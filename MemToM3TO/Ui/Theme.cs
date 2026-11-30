using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MemToM3TO.Ui
{
    /// <summary>
    /// Colors, fonts and drawing helpers for the sci-fi HUD look of the app
    /// </summary>
    public static class Theme
    {
        public static readonly Color Background = Color.FromArgb(8, 11, 16);
        public static readonly Color Panel = Color.FromArgb(15, 21, 29);
        public static readonly Color PanelLight = Color.FromArgb(22, 31, 42);
        public static readonly Color Input = Color.FromArgb(9, 13, 19);
        public static readonly Color Border = Color.FromArgb(36, 54, 72);
        public static readonly Color Text = Color.FromArgb(220, 230, 238);
        public static readonly Color TextMuted = Color.FromArgb(120, 140, 160);
        public static readonly Color Holo = Color.FromArgb(70, 190, 235);      // holographic cyan
        public static readonly Color Omni = Color.FromArgb(240, 128, 40);      // omni-tool orange
        public static readonly Color Success = Color.FromArgb(110, 200, 140);
        public static readonly Color Danger = Color.FromArgb(225, 75, 65);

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

        /// <summary>Spreads the letters of a heading, for the wide HUD look</summary>
        public static string Spaced(string s) => string.Join(" ", s.ToUpperInvariant().ToCharArray());

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        /// <summary>Dark native scroll bars on a list or text box</summary>
        public static void UseDarkScrollBars(Control control)
        {
            try
            {
                SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            }
            catch
            {
                // Theme not available, keep the default scroll bars
            }
        }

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
