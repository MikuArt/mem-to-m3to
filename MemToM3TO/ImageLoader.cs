using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;

namespace MemToM3TO
{
    /// <summary>
    /// Decodes images through ImageSharp, which also reads WebP: Nexus serves WebP even for .png URLs,
    /// and GDI+ (System.Drawing) cannot read it.
    /// </summary>
    public static class ImageLoader
    {
        /// <summary>Decodes PNG, JPEG, WebP, GIF or BMP into a bitmap; throws if the data is not an image</summary>
        public static System.Drawing.Bitmap Decode(byte[] data)
        {
            using var image = SixLabors.ImageSharp.Image.Load(data);
            using var png = new MemoryStream();
            image.Save(png, new PngEncoder());
            png.Position = 0;
            using var gdi = System.Drawing.Image.FromStream(png);
            return new System.Drawing.Bitmap(gdi); // detached from the stream
        }

        public static System.Drawing.Bitmap Load(string path) => Decode(File.ReadAllBytes(path));

        /// <summary>Banner shape Mod Manager shows (580x47); it hides banners with another aspect ratio</summary>
        public static readonly System.Drawing.Size BannerShape = new(580, 47);

        /// <summary>
        /// Scales the image to cover <paramref name="width"/> x <paramref name="height"/> and crops the overflow.
        /// <paramref name="focus"/> picks the kept part, from 0 (left/top) to 1 (right/bottom); 0.5 keeps the center.
        /// </summary>
        public static System.Drawing.Bitmap RenderBanner(System.Drawing.Image source, int width, int height, System.Drawing.PointF focus)
        {
            double scale = Math.Max((double)width / source.Width, (double)height / source.Height);
            float w = (float)(source.Width * scale), h = (float)(source.Height * scale);
            var banner = new System.Drawing.Bitmap(width, height);
            using var g = System.Drawing.Graphics.FromImage(banner);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(source, (width - w) * Math.Clamp(focus.X, 0, 1), (height - h) * Math.Clamp(focus.Y, 0, 1), w, h);
            return banner;
        }

        /// <summary>Saves an image picked from Nexus, the clipboard or a drop as a PNG in the temp folder, deleted when the app closes</summary>
        public static string SaveTemp(System.Drawing.Image image)
        {
            var folder = Directory.CreateDirectory(Path.Combine(Archives.TempRoot, "images")).FullName;
            var path = Path.Combine(folder, $"{Guid.NewGuid():N}.png");
            image.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            return path;
        }
    }
}
