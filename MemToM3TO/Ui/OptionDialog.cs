using LegendaryExplorerCore.Packages;

namespace MemToM3TO.Ui
{
    /// <summary>
    /// Picks the install option of the selected files: a group (mutually exclusive options) and an option name.
    /// Both empty puts the files back in the base, always installed.
    /// Required mods make the option automatic (applied when they are installed); on base files they are required by the whole mod.
    /// </summary>
    public class OptionDialog : Form
    {
        /// <summary>Characters Mod Manager's moddesc struct parser cannot take in a value</summary>
        private static readonly char[] Forbidden = { ';', ',', '(', ')', '"', '=', '[', ']' };

        private readonly HudComboBox cboGroup = NewCombo();
        private readonly HudComboBox cboName = NewCombo();
        private readonly HudTextBox descriptionInput = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        private readonly IReadOnlyCollection<(string Group, string Name)> existing;
        private readonly PictureBox preview = new()
        {
            Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Input, Margin = new Padding(0, 0, 6, 0)
        };
        private readonly string nexusUrl;
        private readonly MEGame game;
        private readonly Label lblRequired = new()
        {
            Dock = DockStyle.Fill, AutoEllipsis = true, Font = Theme.Body, BackColor = Theme.Input, Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 4, 0), Margin = new Padding(0, 0, 6, 0)
        };
        private CancellationTokenSource downloadCts;
        private CancellationTokenSource detectCts;
        private readonly Func<Action<int, int>, CancellationToken, Task<(List<string> Folders, Dictionary<string, string> Names)>> detect;
        private HudButton btnDetect;

        public string Group => Clean(cboGroup.Text);
        public string OptionName => Clean(cboName.Text);
        /// <summary>Text shown under the option in Mod Manager, null for the list of converted files</summary>
        public string Description => string.IsNullOrWhiteSpace(descriptionInput.Box.Text) ? null : descriptionInput.Box.Text.Trim();
        /// <summary>.png or .jpg shown under the option in Mod Manager, null for none</summary>
        public string ImagePath { get; private set; }
        /// <summary>DLC folders of the required mods</summary>
        public List<string> RequiredDlc { get; private set; }
        /// <summary>Readable name of each required DLC folder</summary>
        public Dictionary<string, string> DlcNames { get; private set; }

        /// <param name="existing">Labels already used in the list, offered in the drop-downs</param>
        /// <param name="nexusUrl">Source URL of the mod info card, used by "From Nexus"</param>
        /// <param name="dlcNames">Readable names of DLC folders already known, used for <paramref name="requiredDlc"/></param>
        public OptionDialog(IReadOnlyCollection<(string Group, string Name)> existing, (string Group, string Name)? current,
            string currentImage, string currentDescription, string nexusUrl, MEGame game, IReadOnlyList<string> requiredDlc, IReadOnlyDictionary<string, string> dlcNames,
            Func<Action<int, int>, CancellationToken, Task<(List<string> Folders, Dictionary<string, string> Names)>> detect)
        {
            this.existing = existing;
            this.nexusUrl = nexusUrl;
            this.game = game;
            this.detect = detect;
            RequiredDlc = requiredDlc.ToList();
            DlcNames = RequiredDlc.ToDictionary(f => f, f => dlcNames.GetValueOrDefault(f) ?? f, StringComparer.OrdinalIgnoreCase);
            Text = L.T("option.title");
            Font = Theme.Body;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 528);
            Padding = new Padding(18, 14, 18, 14);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 12, BackColor = Theme.Panel };
            foreach (var height in new[] { 24, 34, 24, 34, 24, 38, 24, 34, 24, 100, 80, 40 })
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.Controls.Add(new HudCaption(L.T("option.group")), 0, 0);
            layout.Controls.Add(cboGroup, 0, 1);
            layout.Controls.Add(new HudCaption(L.T("option.name")), 0, 2);
            layout.Controls.Add(cboName, 0, 3);
            layout.Controls.Add(new HudCaption(L.T("option.description")), 0, 4);
            layout.Controls.Add(descriptionInput, 0, 5);
            layout.Controls.Add(new HudCaption(L.T("option.required")), 0, 6);
            layout.Controls.Add(BuildRequiredRow(), 0, 7);
            layout.Controls.Add(new HudCaption(L.T("option.image")), 0, 8);
            layout.Controls.Add(BuildImageRow(), 0, 9);
            layout.Controls.Add(new Label
            {
                Text = L.T("option.hint"), Dock = DockStyle.Fill, ForeColor = Theme.TextMuted, Font = Theme.BodySmall,
                Padding = new Padding(0, 8, 0, 0)
            }, 0, 10);

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel, Margin = Padding.Empty };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            var ok = new HudButton { Text = "OK", Style = HudButtonStyle.Primary, Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(4, 0, 4, 0) };
            var cancel = new HudButton { Text = L.T("btn.cancel"), Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(4, 0, 0, 0) };
            ok.Click += (_, _) => Accept();
            cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(ok, 1, 0);
            buttons.Controls.Add(cancel, 2, 0);
            layout.Controls.Add(buttons, 0, 11);
            Controls.Add(layout);

            cboGroup.SetItems(existing.Select(x => x.Group).Where(g => g != null).Distinct(StringComparer.OrdinalIgnoreCase));
            cboGroup.TextChanged += (_, _) => FillNames();
            cboGroup.Text = current?.Group ?? "";
            FillNames();
            cboName.Text = current?.Name ?? "";
            SetImage(currentImage);
            descriptionInput.Box.PlaceholderText = L.T("option.descriptionHint");
            descriptionInput.Box.Text = currentDescription ?? "";
            UpdateRequired();
            FormClosed += (_, _) => { downloadCts?.Cancel(); detectCts?.Cancel(); preview.Image?.Dispose(); };
            KeyPreview = true;
            KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) Accept();
                else if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
                // Ctrl+V pastes an image, unless text is being pasted into a drop-down
                else if (e.Control && e.KeyCode == Keys.V && (ImageDrop.ClipboardHasImage() || !(ActiveControl is TextBox) && Clipboard.ContainsText()))
                {
                    e.SuppressKeyPress = true;
                    await TakeImageAsync(Clipboard.GetDataObject());
                }
            };

            // Drop an image from the browser (e.g. the Nexus images tab) or from the explorer
            ImageDrop.Enable(this, TakeImageAsync);
            preview.Paint += PaintPreviewHint;
            var menu = new ContextMenuStrip { Renderer = new HudMenuRenderer(), BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false, Font = Theme.Body };
            menu.Items.Add(L.T("option.paste"), null, async (_, _) => await TakeImageAsync(Clipboard.GetDataObject()));
            preview.ContextMenuStrip = menu;
        }

        private Control BuildRequiredRow()
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            btnDetect = new HudButton { Text = L.T("btn.detect"), Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(0, 0, 4, 0) };
            new ToolTip().SetToolTip(btnDetect, L.T("btn.detectTip"));
            btnDetect.Click += async (_, _) => await DetectAsync();
            var edit = new HudButton { Text = L.T("deps.edit"), Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(4, 0, 0, 0) };
            edit.Click += (_, _) => EditRequired();
            lblRequired.Click += (_, _) => EditRequired();
            row.Controls.Add(lblRequired, 0, 0);
            row.Controls.Add(btnDetect, 1, 0);
            row.Controls.Add(edit, 2, 0);
            return row;
        }

        /// <summary>Adds the installed mods the textures of the selected files come from; kept only if the window is closed with OK</summary>
        private async Task DetectAsync()
        {
            detectCts = new CancellationTokenSource();
            btnDetect.Enabled = false;
            lblRequired.ForeColor = Theme.TextMuted;
            lblRequired.Text = L.T("status.detecting");
            void Progress(int done, int total) => BeginInvoke(() =>
            {
                if (!IsDisposed && total > 0) lblRequired.Text = $"{L.T("status.detecting")} {done * 100 / total} %";
            });
            try
            {
                var (folders, names) = await detect(Progress, detectCts.Token);
                if (IsDisposed) return;
                foreach (var folder in folders.Where(f => !RequiredDlc.Contains(f, StringComparer.OrdinalIgnoreCase)))
                {
                    RequiredDlc.Add(folder);
                    DlcNames[folder] = names.GetValueOrDefault(folder) ?? folder;
                }
                UpdateRequired();
                if (folders.Count == 0)
                {
                    lblRequired.ForeColor = Theme.TextMuted;
                    lblRequired.Text = L.T("option.detectNone");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                UpdateRequired();
                MessageBox.Show(this, ex.Message, L.T("msg.errorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) btnDetect.Enabled = true;
            }
        }

        /// <summary>Picks the required mods in the dependency window of the game</summary>
        private void EditRequired()
        {
            using var dialog = new DependencyDialog(game, RequiredDlc, DlcNames, nexusUrl);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            RequiredDlc = dialog.Folders;
            DlcNames = dialog.Names;
            UpdateRequired();
        }

        private void UpdateRequired()
        {
            lblRequired.ForeColor = RequiredDlc.Count == 0 ? Theme.TextMuted : Theme.Text;
            lblRequired.Text = RequiredDlc.Count == 0 ? L.T("deps.none") : string.Join(", ", RequiredDlc.Select(f => DlcNames.GetValueOrDefault(f) ?? f));
        }

        private Control BuildImageRow()
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = Theme.Panel, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            for (int i = 0; i < 3; i++)
                row.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
            row.Controls.Add(preview, 0, 0);
            row.SetRowSpan(preview, 3);

            HudButton Button(string text, Action onClick, HudButtonStyle style = HudButtonStyle.Secondary)
            {
                var b = new HudButton { Text = text, Style = style, Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(0, 1, 0, 1) };
                b.Click += (_, _) => onClick();
                return b;
            }
            row.Controls.Add(Button(L.T("btn.browse"), BrowseImage), 1, 0);
            var fromNexus = Button(L.T("option.fromNexus"), PickNexusImage);
            fromNexus.Enabled = Nexus.ParseModUrl(nexusUrl) != null;
            row.Controls.Add(fromNexus, 1, 1);
            row.Controls.Add(Button(L.T("option.noImage"), () => SetImage(null), HudButtonStyle.Danger), 1, 2);
            return row;
        }

        private void BrowseImage()
        {
            using var ofd = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                SetImage(ofd.FileName);
        }

        private void PickNexusImage()
        {
            if (Nexus.ParseModUrl(nexusUrl) is not { } mod) return;
            using var picker = new NexusImagePicker(mod.Domain, mod.ModId);
            if (picker.ShowDialog(this) == DialogResult.OK)
                SetImage(picker.SelectedPath);
        }

        /// <summary>Takes an image from a drop or the clipboard (see <see cref="ImageDrop.GetImagePathAsync"/>)</summary>
        private async Task TakeImageAsync(IDataObject data)
        {
            downloadCts?.Cancel();
            var cts = downloadCts = new CancellationTokenSource();
            preview.Tag = L.T("nexus.loading");
            preview.Invalidate();
            try
            {
                var path = await ImageDrop.GetImagePathAsync(data, cts.Token);
                if (path != null && !cts.IsCancellationRequested && !IsDisposed)
                    SetImage(path);
            }
            catch when (cts.IsCancellationRequested || IsDisposed) { }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.T("option.badImage", ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) { preview.Tag = null; preview.Invalidate(); }
            }
        }

        /// <summary>Tells where an image can come from while the preview is empty, or that it is loading</summary>
        private void PaintPreviewHint(object sender, PaintEventArgs e)
        {
            var text = preview.Tag as string ?? (preview.Image == null ? L.T("option.dropHint") : null);
            if (text == null) return;
            TextRenderer.DrawText(e.Graphics, text, Theme.BodySmall, preview.ClientRectangle, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        /// <summary>Shows the image in the preview; an unreadable file is refused</summary>
        private void SetImage(string path)
        {
            Image image = null;
            if (path != null)
            {
                try
                {
                    // Copy so the file is not kept locked
                    image = ImageLoader.Load(path);
                }
                catch
                {
                    MessageBox.Show(this, L.T("option.badImage", Path.GetFileName(path)), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            preview.Image?.Dispose();
            preview.Image = image;
            ImagePath = image == null ? null : path;
        }

        private static HudComboBox NewCombo()
        {
            var combo = new HudComboBox { Dock = DockStyle.Fill, Margin = Padding.Empty };
            combo.Box.MaxLength = 60;
            return combo;
        }

        /// <summary>Offers the option names already used in the typed group</summary>
        private void FillNames()
        {
            var text = cboName.Text;
            var group = Group;
            cboName.SetItems(existing.Where(x => string.Equals(x.Group, group, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase));
            cboName.Text = text;
            cboName.Box.SelectionStart = text.Length;
        }

        private static string Clean(string text) => string.IsNullOrWhiteSpace(text) ? null : string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        private void Accept()
        {
            if (Group != null && OptionName == null)
            {
                MessageBox.Show(this, L.T("option.nameRequired"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if ((Group + OptionName).IndexOfAny(Forbidden) >= 0)
            {
                MessageBox.Show(this, L.T("option.forbidden", string.Join(" ", Forbidden)), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }
}
