using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace MemToM3TO
{
    /// <summary>
    /// Finds the latest GitHub release of the tool and installs it: the release .zip is downloaded and checked
    /// against GitHub's SHA-256, then a script copies it over the app folder once the app has closed, and restarts it
    /// </summary>
    public static class UpdateCheck
    {
        private const string Repository = "MikuArt/mem-to-m3to";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

        static UpdateCheck() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("MemToM3TO");

        /// <param name="ZipUrl">The release's "-win-x64.zip" download, null if it has none</param>
        /// <param name="Sha256">Hex SHA-256 of the zip given by GitHub, null if unknown</param>
        public record Release(Version Version, string Tag, string Url, string ZipUrl, string Sha256);

        /// <summary>Latest release (drafts and pre-releases are left out by GitHub)</summary>
        public static async Task<Release> GetLatestAsync(CancellationToken token = default)
        {
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest", token);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var tag = root.GetProperty("tag_name").GetString() ?? "";
            string zipUrl = null, sha256 = null;
            if (root.TryGetProperty("assets", out var assets))
                foreach (var asset in assets.EnumerateArray())
                {
                    if (!(asset.GetProperty("name").GetString() ?? "").EndsWith("-win-x64.zip", StringComparison.OrdinalIgnoreCase)) continue;
                    zipUrl = asset.GetProperty("browser_download_url").GetString();
                    var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
                    if (digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                        sha256 = digest["sha256:".Length..];
                    break;
                }
            return new Release(ParseVersion(tag), tag, root.GetProperty("html_url").GetString(), zipUrl, sha256);
        }

        /// <summary>The version of this app, Major.Minor.Build</summary>
        public static Version Installed => Normalize(typeof(UpdateCheck).Assembly.GetName().Version ?? new Version(0, 0));

        /// <summary>"v1.2.0" → 1.2.0; null when the tag is not a version</summary>
        public static Version ParseVersion(string tag) =>
            Version.TryParse(tag.Trim().TrimStart('v', 'V').Split('-', '+')[0], out var v) ? Normalize(v) : null;

        /// <summary>Major.Minor.Build only, so that 1.2.0 and 1.2.0.0 are equal</summary>
        public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

        /// <summary>True when the app folder can be written to, so the update can replace its files</summary>
        public static bool CanInstall()
        {
            try
            {
                var probe = Path.Combine(AppContext.BaseDirectory, $".update-probe-{Environment.ProcessId}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Downloads and unpacks the release, then starts the script that installs it once this process has exited.
        /// The caller must close the app right after
        /// </summary>
        public static async Task PrepareInstallAsync(Release release, Action<long, long> progress, CancellationToken ct)
        {
            if (release.ZipUrl == null)
                throw new InvalidOperationException(L.T("update.noPackage"));
            var work = Path.Combine(Path.GetTempPath(), "MemToM3TO-update");
            if (Directory.Exists(work))
                Directory.Delete(work, true);
            Directory.CreateDirectory(work);
            var zipPath = Path.Combine(work, "update.zip");

            // No overall timeout for the download itself: the file is large, cancellation stops it
            using (var download = new HttpClient())
            {
                download.DefaultRequestHeaders.UserAgent.ParseAdd("MemToM3TO");
                using var response = await download.GetAsync(release.ZipUrl, HttpCompletionOption.ResponseHeadersRead, ct);
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? -1;
                await using var input = await response.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(zipPath);
                var buffer = new byte[1 << 16];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    done += read;
                    progress(done, total);
                }
            }

            if (release.Sha256 != null)
            {
                await using var zip = File.OpenRead(zipPath);
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(zip, ct));
                if (!hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(L.T("update.badHash"));
            }

            var extracted = Path.Combine(work, "files");
            ZipFile.ExtractToDirectory(zipPath, extracted);
            // The zip holds a top-level MemToM3TO folder
            var source = Directory.GetFiles(extracted, "MemToM3TO.exe", SearchOption.AllDirectories)
                             .Select(Path.GetDirectoryName).OrderBy(d => d.Length).FirstOrDefault()
                         ?? throw new InvalidDataException(L.T("update.noPackage"));

            var target = AppContext.BaseDirectory.TrimEnd('\\', '/');
            var exe = Path.Combine(target, "MemToM3TO.exe");
            var script = Path.Combine(work, "install.ps1");
            File.WriteAllText(script, """
                param([int]$AppPid, [string]$Source, [string]$Target, [string]$Exe, [string]$Work)
                try { Wait-Process -Id $AppPid -Timeout 60 -ErrorAction Stop } catch { }
                # Retries while files are still locked; exit codes below 8 mean success
                robocopy $Source $Target /E /IS /IT /R:20 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
                $ok = $LASTEXITCODE -lt 8
                Start-Process -FilePath $Exe -WorkingDirectory $Target
                if ($ok) { Start-Sleep -Seconds 2; Remove-Item -LiteralPath $Work -Recurse -Force -ErrorAction SilentlyContinue }
                """);
            Process.Start(new ProcessStartInfo("powershell.exe")
            {
                ArgumentList =
                {
                    "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script,
                    "-AppPid", Environment.ProcessId.ToString(), "-Source", source, "-Target", target, "-Exe", exe, "-Work", work
                },
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
    }
}
