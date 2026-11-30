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
        /// <summary>Also pack the finished mod folder into a .7z</summary>
        public bool CreateArchive = true;
        /// <summary>DLC mount priority, null for the automatic value</summary>
        public int? MountPriority;
        /// <summary>TLK string ID of the DLC name, null for the automatic value</summary>
        public int? TlkId;
    }

    public class ConversionResult
    {
        public int Converted;
        public int Skipped;
        public string ModFolder;
        public string ArchivePath;
    }

    /// <summary>
    /// Converts MassEffectModder .mem texture mods into an ME3Tweaks Mod Manager texture override (M3TO) DLC mod
    /// </summary>
    public class Converter
    {
        /// <summary>Keep each TO_ package well below the 2 GB package size limit</summary>
        private const long MaxPackageDataSize = 1_000_000_000;

        private readonly ConversionOptions options;
        private readonly Action<LogLevel, string> log;
        private readonly Action<int, int> progress;

        public Converter(ConversionOptions options, Action<LogLevel, string> log, Action<int, int> progress)
        {
            this.options = options;
            this.log = log;
            this.progress = progress;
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
            var result = new ConversionResult();
            int gameNumber = GameNumber(options.Game);
            var gameRoot = ResolveGameRoot(options.LegendaryEditionRoot, options.Game)
                           ?? throw new DirectoryNotFoundException(L.T("err.gameFolder", gameNumber));

            if (!OodleHelper.EnsureOodleDll(gameRoot, AppDataFolder()))
                throw new Exception(L.T("err.oodle"));

            // 1. Read the .mem files
            log(LogLevel.Info, L.T("log.loadingMap", gameNumber));
            var map = new TextureMap(gameNumber);
            log(LogLevel.Detail, "  " + L.T("log.knownTextures", map.Count));

            // Later .mem files win over earlier ones, like a MEM install
            var modsByCrc = new Dictionary<uint, (MemFile mem, MemEntry entry)>();
            var unresolved = new Dictionary<uint, MemEntry>();
            foreach (var memPath in options.MemFiles)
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
                        result.Skipped++;
                        continue;
                    }
                    if (entry.Tag != MemEntry.FileTextureTag)
                    {
                        result.Skipped++;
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

            var dlcSuffix = SanitizeName(options.ModName);

            // Textures that are not in the vanilla game belong to other mods: look for them in the installed DLC mods
            if (unresolved.Count > 0)
            {
                log(LogLevel.Info, L.T("log.scanStart", unresolved.Count));
                var scanned = ModTextureScanner.Scan(options.Game, gameRoot, unresolved.Keys.ToHashSet(), $"DLC_MOD_{dlcSuffix}", log, progress, ct);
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
                    result.Skipped++;
                }
            }

            if (modsByCrc.Count == 0)
                throw new Exception(L.T("err.nothingToConvert"));

            // 3. Prepare output mod
            var modFolder = Path.Combine(options.OutputFolder, options.ModName.Trim());
            if (Directory.Exists(modFolder))
                Directory.Delete(modFolder, true);
            var defaults = DlcGenerator.DefaultIds(dlcSuffix);
            int mountPriority = options.MountPriority ?? defaults.MountPriority;
            int tlkId = options.TlkId ?? defaults.TlkId;
            log(LogLevel.Info, L.T("log.creatingMod", $"DLC_MOD_{dlcSuffix}"));
            log(LogLevel.Detail, "  " + L.T("log.dlcIds", mountPriority, tlkId));
            var cookedDir = DlcGenerator.CreateDlcMod(modFolder, options.Game, dlcSuffix, options.ModName.Trim(),
                L.T("moddesc.convertedFrom", string.Join(", ", options.MemFiles.Select(Path.GetFileName))), mountPriority, tlkId);
            result.ModFolder = modFolder;

            // 4. Port each texture into TO_ packages and replace its data with the .mem texture
            var manifest = new M3TOManifest { Game = options.Game.ToString() };
            var doneIfps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var convertedCrcs = new HashSet<uint>();
            int packageNumber = 0;
            long currentPackageSize = 0;
            IMEPackage toPackage = null;
            string toPackageName = null;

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
                            toPackageName = $"TO_{dlcSuffix}_{packageNumber:D2}.pcc";
                            toPackage = MEPackageHandler.CreateAndOpenPackage(Path.Combine(cookedDir, toPackageName), options.Game);
                            currentPackageSize = 0;
                        }

                        var newExport = PortTexture(sourceExport, toPackage);
                        // The manifest must name the texture exactly as it is in the TO_ package (Mod Manager looks it up there)
                        ifp = newExport.InstancedFullPath;

                        var dds = mem.ReadEntryData(entry);
                        var image = DdsLoader.Load(dds);
                        var texture = new Texture2D(newExport);
                        var props = newExport.GetProperties();
                        props.RemoveNamedProperty("TextureFileCacheName");
                        props.RemoveNamedProperty("TFCFileGuid");
                        var forcedFormat = entry.MarkToConvert ? image.pixelFormat : PixelFormat.Unknown;
                        var messages = texture.Replace(image, props, isPackageStored: true, forcedNewFormat: forcedFormat,
                            useSuppliedMips: image.HasCompleteMipChain());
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

            if (manifest.Textures.Count == 0)
                throw new Exception(L.T("err.noneConverted"));

            var manifestPath = Path.Combine(cookedDir, $"TextureOverride-{dlcSuffix}.m3to");
            File.WriteAllText(manifestPath, JsonConvert.SerializeObject(manifest, Formatting.Indented));

            result.Converted = convertedCrcs.Count;
            result.Skipped += modsByCrc.Count - convertedCrcs.Count;
            log(LogLevel.Highlight, L.T("log.done", result.Converted, manifest.Textures.Count, result.Skipped));
            log(LogLevel.Highlight, L.T("log.modCreated", modFolder));

            if (options.CreateArchive)
            {
                ct.ThrowIfCancellationRequested();
                log(LogLevel.Info, L.T("log.zipping"));
                result.ArchivePath = Archives.CreateSevenZip(modFolder);
                log(LogLevel.Highlight, L.T("log.zipCreated", result.ArchivePath));
            }
            return result;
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
