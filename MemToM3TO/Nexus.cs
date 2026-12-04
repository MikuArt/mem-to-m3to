using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MemToM3TO
{
    /// <summary>Public mod page data from the Nexus Mods v2 API (no API key needed)</summary>
    /// <param name="PictureUrl">Main image of the page, null if none</param>
    /// <param name="Author">Author shown on the page, else the uploader; null if none</param>
    /// <param name="Version">Version shown on the page, free text (e.g. "v1.2b"); null if none</param>
    /// <param name="Requirements">Mods listed as requirements on the page (Nexus mods of any game of the same site)</param>
    public record NexusModInfo(string Name, string Author, string Version, string Summary, string PictureUrl, IReadOnlyList<string> ImageUrls,
        IReadOnlyList<NexusRequirement> Requirements);

    public record NexusRequirement(int ModId, string Name);

    public static class Nexus
    {
        private const string ApiUrl = "https://api.nexusmods.com/v2/graphql";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
        private static readonly Regex ModUrl = new(@"^https?://(?:www\.)?nexusmods\.com/([a-z0-9]+)/mods/(\d+)", RegexOptions.IgnoreCase);
        private static readonly Regex ImgTag = new(@"\[img[^\]]*\]\s*(https?://[^\[\s]+?)\s*\[/img\]", RegexOptions.IgnoreCase);

        static Nexus() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("MemToM3TO");

        /// <summary>Game domain and mod ID of a nexusmods.com mod page URL, null if it is not one</summary>
        public static (string Domain, int ModId)? ParseModUrl(string url)
        {
            var m = ModUrl.Match(url?.Trim() ?? "");
            return m.Success && int.TryParse(m.Groups[2].Value, out var id) ? (m.Groups[1].Value.ToLowerInvariant(), id) : null;
        }

        /// <summary>Name, summary, then the main picture and the images of the description, in page order. Null if the mod is not found</summary>
        public static async Task<NexusModInfo> GetModAsync(string domain, int modId, CancellationToken ct = default)
        {
            var query = new
            {
                query = "query($ids: [CompositeDomainWithIdInput!]!) { legacyModsByDomain(ids: $ids) { nodes { name author version uploader { name } summary description pictureUrl modRequirements { nexusRequirements { nodes { modId modName } } } } } }",
                variables = new { ids = new[] { new { gameDomain = domain, modId } } }
            };
            using var content = new StringContent(JsonConvert.SerializeObject(query), Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync(ApiUrl, content, ct);
            response.EnsureSuccessStatusCode();
            var json = JObject.Parse(await response.Content.ReadAsStringAsync(ct));
            var node = json.SelectToken("data.legacyModsByDomain.nodes[0]");
            if (node == null || node.Type != JTokenType.Object)
                return null;

            var images = new List<string>();
            var picture = (string)node["pictureUrl"] is { Length: > 0 } p ? p : null;
            if (picture != null)
                images.Add(picture);
            foreach (Match m in ImgTag.Matches((string)node["description"] ?? ""))
                if (!images.Contains(m.Groups[1].Value, StringComparer.OrdinalIgnoreCase))
                    images.Add(m.Groups[1].Value);
            var author = ((string)node["author"])?.Trim();
            if (string.IsNullOrEmpty(author))
                author = ((string)node.SelectToken("uploader.name"))?.Trim();
            var requirements = (node.SelectToken("modRequirements.nexusRequirements.nodes") as JArray ?? new JArray())
                .Select(r => int.TryParse((string)r["modId"], out var id) ? new NexusRequirement(id, ((string)r["modName"])?.Trim()) : null)
                .Where(r => r != null)
                .ToList();
            return new NexusModInfo((string)node["name"], string.IsNullOrEmpty(author) ? null : author, ((string)node["version"])?.Trim(), ((string)node["summary"])?.Trim(), picture, images, requirements);
        }

        private const long MaxImageBytes = 30 * 1024 * 1024;

        /// <summary>Downloads an http(s) image (any site, not only Nexus); throws if the server does not return one</summary>
        public static async Task<Image> DownloadImageAsync(string url, CancellationToken ct = default)
        {
            if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException("Not an http(s) URL", nameof(url));
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxImageBytes)
                throw new InvalidDataException("Image too large");
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, ct)) > 0)
            {
                ms.Write(buffer, 0, read);
                if (ms.Length > MaxImageBytes)
                    throw new InvalidDataException("Image too large");
            }
            return ImageLoader.Decode(ms.ToArray());
        }
    }
}
