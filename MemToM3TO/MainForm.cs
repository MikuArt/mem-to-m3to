using System.Diagnostics;
using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using LegendaryExplorerCore.GameFilesystem;
using LegendaryExplorerCore.Packages;
using MemToM3TO.Ui;

namespace MemToM3TO
{
    public class MainForm : Form
    {
        private readonly GameTile tileLE1 = new() { Numeral = "I", Selected = true };
        private readonly GameTile tileLE2 = new() { Numeral = "II" };
        private readonly GameTile tileLE3 = new() { Numeral = "III" };
        private readonly ListBox lstMem = new()
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 44,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            IntegralHeight = false,
            SelectionMode = SelectionMode.MultiExtended,
            Dock = DockStyle.Fill
        };
        private readonly Label lblEmpty = new()
        {
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Input,
            Font = Theme.Body
        };
        private readonly Label lblOrderHint = new() { ForeColor = Theme.TextMuted, Font = Theme.BodySmall, Dock = DockStyle.Fill, BackColor = Theme.Panel };
        private readonly HudTextBox gamePathInput = new();
        private readonly HudTextBox outputInput = new();
        private readonly HudTextBox modNameInput = new();
        private TextBox txtGamePath => gamePathInput.Box;
        private TextBox txtOutput => outputInput.Box;
        private TextBox txtModName => modNameInput.Box;
        private readonly HudCheckBox chkZip = new() { Checked = true, BackColor = Theme.Panel, Dock = DockStyle.Fill };

        /// <summary>Margin between the window edges and the cards</summary>
        private const int Gutter = 12;
        private const int SettingsCardHeight = 172;
        private const int SettingsPopupWidth = 480;
        // Mod info card (mount priority, TLK ID, web page, description), above the log: empty input = automatic value
        private const int ModInfoCardHeight = 74 + 64 + 64 + 64 + 26 + 80 + BannerRowHeight + 26;
        private const int BannerRowHeight = 56;
        private readonly HudTextBox mountPriorityInput = new();
        private readonly HudTextBox tlkIdInput = new();
        private readonly HudCaption lblMountPriority = new("") { BackColor = Theme.Panel };
        private readonly HudCaption lblTlkId = new("") { BackColor = Theme.Panel };
        private readonly HudTextBox sourceUrlInput = new();
        private readonly HudTextBox authorInput = new();
        private readonly HudCaption lblAuthor = new("") { BackColor = Theme.Panel };
        private readonly HudTextBox versionInput = new();
        private readonly HudCaption lblVersion = new("") { BackColor = Theme.Panel };
        private readonly HudTextBox descriptionInput = new();
        private readonly HudCaption lblSourceUrl = new("") { BackColor = Theme.Panel };
        private readonly HudCaption lblDescription = new("") { BackColor = Theme.Panel };
        private readonly RichTextBox txtLog = new()
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.TextMuted,
            Font = Theme.Mono,
            WordWrap = true,
            Dock = DockStyle.Fill,
            DetectUrls = false
        };
        private readonly HudProgressBar progressBar = new() { Dock = DockStyle.Fill, BackColor = Theme.Background };
        private readonly Label lblStatus = new() { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Heading, ForeColor = Theme.Holo, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Background };
        private readonly HudButton btnConvert = new() { Style = HudButtonStyle.Primary, Dock = DockStyle.Fill, BackColor = Theme.Background, Font = new Font("Bahnschrift SemiBold", 12f) };
        private readonly HudButton btnCancel = new() { Style = HudButtonStyle.Danger, Dock = DockStyle.Fill, Enabled = false, BackColor = Theme.Background };
        /// <summary>Version of the app, as set in the project file</summary>
        private static readonly string AppVersion = "v" + (typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "?");
        private readonly HudButton btnLanguage = new() { Chamfered = true, Width = 170, Height = 32, BackColor = Color.Transparent, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        /// <summary>Gear button of the header: opens the game folder and output folder settings</summary>
        private readonly HudButton btnSettings = new() { Chamfered = true, Glyph = true, Width = 42, Height = 32, Text = "⚙", Font = new Font("Segoe UI Symbol", 13f), BackColor = Color.Transparent, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        /// <summary>Header button left of the gear: asks GitHub whether a newer release exists</summary>
        private readonly HudButton btnUpdate = new() { Chamfered = true, Glyph = true, Width = 42, Height = 32, Text = "\U0001F504", Font = new Font("Segoe UI Symbol", 12f), BackColor = Color.Transparent, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        private readonly ToolStripDropDown settingsPopup = new() { Padding = Padding.Empty, BackColor = Theme.Panel, Renderer = new HudMenuRenderer() };
        private readonly ToolTip settingsTip = new();
        private readonly ContextMenuStrip languageMenu = new() { Renderer = new HudMenuRenderer(), BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false, ShowCheckMargin = true, Font = Theme.Body };
        private readonly List<HudButton> fileButtons = new();

        // Translatable pieces of the layout: control -> text key
        private readonly Dictionary<HudPanel, string> cardTitles = new();
        private readonly Dictionary<Control, string> controlTexts = new();
        private Panel header;

        private readonly ConcurrentQueue<(LogLevel level, string text)> pendingLog = new();
        private readonly System.Windows.Forms.Timer logTimer = new() { Interval = 120 };
        private readonly Dictionary<string, int> textureCounts = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Install option of each labelled file; files without one are the base, always installed</summary>
        private readonly Dictionary<string, (string Group, string Name)> fileOptions = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Image of each install option, by <see cref="OptionKey"/></summary>
        private readonly Dictionary<string, string> optionImages = new();
        /// <summary>Text shown under each install option in Mod Manager, by <see cref="OptionKey"/></summary>
        private readonly Dictionary<string, string> optionDescriptions = new();
        /// <summary>Image shown above the description in Mod Manager: a file, or the Nexus main image fetched with the summary</summary>
        private string bannerPath;
        /// <summary>Banner image downscaled for a fast preview, and the part of it kept by the crop</summary>
        private Bitmap bannerSource;
        private PointF bannerFocus = new(0.5f, 0.5f);
        private Point? bannerDragStart;
        private PointF bannerDragFocus;
        private bool bannerDragged;
        private readonly ToolTip bannerTip = new();
        private readonly PictureBox bannerPreview = new()
        {
            Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Input, Margin = new Padding(0, 0, 6, 4), Cursor = Cursors.Hand
        };
        private readonly HudCaption lblBanner = new("") { BackColor = Theme.Panel };
        private readonly HudButton btnBannerClear = new() { Dock = DockStyle.Fill, Style = HudButtonStyle.Danger, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 4), Text = "✕", Glyph = true, Font = new Font("Segoe UI Symbol", 11f) };
        private CancellationTokenSource bannerCts;
        /// <summary>Mods each file needs, as DLC folder names: an automatic option on option files, a requirement of the whole mod on base files</summary>
        private readonly Dictionary<string, List<string>> fileDeps = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Readable name of each DLC folder picked as a dependency</summary>
        private readonly Dictionary<string, string> dlcNames = new(StringComparer.OrdinalIgnoreCase);
        private readonly HudButton btnNexus = new() { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(6, 0, 0, 4), Enabled = false };
        private readonly System.Windows.Forms.Timer nexusDelay = new() { Interval = 700 };
        private CancellationTokenSource nexusCts;
        private MEGame selectedGame = MEGame.LE1;
        private CancellationTokenSource cts;
        private bool busy;
        private bool modNameEditedByUser;
        private bool settingModName;
        private (string key, object[] args, Color color) status = ("status.waiting", Array.Empty<object>(), Theme.Holo);

        public MainForm()
        {
            Text = "MEM → M3TO · Mass Effect Legendary Edition";
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
            Width = 1120;
            Height = 900;
            MinimumSize = new Size(960, 800);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Padding = Padding.Empty;
            DoubleBuffered = true;

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Background };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Theme.Background, Margin = Padding.Empty };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, SettingsCardHeight));
            left.Controls.Add(BuildGameCard(), 0, 0);
            left.Controls.Add(BuildFilesCard(), 0, 1);
            left.Controls.Add(BuildSettingsCard(), 0, 2);
            BuildSettingsPopup();

            var logCard = Card("05", "card.log");
            logCard.Controls.Add(Framed(txtLog));

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Background, Margin = Padding.Empty };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, ModInfoCardHeight));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.Controls.Add(BuildModInfoCard(), 0, 0);
            right.Controls.Add(logCard, 0, 1);

            body.Controls.Add(left, 0, 0);
            body.Controls.Add(right, 1, 0);

            // The header spans the whole width; the rest keeps a margin from the window edges
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(Gutter, 0, Gutter, 10) };
            content.Controls.Add(body);
            content.Controls.Add(BuildFooter());
            Controls.Add(content);
            Controls.Add(BuildHeader());

            Translate(chkZip, "settings.zip");
            Translate(lblEmpty, "files.empty");
            Translate(lblOrderHint, "files.orderHint");
            Translate(btnConvert, "btn.convert");
            Translate(btnCancel, "btn.cancel");
            BuildLanguageMenu();

            // Last session's setup, else the defaults. A game folder that no longer exists is detected again
            var settings = AppSettings.Current;
            txtOutput.Text = string.IsNullOrWhiteSpace(settings.OutputFolder)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "M3TO Mods")
                : settings.OutputFolder;
            txtGamePath.Text = Directory.Exists(settings.GamePath) ? settings.GamePath : DetectGamePath();
            chkZip.Checked = settings.SevenZipOnly ?? true;
            if (settings.Game is { } game)
                SelectGame(game);
            txtModName.Text = "MyTextureMod";
            txtModName.TextChanged += (_, _) =>
            {
                if (!settingModName)
                    modNameEditedByUser = !string.IsNullOrWhiteSpace(txtModName.Text);
                UpdateModInfoHints();
            };

            EnableFileDrop(this);
            logTimer.Tick += (_, _) => FlushLog();
            logTimer.Start();
            L.Changed += ApplyLanguage;
            ApplyLanguage();
            UpdateFileState();
            Log(LogLevel.Info, L.T("log.welcome"));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkTitleBar(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            await CheckForUpdateAsync(true);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            L.Changed -= ApplyLanguage;
            var settings = AppSettings.Current;
            settings.Game = SelectedGame;
            settings.GamePath = txtGamePath.Text.Trim();
            settings.OutputFolder = txtOutput.Text.Trim();
            settings.SevenZipOnly = chkZip.Checked;
            settings.Save();
            base.OnFormClosed(e);
        }

        // ---------------------------------------------------------------- Language

        private void Translate(Control control, string key) => controlTexts[control] = key;

        private HudPanel Card(string number, string titleKey)
        {
            var card = new HudPanel { Number = number, Dock = DockStyle.Fill };
            cardTitles[card] = titleKey;
            return card;
        }

        private void BuildLanguageMenu()
        {
            foreach (var (code, name) in L.Languages)
            {
                var item = new ToolStripMenuItem(name) { Tag = code, ForeColor = Theme.Text };
                item.Click += (_, _) => L.Set(code);
                languageMenu.Items.Add(item);
            }
            ToggleWith(btnLanguage, languageMenu, () => languageMenu.Show(btnLanguage, new Point(0, btnLanguage.Height + 2)));
        }

        /// <summary>Makes <paramref name="button"/> open the drop-down, and close it on a second click</summary>
        private static void ToggleWith(HudButton button, ToolStripDropDown dropDown, Action show)
        {
            // A click on the button would first close the drop-down, then the click would reopen it:
            // keep it open here so that the click itself closes it
            dropDown.Closing += (_, e) =>
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && button.ClientRectangle.Contains(button.PointToClient(Cursor.Position)))
                    e.Cancel = true;
            };
            button.Click += (_, _) =>
            {
                if (dropDown.Visible) dropDown.Close();
                else show();
            };
        }

        /// <summary>Re-applies every interface text in the current language</summary>
        private void ApplyLanguage()
        {
            foreach (var (card, key) in cardTitles)
            {
                card.Title = L.T(key);
                card.Invalidate();
            }
            foreach (var (control, key) in controlTexts)
                control.Text = control is HudCaption ? Theme.Spaced(L.T(key)) : L.T(key);

            btnLanguage.Text = LanguageButtonText(L.Current);
            settingsTip.SetToolTip(btnSettings, $"{L.T("settings.gamePath")} · {L.T("settings.output")}");
            settingsTip.SetToolTip(btnUpdate, L.T("update.tooltip"));
            // Same width for every language, wide enough for the longest label (letters are spread out)
            btnLanguage.Width = L.Languages.Max(l => TextRenderer.MeasureText(Theme.Spaced(LanguageButtonText(l.Code)), btnLanguage.Font).Width) + 40;
            PlaceHeaderButtons();
            foreach (ToolStripMenuItem item in languageMenu.Items)
                item.Checked = (string)item.Tag == L.Current;

            header?.Invalidate();
            lstMem.Invalidate();
            RefreshStatus();
            UpdateModInfoHints();
        }

        private void PlaceHeaderButtons()
        {
            if (header == null) return;
            btnLanguage.Location = new Point(header.Width - btnLanguage.Width - Gutter - 10, 16);
            btnSettings.Location = new Point(btnLanguage.Left - btnSettings.Width - 8, 16);
            btnUpdate.Location = new Point(btnSettings.Left - btnUpdate.Width - 8, 16);
            header.Invalidate();
        }

        private static string LanguageButtonText(string code) =>
            $"{code.ToUpperInvariant()} · {L.Languages.First(l => l.Code == code).Name} ▾";

        // ---------------------------------------------------------------- Layout

        private Control BuildHeader()
        {
            header = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = Theme.Background };
            header.Controls.Add(btnLanguage);
            header.Controls.Add(btnSettings);
            header.Controls.Add(btnUpdate);
            btnUpdate.Click += async (_, _) => await CheckForUpdateAsync(false);
            header.Resize += (_, _) =>
            {
                PlaceHeaderButtons();
                header.Invalidate();
            };
            header.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Theme.Smooth(g);
                var w = header.Width;

                using (var bg = new SolidBrush(Theme.Background))
                    g.FillRectangle(bg, 0, 0, w, header.Height);
                // Soft blue glow in the top right corner
                using (var glowPath = new GraphicsPath())
                {
                    glowPath.AddEllipse(w * 0.78f - 520, -260, 1040, 440);
                    using var glow = new PathGradientBrush(glowPath) { CenterColor = Color.FromArgb(15, 38, 56), SurroundColors = new[] { Theme.Background } };
                    g.FillPath(glow, glowPath);
                }

                TextRenderer.DrawText(g, "MEM", Theme.HeadingLarge, new Point(Gutter + 4, 16), Theme.Text);
                var memWidth = Gutter + TextRenderer.MeasureText(g, "MEM", Theme.HeadingLarge).Width;
                using (var chevron = new SolidBrush(Theme.Omni))
                    g.FillPolygon(chevron, new[] { new Point(memWidth + 8, 26), new Point(memWidth + 18, 34), new Point(memWidth + 8, 42) });
                TextRenderer.DrawText(g, "M3TO", Theme.HeadingLarge, new Point(memWidth + 22, 16), Theme.Omni);
                TextRenderer.DrawText(g, Theme.Spaced(L.T("app.subtitle")), Theme.Heading, new Point(Gutter + 8, 58), Theme.Holo);

                var right = Theme.Spaced($"ME3Tweaks Texture Override · {AppVersion}");
                var size = TextRenderer.MeasureText(g, right, Theme.HeadingCondensed);
                TextRenderer.DrawText(g, right, Theme.HeadingCondensed, new Point(w - size.Width - Gutter - 6, 60), Theme.TextMuted);

                // Bottom rule
                using (var line = new SolidBrush(Theme.BorderSoft))
                    g.FillRectangle(line, 0, header.Height - 1, w, 1);
            };
            return header;
        }

        private Control BuildGameCard()
        {
            var card = Card("01", "card.game");
            var tiles = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel };
            for (int i = 0; i < 3; i++)
                tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            foreach (var (tile, game) in new[] { (tileLE1, MEGame.LE1), (tileLE2, MEGame.LE2), (tileLE3, MEGame.LE3) })
            {
                tile.Dock = DockStyle.Fill;
                tile.BackColor = Theme.Panel;
                tile.Margin = new Padding(4, 2, 4, 0);
                tile.Click += (_, _) => SelectGame(game);
                tiles.Controls.Add(tile);
            }
            card.Controls.Add(tiles);
            txtGamePath.TextChanged += (_, _) => LoadGameLogos();
            return card;
        }

        /// <summary>Shows each game's logo, taken from its exe, when it is found in the game folder</summary>
        private void LoadGameLogos()
        {
            foreach (var (tile, game) in new[] { (tileLE1, MEGame.LE1), (tileLE2, MEGame.LE2), (tileLE3, MEGame.LE3) })
                tile.Logo = GameIcons.Load(txtGamePath.Text, game, 128);
        }

        private Control BuildFilesCard()
        {
            var card = Card("02", "card.files");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Theme.Panel };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            layout.Controls.Add(lblOrderHint, 0, 0);

            var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Input, Margin = new Padding(0, 2, 0, 2) };
            listHost.Controls.Add(lblEmpty);
            listHost.Controls.Add(new HudScrollHost(lstMem));
            lstMem.DrawItem += DrawFileItem;
            lstMem.SelectedIndexChanged += (_, _) => lstMem.Invalidate();
            layout.Controls.Add(Framed(listHost), 0, 1);

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, BackColor = Theme.Panel, Margin = new Padding(0, 6, 0, 0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            AddFileButton(buttons, 0, "btn.add", HudButtonStyle.Secondary, BrowseMemFiles);
            AddFileButton(buttons, 1, "btn.remove", HudButtonStyle.Danger, RemoveSelected);
            AddFileButton(buttons, 2, "btn.option", HudButtonStyle.Secondary, EditOption);
            AddFileButton(buttons, 4, null, HudButtonStyle.Secondary, () => MoveSelected(-1), "▲");
            AddFileButton(buttons, 5, null, HudButtonStyle.Secondary, () => MoveSelected(1), "▼");
            layout.Controls.Add(buttons, 0, 2);

            card.Controls.Add(layout);
            return card;
        }

        private void AddFileButton(TableLayoutPanel panel, int column, string textKey, HudButtonStyle style, Action onClick, string fixedText = null)
        {
            var btn = new HudButton { Text = fixedText, Style = style, Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(column == 0 ? 0 : 4, 0, 4, 0) };
            // A lone symbol is centered on its drawn shape, not on the font's text box
            if (fixedText != null)
            {
                btn.Glyph = true;
                btn.Font = new Font("Segoe UI Symbol", 10f);
            }
            if (textKey != null)
                Translate(btn, textKey);
            btn.Click += (_, _) => onClick();
            panel.Controls.Add(btn, column, 0);
            fileButtons.Add(btn);
        }

        private Control BuildSettingsCard()
        {
            var card = Card("03", "card.settings");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = Theme.Panel };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

            AddInputRow(layout, 0, "settings.modName", modNameInput, null);
            chkZip.Margin = new Padding(0, 8, 0, 0);
            layout.Controls.Add(chkZip, 0, 2);
            layout.SetColumnSpan(chkZip, 2);

            card.Controls.Add(layout);
            return card;
        }

        /// <summary>Game folder and output folder, in a drop-down under the gear button of the header</summary>
        private void BuildSettingsPopup()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, BackColor = Theme.Panel };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            for (int i = 0; i < 2; i++)
            {
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            }
            // The popup closes when a folder dialog takes the focus: it is shown again after
            AddInputRow(layout, 0, "settings.gamePath", gamePathInput, () => BrowseFromPopup(txtGamePath, "dialog.gameFolder"));
            AddInputRow(layout, 2, "settings.output", outputInput, () => BrowseFromPopup(txtOutput, "dialog.outputFolder"));

            var frame = new Panel { Size = new Size(SettingsPopupWidth, 2 * (26 + 38) + 28), Padding = new Padding(14), BackColor = Theme.Panel };
            frame.Paint += (_, e) =>
            {
                using var pen = new Pen(Theme.Holo.WithAlpha(150));
                e.Graphics.DrawRectangle(pen, 0, 0, frame.Width - 1, frame.Height - 1);
            };
            frame.Controls.Add(layout);
            settingsPopup.Items.Add(new ToolStripControlHost(frame) { AutoSize = false, Size = frame.Size, Margin = Padding.Empty, Padding = Padding.Empty });
            ToggleWith(btnSettings, settingsPopup, ShowSettings);
        }

        /// <summary>
        /// Looks for a newer release on GitHub and offers to install it. At startup (<paramref name="silent"/>) nothing is
        /// shown unless an update is found; from the button, "up to date" and errors are shown too
        /// </summary>
        private async Task CheckForUpdateAsync(bool silent)
        {
            btnUpdate.Enabled = false;
            try
            {
                var latest = await UpdateCheck.GetLatestAsync();
                if (latest.Version == null || latest.Version <= UpdateCheck.Installed)
                {
                    if (!silent)
                        MessageBox.Show(this, L.T("update.latest", AppVersion), L.T("update.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                // Never interrupt a conversion: the button can be used once it is over
                if (busy) return;

                if (latest.ZipUrl == null || !UpdateCheck.CanInstall())
                {
                    // No package, or a folder the app cannot write to: the download page instead
                    if (MessageBox.Show(this, L.T("update.availablePage", latest.Tag, AppVersion), L.T("update.title"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes && latest.Url != null)
                        Process.Start(new ProcessStartInfo(latest.Url) { UseShellExecute = true });
                    return;
                }
                if (MessageBox.Show(this, L.T("update.available", latest.Tag, AppVersion), L.T("update.title"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
                    return;
                await InstallUpdateAsync(latest);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException)
            {
                if (!silent)
                    MessageBox.Show(this, L.T("update.failed", ex.Message), L.T("update.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) btnUpdate.Enabled = true;
            }
        }

        /// <summary>Downloads the release with progress (Cancel stops it), then closes the app so the script can replace it</summary>
        private async Task InstallUpdateAsync(UpdateCheck.Release release)
        {
            SetBusy(true);
            SetStatus("update.downloading", Theme.Omni, release.Tag);
            cts = new CancellationTokenSource();
            progressBar.Value = 0;
            try
            {
                await UpdateCheck.PrepareInstallAsync(release, (done, total) => BeginInvoke(() =>
                {
                    if (total <= 0) return;
                    progressBar.Maximum = 100;
                    progressBar.Value = (int)(done * 100 / total);
                }), cts.Token);
                Log(LogLevel.Success, L.T("update.restarting", release.Tag));
                FlushLog();
                Close();
            }
            catch (OperationCanceledException)
            {
                SetStatus("status.cancelled", Theme.Omni);
                SetBusy(false);
            }
            catch (Exception ex)
            {
                SetStatus("status.failed", Theme.Danger);
                SetBusy(false);
                MessageBox.Show(this, L.T("update.installFailed", ex.Message), L.T("update.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowSettings() =>
            settingsPopup.Show(btnSettings, new Point(btnSettings.Width - SettingsPopupWidth, btnSettings.Height + 4));

        private void BrowseFromPopup(TextBox target, string descriptionKey)
        {
            settingsPopup.Close();
            BrowseFolder(target, L.T(descriptionKey));
            ShowSettings();
        }

        /// <summary>Mount priority and TLK ID side by side, then the web page and the description</summary>
        private Control BuildModInfoCard()
        {
            var card = Card("04", "card.modInfo");
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 10, BackColor = Theme.Panel };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foreach (var height in new[] { 26, 38, 26, 38, 26, 38, 26, 80, 26, BannerRowHeight })
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            foreach (var (caption, input, column) in new[] { (lblMountPriority, mountPriorityInput, 0), (lblTlkId, tlkIdInput, 1) })
            {
                input.Dock = DockStyle.Fill;
                input.Margin = new Padding(column == 0 ? 0 : 6, 0, column == 0 ? 6 : 0, 4);
                caption.Margin = new Padding(column == 0 ? 0 : 6, 0, 0, 3);
                // Numbers only
                input.Box.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar);
                panel.Controls.Add(caption, column, 0);
                panel.Controls.Add(input, column, 1);
            }

            // Text written to moddesc.ini, shown by Mod Manager
            descriptionInput.Box.Multiline = true;
            descriptionInput.Box.AcceptsReturn = true;
            descriptionInput.Controls.Remove(descriptionInput.Box);
            descriptionInput.Controls.Add(new HudScrollHost(descriptionInput.Box));
            sourceUrlInput.Box.PlaceholderText = "https://www.nexusmods.com/...";
            foreach (var (caption, input, row) in new[] { (lblSourceUrl, sourceUrlInput, 2), (lblDescription, descriptionInput, 6) })
            {
                input.Dock = DockStyle.Fill;
                input.Margin = new Padding(0, 0, 0, 4);
                caption.Margin = new Padding(0, 0, 0, 3);
                panel.Controls.Add(caption, 0, row);
                panel.SetColumnSpan(caption, 2);
            }

            // Author and version side by side; the author caption is longer
            var authorRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Panel, Margin = Padding.Empty };
            authorRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            authorRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            authorRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            authorRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            foreach (var (caption, input, column) in new[] { (lblAuthor, authorInput, 0), (lblVersion, versionInput, 1) })
            {
                input.Dock = DockStyle.Fill;
                input.Margin = new Padding(column == 0 ? 0 : 6, 0, column == 0 ? 6 : 0, 4);
                caption.Margin = new Padding(column == 0 ? 0 : 6, 0, 0, 3);
                authorRow.Controls.Add(caption, column, 0);
                authorRow.Controls.Add(input, column, 1);
            }
            // Mod Manager wants a dotted number
            versionInput.Box.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && e.KeyChar != '.';
            panel.Controls.Add(authorRow, 0, 4);
            panel.SetColumnSpan(authorRow, 2);
            panel.SetRowSpan(authorRow, 2);
            panel.Controls.Add(descriptionInput, 0, 7);
            panel.SetColumnSpan(descriptionInput, 2);

            // URL and the button that fills the description from the Nexus page
            var urlRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Panel, Margin = Padding.Empty };
            urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            urlRow.Controls.Add(sourceUrlInput, 0, 0);
            urlRow.Controls.Add(btnNexus, 1, 0);
            panel.Controls.Add(urlRow, 0, 3);
            panel.SetColumnSpan(urlRow, 2);
            btnNexus.Text = "↻ Nexus";
            btnNexus.Click += async (_, _) => await FillFromNexusAsync(overwrite: true);
            // Pasting a Nexus URL fills an empty description, once typing stops
            sourceUrlInput.Box.TextChanged += (_, _) =>
            {
                btnNexus.Enabled = Nexus.ParseModUrl(sourceUrlInput.Box.Text) != null;
                nexusDelay.Stop();
                nexusDelay.Start();
            };
            nexusDelay.Tick += async (_, _) =>
            {
                nexusDelay.Stop();
                await FillFromNexusAsync(overwrite: false);
            };
            // Banner: click to browse, drop or paste an image; filled from the Nexus main image
            lblBanner.Margin = new Padding(0, 0, 0, 3);
            panel.Controls.Add(lblBanner, 0, 8);
            panel.SetColumnSpan(lblBanner, 2);
            var bannerRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Panel, Margin = Padding.Empty };
            bannerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bannerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            bannerRow.Controls.Add(bannerPreview, 0, 0);
            bannerRow.Controls.Add(btnBannerClear, 1, 0);
            panel.Controls.Add(bannerRow, 0, 9);
            panel.SetColumnSpan(bannerRow, 2);
            bannerPreview.Paint += PaintBannerHint;
            // Drag to choose the part of the image kept; a click without dragging picks another image
            bannerPreview.MouseDown += (_, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                bannerDragStart = e.Location;
                bannerDragFocus = bannerFocus;
                bannerDragged = false;
            };
            bannerPreview.MouseMove += (_, e) => DragBanner(e.Location);
            bannerPreview.MouseUp += (_, e) =>
            {
                if (e.Button != MouseButtons.Left || bannerDragStart == null) return;
                bannerDragStart = null;
                if (!bannerDragged) BrowseBanner();
            };
            btnBannerClear.Click += (_, _) => SetBanner(null);
            ImageDrop.Enable(bannerRow, TakeBannerAsync);
            var bannerMenu = new ContextMenuStrip { Renderer = new HudMenuRenderer(), BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false, Font = Theme.Body };
            bannerMenu.Opening += (_, _) =>
            {
                bannerMenu.Items.Clear();
                bannerMenu.Items.Add(L.T("btn.browse"), null, (_, _) => BrowseBanner());
                bannerMenu.Items.Add(L.T("option.paste"), null, async (_, _) => await TakeBannerAsync(Clipboard.GetDataObject()));
            };
            bannerPreview.ContextMenuStrip = bannerMenu;
            bannerPreview.PreviewKeyDown += (_, e) => e.IsInputKey = e.Control && e.KeyCode == Keys.V;
            bannerPreview.KeyDown += async (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.V) await TakeBannerAsync(Clipboard.GetDataObject());
            };
            SetBanner(null);

            card.Controls.Add(panel);
            return card;
        }

        private void BrowseBanner()
        {
            if (busy) return;
            using var ofd = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                SetBanner(ofd.FileName);
        }

        /// <summary>Takes the banner from a drop or the clipboard</summary>
        private async Task TakeBannerAsync(IDataObject data)
        {
            if (busy) return;
            bannerCts?.Cancel();
            var cts = bannerCts = new CancellationTokenSource();
            try
            {
                var path = await ImageDrop.GetImagePathAsync(data, cts.Token);
                if (path != null && !cts.IsCancellationRequested)
                    SetBanner(path);
            }
            catch when (cts.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Log(LogLevel.Warning, L.T("option.badImage", ex.Message));
            }
        }

        /// <summary>Loads the banner image; the crop starts at the center</summary>
        private void SetBanner(string path)
        {
            Bitmap source = null;
            if (path != null)
            {
                try
                {
                    using var full = ImageLoader.Load(path);
                    // Twice the banner size is plenty for the preview and keeps dragging smooth
                    double scale = Math.Min(1.0, Math.Max(ImageLoader.BannerShape.Width * 2.0 / full.Width, ImageLoader.BannerShape.Height * 2.0 / full.Height));
                    source = new Bitmap(full, Math.Max(1, (int)(full.Width * scale)), Math.Max(1, (int)(full.Height * scale)));
                }
                catch (Exception ex)
                {
                    Log(LogLevel.Warning, L.T("option.badImage", ex.Message));
                    return;
                }
            }
            bannerSource?.Dispose();
            bannerSource = source;
            bannerPath = path;
            bannerFocus = new PointF(0.5f, 0.5f);
            btnBannerClear.Enabled = path != null && !busy;
            bannerPreview.Cursor = path != null ? Cursors.SizeAll : Cursors.Hand;
            bannerTip.SetToolTip(bannerPreview, path != null ? L.T("banner.cropHint") : null);
            RenderBannerPreview();
        }

        /// <summary>Shows the banner as Mod Manager will: cropped to the 580x47 shape around the focus</summary>
        private void RenderBannerPreview()
        {
            var old = bannerPreview.Image;
            bannerPreview.Image = bannerSource == null ? null
                : ImageLoader.RenderBanner(bannerSource, ImageLoader.BannerShape.Width, ImageLoader.BannerShape.Height, bannerFocus);
            old?.Dispose();
        }

        /// <summary>Moves the crop so the image follows the mouse</summary>
        private void DragBanner(Point location)
        {
            if (bannerDragStart is not { } start || bannerSource == null || busy) return;
            int dx = location.X - start.X, dy = location.Y - start.Y;
            if (!bannerDragged && Math.Abs(dx) + Math.Abs(dy) < 4) return;
            bannerDragged = true;

            // Size of the banner as drawn in the preview (zoomed to fit), and of the scaled image in those pixels
            var shape = ImageLoader.BannerShape;
            double shown = Math.Min((double)bannerPreview.Width / shape.Width, (double)bannerPreview.Height / shape.Height);
            double cover = Math.Max((double)shape.Width / bannerSource.Width, (double)shape.Height / bannerSource.Height);
            double overflowX = (bannerSource.Width * cover - shape.Width) * shown;
            double overflowY = (bannerSource.Height * cover - shape.Height) * shown;
            bannerFocus = new PointF(
                overflowX > 0.5 ? (float)Math.Clamp(bannerDragFocus.X - dx / overflowX, 0, 1) : 0.5f,
                overflowY > 0.5 ? (float)Math.Clamp(bannerDragFocus.Y - dy / overflowY, 0, 1) : 0.5f);
            RenderBannerPreview();
        }

        private void PaintBannerHint(object sender, PaintEventArgs e)
        {
            if (bannerPreview.Image != null) return;
            TextRenderer.DrawText(e.Graphics, L.T("banner.hint"), Theme.BodySmall, bannerPreview.ClientRectangle, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        /// <summary>Puts the main image of the Nexus page as banner</summary>
        private async Task FillBannerFromNexusAsync(string pictureUrl, CancellationToken ct)
        {
            using var image = await Nexus.DownloadImageAsync(pictureUrl, ct);
            if (ct.IsCancellationRequested) return;
            SetBanner(ImageLoader.SaveTemp(image));
            Log(LogLevel.Success, L.T("nexus.bannerFilled"));
        }

        /// <summary>Captions, and the automatic values (with the valid range) shown in the empty inputs</summary>
        private void UpdateModInfoHints()
        {
            var (min, max) = DlcGenerator.MountPriorityRange(SelectedGame);
            lblMountPriority.Text = Theme.Spaced(L.T("settings.mountPriority"));
            lblTlkId.Text = Theme.Spaced(L.T("settings.tlkId"));
            lblSourceUrl.Text = Theme.Spaced(L.T("settings.sourceUrl"));
            lblDescription.Text = Theme.Spaced(L.T("settings.description"));
            lblAuthor.Text = Theme.Spaced(L.T("settings.author"));
            authorInput.Box.PlaceholderText = L.T("settings.authorHint");
            lblVersion.Text = Theme.Spaced(L.T("settings.version"));
            versionInput.Box.PlaceholderText = L.T("settings.versionHint");
            lblBanner.Text = Theme.Spaced(L.T("settings.banner"));
            bannerPreview.Invalidate();
            descriptionInput.Box.PlaceholderText = L.T("settings.descriptionHint");
            var defaults = DlcGenerator.DefaultIds(Converter.SanitizeName(txtModName.Text));
            mountPriorityInput.Box.PlaceholderText = $"{L.T("settings.auto", defaults.MountPriority)} · {min}–{max}";
            tlkIdInput.Box.PlaceholderText = L.T("settings.auto", defaults.TlkId);
        }

        /// <summary>Reads the mod info inputs: null means automatic. Shows a message and returns false if a value is invalid.</summary>
        private bool TryReadModInfo(out int? mountPriority, out int? tlkId)
        {
            mountPriority = tlkId = null;
            var (min, max) = DlcGenerator.MountPriorityRange(SelectedGame);
            var mountText = mountPriorityInput.Box.Text.Trim();
            if (mountText.Length > 0)
            {
                if (!int.TryParse(mountText, out var value) || value < min || value > max)
                {
                    MessageBox.Show(this, L.T("err.mountPriority", min, max, SelectedGame), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                mountPriority = value;
            }
            var tlkText = tlkIdInput.Box.Text.Trim();
            if (tlkText.Length > 0)
            {
                if (!int.TryParse(tlkText, out var value) || value <= 0)
                {
                    MessageBox.Show(this, L.T("err.tlkId"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                tlkId = value;
            }
            // Mod Manager opens modsite in the browser: only accept a web address
            var url = sourceUrlInput.Box.Text.Trim();
            if (url.Length > 0 && !(Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            {
                MessageBox.Show(this, L.T("err.sourceUrl"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        private void AddInputRow(TableLayoutPanel layout, int row, string captionKey, HudTextBox input, Action browse)
        {
            var label = new HudCaption("") { BackColor = Theme.Panel };
            Translate(label, captionKey);
            layout.Controls.Add(label, 0, row);
            layout.SetColumnSpan(label, 2);
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(0, 0, 0, 4);
            layout.Controls.Add(input, 0, row + 1);
            if (browse != null)
            {
                var btn = new HudButton { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(8, 0, 0, 4) };
                Translate(btn, "btn.browse");
                btn.Click += (_, _) => browse();
                layout.Controls.Add(btn, 1, row + 1);
                fileButtons.Add(btn);
            }
            else
            {
                layout.SetColumnSpan(input, 2);
            }
        }

        private Control BuildFooter()
        {
            var footer = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 64, ColumnCount = 4, RowCount = 1, BackColor = Theme.Background, Padding = new Padding(6, 10, 6, 0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
            progressBar.Margin = new Padding(12, 14, 16, 14);
            btnCancel.Margin = new Padding(0, 4, 10, 4);
            btnConvert.Margin = new Padding(0, 0, 0, 0);
            btnConvert.Click += async (_, _) => await ConvertAsync();
            btnCancel.Click += (_, _) => cts?.Cancel();
            footer.Controls.Add(lblStatus, 0, 0);
            footer.Controls.Add(progressBar, 1, 0);
            footer.Controls.Add(btnCancel, 2, 0);
            footer.Controls.Add(btnConvert, 3, 0);
            return footer;
        }

        /// <summary>Wraps a borderless control in a thin border</summary>
        private static Control Framed(Control inner)
        {
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BorderSoft, Padding = new Padding(1), Margin = inner.Margin };
            inner.Dock = DockStyle.Fill;
            if (inner is RichTextBox)
            {
                // RichTextBox has no padding: give it some room inside the frame
                var pad = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Input, Padding = new Padding(10, 8, 4, 4) };
                pad.Controls.Add(new HudScrollHost(inner));
                frame.Controls.Add(pad);
            }
            else
            {
                frame.Controls.Add(inner);
            }
            return frame;
        }

        private void EnableFileDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += (_, e) => e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            control.DragDrop += (_, e) => AddMemFiles((string[])e.Data.GetData(DataFormats.FileDrop));
            foreach (Control child in control.Controls)
                EnableFileDrop(child);
        }

        // ---------------------------------------------------------------- File list

        private void DrawFileItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var g = e.Graphics;
            var path = (string)lstMem.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;

            using (var bg = new SolidBrush(Theme.Input))
                g.FillRectangle(bg, e.Bounds);
            var row = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 2, e.Bounds.Width - 8, e.Bounds.Height - 4);
            if (selected)
            {
                using var glow = new LinearGradientBrush(row, Theme.Omni.WithAlpha(46), Theme.Omni.WithAlpha(6), LinearGradientMode.Horizontal);
                g.FillRectangle(glow, row);
            }
            else
            {
                using var tile = new SolidBrush(Theme.PanelLight);
                g.FillRectangle(tile, row);
            }
            using (var edge = new SolidBrush(selected ? Theme.Omni : Theme.Border))
                g.FillRectangle(edge, row.X, row.Y, 2, row.Height);

            TextRenderer.DrawText(g, (e.Index + 1).ToString("D2"), Theme.Heading, new Rectangle(e.Bounds.X + 14, e.Bounds.Y, 32, e.Bounds.Height),
                selected ? Theme.Omni : Theme.TextMuted, TextFormatFlags.VerticalCenter);

            var textX = e.Bounds.X + 48;
            var countText = textureCounts.TryGetValue(path, out var count) ? L.T("files.textures", count) : "";
            var optionText = string.Join("  ·  ", new[]
            {
                fileOptions.TryGetValue(path, out var option) ? OptionLabel(option) : null,
                fileDeps.TryGetValue(path, out var deps) ? "⛓ " + string.Join(", ", deps.Select(DlcName)) : null
            }.Where(t => t != null));
            var countWidth = Math.Min(e.Bounds.Width / 3, Math.Max(TextRenderer.MeasureText(countText, Theme.BodySmall).Width,
                TextRenderer.MeasureText(optionText, Theme.BodySmall).Width) + 12);
            TextRenderer.DrawText(g, Path.GetFileName(path), Theme.Body, new Rectangle(textX, e.Bounds.Y + 5, e.Bounds.Width - textX - countWidth, 20),
                selected ? Color.White : Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, DescribeLocation(path), Theme.BodySmall, new Rectangle(textX, e.Bounds.Y + 23, e.Bounds.Width - textX - countWidth, 16),
                Theme.TextMuted, TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
            if (optionText.Length == 0)
                TextRenderer.DrawText(g, countText, Theme.BodySmall, new Rectangle(e.Bounds.Right - countWidth, e.Bounds.Y, countWidth - 8, e.Bounds.Height),
                    Theme.Holo, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            else
            {
                TextRenderer.DrawText(g, countText, Theme.BodySmall, new Rectangle(e.Bounds.Right - countWidth, e.Bounds.Y + 6, countWidth - 8, 16),
                    Theme.Holo, TextFormatFlags.Right);
                TextRenderer.DrawText(g, optionText, Theme.BodySmall, new Rectangle(e.Bounds.Right - countWidth, e.Bounds.Y + 23, countWidth - 8, 16),
                    Theme.Omni, TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private string DlcName(string folder) => dlcNames.GetValueOrDefault(folder) ?? folder;

        private static string OptionLabel((string Group, string Name) option) => option.Group == null ? option.Name : $"{option.Group} › {option.Name}";

        /// <summary>Folder of the file, or the archive it was extracted from</summary>
        private static string DescribeLocation(string path)
        {
            var tempRoot = Path.GetFullPath(Archives.TempRoot) + Path.DirectorySeparatorChar;
            if (path.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase))
            {
                var extractFolder = path[tempRoot.Length..].Split(Path.DirectorySeparatorChar)[0];
                var underscore = extractFolder.LastIndexOf('_');
                return L.T("files.extractedFrom", underscore > 0 ? extractFolder[..underscore] : extractFolder);
            }
            return Path.GetDirectoryName(path);
        }

        private void UpdateFileState()
        {
            lblEmpty.Visible = lstMem.Items.Count == 0;
            if (lblEmpty.Visible)
                lblEmpty.BringToFront();
            lstMem.Invalidate();
            if (busy) return;
            if (lstMem.Items.Count == 0)
                SetStatus("status.waiting", Theme.Holo);
            else
                SetStatus("status.files", Theme.Holo, lstMem.Items.Count, lstMem.Items.Cast<string>().Sum(p => textureCounts.GetValueOrDefault(p)));
        }

        private void SetStatus(string key, Color color, params object[] args)
        {
            status = (key, args, color);
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            lblStatus.Text = Theme.Spaced(L.T(status.key, status.args));
            lblStatus.ForeColor = status.color;
        }

        private void SelectGame(MEGame game)
        {
            if (busy) return;
            selectedGame = game;
            tileLE1.Selected = game == MEGame.LE1;
            tileLE2.Selected = game == MEGame.LE2;
            tileLE3.Selected = game == MEGame.LE3;
            UpdateModInfoHints();
        }

        private MEGame SelectedGame => selectedGame;

        private static string DetectGamePath()
        {
            try
            {
                if (LEDirectory.LookupDefaultPath())
                    return LegendaryExplorerCore.LegendaryExplorerCoreLibSettings.Instance.LEDirectory;
            }
            catch
            {
                // Not found in the registry, the user will pick it
            }
            return "";
        }

        private void BrowseMemFiles()
        {
            using var ofd = new OpenFileDialog { Filter = L.T("dialog.memFilter"), Multiselect = true, Title = L.T("dialog.memTitle") };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                AddMemFiles(ofd.FileNames);
        }

        private void AddMemFiles(IEnumerable<string> files)
        {
            if (busy) return;
            bool wasEmpty = lstMem.Items.Count == 0;
            string firstSource = null;
            var memFiles = new List<string>();
            foreach (var f in files)
            {
                if (f.EndsWith(".mem", StringComparison.OrdinalIgnoreCase))
                {
                    memFiles.Add(f);
                    firstSource ??= f;
                }
                else if (Archives.IsArchive(f))
                {
                    try
                    {
                        var extracted = Archives.ExtractMemFiles(f);
                        if (extracted.Count == 0)
                            Log(LogLevel.Warning, L.T("log.zipEmpty", Path.GetFileName(f)));
                        else
                            Log(LogLevel.Info, L.T("log.zipExtracted", Path.GetFileName(f), extracted.Count));
                        memFiles.AddRange(extracted);
                        if (extracted.Count > 0)
                            firstSource ??= f;
                    }
                    catch (Exception ex)
                    {
                        Log(LogLevel.Error, L.T("log.zipError", Path.GetFileName(f), ex.Message));
                    }
                }
            }

            foreach (var f in memFiles)
            {
                if (lstMem.Items.Contains(f)) continue;
                lstMem.Items.Add(f);
                InspectMemFile(f);
            }

            // Name the mod after the first file added (the archive or the .mem), unless the user typed a name
            if (wasEmpty && firstSource != null && !modNameEditedByUser)
                SetModNameFromFile(firstSource);
            UpdateFileState();
        }

        private void SetModNameFromFile(string file)
        {
            var name = Path.GetFileNameWithoutExtension(file).Trim();
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            if (string.IsNullOrWhiteSpace(name))
                return;
            settingModName = true;
            txtModName.Text = name;
            settingModName = false;
            Log(LogLevel.Info, L.T("log.modName", name));
        }

        /// <summary>Reads the .mem header: texture count, and pre-selects the game for the first file</summary>
        private void InspectMemFile(string file)
        {
            try
            {
                var mem = new MemFile(file);
                textureCounts[file] = mem.Entries.Count;
                if (!mem.IsLegendaryEdition)
                {
                    Log(LogLevel.Warning, L.T("log.memOT", Path.GetFileName(file)));
                    return;
                }
                if (lstMem.Items.Count == 1)
                    SelectGame(mem.GameId switch { 2 => MEGame.LE2, 3 => MEGame.LE3, _ => MEGame.LE1 });
                Log(LogLevel.Info, L.T("log.memInfo", Path.GetFileName(file), mem.GameId, mem.Entries.Count));
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, L.T("log.memReadError", Path.GetFileName(file), ex.Message));
            }
        }

        private void RemoveSelected()
        {
            foreach (var item in lstMem.SelectedItems.Cast<string>().ToList())
            {
                lstMem.Items.Remove(item);
                fileOptions.Remove(item);
                fileDeps.Remove(item);
            }
            UpdateFileState();
        }

        /// <summary>Sets the install option of the selected files</summary>
        private void EditOption()
        {
            var selected = lstMem.SelectedItems.Cast<string>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show(this, L.T("option.selectFirst"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            (string Group, string Name)? current = fileOptions.TryGetValue(selected[0], out var o) ? o : null;
            var currentKey = current is { } c ? OptionKey(c.Group, c.Name) : null;
            var currentImage = currentKey == null ? null : optionImages.GetValueOrDefault(currentKey);
            var currentDescription = currentKey == null ? null : optionDescriptions.GetValueOrDefault(currentKey);
            using var dialog = new OptionDialog(fileOptions.Values.ToList(), current, currentImage, currentDescription, sourceUrlInput.Box.Text,
                SelectedGame, fileDeps.GetValueOrDefault(selected[0]) ?? new List<string>(), dlcNames,
                (progress, ct) => DetectDependenciesAsync(selected, progress, ct));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            foreach (var (folder, dlcName) in dialog.DlcNames)
                dlcNames[folder] = dlcName;

            // Reuse the spelling already in the list, so "mod a" joins "Mod A"
            var group = dialog.Group == null ? null
                : fileOptions.Values.Select(x => x.Group).FirstOrDefault(g => string.Equals(g, dialog.Group, StringComparison.OrdinalIgnoreCase)) ?? dialog.Group;
            var name = dialog.OptionName == null ? null
                : fileOptions.Values.Where(x => string.Equals(x.Group, group, StringComparison.OrdinalIgnoreCase)).Select(x => x.Name)
                    .FirstOrDefault(n => string.Equals(n, dialog.OptionName, StringComparison.OrdinalIgnoreCase)) ?? dialog.OptionName;
            foreach (var file in selected)
            {
                if (name == null) fileOptions.Remove(file);
                else fileOptions[file] = (group, name);
                if (dialog.RequiredDlc.Count == 0) fileDeps.Remove(file);
                else fileDeps[file] = dialog.RequiredDlc.ToList();
            }
            if (name != null)
            {
                // Joining an option that has an image or a description keeps it, unless a new one was given
                var key = OptionKey(group, name);
                bool sameOption = currentKey == key;
                if (dialog.ImagePath != null) optionImages[key] = dialog.ImagePath;
                else if (sameOption) optionImages.Remove(key);
                if (dialog.Description != null) optionDescriptions[key] = dialog.Description;
                else if (sameOption) optionDescriptions.Remove(key);
            }
            lstMem.Invalidate();
        }

        private static string OptionKey(string group, string name) => $"{group}\u0001{name}".ToLowerInvariant();

        /// <summary>
        /// Fills the description with the summary of the Nexus mod page in the URL field, and the banner with its main image.
        /// Without <paramref name="overwrite"/>, only an empty description or banner is filled.
        /// </summary>
        private async Task FillFromNexusAsync(bool overwrite)
        {
            if (Nexus.ParseModUrl(sourceUrlInput.Box.Text) is not { } mod) return;
            if (!overwrite && descriptionInput.Box.Text.Trim().Length > 0 && authorInput.Box.Text.Trim().Length > 0
                && versionInput.Box.Text.Trim().Length > 0 && bannerPath != null) return;
            nexusCts?.Cancel();
            var cts = nexusCts = new CancellationTokenSource();
            btnNexus.Enabled = false;
            try
            {
                var info = await Nexus.GetModAsync(mod.Domain, mod.ModId, cts.Token);
                if (cts.IsCancellationRequested) return;
                if (info == null)
                {
                    Log(LogLevel.Warning, L.T("nexus.notFound"));
                    return;
                }
                if (!string.IsNullOrWhiteSpace(info.Summary) && (overwrite || descriptionInput.Box.Text.Trim().Length == 0))
                {
                    descriptionInput.Box.Text = info.Summary;
                    Log(LogLevel.Success, L.T("nexus.filled", info.Name));
                }
                if (info.Author != null && (overwrite || authorInput.Box.Text.Trim().Length == 0))
                {
                    authorInput.Box.Text = info.Author;
                    Log(LogLevel.Success, L.T("nexus.authorFilled", info.Author));
                }
                if (DlcGenerator.ToModVersion(info.Version) is { } version && (overwrite || versionInput.Box.Text.Trim().Length == 0))
                {
                    versionInput.Box.Text = version;
                    Log(LogLevel.Success, L.T("nexus.versionFilled", version));
                }
                if (info.PictureUrl != null && (overwrite || bannerPath == null))
                    await FillBannerFromNexusAsync(info.PictureUrl, cts.Token);
            }
            catch (Exception ex) when (!cts.IsCancellationRequested)
            {
                Log(LogLevel.Warning, L.T("nexus.error", ex.Message));
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (nexusCts == cts)
                    btnNexus.Enabled = !busy && Nexus.ParseModUrl(sourceUrlInput.Box.Text) != null;
            }
        }

        /// <summary>
        /// Unlabelled files form the base; labelled ones are grouped into options, ordered by their first file in the list.
        /// The mods needed by base files are required by the whole mod; those of option files make the option automatic.
        /// </summary>
        private (List<string> baseFiles, List<InstallOption> options, List<string> requiredDlc) SplitInstallOptions()
        {
            var baseFiles = new List<string>();
            var options = new List<InstallOption>();
            var requiredDlc = new List<string>();
            void AddDeps(List<string> target, string file)
            {
                foreach (var folder in fileDeps.GetValueOrDefault(file) ?? new List<string>())
                    if (!target.Contains(folder, StringComparer.OrdinalIgnoreCase))
                        target.Add(folder);
            }
            foreach (string file in lstMem.Items)
            {
                if (!fileOptions.TryGetValue(file, out var label))
                {
                    baseFiles.Add(file);
                    AddDeps(requiredDlc, file);
                    continue;
                }
                var option = options.FirstOrDefault(x => string.Equals(x.Group, label.Group, StringComparison.OrdinalIgnoreCase)
                                                         && string.Equals(x.Name, label.Name, StringComparison.OrdinalIgnoreCase));
                if (option == null)
                    options.Add(option = new InstallOption
                    {
                        Group = label.Group, Name = label.Name,
                        ImagePath = optionImages.GetValueOrDefault(OptionKey(label.Group, label.Name)),
                        Description = optionDescriptions.GetValueOrDefault(OptionKey(label.Group, label.Name))
                    });
                option.MemFiles.Add(file);
                AddDeps(option.RequiredDlc, file);
            }
            return (baseFiles, options, requiredDlc);
        }

        private void MoveSelected(int delta)
        {
            if (lstMem.SelectedIndices.Count != 1) return;
            int i = lstMem.SelectedIndex, j = i + delta;
            if (j < 0 || j >= lstMem.Items.Count) return;
            var item = lstMem.Items[i];
            lstMem.Items.RemoveAt(i);
            lstMem.Items.Insert(j, item);
            lstMem.SelectedIndex = j;
        }

        private void BrowseFolder(TextBox target, string description)
        {
            using var fbd = new FolderBrowserDialog { Description = description, UseDescriptionForTitle = true, SelectedPath = target.Text };
            if (fbd.ShowDialog(this) == DialogResult.OK)
                target.Text = fbd.SelectedPath;
        }

        // ---------------------------------------------------------------- Log

        /// <summary>Thread-safe: lines are queued and written in batches by a UI timer</summary>
        private void Log(LogLevel level, string message) => pendingLog.Enqueue((level, message));

        private void FlushLog()
        {
            if (pendingLog.IsEmpty) return;
            int count = 0;
            while (count++ < 2000 && pendingLog.TryDequeue(out var line))
            {
                txtLog.SelectionStart = txtLog.TextLength;
                txtLog.SelectionLength = 0;
                txtLog.SelectionColor = line.level switch
                {
                    LogLevel.Error => Theme.Danger,
                    LogLevel.Warning => Theme.Omni,
                    LogLevel.Success => Theme.Success,
                    LogLevel.Highlight => Theme.Holo,
                    LogLevel.Detail => Theme.TextMuted,
                    _ => Theme.Text
                };
                txtLog.AppendText(line.text + Environment.NewLine);
            }
            txtLog.ScrollToCaret();
        }

        // ---------------------------------------------------------------- Conversion

        private async Task ConvertAsync()
        {
            if (lstMem.Items.Count == 0)
            {
                MessageBox.Show(this, L.T("msg.noFiles"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (Converter.ResolveGameRoot(txtGamePath.Text, SelectedGame) == null)
            {
                MessageBox.Show(this, L.T("msg.gameNotFound", Converter.GameNumber(SelectedGame)), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowSettings();
                return;
            }
            if (string.IsNullOrWhiteSpace(txtModName.Text) || string.IsNullOrWhiteSpace(txtOutput.Text))
            {
                MessageBox.Show(this, L.T("msg.missingFields"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (string.IsNullOrWhiteSpace(txtOutput.Text))
                    ShowSettings();
                return;
            }
            if (!TryReadModInfo(out var mountPriority, out var tlkId))
                return;

            var (baseFiles, installOptions, requiredDlc) = SplitInstallOptions();
            var options = new ConversionOptions
            {
                Game = SelectedGame,
                LegendaryEditionRoot = txtGamePath.Text,
                MemFiles = baseFiles,
                InstallOptions = installOptions,
                OutputFolder = txtOutput.Text,
                ModName = txtModName.Text,
                CreateArchive = chkZip.Checked,
                MountPriority = mountPriority,
                TlkId = tlkId,
                SourceUrl = sourceUrlInput.Box.Text.Trim(),
                Author = authorInput.Box.Text.Trim(),
                Version = versionInput.Box.Text.Trim(),
                Description = descriptionInput.Box.Text,
                BannerPath = bannerPath,
                BannerFocus = bannerFocus,
                RequiredDlc = requiredDlc,
                DlcNames = new Dictionary<string, string>(dlcNames, StringComparer.OrdinalIgnoreCase)
            };

            var modFolder = Path.Combine(options.OutputFolder, options.ModName.Trim());
            if (Directory.Exists(modFolder) &&
                MessageBox.Show(this, L.T("msg.overwrite", modFolder), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true);
            cts = new CancellationTokenSource();
            pendingLog.Clear();
            txtLog.Clear();
            progressBar.Value = 0;
            Log(LogLevel.Info, L.T("log.start", options.Game));
            try
            {
                var converter = new Converter(options, Log, (done, total) => BeginInvoke(() =>
                {
                    progressBar.Maximum = total;
                    progressBar.Value = done;
                }));
                var result = await Task.Run(() => converter.Run(cts.Token));
                FlushLog();
                SetStatus("status.done", Theme.Success);
                var installHint = result.ArchivePath != null
                    ? L.T("msg.installZip")
                    : L.T("msg.installFolder");
                MessageBox.Show(this, L.T("msg.result", result.Converted, result.Skipped, result.ArchivePath ?? result.ModFolder, installHint),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (OperationCanceledException)
            {
                Log(LogLevel.Warning, L.T("log.cancelled"));
                SetStatus("status.cancelled", Theme.Omni);
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, L.T("log.error", ex.Message));
                FlushLog();
                SetStatus("status.failed", Theme.Danger);
                MessageBox.Show(this, ex.Message, L.T("msg.errorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <summary>
        /// Finds the installed mods the textures of <paramref name="files"/> come from (see <see cref="Converter.DetectTextureSources"/>),
        /// logs what each file uses, and returns those mods with their readable names. Converts nothing
        /// </summary>
        private async Task<(List<string> Folders, Dictionary<string, string> Names)> DetectDependenciesAsync(IReadOnlyList<string> files,
            Action<int, int> progress, CancellationToken ct)
        {
            var game = SelectedGame;
            var gamePath = txtGamePath.Text;
            if (Converter.ResolveGameRoot(gamePath, game) == null)
                throw new DirectoryNotFoundException(L.T("msg.gameNotFound", Converter.GameNumber(game)));
            var ownFolder = $"DLC_MOD_{Converter.SanitizeName(txtModName.Text)}";
            Log(LogLevel.Info, L.T("log.detectStart", files.Count));
            var sources = await Task.Run(() => Converter.DetectTextureSources(game, gamePath, files, ownFolder, Log, progress, ct), ct);

            var known = await LoadKnownModNamesAsync(game);
            var folders = new List<string>();
            foreach (var file in files)
            {
                var s = sources[file];
                var mods = string.Join(", ", s.Mods.OrderByDescending(m => m.Value).Select(m => $"{known.GetValueOrDefault(m.Key) ?? m.Key} ({m.Value})"));
                Log(s.Mods.Count > 0 ? LogLevel.Highlight : LogLevel.Detail,
                    L.T("log.detectFile", Path.GetFileName(file), s.Vanilla, s.Mods.Count == 0 ? "-" : mods, s.NotFound));
                folders.AddRange(s.Mods.Keys.Where(f => !folders.Contains(f, StringComparer.OrdinalIgnoreCase)));
            }
            Log(LogLevel.Success, L.T("log.detectDone", folders.Count));
            return (folders, folders.ToDictionary(f => f, f => known.GetValueOrDefault(f) ?? f, StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>Readable names of DLC folders from the ME3Tweaks database; empty if it cannot be loaded</summary>
        private static async Task<Dictionary<string, string>> LoadKnownModNamesAsync(MEGame game)
        {
            try
            {
                return (await ThirdPartyMods.GetAsync(game)).GroupBy(m => m.Folder, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        private void SetBusy(bool value)
        {
            busy = value;
            btnConvert.Enabled = !value;
            btnCancel.Enabled = value;
            btnLanguage.Enabled = !value;
            tileLE1.Enabled = tileLE2.Enabled = tileLE3.Enabled = !value;
            foreach (var b in fileButtons)
                b.Enabled = !value;
            chkZip.Enabled = !value;
            btnNexus.Enabled = !value && Nexus.ParseModUrl(sourceUrlInput.Box.Text) != null;
            btnBannerClear.Enabled = !value && bannerPath != null;
            mountPriorityInput.Box.ReadOnly = tlkIdInput.Box.ReadOnly = sourceUrlInput.Box.ReadOnly = authorInput.Box.ReadOnly = versionInput.Box.ReadOnly = descriptionInput.Box.ReadOnly = value;
            txtGamePath.ReadOnly = txtOutput.ReadOnly = txtModName.ReadOnly = value;
            if (value)
                SetStatus("status.running", Theme.Omni);
            UseWaitCursor = value;
        }
    }
}
