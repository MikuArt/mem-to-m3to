using System.IO.Compression;

namespace MemToM3TO
{
    /// <summary>
    /// Extracts the .mem files contained in a .zip archive to a temporary folder
    /// </summary>
    public static class ZipExtractor
    {
        public static string TempRoot => Path.Combine(Path.GetTempPath(), "MemToM3TO");

        /// <summary>
        /// Extracts every .mem file of the archive (in archive order) and returns their paths
        /// </summary>
        public static List<string> ExtractMemFiles(string zipPath)
        {
            var destDir = Path.Combine(TempRoot, $"{Path.GetFileNameWithoutExtension(zipPath)}_{Guid.NewGuid():N}");
            var result = new List<string>();
            using var archive = ZipFile.OpenRead(zipPath);
            var entries = archive.Entries
                .Where(e => e.FullName.EndsWith(".mem", StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                // Keep the archive's folder layout, but never write outside the destination folder
                var destPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                if (!destPath.StartsWith(Path.GetFullPath(destDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                entry.ExtractToFile(destPath, true);
                result.Add(destPath);
            }
            return result;
        }

        /// <summary>
        /// Removes the files extracted by previous runs
        /// </summary>
        public static void CleanUp()
        {
            try
            {
                if (Directory.Exists(TempRoot))
                    Directory.Delete(TempRoot, true);
            }
            catch
            {
                // Files may still be in use; they will be removed on a later start
            }
        }
    }
}
