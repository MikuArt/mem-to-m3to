using System.Text.RegularExpressions;

namespace MemToM3TO.Ui
{
    /// <summary>Images dropped from the explorer or a browser, or pasted from the clipboard</summary>
    public static class ImageDrop
    {
        private static readonly Regex ImgSrc = new(@"<img[^>]+src\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);

        /// <summary>Lets every control of <paramref name="root"/> take drops: they land on whatever control is under the cursor</summary>
        public static void Enable(Control root, Func<IDataObject, Task> onDrop)
        {
            root.AllowDrop = true;
            root.DragEnter += (_, e) => e.Effect = HasImage(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            root.DragDrop += async (_, e) => await onDrop(e.Data);
            foreach (Control child in root.Controls)
                Enable(child, onDrop);
        }

        public static bool HasImage(IDataObject data) =>
            data != null && (data.GetDataPresent(DataFormats.FileDrop) || data.GetDataPresent(DataFormats.Bitmap)
                             || data.GetDataPresent(DataFormats.Html) || data.GetDataPresent(DataFormats.UnicodeText));

        /// <summary>True if Ctrl+V should paste an image rather than text</summary>
        public static bool ClipboardHasImage() => Clipboard.ContainsImage() || Clipboard.ContainsFileDropList();

        /// <summary>
        /// A file holding the image: the dropped file, else the image downloaded from its web address (original quality),
        /// else the bitmap itself ("Copy image" in a browser), saved to the temp folder.
        /// Null if the data holds none; throws if the download fails and there is no bitmap to fall back on.
        /// </summary>
        public static async Task<string> GetImagePathAsync(IDataObject data, CancellationToken ct)
        {
            if (data == null) return null;
            if (data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
                return files[0];
            var url = ImageUrl(data);
            var bitmap = data.GetData(DataFormats.Bitmap) as Image;
            if (url != null)
            {
                try
                {
                    using var downloaded = await Nexus.DownloadImageAsync(url, ct);
                    return ImageLoader.SaveTemp(downloaded);
                }
                catch when (bitmap != null && !ct.IsCancellationRequested) { /* use the bitmap below */ }
            }
            return bitmap == null ? null : ImageLoader.SaveTemp(bitmap);
        }

        /// <summary>The address of the image: the src of an HTML img (browsers add it when dragging or copying an image), or a plain URL</summary>
        private static string ImageUrl(IDataObject data)
        {
            if (data.GetData(DataFormats.Html) is string html && ImgSrc.Match(html) is { Success: true } m)
                return System.Net.WebUtility.HtmlDecode(m.Groups[1].Value);
            var text = (data.GetData(DataFormats.UnicodeText) as string)?.Trim();
            return text != null && Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                ? text : null;
        }
    }
}
