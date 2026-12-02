using System.Runtime.InteropServices;

namespace MemToM3TO.Ui
{
    /// <summary>
    /// Holds a list or text box and covers its native vertical scroll bar (which can't be recolored)
    /// with a thin themed one that follows and drives it.
    /// </summary>
    public sealed class HudScrollHost : Panel
    {
        private const int BarWidth = 10;
        private readonly Control target;
        private readonly Bar bar;

        public HudScrollHost(Control target)
        {
            this.target = target;
            BackColor = target.BackColor;
            Dock = DockStyle.Fill;
            Margin = target.Margin;
            Padding = Padding.Empty;

            // The native bar is always there, so the visible width of the content never changes
            switch (target)
            {
                case ListBox list: list.ScrollAlwaysVisible = true; break;
                case RichTextBox rich: rich.ScrollBars = RichTextBoxScrollBars.ForcedVertical; break;
                case TextBox box: box.ScrollBars = ScrollBars.Vertical; break;
            }
            target.Dock = DockStyle.None;
            target.Margin = Padding.Empty;
            bar = new Bar(target) { BackColor = target.BackColor };
            Controls.Add(bar);
            Controls.Add(target);
            bar.BringToFront();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            // The native bar lies under ours, the rest of it is cut off by this panel
            target.Bounds = new Rectangle(0, 0, Width - BarWidth + SystemInformation.VerticalScrollBarWidth, Height);
            bar.Bounds = new Rectangle(Width - BarWidth, 0, BarWidth, Height);
        }

        private sealed class Bar : Control
        {
            private readonly Control target;
            private readonly Hook hook;
            private Native.SCROLLINFO info;
            private Rectangle thumb;
            private bool hover, dragging;
            private int grabOffset;

            public Bar(Control target)
            {
                this.target = target;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);
                hook = new Hook(this);
                target.HandleCreated += (_, _) => { hook.AssignHandle(target.Handle); Sync(); };
                target.HandleDestroyed += (_, _) => hook.ReleaseHandle();
                if (target.IsHandleCreated) hook.AssignHandle(target.Handle);
            }

            private int Range => info.nMax - info.nMin + 1;
            private bool CanScroll => info.nPage > 0 && info.nPage < Range;

            /// <summary>Reads the native bar again; repaints only when it moved</summary>
            public void Sync()
            {
                if (!target.IsHandleCreated) return;
                var next = new Native.SCROLLINFO { cbSize = Marshal.SizeOf<Native.SCROLLINFO>(), fMask = Native.SIF_ALL };
                Native.GetScrollInfo(target.Handle, Native.SB_VERT, ref next);
                if (next.nMin == info.nMin && next.nMax == info.nMax && next.nPage == info.nPage && next.nPos == info.nPos) return;
                info = next;
                Invalidate();
            }

            protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                thumb = Rectangle.Empty;
                if (!CanScroll) return;
                int height = Math.Max(24, (int)((long)Height * info.nPage / Range));
                int top = (int)((long)(Height - height) * (info.nPos - info.nMin) / Math.Max(1, Range - info.nPage));
                thumb = new Rectangle(2, top, Width - 4, height);
                var color = dragging ? Theme.Holo : hover ? Theme.Holo.WithAlpha(190) : Theme.CardTop;
                using var brush = new SolidBrush(color);
                e.Graphics.FillRectangle(brush, thumb);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || !CanScroll) return;
                if (thumb.Contains(e.Location))
                {
                    dragging = true;
                    grabOffset = e.Y - thumb.Y;
                    Capture = true;
                    Invalidate();
                }
                else
                    Send(e.Y < thumb.Y ? Native.SB_PAGEUP : Native.SB_PAGEDOWN);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                bool over = thumb.Contains(e.Location);
                if (over != hover) { hover = over; Invalidate(); }
                if (!dragging) return;
                int travel = Math.Max(1, Height - thumb.Height);
                int y = Math.Clamp(e.Y - grabOffset, 0, travel);
                ScrollTo(info.nMin + (int)((long)y * (Range - info.nPage) / travel));
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!dragging) return;
                dragging = false;
                Capture = false;
                Send(Native.SB_ENDSCROLL);
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                for (int i = 0; i < 3; i++)
                    Send(e.Delta > 0 ? Native.SB_LINEUP : Native.SB_LINEDOWN);
            }

            private void ScrollTo(int pos)
            {
                switch (target)
                {
                    case ListBox list:
                        list.TopIndex = pos;
                        break;
                    case RichTextBox:
                        // Rich edit positions are pixels and may not fit in the 16 bits of WM_VSCROLL
                        var point = new Point(0, pos);
                        Native.SendMessage(target.Handle, Native.EM_SETSCROLLPOS, IntPtr.Zero, ref point);
                        break;
                    default:
                        Native.SendMessage(target.Handle, Native.WM_VSCROLL, (IntPtr)((pos << 16) | Native.SB_THUMBPOSITION), IntPtr.Zero);
                        break;
                }
                Sync();
            }

            private void Send(int code)
            {
                Native.SendMessage(target.Handle, Native.WM_VSCROLL, (IntPtr)code, IntPtr.Zero);
                Sync();
            }

            /// <summary>Follows the target's messages, so the bar moves with the wheel, the keys and new content</summary>
            private sealed class Hook : NativeWindow
            {
                private readonly Bar bar;
                public Hook(Bar bar) => this.bar = bar;

                protected override void WndProc(ref Message m)
                {
                    base.WndProc(ref m);
                    bar.Sync();
                }
            }
        }

        private static class Native
        {
            public const int SB_VERT = 1, SIF_ALL = 0x17;
            public const int WM_VSCROLL = 0x115, EM_SETSCROLLPOS = 0x400 + 222;
            public const int SB_LINEUP = 0, SB_LINEDOWN = 1, SB_PAGEUP = 2, SB_PAGEDOWN = 3, SB_THUMBPOSITION = 4, SB_ENDSCROLL = 8;

            [StructLayout(LayoutKind.Sequential)]
            public struct SCROLLINFO
            {
                public int cbSize, fMask, nMin, nMax;
                public int nPage, nPos, nTrackPos;
            }

            [DllImport("user32.dll")]
            public static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref SCROLLINFO info);

            [DllImport("user32.dll")]
            public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, ref Point lParam);
        }
    }
}
