using System.Drawing.Drawing2D;

namespace MemToM3TO.Ui
{
    /// <summary>Base class for the owner-drawn controls</summary>
    public abstract class HudControl : Control
    {
        protected bool Hover;
        protected bool Pressed;

        protected HudControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    public enum HudButtonStyle { Primary, Secondary, Danger }

    /// <summary>Flat button; the primary one, and those marked <see cref="Chamfered"/>, have cut corners</summary>
    public class HudButton : HudControl
    {
        private static readonly Color PrimaryTop = Color.FromArgb(245, 154, 69);
        private static readonly Color PrimaryBottom = Color.FromArgb(224, 122, 34);
        private static readonly Color DangerFill = Color.FromArgb(20, 15, 19);
        private static readonly Color DangerBorder = Color.FromArgb(90, 44, 48);

        public HudButtonStyle Style { get; set; } = HudButtonStyle.Secondary;
        public bool Chamfered { get; set; }

        /// <summary>The text is a single symbol (icon button): centred on its drawn shape, not on the text box</summary>
        public bool Glyph { get; set; }

        public HudButton()
        {
            Font = Theme.Heading;
            Height = 34;
            // A quick second click is a click too, not a double-click that would be lost
            SetStyle(ControlStyles.StandardDoubleClick, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = Style == HudButtonStyle.Primary || Chamfered ? Theme.Chamfer(rect, Math.Min(10, Height / 3f)) : Theme.Rect(rect);

            Brush fill;
            Color border, text;
            if (!Enabled)
            {
                fill = new SolidBrush(Theme.Panel);
                border = Theme.BorderSoft;
                text = Theme.TextMuted.WithAlpha(150);
            }
            else if (Style == HudButtonStyle.Primary)
            {
                var top = Pressed ? ControlPaint.Dark(PrimaryTop, 0.05f) : Hover ? ControlPaint.Light(PrimaryTop, 0.2f) : PrimaryTop;
                var bottom = Pressed ? ControlPaint.Dark(PrimaryBottom, 0.05f) : Hover ? ControlPaint.Light(PrimaryBottom, 0.2f) : PrimaryBottom;
                fill = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical);
                border = bottom;
                text = Color.FromArgb(23, 10, 0);
            }
            else if (Style == HudButtonStyle.Danger)
            {
                fill = new SolidBrush(Pressed ? Theme.Danger.WithAlpha(60) : Hover ? Theme.Danger.WithAlpha(30) : DangerFill);
                border = Hover ? Theme.Danger : DangerBorder;
                text = Theme.DangerText;
            }
            else
            {
                // Cut-corner buttons sit on the header glow: a see-through fill keeps it showing
                fill = new SolidBrush(Pressed ? Theme.Holo.WithAlpha(60) : Hover ? Theme.Holo.WithAlpha(28) : Chamfered ? Theme.Holo.WithAlpha(10) : Theme.PanelLight);
                border = Hover ? Theme.Holo : Theme.CardTop;
                text = Hover ? Theme.Text : Theme.HoloLight;
            }

            using (fill)
                g.FillPath(fill, path);
            using (var pen = new Pen(border, 1f))
                g.DrawPath(pen, path);

            if (Glyph)
                DrawGlyph(g, rect, text);
            else
                TextRenderer.DrawText(g, Theme.Spaced(Text), Font, Rectangle.Round(rect), text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        private void DrawGlyph(Graphics g, RectangleF rect, Color color)
        {
            using var shape = new GraphicsPath();
            shape.AddString(Text ?? "", Font.FontFamily, (int)Font.Style, g.DpiY * Font.SizeInPoints / 72f, PointF.Empty, StringFormat.GenericTypographic);
            var bounds = shape.GetBounds();
            using (var move = new Matrix())
            {
                move.Translate(rect.X + (rect.Width - bounds.Width) / 2 - bounds.X, rect.Y + (rect.Height - bounds.Height) / 2 - bounds.Y);
                shape.Transform(move);
            }
            using var brush = new SolidBrush(color);
            g.FillPath(brush, shape);
        }
    }

    /// <summary>Large selectable card for one of the three games</summary>
    public class GameTile : HudControl
    {
        private bool selected;
        private Bitmap logo;
        public string Numeral { get; set; }

        /// <summary>The game's own logo; the numeral is drawn when there is none (game not found)</summary>
        public Bitmap Logo
        {
            get => logo;
            set { logo?.Dispose(); logo = value; Invalidate(); }
        }

        public bool Selected
        {
            get => selected;
            set { selected = value; Invalidate(); }
        }

        public GameTile()
        {
            Height = 92;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var rect = new RectangleF(1, 1, Width - 3, Height - 3);
            using var path = Theme.Chamfer(rect, 14);

            var accent = !Enabled ? Theme.BorderSoft : selected ? Theme.Omni : Hover ? Theme.Holo : Theme.Border;
            using (var bg = new SolidBrush(Theme.Input))
                g.FillPath(bg, path);
            // Orange glow from the left on the selected game, faint blue on hover
            if (selected || Hover)
            {
                var glow = selected ? Theme.Omni : Theme.Holo;
                using var brush = new LinearGradientBrush(rect, glow.WithAlpha(selected ? 60 : 22), glow.WithAlpha(selected ? 8 : 0), LinearGradientMode.Horizontal);
                g.FillPath(brush, path);
            }
            using (var pen = new Pen(accent, 1f))
                g.DrawPath(pen, path);

            // Numeral in the corner, as a watermark (drawn big in the middle when there is no logo)
            if (logo != null)
                TextRenderer.DrawText(g, Numeral, Theme.HeadingLarge, new Rectangle(0, 2, Width - 10, 40),
                    (selected ? Theme.Omni : Theme.Holo).WithAlpha(selected ? 90 : 45), TextFormatFlags.Right | TextFormatFlags.Top);

            var numeralColor = selected ? Theme.Omni : Hover ? Theme.Holo : Theme.TextMuted;
            // Content block centered vertically in the tile
            int top = Math.Max(4, (Height - 86) / 2);
            if (logo != null)
            {
                const int size = 44;
                var dest = new Rectangle((Width - size) / 2, top + 1, size, size);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                if (selected || Hover)
                    g.DrawImage(logo, dest);
                else
                {
                    // Dimmed while not selected
                    using var attrs = new System.Drawing.Imaging.ImageAttributes();
                    attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.45f });
                    g.DrawImage(logo, dest, 0, 0, logo.Width, logo.Height, GraphicsUnit.Pixel, attrs);
                }
            }
            else
                TextRenderer.DrawText(g, Numeral, Theme.Numeral, new Rectangle(0, top, Width, 46), numeralColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Theme.Spaced("Mass Effect"), Theme.Heading, new Rectangle(0, top + 48, Width, 20),
                selected ? Color.White : Theme.TextMuted, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, Theme.Spaced("Legendary Edition"), Theme.HeadingCondensed, new Rectangle(0, top + 67, Width, 18),
                selected ? Theme.OmniLight : Theme.TextMuted, TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>Check box drawn as a small HUD toggle</summary>
    public class HudCheckBox : HudControl
    {
        private bool isChecked;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get => isChecked;
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public HudCheckBox()
        {
            Font = Theme.Body;
            Height = 24;
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var box = new RectangleF(1, (Height - 16) / 2f, 16, 16);
            using var path = Theme.Chamfer(box, 4);
            var accent = Enabled ? (isChecked ? Theme.Omni : Hover ? Theme.Holo : Theme.Border) : Theme.BorderSoft;
            using (var brush = new SolidBrush(isChecked ? Theme.Omni.WithAlpha(40) : Theme.Input))
                g.FillPath(brush, path);
            using (var pen = new Pen(accent))
                g.DrawPath(pen, path);
            if (isChecked)
            {
                using var inner = Theme.Chamfer(RectangleF.Inflate(box, -4, -4), 2);
                using var fill = new SolidBrush(Theme.Omni);
                g.FillPath(fill, inner);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(26, 0, Width - 26, Height), Enabled ? Theme.Text : Theme.TextMuted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Segmented progress bar</summary>
    public class HudProgressBar : HudControl
    {
        private int value;
        private int maximum = 100;

        public int Maximum
        {
            get => maximum;
            set { maximum = Math.Max(1, value); Invalidate(); }
        }

        public int Value
        {
            get => value;
            set { this.value = Math.Clamp(value, 0, maximum); Invalidate(); }
        }

        public HudProgressBar()
        {
            Cursor = Cursors.Default;
            Height = 22;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            const int segment = 10, gap = 3, height = 8, percentWidth = 52;
            var barWidth = Width - percentWidth;
            var top = (Height - height) / 2;
            int segments = Math.Max(1, (barWidth + gap) / (segment + gap));
            int lit = (int)Math.Round(segments * (double)value / maximum);

            using var on = new SolidBrush(Theme.Omni);
            using var off = new SolidBrush(Color.FromArgb(20, 40, 58));
            for (int i = 0; i < segments; i++)
                g.FillRectangle(i < lit ? on : off, i * (segment + gap), top, segment, height);

            var percent = $"{(int)Math.Round(100.0 * value / maximum)} %";
            TextRenderer.DrawText(g, percent, Theme.Heading, new Rectangle(barWidth, 0, percentWidth, Height),
                value > 0 ? Theme.Text : Theme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Card with a lit top edge and a numbered heading, e.g. "01  JEU"</summary>
    public class HudPanel : Panel
    {
        public const int HeaderHeight = 36;
        public string Number { get; set; }
        public string Title { get; set; }

        public HudPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Padding = new Padding(14, HeaderHeight + 4, 14, 14);
            Margin = new Padding(6);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var brush = new SolidBrush(Theme.Panel))
                g.FillRectangle(brush, ClientRectangle);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var top = new SolidBrush(Theme.CardTop))
                g.FillRectangle(top, 0, 0, Width, 2);

            // Heading: orange number, then the title
            TextRenderer.DrawText(g, Number, Theme.Heading, new Point(16, 12), Theme.Omni);
            var numberWidth = TextRenderer.MeasureText(g, Number ?? "", Theme.Heading).Width;
            TextRenderer.DrawText(g, Theme.Spaced(Title), Theme.Heading, new Point(16 + numberWidth + 4, 12), Theme.HoloLight);
        }
    }

    /// <summary>Single-line input with a drawn border that lights up on focus</summary>
    public class HudTextBox : Panel
    {
        public TextBox Box { get; } = new()
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Body,
            Dock = DockStyle.Fill
        };

        public HudTextBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Input;
            Padding = new Padding(10, 8, 10, 6);
            Height = 34;
            Controls.Add(Box);
            Box.GotFocus += (_, _) => Invalidate();
            Box.LostFocus += (_, _) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using var pen = new Pen(Box.Focused ? Theme.Holo : Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (Box.Focused)
            {
                using var bar = new SolidBrush(Theme.Holo);
                e.Graphics.FillRectangle(bar, 0, 0, 3, Height);
            }
        }
    }

    /// <summary>Text input with a themed drop-down list of suggestions (an editable combo box)</summary>
    public class HudComboBox : HudTextBox
    {
        private const int ArrowWidth = 28;
        private readonly ContextMenuStrip menu = new()
        {
            Renderer = new HudMenuRenderer(), BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false, Font = Theme.Body
        };
        private string[] items = Array.Empty<string>();
        private bool arrowHover;

        public HudComboBox()
        {
            Padding = new Padding(10, 8, ArrowWidth, 6);
            Box.AutoCompleteMode = AutoCompleteMode.Append;
            Box.AutoCompleteSource = AutoCompleteSource.CustomSource;
            Box.TextChanged += (_, e) => OnTextChanged(e);
            Box.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.F4 || e.Alt && e.KeyCode == Keys.Down) { Toggle(); e.Handled = true; }
            };
            // A click on the arrow would close the list and then reopen it: keep it open so the click closes it
            menu.Closing += (_, e) =>
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && ArrowArea.Contains(PointToClient(Cursor.Position)))
                    e.Cancel = true;
            };
        }

        public override string Text
        {
            get => Box.Text;
            set => Box.Text = value;
        }

        public void SetItems(IEnumerable<string> values)
        {
            items = values.ToArray();
            var source = new AutoCompleteStringCollection();
            source.AddRange(items);
            Box.AutoCompleteCustomSource = source;
            Invalidate();
        }

        private Rectangle ArrowArea => new(Width - ArrowWidth, 0, ArrowWidth, Height);

        private void Toggle()
        {
            if (menu.Visible) { menu.Close(); return; }
            if (items.Length == 0 || !Enabled) return;
            menu.Items.Clear();
            foreach (var value in items)
            {
                var item = new ToolStripMenuItem(value) { ForeColor = Theme.Text };
                item.Click += (_, _) =>
                {
                    Box.Text = value;
                    Box.SelectionStart = value.Length;
                    Box.Focus();
                };
                menu.Items.Add(item);
            }
            menu.MinimumSize = new Size(Width, 0);
            menu.Show(this, new Point(0, Height));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && ArrowArea.Contains(e.Location)) Toggle();
            else Box.Focus();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var over = ArrowArea.Contains(e.Location);
            if (over == arrowHover) return;
            arrowHover = over;
            Cursor = over && items.Length > 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); arrowHover = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            Theme.Smooth(g);
            var color = !Enabled || items.Length == 0 ? Theme.Border : arrowHover || menu.Visible ? Theme.Text : Theme.Holo;
            var cx = Width - ArrowWidth / 2f;
            var cy = Height / 2f;
            using var pen = new Pen(color, 1.8f);
            g.DrawLines(pen, new[] { new PointF(cx - 4.5f, cy - 2), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2) });
        }
    }

    /// <summary>Small uppercase caption above an input</summary>
    public class HudCaption : Label
    {
        public HudCaption(string text)
        {
            Text = Theme.Spaced(text);
            Font = Theme.HeadingCondensed;
            ForeColor = Theme.TextMuted;
            // Fixed height aligned to the bottom: AutoSize clips the accents of capital letters with this font
            AutoSize = false;
            Dock = DockStyle.Fill;
            TextAlign = ContentAlignment.BottomLeft;
            Margin = new Padding(0, 0, 0, 3);
        }
    }
}

namespace MemToM3TO.Ui
{
    /// <summary>Dark colors for drop-down menus</summary>
    public class HudMenuRenderer : ToolStripProfessionalRenderer
    {
        public HudMenuRenderer() : base(new HudColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Theme.Text : (e.Item is ToolStripMenuItem { Checked: true } ? Theme.Omni : Theme.Text);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = new Rectangle(e.ImageRectangle.X + 4, e.Item.ContentRectangle.Y + e.Item.ContentRectangle.Height / 2 - 4, 8, 8);
            using var brush = new SolidBrush(Theme.Omni);
            e.Graphics.FillRectangle(brush, r);
        }

        private class HudColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.Panel;
            public override Color MenuBorder => Theme.Holo;
            public override Color MenuItemBorder => Theme.Holo;
            public override Color MenuItemSelected => Theme.Holo.WithAlpha(60);
            public override Color MenuItemSelectedGradientBegin => Theme.Holo.WithAlpha(60);
            public override Color MenuItemSelectedGradientEnd => Theme.Holo.WithAlpha(60);
            public override Color ImageMarginGradientBegin => Theme.Panel;
            public override Color ImageMarginGradientMiddle => Theme.Panel;
            public override Color ImageMarginGradientEnd => Theme.Panel;
            public override Color CheckBackground => Theme.Panel;
            public override Color CheckSelectedBackground => Theme.Panel;
            public override Color CheckPressedBackground => Theme.Panel;
        }
    }
}
