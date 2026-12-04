using SevenZip;

namespace MemToM3TO
{
    /// <summary>
    /// .zip / .7z / .rar handling through 7-Zip: extracts the .mem files of input archives to a temporary folder,
    /// and packs the finished mod as .7z
    /// </summary>
    public static class Archives
    {
        public static readonly string[] InputExtensions = { ".zip", ".7z", ".rar" };

        public static string TempRoot => Path.Combine(Path.GetTempPath(), "MemToM3TO");

        private static bool libraryLoaded;

        public static bool IsArchive(string path) =>
            InputExtensions.Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));

        private static void EnsureLibrary()
        {
            if (libraryLoaded) return;
            SevenZipBase.SetLibraryPath(Path.Combine(AppContext.BaseDirectory, Environment.Is64BitProcess ? "x64" : "x86", "7z.dll"));
            libraryLoaded = true;
        }

        /// <summary>
        /// Paths of every entry of the archive, and the text of the file named <paramref name="fileName"/>
        /// closest to the archive root (null if there is none). Nothing is written to disk
        /// </summary>
        public static (List<string> Paths, string FileText) ListEntries(string archivePath, string fileName)
        {
            EnsureLibrary();
            using var extractor = new SevenZipExtractor(archivePath);
            var entries = extractor.ArchiveFileData;
            var file = entries
                .Where(e => !e.IsDirectory && Path.GetFileName(e.FileName).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.FileName.Count(c => c == '\\' || c == '/'))
                .Cast<ArchiveFileInfo?>()
                .FirstOrDefault();
            string text = null;
            if (file is { } f && f.Size < 1024 * 1024)
            {
                using var stream = new MemoryStream();
                extractor.ExtractFile(f.Index, stream);
                text = System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
            return (entries.Select(e => e.FileName).ToList(), text);
        }

        /// <summary>
        /// Extracts every .mem file of the archive (sorted by path) and returns their paths
        /// </summary>
        public static List<string> ExtractMemFiles(string archivePath)
        {
            EnsureLibrary();
            // The folder name starts with the archive file name, so the interface can show where a file came from
            var destDir = Path.Combine(TempRoot, $"{Path.GetFileName(archivePath)}_{Guid.NewGuid():N}");
            var destRoot = Path.GetFullPath(destDir) + Path.DirectorySeparatorChar;
            var result = new List<string>();

            using var extractor = new SevenZipExtractor(archivePath);
            var entries = extractor.ArchiveFileData
                .Where(e => !e.IsDirectory && e.FileName.EndsWith(".mem", StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.FileName, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                // Keep the archive's folder layout, but never write outside the destination folder
                var destPath = Path.GetFullPath(Path.Combine(destDir, entry.FileName));
                if (!destPath.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                using (var output = File.Create(destPath))
                    extractor.ExtractFile(entry.Index, output);
                result.Add(destPath);
            }
            return result;
        }

        /// <summary>
        /// Packs a mod folder into a .7z at <paramref name="archivePath"/> (replaced if it exists), the way ME3Tweaks Mod Manager deploys mods: the archive contains
        /// the folder itself, and moddesc.ini and the M3Images files are stored uncompressed (Mod Manager reads them
        /// without extracting the archive, and ignores a compressed banner)
        /// </summary>
        public static string CreateSevenZip(string folder, string archivePath)
        {
            EnsureLibrary();
            folder = Path.GetFullPath(folder).TrimEnd('\\', '/');
            archivePath = Path.GetFullPath(archivePath);
            if (File.Exists(archivePath))
                File.Delete(archivePath);

            var root = Path.GetFileName(folder);
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                .ToDictionary(f => Path.Combine(root, Path.GetRelativePath(folder, f)), f => f);
            var imagesPrefix = Path.Combine(root, "M3Images") + Path.DirectorySeparatorChar;
            bool IsStored(string key) => key == Path.Combine(root, "moddesc.ini") || key.StartsWith(imagesPrefix, StringComparison.OrdinalIgnoreCase);

            try
            {
                // Pass 1: folder entries. Mod Manager only sees a folder in a .7z if it has its own entry
                var folders = new[] { root }
                    .Concat(Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).Select(d => Path.Combine(root, Path.GetRelativePath(folder, d))))
                    .ToDictionary(d => d, _ => (string)null);
                new SevenZipCompressor
                {
                    ArchiveFormat = OutArchiveFormat.SevenZip,
                    CompressionLevel = CompressionLevel.None,
                    CompressionMode = CompressionMode.Create
                }.CompressFileDictionary(folders, archivePath);

                // Pass 2: the mod files, compressed. Texture data is already compressed, so a fast level saves time for little size
                var compressor = new SevenZipCompressor
                {
                    ArchiveFormat = OutArchiveFormat.SevenZip,
                    CompressionMethod = CompressionMethod.Lzma2,
                    CompressionLevel = CompressionLevel.Fast,
                    CompressionMode = CompressionMode.Append
                };
                compressor.CustomParameters.Add("mt", "on");
                compressor.CompressFileDictionary(files.Where(f => !IsStored(f.Key)).ToDictionary(f => f.Key, f => f.Value), archivePath);

                // Pass 3: moddesc.ini and images, stored (no compression)
                var store = new SevenZipCompressor
                {
                    ArchiveFormat = OutArchiveFormat.SevenZip,
                    CompressionLevel = CompressionLevel.None,
                    CompressionMode = CompressionMode.Append
                };
                store.CompressFileDictionary(files.Where(f => IsStored(f.Key)).ToDictionary(f => f.Key, f => f.Value), archivePath);
            }
            catch
            {
                // No half-written archive left behind
                File.Delete(archivePath);
                throw;
            }
            return archivePath;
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
