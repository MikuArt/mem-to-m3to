using System.Runtime.InteropServices;
using LegendaryExplorerCore.Packages;

namespace MemToM3TO.Ui
{
    /// <summary>
    /// Game logos, read from the icon of each game's exe in the user's install (nothing from EA ships with the app)
    /// </summary>
    public static class GameIcons
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, uint[] ids, uint count, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        /// <summary>The game's logo at the given size, or null when the game is not found in that folder</summary>
        public static Bitmap Load(string legendaryEditionRoot, MEGame game, int size)
        {
            var root = Converter.ResolveGameRoot(legendaryEditionRoot, game);
            if (root == null) return null;
            int n = Converter.GameNumber(game);
            var exe = Path.Combine(root, "Binaries", "Win64", $"MassEffect{n}.exe");
            if (!File.Exists(exe)) return null;

            var handles = new IntPtr[1];
            if (PrivateExtractIcons(exe, 0, size, size, handles, new uint[1], 1, 0) != 1 || handles[0] == IntPtr.Zero)
                return null;
            try
            {
                using var icon = Icon.FromHandle(handles[0]);
                return icon.ToBitmap();
            }
            finally
            {
                DestroyIcon(handles[0]);
            }
        }
    }
}
