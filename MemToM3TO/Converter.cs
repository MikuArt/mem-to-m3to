using LegendaryExplorerCore.Compression;
using LegendaryExplorerCore.Packages;
using LegendaryExplorerCore.Packages.CloningImportingAndRelinking;
using LegendaryExplorerCore.Textures;
using LegendaryExplorerCore.Unreal;
using LegendaryExplorerCore.Unreal.Classes;
using Image = LegendaryExplorerCore.Textures.Image;
using Newtonsoft.Json;

namespace MemToM3TO
{
    public class ConversionOptions
    {
        public MEGame Game;
        /// <summary>Root of the Legendary Edition install (the folder that contains "Game")</summary>
        public string LegendaryEditionRoot;
        public List<string> MemFiles = new();
        public string OutputFolder;
        public string ModName;
        /// <summary>Output only a .7z of the mod: the folder is built in a temporary folder, deleted once packed</summary>
        public bool CreateArchive = true;
        /// <summary>DLC mount priority, null for the automatic value</summary>
        public int? MountPriority;
        /// <summary>TLK string ID of the DLC name, null for the automatic value</summary>
        public int? TlkId;
        /// <summary>Author of the original mod (moddesc.ini moddev), null to name the converter</summary>
        public string Author;
        /// <summary>Version of the original mod (moddesc.ini modver), null or empty for 1.0</summary>
        public string Version;
        /// <summary>DLC folder names of the mods that must be installed first (moddesc.ini requireddlc)</summary>
        public List<string> RequiredDlc = new();
        /// <summary>Readable names of the DLC folders named in <see cref="RequiredDlc"/> and the options, for the description; a missing one shows the folder</summary>
        public Dictionary<string, string> DlcNames = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Web page of the original mod (moddesc.ini modsite), null for none</summary>
        public string SourceUrl;
        /// <summary>Text shown above "Converted from: ..." in Mod Manager, null for none</summary>
        public string Description;
        /// <summary>Image shown above the description in Mod Manager, cropped to its 580x47 banner shape; null for none</summary>
        public string BannerPath;
        /// <summary>Part of the banner image to keep when cropping, from 0 to 1 on each axis (0.5, 0.5: the center)</summary>
        public PointF BannerFocus = new(0.5f, 0.5f);
        /// <summary>Choices offered by Mod Manager at install time, in list order. <see cref="MemFiles"/> is the base, always installed</summary>
        public List<InstallOption> InstallOptions = new();
    }

    /// <summary>Files converted separately and installed only if the user picks them in Mod Manager</summary>
    public class InstallOption
    {
        /// <summary>Options sharing a group are mutually exclusive; null for an independent checkbox</summary>
        public string Group;
        public string Name;
        public List<string> MemFiles = new();
        /// <summary>.png or .jpg shown under the option in Mod Manager, null for none</summary>
        public string ImagePath;
        /// <summary>Text shown under the option in Mod Manager, null for the list of converted files</summary>
        public string Description;
        /// <summary>DLC folders that must all be installed; when set, Mod Manager applies the option by itself</summary>
        public List<string> RequiredDlc = new();
    }

    public class ConversionResult
    {
        public int Converted;
        public int Skipped;
        public string ModFolder;
        public string ArchivePath;
    }

    /// <summary>Where the textures of a .mem file are: in the base game, in installed DLC mods (by folder), or nowhere</summary>
    public record FileTextureSources(int Vanilla, IReadOnlyDictionary<string, int> Mods, int NotFound);

    /// <summary>
    /// Converts MassEffectModder .mem texture mods into an ME3Tweaks Mod Manager texture override (M3TO) DLC mod
    /// </summary>
    public class Converter
    {
        /// <summary>
        /// Data size at which a new TO_ package is started. The texture override documentation asks for TO_ files of
        /// 5 to 25 MiB: Mod Manager loads them in memory when it compiles the overrides at install time
        /// </summary>
        private const long MaxPackageDataSize = 20 * 1024 * 1024;

        /// <summary>Mip offsets in a TFC are 32-bit signed: start a new TFC well before 2 GiB</summary>
        private const long MaxTfcSize = 1_500_000_000;

        /// <summary>Mod Manager refuses longer TFC names when it compiles the overrides (BTPTFCEntry.TFC_NAME_MAX_SIZE)</summary>
        private const int MaxTfcNameLength = 60;

        private readonly ConversionOptions options;
        private readonly Action<LogLevel, string> log;
        private readonly Action<int, int> progress;

        public Converter(ConversionOptions options, Action<LogLevel, string> log, Action<int, int> progress)
        {
            this.options = options;
            this.log = log;
            this.progress = progress;
        }

        /// <summary>
        /// Finds, for each .mem file, the installed DLC mods its textures come from, with the same lookup as the conversion:
        /// the base game texture map first, then a scan of the installed mods. Nothing is written
        /// </summary>
        /// <param name="excludedDlcFolder">DLC folder to skip (the mod being made, if an earlier version is installed)</param>
        public static Dictionary<string, FileTextureSources> DetectTextureSources(MEGame game, string legendaryEditionRoot, IReadOnlyList<string> memFiles,
            string excludedDlcFolder, Action<LogLevel, string> log, Action<int, int> progress, CancellationToken ct)
        {
            int gameNumber = GameNumber(game);
            var gameRoot = ResolveGameRoot(legendaryEditionRoot, game)
                           ?? throw new DirectoryNotFoundException(L.T("err.gameFolder", gameNumber));
            if (!OodleHelper.EnsureOodleDll(gameRoot, AppDataFolder()))
                throw new Exception(L.T("err.oodle"));

            log(LogLevel.Info, L.T("log.loadingMap", gameNumber));
            var map = new TextureMap(gameNumber);
            var crcsByFile = new Dictionary<string, HashSet<uint>>(StringComparer.OrdinalIgnoreCase);
            foreach (var memPath in memFiles)
            {
                ct.ThrowIfCancellationRequested();
                var mem = new MemFile(memPath);
                var memName = Path.GetFileName(memPath);
                if (!mem.IsLegendaryEdition)
                    throw new InvalidDataException(L.T("log.memOT", memName));
                if (mem.GameId != gameNumber)
                    throw new InvalidDataException(L.T("err.memWrongGame", memName, mem.GameId, gameNumber));
                crcsByFile[memPath] = mem.Entries.Where(e => !e.IsMovie && e.Tag == MemEntry.FileTextureTag).Select(e => e.Crc).ToHashSet();
            }

            var unresolved = crcsByFile.Values.SelectMany(c => c).Where(crc => map.Find(crc) == null).ToHashSet();
            var modsByCrc = new Dictionary<uint, HashSet<string>>();
            if (unresolved.Count > 0)
            {
                log(LogLevel.Info, L.T("log.scanStart", unresolved.Count));
                var dlcDir = Path.Combine(gameRoot, "BioGame", "DLC");
                foreach (var (crc, locations) in ModTextureScanner.Scan(game, gameRoot, unresolved, excludedDlcFolder, log, progress, ct))
                    modsByCrc[crc] = locations.Select(l => Path.GetRelativePath(dlcDir, l.packagePath).Split('\\', '/')[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            // A texture is often copied into several mods (frameworks, patches): one of them is enough. The more specific
            // mod (fewer packages) is the likelier source
            var packageCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int PackageCount(string folder)
            {
                if (!packageCounts.TryGetValue(folder, out var count))
                    packageCounts[folder] = count = Directory.EnumerateFiles(Path.Combine(gameRoot, "BioGame", "DLC", folder), "*.pcc", SearchOption.AllDirectories).Count();
                return count;
            }

            var result = new Dictionary<string, FileTextureSources>(StringComparer.OrdinalIgnoreCase);
            foreach (var (file, crcs) in crcsByFile)
            {
                int vanilla = crcs.Count(crc => !unresolved.Contains(crc));
                var inMods = crcs.Where(modsByCrc.ContainsKey).ToList();
                int notFound = crcs.Count - vanilla - inMods.Count;

                // 1. Mods that alone have some of the textures; 2. the remaining textures, mod covering the most first
                var chosen = inMods.Where(crc => modsByCrc[crc].Count == 1).Select(crc => modsByCrc[crc].First())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var left = inMods.Where(crc => !modsByCrc[crc].Overlaps(chosen)).ToList();
                while (left.Count > 0)
                {
                    var best = left.SelectMany(crc => modsByCrc[crc]).GroupBy(f => f, StringComparer.OrdinalIgnoreCase)
                        .OrderByDescending(g => g.Count()).ThenBy(g => PackageCount(g.Key)).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                        .First().Key;
                    chosen.Add(best);
                    left.RemoveAll(crc => modsByCrc[crc].Contains(best));
                }

                // Each texture counts for one chosen mod: its own if it is in a single one
                var mods = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var crc in inMods)
                {
                    var folder = modsByCrc[crc].Where(chosen.Contains).OrderBy(PackageCount).First();
                    mods[folder] = mods.GetValueOrDefault(folder) + 1;
                }
                result[file] = new FileTextureSources(vanilla, mods, notFound);
            }
            return result;
        }

        public static int GameNumber(MEGame game) => game switch
        {
            MEGame.LE1 => 1,
            MEGame.LE2 => 2,
            MEGame.LE3 => 3,
            _ => throw new ArgumentException(L.T("err.unsupportedGame"))
        };

        /// <summary>
        /// Resolves the game folder (Game\ME1, Game\ME2 or Game\ME3) from the selected install folder
        /// </summary>
        public static string ResolveGameRoot(string selectedFolder, MEGame game)
        {
            if (string.IsNullOrWhiteSpace(selectedFolder) || !Directory.Exists(selectedFolder))
                return null;
            var gameSub = $"ME{GameNumber(game)}";
            var candidates = new[]
            {
                Path.Combine(selectedFolder, "Game", gameSub),
                Path.Combine(selectedFolder, gameSub),
                selectedFolder
            };
            return candidates.FirstOrDefault(c => Directory.Exists(Path.Combine(c, "BioGame", "CookedPCConsole")));
        }

        public ConversionResult Run(CancellationToken ct)
        {
            if (!options.CreateArchive)
                return Build(Path.Combine(options.OutputFolder, options.ModName.Trim()), ct);

            // Next to the output, so the files stay on the same drive; removed even if the conversion fails or is cancelled
            var tempRoot = Path.Combine(options.OutputFolder, ".MemToM3TO-temp");
            try
            {
                var result = Build(Path.Combine(tempRoot, options.ModName.Trim()), ct);
                ct.ThrowIfCancellationRequested();
                log(LogLevel.Info, L.T("log.zipping"));
                result.ArchivePath = Archives.CreateSevenZip(result.ModFolder, Path.Combine(options.OutputFolder, options.ModName.Trim() + ".7z"));
                result.ModFolder = null;
                log(LogLevel.Highlight, L.T("log.zipCreated", result.ArchivePath));
                return result;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempRoot))
                        Directory.Delete(tempRoot, true);
                }
                catch (Exception ex)
                {
                    log(LogLevel.Warning, L.T("log.tempNotDeleted", tempRoot, ex.Message));
                }
            }
        }

        /// <summary>Converts the textures into a mod folder at <paramref name="modFolder"/>, replacing any previous one</summary>
        private ConversionResult Build(string modFolder, CancellationToken ct)
        {
            var result = new ConversionResult();
            int gameNumber = GameNumber(options.Game);
            var gameRoot = ResolveGameRoot(options.LegendaryEditionRoot, options.Game)
                           ?? throw new DirectoryNotFoundException(L.T("err.gameFolder", gameNumber));

            if (!OodleHelper.EnsureOodleDll(gameRoot, AppDataFolder()))
                throw new Exception(L.T("err.oodle"));

            log(LogLevel.Info, L.T("log.loadingMap", gameNumber));
            var map = new TextureMap(gameNumber);
            log(LogLevel.Detail, "  " + L.T("log.knownTextures", map.Count));

            if (options.MemFiles.Count == 0 && options.InstallOptions.Count == 0)
                throw new Exception(L.T("err.nothingToConvert"));

            var dlcSuffix = SanitizeName(options.ModName);
            var dlcFolderName = $"DLC_MOD_{dlcSuffix}";

            // Each option goes in its own folder at the mod root; Mod Manager copies the chosen ones into the DLC at install time
            var optionFolders = options.InstallOptions.Select((o, i) => $"Options/{i + 1:D2}_{SanitizeName(o.Name)}").ToList();
            var altDlcs = BuildAltDlcs(options.InstallOptions, optionFolders);

            // Prepare output mod
            if (Directory.Exists(modFolder))
                Directory.Delete(modFolder, true);
            for (int i = 0; i < options.InstallOptions.Count; i++)
            {
                var imagePath = options.InstallOptions[i].ImagePath;
                if (string.IsNullOrEmpty(imagePath)) continue;
                var assetName = $"{i + 1:D2}_{SanitizeName(options.InstallOptions[i].Name)}.jpg";
                var height = SaveOptionImage(imagePath, Path.Combine(modFolder, "M3Images", assetName));
                altDlcs[i] = altDlcs[i] with { ImageAssetName = assetName, ImageHeight = height };
            }
            string bannerName = null;
            if (!string.IsNullOrEmpty(options.BannerPath))
            {
                bannerName = "banner.png";
                SaveBanner(options.BannerPath, options.BannerFocus, Path.Combine(modFolder, "M3Images", bannerName));
            }
            var defaults = DlcGenerator.DefaultIds(dlcSuffix);
            int mountPriority = options.MountPriority ?? defaults.MountPriority;
            int tlkId = options.TlkId ?? defaults.TlkId;
            log(LogLevel.Info, L.T("log.creatingMod", dlcFolderName));
            log(LogLevel.Detail, "  " + L.T("log.dlcIds", mountPriority, tlkId));
            var cookedDir = DlcGenerator.CreateDlcMod(modFolder, options.Game, dlcSuffix, options.ModName.Trim(),
                ModDescription(), options.Author, options.Version, options.SourceUrl, bannerName, mountPriority, tlkId, WithNoneOptions(altDlcs), options.RequiredDlc);
            result.ModFolder = modFolder;

            // Units: the base into the DLC, then each option into its folder. Manifest names sort in this order, and
            // Mod Manager lets the later manifest win, so options override the base and later options earlier ones
            var units = new List<(string label, IReadOnlyList<string> files, string outDir, string unitSuffix, string manifestName)>();
            if (options.MemFiles.Count > 0)
                units.Add((null, options.MemFiles, cookedDir, dlcSuffix, $"TextureOverride-{dlcSuffix}.m3to"));
            for (int i = 0; i < options.InstallOptions.Count; i++)
            {
                var label = altDlcs[i].Group == null ? altDlcs[i].FriendlyName : $"{altDlcs[i].Group} › {altDlcs[i].FriendlyName}";
                var outDir = Directory.CreateDirectory(Path.Combine(modFolder, optionFolders[i])).FullName;
                units.Add((label, options.InstallOptions[i].MemFiles, outDir, $"{dlcSuffix}_O{i + 1:D2}", $"TextureOverride-{dlcSuffix}_{i + 1:D2}.m3to"));
            }

            int totalEntries = 0;
            foreach (var unit in units)
            {
                if (unit.label != null)
                    log(LogLevel.Highlight, L.T("log.option", unit.label));
                var (converted, skipped, entries) = ConvertUnit(unit.files, unit.outDir, unit.unitSuffix, unit.manifestName,
                    dlcFolderName, gameRoot, gameNumber, map, ct);
                if (entries == 0)
                    throw new Exception(unit.label == null ? L.T("err.noneConverted") : L.T("err.optionEmpty", unit.label));
                result.Converted += converted;
                result.Skipped += skipped;
                totalEntries += entries;
            }

            log(LogLevel.Highlight, L.T("log.done", result.Converted, totalEntries, result.Skipped));
            if (!options.CreateArchive)
                log(LogLevel.Highlight, L.T("log.modCreated", modFolder));
            return result;
        }

        /// <summary>The moddesc entries of the install options, in list order (see <see cref="WithNoneOptions"/> for the None choices)</summary>
        internal static List<AltDlcEntry> BuildAltDlcs(IReadOnlyList<InstallOption> installOptions, IReadOnlyList<string> optionFolders)
        {
            var altDlcs = new List<AltDlcEntry>();
            // Group name as first written: Mod Manager compares group names case-sensitively
            var groupNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < installOptions.Count; i++)
            {
                var option = installOptions[i];
                var group = string.IsNullOrWhiteSpace(option.Group) ? null : option.Group.Trim();
                if (group != null)
                    group = groupNames.TryAdd(group, group) ? group : groupNames[group];
                // Mod Manager needs exactly one option checked by default per group: the first one that needs no other mod
                // (one that does may not be selectable); see WithNoneOptions when they all do
                bool checkedByDefault = group == null
                    || option.RequiredDlc.Count == 0 && !altDlcs.Any(a => a.Group == group && a.CheckedByDefault);
                altDlcs.Add(new AltDlcEntry(optionFolders[i], option.Name.Trim(),
                    option.Description ?? L.T("moddesc.convertedFrom", string.Join(", ", option.MemFiles.Select(Path.GetFileName))), group, checkedByDefault)
                {
                    ConditionalDlc = option.RequiredDlc
                });
            }
            return altDlcs;
        }

        /// <summary>
        /// Adds a "None" option after the last option of each group, so the user can skip a group at install time.
        /// It is checked by default only when every option of the group needs other mods
        /// </summary>
        internal static List<AltDlcEntry> WithNoneOptions(IReadOnlyList<AltDlcEntry> altDlcs)
        {
            var result = new List<AltDlcEntry>();
            for (int i = 0; i < altDlcs.Count; i++)
            {
                result.Add(altDlcs[i]);
                var group = altDlcs[i].Group;
                bool lastOfGroup = group != null && !altDlcs.Skip(i + 1).Any(a => a.Group == group);
                // The default when every option of the group needs other mods
                if (lastOfGroup)
                    result.Add(new AltDlcEntry(null, L.T("moddesc.none"), L.T("moddesc.noneDescription"), group,
                        !altDlcs.Any(a => a.Group == group && a.CheckedByDefault)));
            }
            return result;
        }

        /// <summary>
        /// Converts one set of .mem files into TO_ packages, a TFC and a manifest in <paramref name="outDir"/>.
        /// Later files win over earlier ones, like a MEM install
        /// </summary>
        /// <param name="unitSuffix">Makes the TO_ and TFC names unique across the base and the options</param>
        /// <returns>Textures converted, skipped, and manifest entries (0: nothing written)</returns>
        private (int converted, int skipped, int entries) ConvertUnit(IReadOnlyList<string> memFiles, string outDir, string unitSuffix,
            string manifestName, string dlcFolderName, string gameRoot, int gameNumber, TextureMap map, CancellationToken ct)
        {
            int skipped = 0;
            // Later .mem files win over earlier ones, like a MEM install
            var modsByCrc = new Dictionary<uint, (MemFile mem, MemEntry entry)>();
            var unresolved = new Dictionary<uint, MemEntry>();
            foreach (var memPath in memFiles)
            {
                ct.ThrowIfCancellationRequested();
                var mem = new MemFile(memPath);
                var memName = Path.GetFileName(memPath);
                if (!mem.IsLegendaryEdition)
                    throw new InvalidDataException(L.T("log.memOT", memName));
                if (mem.GameId != gameNumber)
                    throw new InvalidDataException(L.T("err.memWrongGame", memName, mem.GameId, gameNumber));

                log(LogLevel.Info, L.T("log.memTextures", memName, mem.Entries.Count));
                foreach (var entry in mem.Entries)
                {
                    if (entry.IsMovie)
                    {
                        log(LogLevel.Warning, "  " + L.T("log.skipMovie", entry.Name));
                        skipped++;
                        continue;
                    }
                    if (entry.Tag != MemEntry.FileTextureTag)
                    {
                        skipped++;
                        continue;
                    }
                    modsByCrc[entry.Crc] = (mem, entry);
                }
            }

            // 2. Group the export occurrences by package so each game package is opened once
            var workByPackage = new Dictionary<string, List<(int exportIndex, uint crc)>>(StringComparer.OrdinalIgnoreCase);
            void AddWork(string packagePath, int exportIndex, uint crc)
            {
                if (!workByPackage.TryGetValue(packagePath, out var list))
                    workByPackage[packagePath] = list = new();
                list.Add((exportIndex, crc));
            }

            foreach (var (crc, mod) in modsByCrc)
            {
                var mapEntry = map.Find(crc);
                if (mapEntry == null)
                {
                    unresolved[crc] = mod.entry;
                    continue;
                }
                foreach (var pkg in mapEntry.Packages)
                    AddWork(MapPathToGamePath(gameRoot, gameNumber, pkg.PackagePath), pkg.ExportIndex, crc);
            }

            // Textures that are not in the vanilla game belong to other mods: look for them in the installed DLC mods
            if (unresolved.Count > 0)
            {
                log(LogLevel.Info, L.T("log.scanStart", unresolved.Count));
                var scanned = ModTextureScanner.Scan(options.Game, gameRoot, unresolved.Keys.ToHashSet(), dlcFolderName, log, progress, ct);
                foreach (var (crc, locations) in scanned)
                {
                    foreach (var (packagePath, exportIndex) in locations)
                        AddWork(packagePath, exportIndex, crc);
                    unresolved.Remove(crc);
                }
                log(LogLevel.Detail, "  " + L.T("log.scanFound", scanned.Count));
                foreach (var (crc, entry) in unresolved)
                {
                    log(LogLevel.Warning, "  " + L.T("log.skipMissingMod", string.IsNullOrEmpty(entry.Name) ? L.T("common.unnamed") : entry.Name, crc.ToString("X8")));
                    modsByCrc.Remove(crc);
                    skipped++;
                }
            }

            if (modsByCrc.Count == 0)
                return (0, skipped, 0);

            // 4. Port each texture into TO_ packages and replace its data with the .mem texture
            var manifest = new M3TOManifest { Game = options.Game.ToString() };
            var doneIfps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var convertedCrcs = new HashSet<uint>();
            int packageNumber = 0;
            long currentPackageSize = 0;
            IMEPackage toPackage = null;
            string toPackageName = null;

            // Large mips go to the mod's own texture file cache, like game textures; the 6 smallest stay in the package.
            // The game finds the TFC by name in the installed DLC folder at runtime
            int tfcNumber = 0;
            string tfcName = null, tfcPath = null;
            void StartNewTfc()
            {
                tfcNumber++;
                tfcName = TfcName(unitSuffix, tfcNumber);
                tfcPath = Path.Combine(outDir, tfcName + ".tfc");
                // Create it up front: when the TFC does not exist, Texture2D.Replace looks for one of the same name
                // in the installed game and would append to it
                using var fs = new FileStream(tfcPath, FileMode.CreateNew, FileAccess.Write);
                fs.Write(Guid.NewGuid().ToByteArray());
            }
            StartNewTfc();

            void SaveCurrentPackage()
            {
                if (toPackage == null) return;
                log(LogLevel.Info, L.T("log.saving", toPackageName));
                toPackage.Save();
                toPackage.Dispose();
                toPackage = null;
            }

            int processed = 0;
            var packages = workByPackage.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var packagePath in packages)
            {
                ct.ThrowIfCancellationRequested();
                progress(processed++, packages.Count);

                if (!File.Exists(packagePath))
                {
                    log(LogLevel.Warning, "  " + L.T("log.packageMissing", Path.GetRelativePath(gameRoot, packagePath)));
                    continue;
                }

                var wanted = workByPackage[packagePath];
                var wantedIndices = wanted.Select(w => w.exportIndex).ToHashSet();
                using var sourcePackage = MEPackageHandler.UnsafePartialLoad(packagePath,
                    exp => wantedIndices.Contains(exp.UIndex - 1) || exp.ClassName == "Package");

                foreach (var (exportIndex, crc) in wanted)
                {
                    if (exportIndex < 0 || exportIndex >= sourcePackage.ExportCount)
                        continue;
                    var sourceExport = sourcePackage.Exports[exportIndex];
                    if (!sourceExport.IsTexture())
                        continue;
                    // Path of the object in memory: for exports that are not forced exports it starts with the package file name
                    var ifp = sourceExport.MemoryFullPath;
                    if (!doneIfps.Add(ifp))
                        continue; // Already overridden from another package

                    var (mem, entry) = modsByCrc[crc];
                    try
                    {
                        if (toPackage == null || currentPackageSize > MaxPackageDataSize)
                        {
                            SaveCurrentPackage();
                            packageNumber++;
                            toPackageName = $"TO_{unitSuffix}_{packageNumber:D2}.pcc";
                            toPackage = MEPackageHandler.CreateAndOpenPackage(Path.Combine(outDir, toPackageName), options.Game);
                            currentPackageSize = 0;
                        }
                        if (new FileInfo(tfcPath).Length > MaxTfcSize)
                            StartNewTfc();

                        var newExport = PortTexture(sourceExport, toPackage);
                        // The manifest must name the texture exactly as it is in the TO_ package (Mod Manager looks it up there)
                        ifp = newExport.InstancedFullPath;

                        var dds = mem.ReadEntryData(entry);
                        var image = DdsLoader.Load(dds);
                        var texture = new Texture2D(newExport);
                        var props = newExport.GetProperties();
                        var forcedFormat = entry.MarkToConvert ? image.pixelFormat : PixelFormat.Unknown;
                        // Keep the game's storage: textures the game streams from a TFC go to ours; textures it keeps
                        // in the package (NeverStream, e.g. some UI textures) stay there.
                        // Replace sets TextureFileCacheName and TFCFileGuid (or removes them if every mip ends up in the package)
                        var packageStored = texture.GetTopMip().IsPackageStored;
                        var messages = texture.Replace(image, props, forcedTFCName: tfcName, forcedTFCPath: tfcPath,
                            isPackageStored: packageStored, forcedNewFormat: forcedFormat, useSuppliedMips: image.HasCompleteMipChain());
                        foreach (var m in messages)
                            log(LogLevel.Detail, $"  {ifp} : {m}");

                        currentPackageSize += newExport.DataSize;
                        manifest.Textures.Add(new M3TOTexture { SourcePackage = toPackageName, TextureIFP = ifp });
                        convertedCrcs.Add(crc);
                        log(LogLevel.Success, "  " + L.T("log.textureOk", ifp));
                    }
                    catch (Exception ex)
                    {
                        log(LogLevel.Error, "  " + L.T("log.textureError", ifp, ex.Message));
                    }
                }
            }
            SaveCurrentPackage();
            progress(packages.Count, packages.Count);
            // Only its GUID: every texture of the last batch ended up package stored
            if (new FileInfo(tfcPath).Length <= 16)
                File.Delete(tfcPath);

            if (manifest.Textures.Count > 0)
                File.WriteAllText(Path.Combine(outDir, manifestName), JsonConvert.SerializeObject(manifest, Formatting.Indented));
            return (convertedCrcs.Count, skipped + modsByCrc.Count - convertedCrcs.Count, manifest.Textures.Count);
        }

        /// <summary>
        /// Copies a texture export into a TO_ package so that its path there is the path of the object in memory
        /// </summary>
        public static ExportEntry PortTexture(ExportEntry sourceExport, IMEPackage toPackage)
        {
            var rop = new RelinkerOptionsPackage { CheckImportsWhenExportingToPackage = false };
            // Textures under a non-package parent (e.g. the faces of a TextureCube) get a stand-in parent chain:
            // porting the real parent would drag in its data and its other textures
            var targetParent = HasOnlyPackageAncestors(sourceExport) ? null : EnsureParentChain(toPackage, sourceExport.Parent, LinkerPackageName(sourceExport));
            EntryExporter.ExportExportToPackage(sourceExport, toPackage, out var ported, customROP: rop, targetParent: targetParent);
            return (ExportEntry)ported;
        }

        private static bool HasOnlyPackageAncestors(ExportEntry export)
        {
            for (var parent = export.Parent; parent != null; parent = parent.Parent)
            {
                if (parent.ClassName != "Package")
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Recreates the parent chain of a source entry as Package exports with the same names, so the texture keeps its full path
        /// </summary>
        /// <param name="linkerName">Package file name to put at the root, for objects that are not forced exports (null otherwise)</param>
        private static IEntry EnsureParentChain(IMEPackage package, IEntry sourceParent, string linkerName)
        {
            if (sourceParent == null)
                return linkerName == null ? null : FindOrCreatePackage(package, new NameReference(linkerName), null);
            var parent = EnsureParentChain(package, sourceParent.Parent, linkerName);
            return FindOrCreatePackage(package, sourceParent.ObjectName, parent);
        }

        private static IEntry FindOrCreatePackage(IMEPackage package, NameReference name, IEntry parent)
        {
            var existing = package.Exports.FirstOrDefault(e => e.ObjectName == name && e.Parent == parent);
            return existing ?? package.CreateExport(name, "Package", parent);
        }

        /// <summary>
        /// Same rule as LegendaryExplorerCore's porting: a root that is not a forced export lives under its package file
        /// </summary>
        private static string LinkerPackageName(ExportEntry export)
        {
            IEntry root = export;
            while (root.Parent != null)
                root = root.Parent;
            return root.InstancedFullPath != root.MemoryFullPath ? export.FileRef.FileNameNoExtension : null;
        }

        /// <summary>
        /// Map paths are relative to the LE install root, e.g. /Game/ME1/BioGame/CookedPCConsole/X.pcc
        /// </summary>
        private static string MapPathToGamePath(string gameRoot, int gameNumber, string mapPath)
        {
            var gameRelPath = mapPath.Replace('/', '\\').TrimStart('\\');
            var gamePrefix = $"Game\\ME{gameNumber}\\";
            if (gameRelPath.StartsWith(gamePrefix, StringComparison.OrdinalIgnoreCase))
                gameRelPath = gameRelPath[gamePrefix.Length..];
            return Path.Combine(gameRoot, gameRelPath);
        }

        /// <summary>
        /// Textures_DLC_MOD_{suffix}, then _2, _3... A name too long for Mod Manager is shortened and given a hash
        /// of the full suffix so it stays unique
        /// </summary>
        public static string TfcName(string dlcSuffix, int number)
        {
            var end = number > 1 ? $"_{number}" : "";
            var name = $"Textures_DLC_MOD_{dlcSuffix}{end}";
            if (name.Length <= MaxTfcNameLength)
                return name;
            var hash = $"_{DlcGenerator.StableHash(dlcSuffix):X8}";
            var prefix = "Textures_DLC_MOD_";
            return prefix + dlcSuffix[..(MaxTfcNameLength - prefix.Length - hash.Length - end.Length)] + hash + end;
        }

        /// <summary>Largest width kept for option images: Mod Manager shows them in a narrow panel</summary>
        private const int MaxOptionImageWidth = 800;
        /// <summary>Height Mod Manager shows option images at, at most (it accepts 1 to 1039)</summary>
        private const int MaxOptionImageHeight = 300;

        /// <summary>Saves a downscaled JPEG copy of the image and returns the height Mod Manager should show it at</summary>
        private static int SaveOptionImage(string sourcePath, string destPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
            using var source = ImageLoader.Load(sourcePath);
            double scale = Math.Min(1.0, (double)MaxOptionImageWidth / source.Width);
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            using (var resized = new Bitmap(width, height))
            {
                using (var g = Graphics.FromImage(resized))
                {
                    g.Clear(Color.Black); // JPEG has no transparency
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(source, 0, 0, width, height);
                }
                var jpeg = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid);
                using var parameters = new System.Drawing.Imaging.EncoderParameters(1);
                parameters.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                resized.Save(destPath, jpeg, parameters);
            }
            return Math.Min(height, MaxOptionImageHeight);
        }

        /// <summary>Saves the image as a PNG banner, at twice the size Mod Manager shows, cropped around <paramref name="focus"/></summary>
        private static void SaveBanner(string sourcePath, PointF focus, string destPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
            using var source = ImageLoader.Load(sourcePath);
            using var banner = ImageLoader.RenderBanner(source, ImageLoader.BannerShape.Width * 2, ImageLoader.BannerShape.Height * 2, focus);
            banner.Save(destPath, System.Drawing.Imaging.ImageFormat.Png);
        }

        /// <summary>The user's description, the mods it depends on, then the list of converted files</summary>
        private string ModDescription()
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(options.Description))
                parts.Add(options.Description.Trim());
            string DlcName(string folder) => options.DlcNames.TryGetValue(folder, out var n) && !string.IsNullOrWhiteSpace(n) ? n : folder;
            var dependencies = new List<string>();
            if (options.RequiredDlc.Count > 0)
                dependencies.Add(L.T("moddesc.required", string.Join(", ", options.RequiredDlc.Select(DlcName))));
            var patches = options.InstallOptions.Where(o => o.RequiredDlc.Count > 0)
                .Select(o => $"{string.Join(" + ", o.RequiredDlc.Select(DlcName))} (→ {o.Name.Trim()})").ToList();
            if (patches.Count > 0)
                dependencies.Add(L.T("moddesc.autoPatches", string.Join(", ", patches)));
            if (dependencies.Count > 0)
                parts.Add(string.Join("\n", dependencies));
            var allFiles = options.MemFiles.Concat(options.InstallOptions.SelectMany(o => o.MemFiles));
            parts.Add(L.T("moddesc.convertedFrom", string.Join(", ", allFiles.Select(Path.GetFileName))));
            return string.Join("\n\n", parts);
        }

        public static string SanitizeName(string name)
        {
            var chars = name.Trim().Where(c => char.IsAsciiLetterOrDigit(c) || c == '_').ToArray();
            var s = new string(chars);
            return string.IsNullOrEmpty(s) ? "TextureMod" : s;
        }

        private static string AppDataFolder()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MemToM3TO");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public class M3TOManifest
    {
        [JsonProperty("game")]
        public string Game { get; set; }

        [JsonProperty("textures")]
        public List<M3TOTexture> Textures { get; set; } = new();
    }

    public class M3TOTexture
    {
        [JsonProperty("sourcepackage")]
        public string SourcePackage { get; set; }

        [JsonProperty("textureifp")]
        public string TextureIFP { get; set; }
    }
}
