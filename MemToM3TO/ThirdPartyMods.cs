using System.Net.Http;
using LegendaryExplorerCore.Packages;
using Newtonsoft.Json.Linq;

namespace MemToM3TO
{
    /// <summary>A DLC mod known to ME3Tweaks: Mod Manager identifies mods by their DLC folder name</summary>
    public record KnownDlcMod(string Folder, string Name, string ModSite);

    /// <summary>
    /// ME3Tweaks Third Party Mod Identification database, the one Mod Manager uses to show DLC folder names as mod names.
    /// Cached on disk for a week; the cache is used when the service cannot be reached
    /// </summary>
    public static class ThirdPartyMods
    {
        private const string ServiceUrl = "https://me3tweaks.com/modmanager/services/thirdpartyidentificationservice?highprioritysupport=true&allgames=true";
        private static readonly TimeSpan CacheAge = TimeSpan.FromDays(7);
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
        private static readonly SemaphoreSlim Lock = new(1, 1);
        private static JObject database;

        static ThirdPartyMods() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("MemToM3TO");

        private static string CachePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MemToM3TO", "thirdpartymods.json");

        /// <summary>Known DLC mods of the game, sorted by name. Throws if neither the service nor the cache is available</summary>
        public static async Task<IReadOnlyList<KnownDlcMod>> GetAsync(MEGame game, CancellationToken ct = default)
        {
            var db = await LoadAsync(ct);
            if (db[game.ToString()] is not JObject mods)
                return Array.Empty<KnownDlcMod>();
            return mods.Properties()
                .Select(p => new KnownDlcMod(p.Name, ((string)p.Value["modname"])?.Trim() is { Length: > 0 } n ? n : p.Name, (string)p.Value["modsite"]))
                .OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static async Task<JObject> LoadAsync(CancellationToken ct)
        {
            await Lock.WaitAsync(ct);
            try
            {
                if (database != null)
                    return database;
                var cache = new FileInfo(CachePath);
                if (cache.Exists && DateTime.UtcNow - cache.LastWriteTimeUtc < CacheAge)
                    return database = JObject.Parse(await File.ReadAllTextAsync(cache.FullName, ct));
                try
                {
                    var text = await Http.GetStringAsync(ServiceUrl, ct);
                    database = JObject.Parse(text);
                    Directory.CreateDirectory(cache.DirectoryName);
                    await File.WriteAllTextAsync(cache.FullName, text, ct);
                    return database;
                }
                catch (Exception) when (cache.Exists && !ct.IsCancellationRequested)
                {
                    return database = JObject.Parse(await File.ReadAllTextAsync(cache.FullName, ct));
                }
            }
            finally
            {
                Lock.Release();
            }
        }

        /// <summary>
        /// DLC folders of a Nexus mod, found through the mod page each known mod links to.
        /// Best first: the folder whose mod name is the Nexus mod name
        /// </summary>
        public static IReadOnlyList<KnownDlcMod> FindByNexusMod(IReadOnlyList<KnownDlcMod> known, string domain, int modId, string nexusName)
        {
            return known
                .Where(m => Nexus.ParseModUrl(m.ModSite) is { } page && page.ModId == modId && page.Domain == domain)
                .OrderByDescending(m => string.Equals(m.Name, nexusName?.Trim(), StringComparison.OrdinalIgnoreCase))
                .ThenBy(m => m.Folder.Length)
                .ToList();
        }
    }
}
