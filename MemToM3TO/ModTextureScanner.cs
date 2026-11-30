using System.Collections.Concurrent;
using LegendaryExplorerCore.GameFilesystem;
using LegendaryExplorerCore.Packages;
using LegendaryExplorerCore.Unreal;
using LegendaryExplorerCore.Unreal.Classes;

namespace MemToM3TO
{
    /// <summary>
    /// Finds textures that are not in the vanilla texture map by computing the CRC of every texture
    /// in the installed DLC mods, the same way MassEffectModder does when it scans a game.
    /// </summary>
    public static class ModTextureScanner
    {
        /// <summary>
        /// Scans the installed (non official) DLC folders for textures matching the given CRCs
        /// </summary>
        /// <param name="gameRoot">Game folder, e.g. ...\Game\ME2</param>
        /// <param name="excludedDlcFolder">DLC folder to skip (the mod being generated)</param>
        /// <returns>CRC -> list of (absolute package path, 0-based export index)</returns>
        public static Dictionary<uint, List<(string packagePath, int exportIndex)>> Scan(MEGame game, string gameRoot, HashSet<uint> crcs,
            string excludedDlcFolder, Action<LogLevel, string> log, Action<int, int> progress, CancellationToken ct)
        {
            var found = new ConcurrentDictionary<uint, ConcurrentBag<(string, int)>>();
            var dlcDir = Path.Combine(gameRoot, "BioGame", "DLC");
            if (!Directory.Exists(dlcDir))
                return new();

            var official = MEDirectories.OfficialDLC(game).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var modFolders = Directory.GetDirectories(dlcDir)
                .Where(d => !official.Contains(Path.GetFileName(d)) && !Path.GetFileName(d).Equals(excludedDlcFolder, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (modFolders.Count == 0)
            {
                log(LogLevel.Detail, "  " + L.T("log.scanNoMods"));
                return new();
            }
            log(LogLevel.Detail, "  " + L.T("log.scanMods", string.Join(", ", modFolders.Select(Path.GetFileName))));

            var packages = modFolders.SelectMany(d => Directory.EnumerateFiles(d, "*.pcc", SearchOption.AllDirectories))
                .Where(p => !Path.GetFileName(p).StartsWith("TO_", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var tfcs = modFolders.SelectMany(d => Directory.EnumerateFiles(d, "*.tfc", SearchOption.AllDirectories)).ToList();

            int done = 0;
            var options = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.ForEach(packages, options, packagePath =>
            {
                try
                {
                    using var package = MEPackageHandler.UnsafePartialLoad(packagePath, exp => exp.IsTexture());
                    for (int i = 0; i < package.ExportCount; i++)
                    {
                        var export = package.Exports[i];
                        if (!export.IsTexture() || export.IsDefaultObject)
                            continue;
                        uint crc;
                        try
                        {
                            crc = ComputeCrc(export, gameRoot, tfcs);
                        }
                        catch
                        {
                            continue; // Missing TFC or unreadable texture
                        }
                        if (crc != 0 && crcs.Contains(crc))
                            found.GetOrAdd(crc, _ => new()).Add((packagePath, i));
                    }
                }
                catch (Exception ex)
                {
                    log(LogLevel.Warning, "  " + L.T("log.memReadError", Path.GetFileName(packagePath), ex.Message));
                }
                progress(Interlocked.Increment(ref done), packages.Count);
            });

            return found.ToDictionary(kv => kv.Key, kv => kv.Value.Distinct().ToList());
        }

        private static uint ComputeCrc(ExportEntry export, string gameRoot, List<string> tfcs)
        {
            var properties = export.GetProperties();
            var format = properties.GetProp<EnumProperty>("Format");
            if (format == null)
                return 0;
            var cache = properties.GetProp<NameProperty>("TextureFileCacheName");
            var mips = Texture2D.GetTexture2DMipInfos(export, cache?.Value);
            var topMip = mips.FirstOrDefault(x => x.storageType != StorageTypes.empty);
            return topMip == null ? 0 : Texture2D.GetMipCRC(topMip, format.Value, gameRoot, tfcs);
        }
    }
}
