using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MemToM3TO.Ui
{
    /// <summary>
    /// Colors, fonts and drawing helpers for the sci-fi HUD look of the app
    /// </summary>
    public static class Theme
    {
        public static readonly Color Background = Color.FromArgb(6, 11, 17);
        public static readonly Color Panel = Color.FromArgb(10, 20, 29);
        public static readonly Color PanelLight = Color.FromArgb(11, 24, 35);
        public static readonly Color Input = Color.FromArgb(6, 13, 20);
        public static readonly Color Border = Color.FromArgb(35, 70, 92);       // inputs and buttons
        public static readonly Color BorderSoft = Color.FromArgb(22, 48, 63);   // cards and separators
        public static readonly Color CardTop = Color.FromArgb(44, 88, 114);     // top edge of the cards, button borders
        public static readonly Color Text = Color.FromArgb(221, 233, 242);
        public static readonly Color TextMuted = Color.FromArgb(143, 167, 184);
        public static readonly Color Holo = Color.FromArgb(108, 198, 234);      // holographic cyan
        public static readonly Color HoloLight = Color.FromArgb(159, 221, 245); // headings
        public static readonly Color Omni = Color.FromArgb(240, 136, 46);       // omni-tool orange
        public static readonly Color OmniLight = Color.FromArgb(247, 181, 122);
        public static readonly Color Success = Color.FromArgb(127, 220, 164);
        public static readonly Color Danger = Color.FromArgb(225, 75, 65);
        public static readonly Color DangerText = Color.FromArgb(255, 154, 143);

        public static readonly Font Body = new("Segoe UI", 9.5f);
        public static readonly Font BodySmall = new("Segoe UI", 8.25f);
        public static readonly Font Heading = new("Bahnschrift SemiBold", 10f);
        public static readonly Font HeadingLarge = new("Bahnschrift SemiBold", 22f);
        public static readonly Font HeadingCondensed = new("Bahnschrift SemiCondensed", 9f);
        public static readonly Font Numeral = new("Bahnschrift Light", 26f);
        public static readonly Font Mono = new("Consolas", 9f);

        public static Color WithAlpha(this Color c, int alpha) => Color.FromArgb(alpha, c);

        /// <summary>Rectangle with the top-left and bottom-right corners cut off</summary>
        public static GraphicsPath Chamfer(RectangleF r, float cut)
        {
            var path = new GraphicsPath();
            path.AddPolygon(new[]
            {
                new PointF(r.X + cut, r.Y),
                new PointF(r.Right, r.Y),
                new PointF(r.Right, r.Bottom - cut),
                new PointF(r.Right - cut, r.Bottom),
                new PointF(r.X, r.Bottom),
                new PointF(r.X, r.Y + cut)
            });
            return path;
        }

        public static GraphicsPath Rect(RectangleF r)
        {
            var path = new GraphicsPath();
            path.AddRectangle(r);
            return path;
        }

        /// <summary>Spreads the letters of a heading, for the wide HUD look</summary>
        public static string Spaced(string s) => string.Join(" ", s.ToUpperInvariant().EnumerateRunes()); // by rune: a symbol like 🔄 (two UTF-16 chars) stays whole

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Dark window title bar (Windows 10 20H1+)</summary>
        public static void UseDarkTitleBar(IntPtr handle)
        {
            int on = 1;
            try
            {
                DwmSetWindowAttribute(handle, 20, ref on, sizeof(int));
            }
            catch
            {
                // Older Windows, keep the default title bar
            }
        }
    }
}
