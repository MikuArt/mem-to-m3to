namespace MemToM3TO.Ui
{
    /// <summary>
    /// Shows the images of a Nexus mod page (main picture and description images) as thumbnails.
    /// Clicking one saves it to the app's temp folder and closes with <see cref="SelectedPath"/> set.
    /// </summary>
    public class NexusImagePicker : Form
    {
        private readonly FlowLayoutPanel grid = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Input, Padding = new Padding(8) };
        private readonly Label lblStatus = new() { Dock = DockStyle.Bottom, Height = 30, ForeColor = Theme.TextMuted, Font = Theme.BodySmall, TextAlign = ContentAlignment.MiddleLeft };
        private readonly CancellationTokenSource cts = new();
        private readonly string domain;
        private readonly int modId;

        /// <summary>Saved image file, set when the user picked one</summary>
        public string SelectedPath { get; private set; }

        public NexusImagePicker(string domain, int modId)
        {
            this.domain = domain;
            this.modId = modId;
            Text = L.T("nexus.pickTitle");
            Font = Theme.Body;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(790, 520);
            Padding = new Padding(12);
            Controls.Add(grid);
            Controls.Add(lblStatus);
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            Shown += async (_, _) => await LoadImagesAsync();
            FormClosed += (_, _) => cts.Cancel();
        }

        private async Task LoadImagesAsync()
        {
            lblStatus.Text = L.T("nexus.loading");
            NexusModInfo info;
            try
            {
                info = await Nexus.GetModAsync(domain, modId, cts.Token);
            }
            catch (Exception ex) when (!cts.IsCancellationRequested)
            {
                lblStatus.Text = L.T("nexus.error", ex.Message);
                return;
            }
            catch (OperationCanceledException) { return; }

            if (info == null || info.ImageUrls.Count == 0)
            {
                lblStatus.Text = L.T(info == null ? "nexus.notFound" : "nexus.noImages");
                return;
            }
            lblStatus.Text = L.T("nexus.pickHint");
            // Thumbnails load in parallel; each tile appears in page order as a placeholder first
            await Task.WhenAll(info.ImageUrls.Select(AddTileAsync).ToList());
            if (grid.Controls.Count == 0 && !IsDisposed)
                lblStatus.Text = L.T("nexus.noImages");
        }

        private async Task AddTileAsync(string url)
        {
            var tile = new PictureBox
            {
                Size = new Size(228, 140), Margin = new Padding(5), SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.Background, Cursor = Cursors.Hand
            };
            grid.Controls.Add(tile);
            try
            {
                var image = await Nexus.DownloadImageAsync(url, cts.Token);
                if (IsDisposed) { image.Dispose(); return; }
                tile.Image = image;
                tile.Click += (_, _) => Pick(image);
            }
            catch
            {
                // Dead links are common in old descriptions: drop the tile
                if (!IsDisposed) grid.Controls.Remove(tile);
                tile.Dispose();
            }
        }

        private void Pick(Image image)
        {
            SelectedPath = ImageLoader.SaveTemp(image);
            DialogResult = DialogResult.OK;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (PictureBox tile in grid.Controls.OfType<PictureBox>().ToList())
                    tile.Image?.Dispose();
                cts.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
