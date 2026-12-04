using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using LegendaryExplorerCore.Coalesced;
using LegendaryExplorerCore.GameFilesystem;
using LegendaryExplorerCore.Misc;
using LegendaryExplorerCore.Packages;
using LegendaryExplorerCore.TLK;
using LegendaryExplorerCore.TLK.ME1;

namespace MemToM3TO
{
    /// <summary>A folder at the mod root that Mod Manager adds to the DLC's cooked folder if the user picks it at install time</summary>
    /// <param name="Folder">Null for an option that installs nothing (the "None" choice of a group)</param>
    /// <param name="Group">Options sharing a group are mutually exclusive; null for an independent checkbox</param>
    /// <param name="ImageAssetName">File in the mod's M3Images folder, null for none</param>
    public record AltDlcEntry(string Folder, string FriendlyName, string Description, string Group, bool CheckedByDefault)
    {
        public string ImageAssetName { get; init; }
        public int ImageHeight { get; init; }
        /// <summary>
        /// DLC folders that must all be installed. Without a group, Mod Manager then applies the option by itself;
        /// in a group, the option stays a choice the user can only pick when they are installed. Empty for none
        /// </summary>
        public IReadOnlyList<string> ConditionalDlc { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// Generates a minimal, mountable DLC mod folder plus its moddesc.ini.
    /// Based on the ME3Tweaks starter kit (ME3TweaksCore DLCModGenerator).
    /// </summary>
    public static class DlcGenerator
    {
        private static readonly string[] LE1Languages = { "INT", "ES", "DE", "RA", "FR", "IT", "PLPC", "JA", "GE", "RU", "FE", "IE", "PL" };
        private static readonly string[] LE2LE3Languages = { "INT", "ESN", "DEU", "RUS", "FRA", "ITA", "POL", "JPN" };

        /// <summary>
        /// Creates the DLC folder and returns its CookedPCConsole directory
        /// </summary>
        /// <param name="modFolder">Root folder of the mod (where moddesc.ini goes)</param>
        /// <param name="dlcSuffix">Suffix of the DLC folder name: DLC_MOD_{dlcSuffix}</param>
        /// <param name="mountPriority">DLC load order, see <see cref="MountPriorityRange"/></param>
        /// <param name="tlkId">String ID of the DLC name in the game's TLK files</param>
        /// <param name="altDlcs">Install options, empty for none</param>
        /// <param name="bannerImageName">File in the mod's M3Images folder shown above the description, null for none</param>
        /// <param name="author">Author of the original mod, null to name the converter</param>
        /// <param name="version">Mod version, see <see cref="ToModVersion"/>; 1.0 when it has no number</param>
        public static string CreateDlcMod(string modFolder, MEGame game, string dlcSuffix, string modName, string description, string author, string version, string sourceUrl, string bannerImageName,
            int mountPriority, int tlkId, IReadOnlyList<AltDlcEntry> altDlcs, IReadOnlyList<string> requiredDlc)
        {
            string dlcFolderName = $"DLC_MOD_{dlcSuffix}";
            var contentDirectory = Path.Combine(modFolder, dlcFolderName);
            var cookedDir = Directory.CreateDirectory(Path.Combine(contentDirectory, game.CookedDirName())).FullName;

            int moduleNumber = 6000 + (StableHash(dlcFolderName) % 3000);

            if (game == MEGame.LE1)
            {
                var autoload = new AutoloadIni();
                autoload.GlobalTalkTables.Add($"{dlcFolderName}_GlobalTlk.GlobalTlk_tlk");
                autoload.DLCModNameStrRef = tlkId;
                autoload.ModName = modName;
                autoload.ModMount = mountPriority;
                File.WriteAllText(Path.Combine(contentDirectory, "AutoLoad.ini"), autoload.ToString(), new UTF8Encoding(false));

                var blankTlk = ReadResource("LE1_BlankTlkFile.pcc");
                foreach (var lang in LE1Languages)
                {
                    var langExt = lang == "INT" ? "" : $"_{lang}";
                    var tlkPath = Path.Combine(cookedDir, $"{dlcFolderName}_GlobalTlk{langExt}.pcc");
                    File.WriteAllBytes(tlkPath, blankTlk);

                    using var tlkFile = MEPackageHandler.OpenMEPackage(tlkPath, forceLoadFromDisk: true);
                    foreach (var uIndex in new[] { 1, 2 })
                    {
                        var export = tlkFile.GetUExport(uIndex);
                        var tlk = new ME1TalkFile(export);
                        tlk.StringRefs[0].StringID = tlkId;
                        tlk.StringRefs[0].Data = modName;
                        var huff = new HuffmanCompression();
                        huff.LoadInputData(tlk.StringRefs.ToList());
                        huff.SerializeTalkfileToExport(export);
                    }
                    tlkFile.Save();
                }
            }
            else
            {
                var mf = new MountFile
                {
                    Game = game,
                    MountFlags = game == MEGame.LE2 ? new MountFlag(0, true) : new MountFlag(EME3MountFileFlag.LoadsInSingleplayer),
                    ME2Only_DLCFolderName = dlcFolderName,
                    ME2Only_DLCHumanName = modName,
                    MountPriority = (ushort)mountPriority,
                    TLKID = tlkId
                };
                mf.WriteMountFile(Path.Combine(cookedDir, "Mount.dlc"));

                if (game == MEGame.LE3)
                {
                    using var memory = new MemoryStream(ReadResource("Default_DLC_MOD_StarterKit.bin"));
                    var files = CoalescedConverter.DecompileGame3ToMemory(memory);
                    files["BioEngine.xml"] = files["BioEngine.xml"].Replace("StarterKit", dlcSuffix);
                    var newMemory = CoalescedConverter.CompileFromMemory(files);
                    File.WriteAllBytes(Path.Combine(cookedDir, $"Default_{dlcFolderName}.bin"), newMemory.ToArray());
                }
                else
                {
                    var bioEngineIni = new DuplicatingIni();
                    bioEngineIni["Core.System"]["!CookPaths"].Value = "CLEAR";
                    bioEngineIni["Core.System"]["+SeekFreePCPaths"].Value = $@"..\BIOGame\DLC\{dlcFolderName}\CookedPC";
                    bioEngineIni["Engine.DLCModules"][dlcFolderName].Value = moduleNumber.ToString();
                    bioEngineIni["DLCInfo"]["Version"].Value = "0";
                    bioEngineIni["DLCInfo"]["Flags"].Value = "0";
                    bioEngineIni["DLCInfo"]["Name"].Value = tlkId.ToString();
                    bioEngineIni.WriteToFile(Path.Combine(cookedDir, "BIOEngine.ini"), new UTF8Encoding(false));
                }

                var tlkFilePrefix = game == MEGame.LE3 ? dlcFolderName : $"DLC_{moduleNumber}";
                foreach (var lang in LE2LE3Languages)
                {
                    var strs = new List<TLKStringRef>
                    {
                        new(tlkId, modName),
                        new(tlkId + 1, game == MEGame.LE2 ? $"DLC_{moduleNumber}" : dlcFolderName),
                        new(tlkId + 2, lang),
                        new(tlkId + 3, "Male"),
                        new(tlkId + 3, "Female")
                    };
                    foreach (var str in strs)
                        str.Data += '\0';
                    LegendaryExplorerCore.TLK.ME2ME3.HuffmanCompression.SaveToTlkFile(Path.Combine(cookedDir, $"{tlkFilePrefix}_{lang}.tlk"), strs);
                }
            }

            WriteModDesc(modFolder, game, dlcFolderName, modName, description, author, version, sourceUrl, bannerImageName, altDlcs, requiredDlc);
            return cookedDir;
        }

        /// <summary>
        /// Mod Manager reads modver as a dotted number (a lone integer gets ".0"). Returns the first such number of the text,
        /// e.g. "v1.2b" gives "1.2" and "3" gives "3.0"; null if the text has none
        /// </summary>
        public static string ToModVersion(string text)
        {
            var match = Regex.Match(text ?? "", @"\d{1,9}(?:\.\d{1,9}){0,3}");
            if (!match.Success) return null;
            return match.Value.Contains('.') ? match.Value : match.Value + ".0";
        }

        private static void WriteModDesc(string modFolder, MEGame game, string dlcFolderName, string modName, string description, string author, string version, string sourceUrl,
            string bannerImageName, IReadOnlyList<AltDlcEntry> altDlcs, IReadOnlyList<string> requiredDlc)
        {
            var sb = new StringBuilder();
            sb.AppendLine("[ModManager]");
            sb.AppendLine("cmmver = 9.2");
            sb.AppendLine();
            sb.AppendLine("[ModInfo]");
            sb.AppendLine($"game = {game}");
            sb.AppendLine($"modname = {modName}");
            sb.AppendLine(string.IsNullOrWhiteSpace(author)
                ? "moddev = MEM to M3TO Converter"
                : $"moddev = {author.Replace("\r", " ").Replace("\n", " ").Trim()}");
            sb.AppendLine($"moddesc = {description.Replace("\r", "").Replace("\n", "<br>")}");
            sb.AppendLine($"modver = {ToModVersion(version) ?? "1.0"}");
            if (!string.IsNullOrWhiteSpace(sourceUrl))
                sb.AppendLine($"modsite = {sourceUrl.Trim()}");
            if (bannerImageName != null)
                sb.AppendLine($"bannerimagename = {bannerImageName}");
            // Mod Manager refuses to install the mod if one of these DLC folders is missing
            if (requiredDlc.Count > 0)
                sb.AppendLine($"requireddlc = {string.Join(";", requiredDlc)}");
            sb.AppendLine();
            sb.AppendLine("[CUSTOMDLC]");
            sb.AppendLine($"sourcedirs = {dlcFolderName}");
            sb.AppendLine($"destdirs = {dlcFolderName}");
            if (altDlcs.Count > 0)
            {
                var cookedDirName = game.CookedDirName();
                var entries = altDlcs.Select(a =>
                {
                    // An option tied to other mods is applied by Mod Manager when they are all installed, and greyed out otherwise.
                    // In a group it stays a manual choice, only selectable when they are installed (DLCRequirements)
                    bool automatic = a.ConditionalDlc.Count > 0 && a.Group == null;
                    var fields = new List<string>
                    {
                        automatic ? "Condition=COND_ALL_DLC_PRESENT" : "Condition=COND_MANUAL",
                        $"FriendlyName=\"{StructText(a.FriendlyName)}\"",
                        $"Description=\"{StructText(a.Description)}\""
                    };
                    if (a.Folder == null)
                        fields.Insert(1, "ModOperation=OP_NOTHING");
                    else
                        fields.InsertRange(1, new[] { "ModOperation=OP_ADD_FOLDERFILES_TO_CUSTOMDLC", $"ModAltDLC={a.Folder}", $"ModDestDLC={dlcFolderName}/{cookedDirName}" });
                    if (automatic)
                        fields.Add($"ConditionalDLC=({string.Join(";", a.ConditionalDlc)})");
                    else if (a.Group != null)
                    {
                        fields.Add($"OptionGroup=\"{StructText(a.Group)}\"");
                        // No parentheses: Mod Manager splits this value on ';' itself
                        if (a.ConditionalDlc.Count > 0)
                            fields.Add($"DLCRequirements={string.Join(";", a.ConditionalDlc)}");
                    }
                    if (a.CheckedByDefault && !automatic)
                        fields.Add("CheckedByDefault=true");
                    if (a.ImageAssetName != null)
                    {
                        fields.Add($"ImageAssetName={a.ImageAssetName}");
                        fields.Add($"ImageHeight={a.ImageHeight}");
                    }
                    return "(" + string.Join(", ", fields) + ")";
                });
                sb.AppendLine($"altdlc = ({string.Join(",", entries)})");
            }
            File.WriteAllText(Path.Combine(modFolder, "moddesc.ini"), sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>
        /// Mod Manager's struct parser counts ( ) and [ ] even inside quotes and has no escape for quotes:
        /// keep brackets only if they are balanced
        /// </summary>
        private static string StructText(string text)
        {
            text = text.Replace('(', '[').Replace(')', ']').Replace("\"", "").Replace("\r", "").Replace('\n', ' ');
            int depth = 0;
            foreach (var c in text)
            {
                depth += c == '[' ? 1 : c == ']' ? -1 : 0;
                if (depth < 0) break;
            }
            return depth == 0 ? text : text.Replace("[", "").Replace("]", "");
        }

        /// <summary>
        /// Automatic values: stable "random" numbers derived from the DLC folder name, so converting again gives the same values
        /// </summary>
        public static (int MountPriority, int TlkId) DefaultIds(string dlcSuffix)
        {
            int seed = StableHash($"DLC_MOD_{dlcSuffix}");
            return (4100 + (seed % 3000), 6_000_000 + (seed % 3_000_000));
        }

        /// <summary>
        /// Valid mount priorities for a DLC mod, the same limits as ME3Tweaks Mod Manager's starter kit
        /// </summary>
        public static (int Min, int Max) MountPriorityRange(MEGame game) => game switch
        {
            MEGame.LE1 => (11, 31999),
            MEGame.LE2 => (2501, 31999),
            _ => (4001, 31999)
        };

        internal static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s.ToUpperInvariant())
                    h = h * 31 + c;
                return h & 0x7FFFFFFF;
            }
        }

        private static byte[] ReadResource(string fileName)
        {
            var asm = Assembly.GetExecutingAssembly();
            var resName = asm.GetManifestResourceNames().First(n => n.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase));
            using var stream = asm.GetManifestResourceStream(resName);
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }
    }
}
