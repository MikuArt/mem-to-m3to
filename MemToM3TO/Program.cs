using LegendaryExplorerCore;
using LegendaryExplorerCore.Packages;

namespace MemToM3TO
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            LegendaryExplorerCoreLib.InitLib(TaskScheduler.Default, objectDBsToLoad: new[] { MEGame.LE1, MEGame.LE2, MEGame.LE3 });
            Archives.CleanUp();
            L.Initialize();
            Application.Run(new MainForm());
            Archives.CleanUp();
        }
    }
}
