using System.Diagnostics;
using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// Base of every secondary window: the main window's wallpaper and glass, its own title row
/// instead of the Windows caption, a dimmed window behind it, and a spring in and out.
/// The dialog builds its controls, then calls <see cref="DialogTheme.Apply"/>.
/// </summary>
internal class GlassDialog : Form, IGlassHost {

    private const int WS_SYSMENU = 0x00080000;
    private const int WS_MINIMIZEBOX = 0x00020000;
    private const int HeaderDip = 58;
    private const int EdgeDip = 7;
    /// <summary>Not quite 1: staying a layered window avoids a flash when the fade-out starts.</summary>
    private const double Solid = 0.998;

    private bool _resizable;
    private Scrim? _scrim;

    protected GlassDialog() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
    }

    /// <summary>Popups picked from in a hurry close at once instead of fading.</summary>
    protected virtual bool FadesOut => true;

    /// <summary>Swaps the Windows frame for the glass one. Called once, by <see cref="DialogTheme.Apply"/>.</summary>
    public void Dress() {
        // Sizes in the dialogs are for 100%; Windows scales them from there.
        AutoScaleDimensions = new SizeF(96, 96);
        Size client = ClientSize;
        _resizable = FormBorderStyle is FormBorderStyle.Sizable or FormBorderStyle.SizableToolWindow;
        FormBorderStyle = FormBorderStyle.None;
        // Glass is painted by hand, and Windows would flip that drawing in a mirrored window.
        // The panels inside still lay themselves out from the right.
        RightToLeftLayout = false;
        Padding = new Padding(22, ControlBox ? 12 : 22, 22, 22);
        if (ControlBox) {
            Controls.Add(new Header(this) { Dock = DockStyle.Top, Height = HeaderDip });
            client.Height += HeaderDip - 10;
        }
        if (!AutoSize) {
            ClientSize = client;
        }
    }

    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
            // Alt+F4 and the taskbar's minimize still work without a Windows caption.
            cp.Style |= WS_SYSMENU | (MinimizeBox ? WS_MINIMIZEBOX : 0);
            return cp;
        }
    }

    public void PaintGlass(Graphics g) => Glass.PaintWallpaper(g, this);

    protected override void OnPaintBackground(PaintEventArgs e) => PaintGlass(e.Graphics);

    // ── In and out ────────────────────────────────────────────

    protected override void OnLoad(EventArgs e) {
        base.OnLoad(e);
        if (Owner is { Visible: true, WindowState: not FormWindowState.Minimized } owner) {
            var area = Screen.FromControl(owner).WorkingArea;
            Location = new Point(
                Math.Clamp(owner.Left + (owner.Width - Width) / 2, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(owner.Top + (owner.Height - Height) / 2, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            _scrim = new Scrim(owner);
            _scrim.Show(owner);
        }
        Opacity = Animator.Reduced ? Solid : 0;
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        if (Animator.Reduced) {
            _scrim?.Shade(1);
            return;
        }
        var rise = new Spring(0, 0.36f, 0.76f) { Target = 1 };
        int offset = HudTheme.Dip(this, 26);
        int applied = 0;
        Animator.Start(this, dt => {
            bool more = rise.Step(dt);
            int now = (int)MathF.Round((1 - rise.Value) * offset);
            // Relative moves, so dragging the window meanwhile still works.
            Top += now - applied;
            applied = now;
            float shown = more ? Math.Clamp(rise.Value * 1.5f, 0, 1) : 1;
            Opacity = shown * Solid;
            _scrim?.Shade(shown);
            return more;
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        base.OnFormClosing(e);
        if (e.Cancel || !FadesOut || !Visible || Animator.Reduced || WindowState == FormWindowState.Minimized
            || e.CloseReason is CloseReason.WindowsShutDown or CloseReason.ApplicationExitCall or CloseReason.TaskManagerClosing) {
            return;
        }
        // Played here and now, so whoever opened the dialog still gets its answer the usual way.
        Animator.Stop(this);
        const float length = 0.11f;
        double from = Opacity;
        int top = Top;
        int drop = HudTheme.Dip(this, 10);
        long started = Stopwatch.GetTimestamp();
        float t;
        do {
            t = Math.Min(1, (float)Stopwatch.GetElapsedTime(started).TotalSeconds / length);
            Opacity = from * (1 - t);
            Top = top + (int)(drop * t * t);
            _scrim?.Shade(1 - t);
            Thread.Sleep(7);
        } while (t < 1);
    }

    protected override void OnFormClosed(FormClosedEventArgs e) {
        DropScrim();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            DropScrim();
        }
        base.Dispose(disposing);
    }

    private void DropScrim() {
        _scrim?.Dispose();
        _scrim = null;
    }

    // ── Frame ─────────────────────────────────────────────────

    private void ToggleMaximized() {
        if (WindowState == FormWindowState.Maximized) {
            WindowState = FormWindowState.Normal;
            return;
        }
        // Without a Windows frame, maximizing would cover the taskbar.
        var screen = Screen.FromControl(this);
        MaximizedBounds = new Rectangle(screen.WorkingArea.X - screen.Bounds.X, screen.WorkingArea.Y - screen.Bounds.Y,
            screen.WorkingArea.Width, screen.WorkingArea.Height);
        WindowState = FormWindowState.Maximized;
    }

    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if (m.Msg != NativeMethods.WM_NCHITTEST || !_resizable || WindowState != FormWindowState.Normal
            || (int)m.Result != NativeMethods.HTCLIENT) {
            return;
        }
        long at = m.LParam.ToInt64();
        Point p = PointToClient(new Point((short)(at & 0xFFFF), (short)((at >> 16) & 0xFFFF)));
        int edge = HudTheme.Dip(this, EdgeDip);
        int corner = edge * 2;
        bool top = p.Y < edge, bottom = p.Y >= Height - edge, left = p.X < edge, right = p.X >= Width - edge;
        if (!top && !bottom && !left && !right) {
            return;
        }
        bool nearTop = p.Y < corner, nearBottom = p.Y >= Height - corner, nearLeft = p.X < corner, nearRight = p.X >= Width - corner;
        int hit = nearTop && nearLeft ? NativeMethods.HTTOPLEFT
            : nearTop && nearRight ? NativeMethods.HTTOPRIGHT
            : nearBottom && nearLeft ? NativeMethods.HTBOTTOMLEFT
            : nearBottom && nearRight ? NativeMethods.HTBOTTOMRIGHT
            : top ? NativeMethods.HTTOP
            : bottom ? NativeMethods.HTBOTTOM
            : left ? NativeMethods.HTLEFT : NativeMethods.HTRIGHT;
        m.Result = hit;
    }

    /// <summary>The title and the round window buttons; drag it to move the dialog.</summary>
    private sealed class Header : GlassPanel {

        private readonly GlassDialog _dialog;
        private readonly List<HudCaptionButton> _buttons = [];

        public Header(GlassDialog dialog) {
            _dialog = dialog;
            TabStop = false;
            AddButton(HudCaptionButton.Glyph.Close, Loc.T("Close"), dialog.Close);
            if (dialog.MaximizeBox) {
                AddButton(HudCaptionButton.Glyph.Maximize, Loc.T("Maximize"), dialog.ToggleMaximized);
            }
            if (dialog.MinimizeBox) {
                AddButton(HudCaptionButton.Glyph.Minimize, Loc.T("Minimize"), () => dialog.WindowState = FormWindowState.Minimized);
            }
            dialog.TextChanged += (_, _) => Invalidate();
        }

        private void AddButton(HudCaptionButton.Glyph icon, string name, Action click) {
            var button = new HudCaptionButton { Icon = icon, AccessibleName = name };
            button.Click += (_, _) => click();
            _buttons.Add(button);
            Controls.Add(button);
        }

        private int ButtonSize => HudTheme.Dip(this, 34);

        protected override void OnLayout(LayoutEventArgs levent) {
            base.OnLayout(levent);
            int size = ButtonSize;
            int x = Width - size;
            foreach (var button in _buttons) {
                button.Bounds = Loc.Mirror(new Rectangle(x, HudTheme.Dip(this, 5), size, size), Width);
                x -= size + HudTheme.Dip(this, 6);
            }
        }

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            int room = _buttons.Count * (ButtonSize + HudTheme.Dip(this, 8));
            TextRenderer.DrawText(e.Graphics, _dialog.Text, HudTheme.Display,
                Loc.Mirror(new Rectangle(0, 0, Math.Max(0, Width - room), HudTheme.Dip(this, 44)), Width), HudTheme.Ink,
                Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding
                    | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix));
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) {
                return;
            }
            if (e.Clicks == 2) {
                if (_dialog.MaximizeBox) {
                    _dialog.ToggleMaximized();
                }
            } else if (_dialog.WindowState == FormWindowState.Normal) {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessageW(_dialog.Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, IntPtr.Zero);
            }
        }
    }

    /// <summary>A shade over the window behind, so the dialog is clearly in front.</summary>
    private sealed class Scrim : Form {

        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int DwmColorNone = unchecked((int)0xFFFFFFFE);

        public Scrim(Form behind) {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = behind.TopMost;
            BackColor = Color.Black;
            Opacity = 0;
            // The client area, plus the caption: the frame around it is invisible.
            var client = behind.RectangleToScreen(behind.ClientRectangle);
            Bounds = Rectangle.FromLTRB(client.Left, Math.Max(behind.Top, Screen.FromControl(behind).WorkingArea.Top), client.Right, client.Bottom);
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            HudTheme.ApplyChrome(this);
            int none = DwmColorNone;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_BORDER_COLOR, ref none, sizeof(int));
        }

        public void Shade(float amount) {
            if (!IsDisposed) {
                Opacity = Math.Clamp(amount, 0, 1) * (HudTheme.IsDark ? 0.5 : 0.28);
            }
        }
    }
}
