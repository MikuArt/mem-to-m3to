using System.Text.Json;

namespace MemToM3TO
{
    /// <summary>Asks GitHub for the latest published release of the tool (check only, nothing is downloaded)</summary>
    public static class UpdateCheck
    {
        private const string Repository = "MikuArt/mem-to-m3to";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

        static UpdateCheck() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("MemToM3TO");

        public record Release(Version Version, string Tag, string Url);

        /// <summary>Latest release (drafts and pre-releases are left out by GitHub)</summary>
        public static async Task<Release> GetLatestAsync(CancellationToken token = default)
        {
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest", token);
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            var url = doc.RootElement.GetProperty("html_url").GetString();
            return new Release(ParseVersion(tag), tag, url);
        }

        /// <summary>"v1.2.0" → 1.2.0; null when the tag is not a version</summary>
        public static Version ParseVersion(string tag) =>
            Version.TryParse(tag.Trim().TrimStart('v', 'V').Split('-', '+')[0], out var v) ? Normalize(v) : null;

        /// <summary>Major.Minor.Build only, so that 1.2.0 and 1.2.0.0 are equal</summary>
        public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
    }
}
