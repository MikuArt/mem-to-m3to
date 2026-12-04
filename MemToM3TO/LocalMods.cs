using System.Text.RegularExpressions;
using LegendaryExplorerCore.GameFilesystem;
using LegendaryExplorerCore.Packages;

namespace MemToM3TO
{
    /// <summary>DLC folders found in a mod on disk, with the mod's name and game from its moddesc.ini when it has one</summary>
    public record LocalMod(IReadOnlyList<string> Folders, string Name, string Game);

    /// <summary>
    /// Reads a mod the user has on disk (a Mod Manager mod folder or archive, or an installed DLC folder) to use it as a dependency.
    /// A DLC folder is a "DLC_..." folder that holds a CookedPCConsole folder
    /// </summary>
    public static class LocalMods
    {
        private static readonly Regex DlcFolderName = new(@"^DLC_[A-Za-z0-9_]+$");
        private const string CookedDir = "CookedPCConsole";

        /// <summary>Scans a folder, or a .7z / .zip / .rar without extracting it (only its moddesc.ini is read)</summary>
        public static LocalMod Read(string path, MEGame game)
        {
            List<string> paths;
            string moddesc;
            if (Directory.Exists(path))
            {
                var root = Path.GetFullPath(path).TrimEnd('\\', '/');
                // The chosen folder's own name counts too, so picking a DLC_MOD_ folder itself works
                var parent = Path.GetDirectoryName(root) ?? root;
                paths = Directory.EnumerateDirectories(root, CookedDir, SearchOption.AllDirectories)
                    .Select(d => Path.GetRelativePath(parent, d))
                    .ToList();
                var moddescPath = Path.Combine(root, "moddesc.ini");
                moddesc = File.Exists(moddescPath) ? File.ReadAllText(moddescPath) : null;
            }
            else
            {
                (paths, moddesc) = Archives.ListEntries(path, "moddesc.ini");
            }

            var official = MEDirectories.OfficialDLC(game);
            var folders = paths
                .Select(p => p.Split('\\', '/'))
                .SelectMany(parts => parts.Zip(parts.Skip(1), (folder, child) => (folder, child)))
                .Where(x => x.child.Equals(CookedDir, StringComparison.OrdinalIgnoreCase) && DlcFolderName.IsMatch(x.folder))
                .Select(x => x.folder)
                .Where(f => !official.Contains(f, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new LocalMod(folders, IniValue(moddesc, "modname"), IniValue(moddesc, "game"));
        }

        /// <summary>First "key = value" of an ini text, null if absent</summary>
        private static string IniValue(string ini, string key)
        {
            if (ini == null) return null;
            var match = Regex.Match(ini, $@"^\s*{key}\s*=\s*(.+?)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return match.Success && match.Groups[1].Value.Length > 0 ? match.Groups[1].Value : null;
        }
    }
}
