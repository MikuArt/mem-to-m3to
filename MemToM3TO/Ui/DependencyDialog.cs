using System.Text.RegularExpressions;
using LegendaryExplorerCore.Packages;

namespace MemToM3TO.Ui
{
    /// <summary>
    /// Picks the DLC mods the converted mod requires. Mod Manager identifies them by DLC folder name:
    /// they are searched by name in the ME3Tweaks database, taken from the Nexus page requirements, read from a mod on disk, or typed by hand
    /// </summary>
    public class DependencyDialog : Form
    {
        private static readonly Regex FolderName = new(@"^DLC_[A-Za-z0-9_]+$");

        private readonly MEGame game;
        private readonly string nexusUrl;
        private readonly CancellationTokenSource cts = new();
        private readonly TextBox txtSearch = NewTextBox();
        private readonly ListBox lstKnown = NewList();
        private readonly ListBox lstChosen = NewList();
        private readonly Label lblStatus = new() { Dock = DockStyle.Fill, ForeColor = Theme.TextMuted, Font = Theme.BodySmall, TextAlign = ContentAlignment.MiddleLeft };
        private readonly HudButton btnNexus;
        private readonly HudButton btnLocal;
        private IReadOnlyList<KnownDlcMod> known = Array.Empty<KnownDlcMod>();

        /// <summary>Chosen DLC folder names, in order</summary>
        public List<string> Folders => lstChosen.Items.Cast<Entry>().Select(e => e.Folder).ToList();

        /// <summary>Readable name of each chosen folder (the folder itself when unknown)</summary>
        public Dictionary<string, string> Names => lstChosen.Items.Cast<Entry>().ToDictionary(e => e.Folder, e => e.Name, StringComparer.OrdinalIgnoreCase);

        private sealed record Entry(string Folder, string Name)
        {
            public override string ToString() => Name == Folder ? Folder : $"{Name}   ({Folder})";
        }

        public DependencyDialog(MEGame game, IReadOnlyList<string> folders, IReadOnlyDictionary<string, string> names, string nexusUrl)
        {
            this.game = game;
            this.nexusUrl = nexusUrl;
            Text = L.T("deps.title", game);
            Font = Theme.Body;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(900, 520);
            Padding = new Padding(18, 14, 18, 14);

            foreach (var f in folders)
                lstChosen.Items.Add(new Entry(f, names.TryGetValue(f, out var n) ? n : f));

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 5, BackColor = Theme.Panel };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foreach (var height in new[] { 24, 34, 0, 30, 40 })
                layout.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));

            layout.Controls.Add(new HudCaption(L.T("deps.search")), 0, 0);
            layout.Controls.Add(new HudCaption(L.T("deps.chosen")), 2, 0);
            layout.Controls.Add(Framed(txtSearch), 0, 1);
            layout.Controls.Add(Framed(new HudScrollHost(lstKnown)), 0, 2);
            var chosen = Framed(new HudScrollHost(lstChosen));
            layout.Controls.Add(chosen, 2, 1);
            layout.SetRowSpan(chosen, 2);

            var middle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Theme.Panel, Margin = Padding.Empty };
            foreach (var height in new[] { 40, 40, 40, 40, 0 })
                middle.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            middle.Controls.Add(Button(L.T("deps.add"), AddSelectedOrTyped), 0, 0);
            middle.Controls.Add(Button(L.T("btn.remove"), RemoveSelected, HudButtonStyle.Danger), 0, 1);
            btnNexus = Button(L.T("deps.fromNexus"), async () => await AddFromNexusAsync());
            btnNexus.Enabled = Nexus.ParseModUrl(nexusUrl) != null;
            middle.Controls.Add(btnNexus, 0, 2);
            btnLocal = Button(L.T("deps.local"), ShowLocalMenu);
            middle.Controls.Add(btnLocal, 0, 3);
            layout.Controls.Add(middle, 1, 1);
            layout.SetRowSpan(middle, 2);

            layout.Controls.Add(lblStatus, 0, 3);
            layout.SetColumnSpan(lblStatus, 3);

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel, Margin = Padding.Empty };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            var ok = new HudButton { Text = "OK", Style = HudButtonStyle.Primary, Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(4, 0, 4, 0) };
            var cancel = new HudButton { Text = L.T("btn.cancel"), Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(4, 0, 0, 0) };
            ok.Click += (_, _) =>
            {
                // A mod picked in the list or a folder typed but not yet added with "Add" is what the user meant to add
                if (lstKnown.SelectedItem is Entry || FolderName.IsMatch(txtSearch.Text.Trim()))
                    AddSelectedOrTyped();
                DialogResult = DialogResult.OK;
            };
            cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(ok, 1, 0);
            buttons.Controls.Add(cancel, 2, 0);
            layout.Controls.Add(buttons, 0, 4);
            layout.SetColumnSpan(buttons, 3);
            Controls.Add(layout);

            txtSearch.PlaceholderText = L.T("deps.searchHint");
            txtSearch.TextChanged += (_, _) => FillKnown();
            txtSearch.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { AddSelectedOrTyped(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down && lstKnown.Items.Count > 0) { lstKnown.Focus(); lstKnown.SelectedIndex = 0; e.Handled = true; }
            };
            lstKnown.DoubleClick += (_, _) => AddSelectedOrTyped();
            lstKnown.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) AddSelectedOrTyped(); };
            lstChosen.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            Shown += async (_, _) => await LoadKnownAsync();
            FormClosed += (_, _) => cts.Cancel();
        }

        private async Task LoadKnownAsync()
        {
            lblStatus.Text = L.T("deps.loading");
            try
            {
                known = await ThirdPartyMods.GetAsync(game, cts.Token);
                lblStatus.Text = L.T("deps.loaded", known.Count, game);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                lblStatus.Text = L.T("deps.loadError", ex.Message);
            }
            if (!IsDisposed) FillKnown();
        }

        /// <summary>Known mods whose name or folder contains every word typed</summary>
        private void FillKnown()
        {
            var words = txtSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var matches = known.Where(m => words.All(w => m.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || m.Folder.Contains(w, StringComparison.OrdinalIgnoreCase)))
                .Take(300).Select(m => new Entry(m.Folder, m.Name)).Cast<object>().ToArray();
            lstKnown.BeginUpdate();
            lstKnown.Items.Clear();
            lstKnown.Items.AddRange(matches);
            lstKnown.EndUpdate();
        }

        /// <summary>Adds the selected known mod, or the typed text if it is a DLC folder name</summary>
        private void AddSelectedOrTyped()
        {
            if (lstKnown.SelectedItem is Entry entry)
            {
                Add(entry);
                return;
            }
            var typed = txtSearch.Text.Trim();
            if (FolderName.IsMatch(typed))
            {
                var match = known.FirstOrDefault(m => string.Equals(m.Folder, typed, StringComparison.OrdinalIgnoreCase));
                Add(match != null ? new Entry(match.Folder, match.Name) : new Entry(typed, typed));
                txtSearch.Clear();
            }
            else if (lstKnown.Items.Count == 1)
                Add((Entry)lstKnown.Items[0]);
            else
                lblStatus.Text = L.T("deps.pickOrType");
        }

        private bool Add(Entry entry)
        {
            if (lstChosen.Items.Cast<Entry>().Any(e => string.Equals(e.Folder, entry.Folder, StringComparison.OrdinalIgnoreCase)))
                return false;
            lstChosen.Items.Add(entry);
            return true;
        }

        private void RemoveSelected()
        {
            foreach (var item in lstChosen.SelectedItems.Cast<object>().ToList())
                lstChosen.Items.Remove(item);
        }

        /// <summary>Adds the requirements of the Nexus page that have a DLC folder for this game; tells which ones were not found</summary>
        private async Task AddFromNexusAsync()
        {
            if (Nexus.ParseModUrl(nexusUrl) is not { } page) return;
            btnNexus.Enabled = false;
            lblStatus.Text = L.T("nexus.loading");
            try
            {
                if (known.Count == 0)
                    known = await ThirdPartyMods.GetAsync(game, cts.Token);
                var info = await Nexus.GetModAsync(page.Domain, page.ModId, cts.Token);
                if (IsDisposed) return;
                if (info == null)
                {
                    lblStatus.Text = L.T("nexus.notFound");
                    return;
                }
                var added = new List<string>();
                var missing = new List<string>();
                foreach (var req in info.Requirements)
                {
                    var best = ThirdPartyMods.FindByNexusMod(known, page.Domain, req.ModId, req.Name).FirstOrDefault();
                    if (best == null)
                        missing.Add(req.Name);
                    else if (Add(new Entry(best.Folder, best.Name)))
                        added.Add(best.Name);
                }
                lblStatus.Text = info.Requirements.Count == 0 ? L.T("deps.nexusNone")
                    : L.T("deps.nexusResult", added.Count, missing.Count == 0 ? "-" : string.Join(", ", missing), game);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!IsDisposed) lblStatus.Text = L.T("nexus.error", ex.Message);
            }
            finally
            {
                if (!IsDisposed) btnNexus.Enabled = true;
            }
        }

        private void ShowLocalMenu()
        {
            var menu = new ContextMenuStrip { Renderer = new HudMenuRenderer(), BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false, Font = Theme.Body };
            menu.Items.Add(L.T("deps.localFolder"), null, async (_, _) =>
            {
                using var fbd = new FolderBrowserDialog { Description = L.T("deps.localFolderHint"), UseDescriptionForTitle = true };
                if (fbd.ShowDialog(this) == DialogResult.OK) await AddLocalAsync(fbd.SelectedPath);
            });
            menu.Items.Add(L.T("deps.localArchive"), null, async (_, _) =>
            {
                using var ofd = new OpenFileDialog { Filter = L.T("deps.localArchiveFilter") };
                if (ofd.ShowDialog(this) == DialogResult.OK) await AddLocalAsync(ofd.FileName);
            });
            menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
            menu.Show(btnLocal, new Point(0, btnLocal.Height));
        }

        /// <summary>Adds the DLC folders of a mod on disk (folder or archive), named after the database or its moddesc.ini</summary>
        private async Task AddLocalAsync(string path)
        {
            var label = Path.GetFileName(path.TrimEnd('\\', '/'));
            btnLocal.Enabled = false;
            lblStatus.Text = L.T("deps.localReading", label);
            try
            {
                var mod = await Task.Run(() => LocalMods.Read(path, game));
                if (IsDisposed) return;
                if (mod.Game != null && !mod.Game.Equals(game.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    lblStatus.Text = L.T("deps.localOtherGame", mod.Name ?? label, mod.Game, game);
                    return;
                }
                if (mod.Folders.Count == 0)
                {
                    lblStatus.Text = L.T("deps.localNone", label);
                    return;
                }
                int added = 0;
                foreach (var folder in mod.Folders)
                {
                    var name = known.FirstOrDefault(m => string.Equals(m.Folder, folder, StringComparison.OrdinalIgnoreCase))?.Name ?? mod.Name ?? folder;
                    if (Add(new Entry(folder, name))) added++;
                }
                lblStatus.Text = L.T("deps.localResult", mod.Name ?? label, added, string.Join(", ", mod.Folders));
            }
            catch (Exception ex)
            {
                if (!IsDisposed) lblStatus.Text = L.T("deps.localError", label, ex.Message);
            }
            finally
            {
                if (!IsDisposed) btnLocal.Enabled = true;
            }
        }

        private static TextBox NewTextBox() => new()
        {
            BorderStyle = BorderStyle.None, BackColor = Theme.Input, ForeColor = Theme.Text, Font = Theme.Body, Dock = DockStyle.Fill
        };

        private static ListBox NewList() => new()
        {
            BorderStyle = BorderStyle.None, BackColor = Theme.Input, ForeColor = Theme.Text, Font = Theme.Body, Dock = DockStyle.Fill,
            IntegralHeight = false, SelectionMode = SelectionMode.MultiExtended
        };

        /// <summary>Input background with a little padding around the control</summary>
        private static Control Framed(Control inner)
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Input, Padding = new Padding(8, 7, 8, 4), Margin = new Padding(0, 0, 0, 6) };
            host.Controls.Add(inner);
            return host;
        }

        private static HudButton Button(string text, Action onClick, HudButtonStyle style = HudButtonStyle.Secondary)
        {
            var b = new HudButton { Text = text, Style = style, Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(8, 0, 8, 6) };
            b.Click += (_, _) => onClick();
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) cts.Dispose();
            base.Dispose(disposing);
        }
    }
}
