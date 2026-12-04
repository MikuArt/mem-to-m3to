using LegendaryExplorerCore.Packages;
using Newtonsoft.Json;

namespace MemToM3TO
{
    /// <summary>
    /// App preferences kept between sessions in %LocalAppData%\MemToM3TO\settings.json. Only what belongs to the user's
    /// setup: what describes one mod (name, Nexus link, options...) starts fresh each time
    /// </summary>
    public sealed class AppSettings
    {
        public string Language;
        public MEGame? Game;
        public string GamePath;
        public string OutputFolder;
        public bool? SevenZipOnly;

        private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MemToM3TO");
        private static string FilePath => Path.Combine(Folder, "settings.json");
        /// <summary>Language choice saved by versions before 1.4</summary>
        private static string LegacyLanguageFile => Path.Combine(Folder, "language.txt");

        public static AppSettings Current { get; } = Load();

        private static AppSettings Load()
        {
            AppSettings settings = null;
            try
            {
                if (File.Exists(FilePath))
                    settings = JsonConvert.DeserializeObject<AppSettings>(File.ReadAllText(FilePath));
                else if (File.Exists(LegacyLanguageFile))
                    settings = new AppSettings { Language = File.ReadAllText(LegacyLanguageFile).Trim() };
            }
            catch
            {
                // Unreadable file: defaults, it is rewritten at the next save
            }
            settings ??= new AppSettings();
            if (settings.Game is not (MEGame.LE1 or MEGame.LE2 or MEGame.LE3))
                settings.Game = null;
            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented,
                    new Newtonsoft.Json.Converters.StringEnumConverter()));
                if (File.Exists(LegacyLanguageFile))
                    File.Delete(LegacyLanguageFile);
            }
            catch
            {
                // Not saved: the settings still apply for this session
            }
        }
    }
}
