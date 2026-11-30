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

    /// <summary>Flat button with cut corners</summary>
    public class HudButton : HudControl
    {
        public HudButtonStyle Style { get; set; } = HudButtonStyle.Secondary;

        public HudButton()
        {
            Font = Theme.Heading;
            Height = 34;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = Theme.Chamfer(rect, Math.Min(10, Height / 3f));

            Color accent = Style switch
            {
                HudButtonStyle.Primary => Theme.Omni,
                HudButtonStyle.Danger => Theme.Danger,
                _ => Theme.Holo
            };
            if (!Enabled)
                accent = Theme.Border;

            Color fill, text;
            if (Style == HudButtonStyle.Primary && Enabled)
            {
                fill = Pressed ? ControlPaint.Dark(accent, 0.1f) : Hover ? ControlPaint.Light(accent, 0.25f) : accent;
                text = Theme.Background;
            }
            else
            {
                fill = accent.WithAlpha(Pressed ? 70 : Hover ? 40 : 14);
                text = Enabled ? (Hover ? Theme.Text : accent) : Theme.TextMuted;
            }

            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using (var pen = new Pen(accent, 1f))
                g.DrawPath(pen, path);

            TextRenderer.DrawText(g, Theme.Spaced(Text), Font, Rectangle.Round(rect), text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Large selectable card for one of the three games</summary>
    public class GameTile : HudControl
    {
        private bool selected;
        public string Numeral { get; set; }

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

            var accent = !Enabled ? Theme.Border : selected ? Theme.Omni : Hover ? Theme.Holo : Theme.Border;
            using (var brush = new LinearGradientBrush(rect, selected ? Theme.Omni.WithAlpha(55) : Theme.PanelLight,
                       selected ? Theme.Omni.WithAlpha(8) : Theme.Panel, LinearGradientMode.Vertical))
                g.FillPath(brush, path);
            using (var pen = new Pen(accent, selected ? 2f : 1f))
                g.DrawPath(pen, path);

            // Corner bracket
            if (selected)
            {
                using var bracket = new Pen(Theme.Omni, 3f);
                g.DrawLine(bracket, rect.Right - 22, rect.Y + 5, rect.Right - 5, rect.Y + 5);
                g.DrawLine(bracket, rect.Right - 5, rect.Y + 5, rect.Right - 5, rect.Y + 22);
            }

            var numeralColor = selected ? Theme.Omni : Hover ? Theme.Holo : Theme.TextMuted;
            // Content block centered vertically in the tile
            int top = Math.Max(4, (Height - 86) / 2);
            TextRenderer.DrawText(g, Numeral, Theme.Numeral, new Rectangle(0, top, Width, 46), numeralColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Theme.Spaced("Mass Effect"), Theme.Heading, new Rectangle(0, top + 48, Width, 20),
                selected ? Theme.Text : Theme.TextMuted, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, Theme.Spaced("Legendary Edition"), Theme.BodySmall, new Rectangle(0, top + 67, Width, 18),
                Theme.TextMuted, TextFormatFlags.HorizontalCenter);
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
            var accent = Enabled ? (isChecked || Hover ? Theme.Holo : Theme.Border) : Theme.Border;
            using (var brush = new SolidBrush(isChecked ? Theme.Holo.WithAlpha(40) : Theme.Input))
                g.FillPath(brush, path);
            using (var pen = new Pen(accent))
                g.DrawPath(pen, path);
            if (isChecked)
            {
                using var inner = Theme.Chamfer(RectangleF.Inflate(box, -4, -4), 2);
                using var fill = new SolidBrush(Theme.Holo);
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
            const int segment = 6, gap = 2, percentWidth = 48;
            var barWidth = Width - percentWidth;
            var top = (Height - 12) / 2;
            int segments = Math.Max(1, (barWidth + gap) / (segment + gap));
            int lit = (int)Math.Round(segments * (double)value / maximum);

            using var on = new SolidBrush(Theme.Holo);
            using var off = new SolidBrush(Theme.PanelLight);
            for (int i = 0; i < segments; i++)
                g.FillRectangle(i < lit ? on : off, i * (segment + gap), top, segment, 12);

            var percent = $"{(int)Math.Round(100.0 * value / maximum)}%";
            TextRenderer.DrawText(g, percent, Theme.Heading, new Rectangle(barWidth, 0, percentWidth, Height),
                value > 0 ? Theme.Holo : Theme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Panel with cut corners and a numbered heading, e.g. "01  JEU"</summary>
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
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = Theme.Chamfer(rect, 16);
            using (var brush = new SolidBrush(Theme.Panel))
                g.FillPath(brush, path);
            using (var pen = new Pen(Theme.Border))
                g.DrawPath(pen, path);

            // Heading
            using (var accent = new SolidBrush(Theme.Omni))
                g.FillRectangle(accent, 16, 14, 3, 12);
            TextRenderer.DrawText(g, Number, Theme.Heading, new Point(24, 11), Theme.Omni);
            TextRenderer.DrawText(g, Theme.Spaced(Title), Theme.Heading, new Point(50, 11), Theme.Holo);

            // Fading underline
            using (var line = new LinearGradientBrush(new RectangleF(16, HeaderHeight - 2, Width - 32, 1),
                       Theme.Holo.WithAlpha(120), Theme.Holo.WithAlpha(0), LinearGradientMode.Horizontal))
                g.FillRectangle(line, 16, HeaderHeight - 2, Width - 32, 1);

            // Small corner ticks
            using var tick = new Pen(Theme.Holo.WithAlpha(160), 2f);
            g.DrawLine(tick, rect.Right - 1, rect.Bottom - 40, rect.Right - 1, rect.Bottom - 24);
            g.DrawLine(tick, rect.X + 1, rect.Y + 24, rect.X + 1, rect.Y + 40);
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
