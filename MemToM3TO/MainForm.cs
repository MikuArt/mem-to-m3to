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
            ItemHeight = 40,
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

        // Advanced settings (hidden by default): empty input = automatic value
        /// <summary>Margin between the window edges and the cards</summary>
        private const int Gutter = 12;
        private const int SettingsCardHeight = 300;
        private const int AdvancedHeight = 64;
        private readonly HudButton btnAdvanced = new() { BackColor = Theme.Panel, Dock = DockStyle.Fill, Margin = new Padding(8, 4, 0, 0) };
        private readonly HudTextBox mountPriorityInput = new();
        private readonly HudTextBox tlkIdInput = new();
        private readonly HudCaption lblMountPriority = new("") { BackColor = Theme.Panel };
        private readonly HudCaption lblTlkId = new("") { BackColor = Theme.Panel };
        private TableLayoutPanel leftLayout;
        private TableLayoutPanel settingsLayout;
        private Control advancedPanel;
        private bool advancedOpen;
        private int formHeightAddedForAdvanced;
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
        private readonly HudButton btnLanguage = new() { Width = 170, Height = 30, BackColor = Theme.Background, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        private readonly ContextMenuStrip languageMenu = new() { Renderer = new HudMenuRenderer(), BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false, ShowCheckMargin = true, Font = Theme.Body };
        private readonly List<HudButton> fileButtons = new();

        // Translatable pieces of the layout: control -> text key
        private readonly Dictionary<HudPanel, string> cardTitles = new();
        private readonly Dictionary<Control, string> controlTexts = new();
        private Panel header;

        private readonly ConcurrentQueue<(LogLevel level, string text)> pendingLog = new();
        private readonly System.Windows.Forms.Timer logTimer = new() { Interval = 120 };
        private readonly Dictionary<string, int> textureCounts = new(StringComparer.OrdinalIgnoreCase);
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

            var left = leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Theme.Background, Margin = Padding.Empty };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, SettingsCardHeight));
            left.Controls.Add(BuildGameCard(), 0, 0);
            left.Controls.Add(BuildFilesCard(), 0, 1);
            left.Controls.Add(BuildSettingsCard(), 0, 2);

            var logCard = Card("04", "card.log");
            logCard.Controls.Add(Framed(txtLog));

            body.Controls.Add(left, 0, 0);
            body.Controls.Add(logCard, 1, 0);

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

            txtOutput.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "M3TO Mods");
            txtGamePath.Text = DetectGamePath();
            txtModName.Text = "MyTextureMod";
            txtModName.TextChanged += (_, _) =>
            {
                if (!settingModName)
                    modNameEditedByUser = !string.IsNullOrWhiteSpace(txtModName.Text);
                UpdateAdvancedHints();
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
            Theme.UseDarkScrollBars(lstMem);
            Theme.UseDarkScrollBars(txtLog);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            L.Changed -= ApplyLanguage;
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
            btnLanguage.Click += (_, _) => languageMenu.Show(btnLanguage, new Point(0, btnLanguage.Height + 2));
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
            // Same width for every language, wide enough for the longest label (letters are spread out)
            btnLanguage.Width = L.Languages.Max(l => TextRenderer.MeasureText(Theme.Spaced(LanguageButtonText(l.Code)), btnLanguage.Font).Width) + 40;
            if (header != null)
                btnLanguage.Location = new Point(header.Width - btnLanguage.Width - Gutter - 10, 16);
            foreach (ToolStripMenuItem item in languageMenu.Items)
                item.Checked = (string)item.Tag == L.Current;

            header?.Invalidate();
            lstMem.Invalidate();
            RefreshStatus();
            UpdateAdvancedHints();
        }

        private static string LanguageButtonText(string code) =>
            $"{code.ToUpperInvariant()} · {L.Languages.First(l => l.Code == code).Name} ▾";

        // ---------------------------------------------------------------- Layout

        private Control BuildHeader()
        {
            header = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = Theme.Background };
            header.Controls.Add(btnLanguage);
            header.Resize += (_, _) =>
            {
                btnLanguage.Location = new Point(header.Width - btnLanguage.Width - Gutter - 10, 16);
                header.Invalidate();
            };
            header.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Theme.Smooth(g);
                var w = header.Width;

                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, w, header.Height), Color.FromArgb(14, 26, 38), Theme.Background, LinearGradientMode.Vertical))
                    g.FillRectangle(bg, 0, 0, w, header.Height);

                // Faint diagonal scan lines on the right
                using (var scan = new Pen(Theme.Holo.WithAlpha(14)))
                    for (int x = w - 420; x < w + 100; x += 14)
                        g.DrawLine(scan, x, 0, x - 60, header.Height);

                TextRenderer.DrawText(g, "MEM", Theme.HeadingLarge, new Point(Gutter + 4, 16), Theme.Text);
                var memWidth = Gutter + TextRenderer.MeasureText(g, "MEM", Theme.HeadingLarge).Width;
                using (var chevron = new SolidBrush(Theme.Omni))
                    g.FillPolygon(chevron, new[] { new Point(memWidth + 8, 26), new Point(memWidth + 18, 34), new Point(memWidth + 8, 42) });
                TextRenderer.DrawText(g, "M3TO", Theme.HeadingLarge, new Point(memWidth + 22, 16), Theme.Omni);
                TextRenderer.DrawText(g, Theme.Spaced(L.T("app.subtitle")), Theme.Heading, new Point(Gutter + 8, 58), Theme.Holo);

                var right = Theme.Spaced("ME3Tweaks Texture Override");
                var size = TextRenderer.MeasureText(g, right, Theme.HeadingCondensed);
                TextRenderer.DrawText(g, right, Theme.HeadingCondensed, new Point(w - size.Width - Gutter - 6, 60), Theme.TextMuted);

                // Bottom rule: orange segment then fading holo line
                using (var orange = new SolidBrush(Theme.Omni))
                    g.FillRectangle(orange, Gutter + 6, header.Height - 8, 140, 3);
                using (var line = new LinearGradientBrush(new Rectangle(Gutter + 150, header.Height - 7, Math.Max(1, w - 2 * Gutter - 156), 1), Theme.Holo.WithAlpha(150), Theme.Holo.WithAlpha(0), LinearGradientMode.Horizontal))
                    g.FillRectangle(line, Gutter + 150, header.Height - 7, w - 2 * Gutter - 156, 1);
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
            return card;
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
            listHost.Controls.Add(lstMem);
            lstMem.DrawItem += DrawFileItem;
            lstMem.SelectedIndexChanged += (_, _) => lstMem.Invalidate();
            layout.Controls.Add(Framed(listHost), 0, 1);

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Theme.Panel, Margin = new Padding(0, 6, 0, 0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            AddFileButton(buttons, 0, "btn.add", HudButtonStyle.Secondary, BrowseMemFiles);
            AddFileButton(buttons, 1, "btn.remove", HudButtonStyle.Danger, RemoveSelected);
            AddFileButton(buttons, 3, null, HudButtonStyle.Secondary, () => MoveSelected(-1), "▲");
            AddFileButton(buttons, 4, null, HudButtonStyle.Secondary, () => MoveSelected(1), "▼");
            layout.Controls.Add(buttons, 0, 2);

            card.Controls.Add(layout);
            return card;
        }

        private void AddFileButton(TableLayoutPanel panel, int column, string textKey, HudButtonStyle style, Action onClick, string fixedText = null)
        {
            var btn = new HudButton { Text = fixedText, Style = style, Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(column == 0 ? 0 : 4, 0, 4, 0) };
            if (textKey != null)
                Translate(btn, textKey);
            btn.Click += (_, _) => onClick();
            panel.Controls.Add(btn, column, 0);
            fileButtons.Add(btn);
        }

        private Control BuildSettingsCard()
        {
            var card = Card("03", "card.settings");
            var layout = settingsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8, BackColor = Theme.Panel };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            for (int i = 0; i < 3; i++)
            {
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            }
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0)); // advanced settings, opened on demand

            AddInputRow(layout, 0, "settings.gamePath", gamePathInput, () => BrowseFolder(txtGamePath, L.T("dialog.gameFolder")));
            AddInputRow(layout, 2, "settings.output", outputInput, () => BrowseFolder(txtOutput, L.T("dialog.outputFolder")));
            AddInputRow(layout, 4, "settings.modName", modNameInput, null);
            chkZip.Margin = new Padding(0, 8, 0, 0);
            layout.Controls.Add(chkZip, 0, 6);
            btnAdvanced.Click += (_, _) => ToggleAdvanced();
            layout.Controls.Add(btnAdvanced, 1, 6);

            advancedPanel = BuildAdvancedPanel();
            layout.Controls.Add(advancedPanel, 0, 7);
            layout.SetColumnSpan(advancedPanel, 2);

            card.Controls.Add(layout);
            return card;
        }

        private Control BuildAdvancedPanel()
        {
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Panel, Margin = Padding.Empty, Visible = false };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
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
            return panel;
        }

        private void ToggleAdvanced()
        {
            advancedOpen = !advancedOpen;
            advancedPanel.Visible = advancedOpen;
            settingsLayout.RowStyles[7].Height = advancedOpen ? AdvancedHeight : 0;
            leftLayout.RowStyles[2].Height = SettingsCardHeight + (advancedOpen ? AdvancedHeight : 0);

            // Make room for the new row instead of squeezing the file list, when the screen allows it
            if (advancedOpen && WindowState == FormWindowState.Normal)
            {
                var available = Screen.FromControl(this).WorkingArea.Bottom - Bottom;
                formHeightAddedForAdvanced = Math.Clamp(available, 0, AdvancedHeight);
                Height += formHeightAddedForAdvanced;
            }
            else if (!advancedOpen && formHeightAddedForAdvanced > 0)
            {
                Height -= formHeightAddedForAdvanced;
                formHeightAddedForAdvanced = 0;
            }
            UpdateAdvancedHints();
        }

        /// <summary>Button label, captions with the valid range, and the automatic values shown in the empty inputs</summary>
        private void UpdateAdvancedHints()
        {
            btnAdvanced.Text = (advancedOpen ? "▾ " : "▸ ") + L.T("settings.advanced");
            var (min, max) = DlcGenerator.MountPriorityRange(SelectedGame);
            lblMountPriority.Text = Theme.Spaced(L.T("settings.mountPriority", min, max));
            lblTlkId.Text = Theme.Spaced(L.T("settings.tlkId"));
            var defaults = DlcGenerator.DefaultIds(Converter.SanitizeName(txtModName.Text));
            mountPriorityInput.Box.PlaceholderText = L.T("settings.auto", defaults.MountPriority);
            tlkIdInput.Box.PlaceholderText = L.T("settings.auto", defaults.TlkId);
        }

        /// <summary>Reads the advanced inputs: null means automatic. Shows a message and returns false if a value is invalid.</summary>
        private bool TryReadAdvanced(out int? mountPriority, out int? tlkId)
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
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Border, Padding = new Padding(1), Margin = inner.Margin };
            inner.Dock = DockStyle.Fill;
            if (inner is RichTextBox)
            {
                // RichTextBox has no padding: give it some room inside the frame
                var pad = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Input, Padding = new Padding(10, 8, 4, 4) };
                pad.Controls.Add(inner);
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

            using (var bg = new SolidBrush(selected ? Theme.Holo.WithAlpha(38) : Theme.Input))
                g.FillRectangle(bg, e.Bounds);
            if (selected)
            {
                using var bar = new SolidBrush(Theme.Holo);
                g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8);
            }
            using (var sep = new Pen(Theme.Border.WithAlpha(120)))
                g.DrawLine(sep, e.Bounds.X + 10, e.Bounds.Bottom - 1, e.Bounds.Right - 10, e.Bounds.Bottom - 1);

            TextRenderer.DrawText(g, (e.Index + 1).ToString("D2"), Theme.Heading, new Rectangle(e.Bounds.X + 12, e.Bounds.Y, 32, e.Bounds.Height),
                Theme.Omni, TextFormatFlags.VerticalCenter);

            var textX = e.Bounds.X + 48;
            var countText = textureCounts.TryGetValue(path, out var count) ? L.T("files.textures", count) : "";
            var countWidth = TextRenderer.MeasureText(countText, Theme.BodySmall).Width + 12;
            TextRenderer.DrawText(g, Path.GetFileName(path), Theme.Body, new Rectangle(textX, e.Bounds.Y + 3, e.Bounds.Width - textX - countWidth, 20),
                Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, DescribeLocation(path), Theme.BodySmall, new Rectangle(textX, e.Bounds.Y + 21, e.Bounds.Width - textX - countWidth, 16),
                Theme.TextMuted, TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, countText, Theme.BodySmall, new Rectangle(e.Bounds.Right - countWidth, e.Bounds.Y, countWidth - 8, e.Bounds.Height),
                Theme.Holo, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }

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
            UpdateAdvancedHints();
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
                lstMem.Items.Remove(item);
            UpdateFileState();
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
                return;
            }
            if (string.IsNullOrWhiteSpace(txtModName.Text) || string.IsNullOrWhiteSpace(txtOutput.Text))
            {
                MessageBox.Show(this, L.T("msg.missingFields"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!TryReadAdvanced(out var mountPriority, out var tlkId))
                return;

            var options = new ConversionOptions
            {
                Game = SelectedGame,
                LegendaryEditionRoot = txtGamePath.Text,
                MemFiles = lstMem.Items.Cast<string>().ToList(),
                OutputFolder = txtOutput.Text,
                ModName = txtModName.Text,
                CreateArchive = chkZip.Checked,
                MountPriority = mountPriority,
                TlkId = tlkId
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
                    ? L.T("msg.installZip", result.ArchivePath)
                    : L.T("msg.installFolder");
                MessageBox.Show(this, L.T("msg.result", result.Converted, result.Skipped, result.ModFolder, installHint),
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
            btnAdvanced.Enabled = !value;
            mountPriorityInput.Box.ReadOnly = tlkIdInput.Box.ReadOnly = value;
            txtGamePath.ReadOnly = txtOutput.ReadOnly = txtModName.ReadOnly = value;
            if (value)
                SetStatus("status.running", Theme.Omni);
            UseWaitCursor = value;
        }
    }
}
