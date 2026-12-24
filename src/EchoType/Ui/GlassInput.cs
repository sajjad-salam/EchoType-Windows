using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// The dialogs' text field: a rounded sheet around a borderless text box, with a ring that
/// springs in with the keyboard focus, a shake for a wrong value and a thin scroll indicator.
/// <see cref="DialogTheme"/> wraps every text box of a dialog in one.
/// </summary>
internal sealed class GlassInput : GlassPanel {

    private const int EM_LINESCROLL = 0x00B6;
    private const int EM_GETLINECOUNT = 0x00BA;
    private const int EM_GETFIRSTVISIBLELINE = 0x00CE;

    private readonly TextBox _box;
    private readonly Spring _focus = new(0, 0.30f, 0.82f);
    private readonly Spring _hover = new(0, 0.28f, 1f);
    private readonly Spring _shake = new(0, 0.16f, 0.20f, rest: 0.05f);
    private bool _wrong;
    private int _first;
    private int _lines = 1;
    private int _grabY = -1;
    private int _grabLine;

    public GlassInput(TextBox box) {
        _box = box;
        box.BorderStyle = BorderStyle.None;
        box.AutoSize = false; // the automatic height clips descenders
        if (box.Multiline) {
            box.ScrollBars = ScrollBars.None;
            if (box.TextLength > 0) {
                // Existing text reads in its own direction, whatever the interface language.
                box.RightToLeft = ArabicFont.StartsRightToLeft(box.Text) ? RightToLeft.Yes : RightToLeft.No;
            }
        } else {
            Height = Math.Max(44, (int)(box.Font.SizeInPoints * 2.4f) + 14);
        }
        TabStop = false;
        Cursor = Cursors.IBeam;
        KeepHint(box);

        box.GotFocus += (_, _) => {
            _focus.Target = 1;
            Animate();
            if (box is { ReadOnly: true, Multiline: false }) {
                BeginInvoke(() => box.SelectionLength = 0);
            }
        };
        box.LostFocus += (_, _) => { _focus.Target = 0; Animate(); };
        box.MouseEnter += (_, _) => { _hover.Target = 1; Animate(); };
        box.MouseLeave += (_, _) => { _hover.Target = 0; Animate(); };
        box.BackColorChanged += (_, _) => Invalidate();
        box.FontChanged += (_, _) => PerformLayout();
        box.TextChanged += (_, _) => {
            _wrong = false;
            Invalidate();
            TrackLater();
        };
        box.KeyDown += (_, _) => TrackLater();
        box.MouseMove += (_, e) => {
            if (e.Button != MouseButtons.None) {
                TrackLater();
            }
        };
        box.HandleCreated += (_, _) => TrackLater();
        box.MouseWheel += OnBoxWheel;
        Decorate += Draw;
    }

    /// <summary>
    /// Leaves the hint readable until something is typed; the standard one disappears with
    /// the focus, which a dialog gives its first field at once.
    /// </summary>
    private static void KeepHint(TextBox box) {
        string hint = box.PlaceholderText;
        if (box.Multiline || hint.Length == 0) {
            return;
        }
        box.PlaceholderText = "";
        box.AccessibleName ??= hint;
        var painter = new HintPainter(box, hint);
        box.HandleCreated += (_, _) => painter.AssignHandle(box.Handle);
        if (box.IsHandleCreated) {
            painter.AssignHandle(box.Handle);
        }
        box.TextChanged += (_, _) => {
            if (box.TextLength <= 1) {
                box.Invalidate();
            }
        };
    }

    /// <summary>Draws the hint over an empty box, focused or not, in the theme's colour.</summary>
    private sealed class HintPainter(TextBox box, string hint) : NativeWindow {

        private const int WM_PAINT = 0x000F;
        private const int WM_NCDESTROY = 0x0082;

        [DllImport("user32.dll")]
        private static extern bool HideCaret(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowCaret(IntPtr hWnd);

        protected override void WndProc(ref Message m) {
            base.WndProc(ref m);
            if (m.Msg == WM_NCDESTROY) {
                ReleaseHandle();
            } else if (m.Msg == WM_PAINT && box.TextLength == 0) {
                // The caret blinks by inverting: drawing under a visible one leaves a trace.
                bool hidden = HideCaret(Handle);
                bool rtl = box.RightToLeft == RightToLeft.Yes;
                using (var g = Graphics.FromHwnd(Handle)) {
                    // Right-to-left swaps the meaning of Left and Right.
                    TextRenderer.DrawText(g, hint, box.Font, box.ClientRectangle, HudTheme.InkMuted, box.BackColor,
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                        | (rtl ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : TextFormatFlags.Left));
                }
                if (hidden) {
                    ShowCaret(Handle);
                }
            }
        }
    }

    /// <summary>The field around <paramref name="box"/>, or the box itself when it has none.</summary>
    public static Control Of(TextBox box) => box.Parent as GlassInput ?? (Control)box;

    /// <summary>Marks the value as wrong until it is edited, and puts the cursor in it.</summary>
    public static void Reject(TextBox box) {
        box.Select();
        if (box.Parent is GlassInput field) {
            field._wrong = true;
            field._shake.Velocity = 190;
            field.Animate();
        }
    }

    private void Animate() => Animator.Start(this, dt => {
        bool more = _focus.Step(dt) | _hover.Step(dt);
        if (_shake.Step(dt)) {
            more = true;
            PerformLayout();
        }
        Invalidate();
        return more;
    });

    private int Radius => HudTheme.Dip(this, 14);

    protected override void OnLayout(LayoutEventArgs levent) {
        base.OnLayout(levent);
        int side = HudTheme.Dip(this, 16);
        int shake = (int)HudTheme.DipF(this, _shake.Value);
        if (_box.Multiline) {
            int top = HudTheme.Dip(this, 12);
            _box.Bounds = new Rectangle(side + shake, top, Math.Max(10, Width - side * 2), Math.Max(10, Height - top * 2));
            TrackLater();
        } else {
            int h = Math.Min(Height - 8, _box.Font.Height + 4);
            _box.Bounds = new Rectangle(side + shake, (Height - h) / 2, Math.Max(10, Width - side * 2), h);
        }
    }

    private void Draw(Graphics g) {
        float room = HudTheme.DipF(this, 2.5f);
        var r = new RectangleF(room + HudTheme.DipF(this, _shake.Value), room, Width - room * 2 - 1, Height - room * 2 - 1);
        if (r.Width < 4 || r.Height < 4) {
            return;
        }
        float focus = Math.Clamp(_focus.Value, 0, 1.15f);
        Color accent = _wrong ? HudTheme.Negative
            : HudTheme.IsDark ? HudTheme.Lerp(HudTheme.Accent, Color.White, 0.2f) : HudTheme.Accent;
        float lit = _wrong ? 1 : focus;
        if (lit > 0.01f) {
            // A soft halo just outside the edge.
            using var halo = HudTheme.Rounded(RectangleF.Inflate(r, room * 0.45f, room * 0.45f), Radius + room * 0.45f);
            using var glow = new Pen(Color.FromArgb((int)(50 * Math.Min(1, lit)), accent), room * 1.1f);
            g.DrawPath(glow, halo);
        }
        using var path = HudTheme.Rounded(r, Radius);
        using (var fill = new SolidBrush(_box.BackColor)) {
            g.FillPath(fill, path);
        }
        Glass.Rim(g, r, Radius, 0.7f + 0.6f * Math.Clamp(_hover.Value, 0, 1));
        if (lit > 0.01f) {
            using var ring = new Pen(Color.FromArgb((int)(210 * Math.Min(1, lit)), accent), HudTheme.DipF(this, 1.5f));
            g.DrawPath(ring, path);
        }
        if (_box.Multiline && ThumbBounds() is { IsEmpty: false } thumb) {
            using var bar = HudTheme.Rounded(thumb, thumb.Width / 2);
            using var ink = new SolidBrush(Color.FromArgb(_grabY >= 0 ? 150 : 80, HudTheme.Ink));
            g.FillPath(ink, bar);
        }
    }

    // ── Scrolling ─────────────────────────────────────────────

    private int VisibleLines => Math.Max(1, _box.ClientSize.Height / Math.Max(1, _box.Font.Height));

    private int Send(int message, int value = 0) =>
        (int)NativeMethods.SendMessageW(_box.Handle, message, IntPtr.Zero, value);

    /// <summary>The text box moves only after it has handled the key; look again then.</summary>
    private void TrackLater() {
        if (_box.Multiline && IsHandleCreated && _box.IsHandleCreated) {
            BeginInvoke(Track);
        }
    }

    private void Track() {
        if (IsDisposed || !_box.IsHandleCreated) {
            return;
        }
        int first = Send(EM_GETFIRSTVISIBLELINE);
        int lines = Send(EM_GETLINECOUNT);
        if (first != _first || lines != _lines) {
            _first = first;
            _lines = lines;
            Invalidate();
        }
    }

    private RectangleF ThumbBounds() {
        int visible = VisibleLines;
        if (_lines <= visible) {
            return RectangleF.Empty;
        }
        float pad = HudTheme.DipF(this, 14);
        float track = Height - pad * 2;
        float h = Math.Max(HudTheme.DipF(this, 24), track * visible / _lines);
        float at = Math.Clamp(_first / (float)(_lines - visible), 0, 1);
        float w = HudTheme.DipF(this, 4);
        return Loc.Mirror(new RectangleF(Width - HudTheme.DipF(this, 12), pad + (track - h) * at, w, h), Width);
    }

    private void OnBoxWheel(object? sender, MouseEventArgs e) {
        if (!_box.Multiline || e is not HandledMouseEventArgs handled) {
            return;
        }
        int before = Send(EM_GETFIRSTVISIBLELINE);
        Send(EM_LINESCROLL, (int)Math.Round(-e.Delta / 120f * 3));
        Track();
        // At the end, the wheel carries on to the page around the field.
        handled.Handled = Send(EM_GETFIRSTVISIBLELINE) != before;
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        var thumb = ThumbBounds();
        if (_box.Multiline && !thumb.IsEmpty && RectangleF.Inflate(thumb, HudTheme.Dip(this, 6), 2).Contains(e.Location)) {
            _grabY = e.Y;
            _grabLine = _first;
            Invalidate();
        } else {
            _box.Focus();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        var thumb = ThumbBounds();
        Cursor = !thumb.IsEmpty && RectangleF.Inflate(thumb, HudTheme.Dip(this, 6), 2).Contains(e.Location) ? Cursors.Default : Cursors.IBeam;
        if (_grabY < 0) {
            return;
        }
        float track = Math.Max(1, Height - HudTheme.DipF(this, 28) - thumb.Height);
        int target = Math.Clamp(_grabLine + (int)Math.Round((e.Y - _grabY) / track * (_lines - VisibleLines)), 0, _lines - 1);
        Send(EM_LINESCROLL, target - _first);
        Track();
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        _grabY = -1;
        Invalidate();
    }
}

/// <summary>
/// A rounded sheet around a list or grid, which can't be see-through itself, with the same
/// thin scroll indicator as the text fields instead of the standard scrollbar.
/// </summary>
internal sealed class GlassFrame : GlassPanel {

    private readonly Control _inner;
    private (int First, int Visible, int Count) _seen;
    private int _wheel;
    private int _grabY = -1;
    private int _grabFirst;

    public GlassFrame(Control inner) {
        _inner = inner;
        TabStop = false;
        Decorate += Draw;
        Padding = new Padding(9);
        inner.Dock = DockStyle.Fill;
        inner.MouseWheel += OnWheel;
        if (inner is DataGridView grid) {
            grid.ScrollBars = ScrollBars.None;
            grid.Paint += (_, _) => Track();
        } else if (inner is ListBox list) {
            list.DrawItem += (_, _) => Track();
        }
    }

    private (int First, int Visible, int Count) Position() => _inner switch {
        DataGridView grid => (Math.Max(0, grid.FirstDisplayedScrollingRowIndex), grid.DisplayedRowCount(false), grid.RowCount),
        ListBox list => (list.TopIndex, list.ClientSize.Height / Math.Max(1, list.ItemHeight), list.Items.Count),
        _ => default,
    };

    private void ScrollTo(int first) {
        var (at, visible, count) = Position();
        first = Math.Clamp(first, 0, Math.Max(0, count - visible));
        if (first == at || visible == 0) {
            return;
        }
        if (_inner is DataGridView grid) {
            grid.FirstDisplayedScrollingRowIndex = first;
        } else if (_inner is ListBox list) {
            list.TopIndex = first;
        }
        Track();
    }

    private void Track() {
        var now = Position();
        if (now != _seen) {
            _seen = now;
            Invalidate();
        }
    }

    private void OnWheel(object? sender, MouseEventArgs e) {
        // Touchpads send many small steps; keep what doesn't make a whole row yet.
        _wheel -= e.Delta * 3;
        int rows = _wheel / 120;
        _wheel -= rows * 120;
        ScrollTo(Position().First + rows);
        if (e is HandledMouseEventArgs handled) {
            handled.Handled = true;
        }
    }

    private RectangleF Thumb() {
        var (first, visible, count) = _seen;
        if (visible <= 0 || count <= visible) {
            return RectangleF.Empty;
        }
        float pad = HudTheme.DipF(this, 18);
        float track = Height - pad * 2;
        float h = Math.Max(HudTheme.DipF(this, 24), track * visible / count);
        float at = Math.Clamp(first / (float)(count - visible), 0, 1);
        float w = HudTheme.DipF(this, 4);
        return Loc.Mirror(new RectangleF(Width - HudTheme.DipF(this, 7), pad + (track - h) * at, w, h), Width);
    }

    private void Draw(Graphics g) {
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (r.Width < 4 || r.Height < 4) {
            return;
        }
        float radius = HudTheme.DipF(this, 18);
        using var path = HudTheme.Rounded(r, radius);
        using (var fill = new SolidBrush(HudTheme.Surface)) {
            g.FillPath(fill, path);
        }
        Glass.Rim(g, r, radius, 0.8f);
        if (Thumb() is { IsEmpty: false } thumb) {
            using var bar = HudTheme.Rounded(thumb, thumb.Width / 2);
            using var ink = new SolidBrush(Color.FromArgb(_grabY >= 0 ? 150 : 80, HudTheme.Ink));
            g.FillPath(ink, bar);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        var thumb = Thumb();
        if (!thumb.IsEmpty && RectangleF.Inflate(thumb, HudTheme.Dip(this, 6), 2).Contains(e.Location)) {
            _grabY = e.Y;
            _grabFirst = _seen.First;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        if (_grabY >= 0) {
            float track = Math.Max(1, Height - HudTheme.DipF(this, 36) - Thumb().Height);
            ScrollTo(_grabFirst + (int)Math.Round((e.Y - _grabY) / track * (_seen.Count - _seen.Visible)));
        }
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        _grabY = -1;
        Invalidate();
    }
}

/// <summary>A list box without the standard scrollbar; <see cref="GlassFrame"/> shows its own.</summary>
internal sealed class GlassList : ListBox {

    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            cp.Style &= ~0x00200000; // WS_VSCROLL
            return cp;
        }
    }
}

/// <summary>
/// Rows under each other in a <see cref="GlassScroller"/>: either on one card with hairlines
/// (a list), or each on its own with a gap.
/// </summary>
internal sealed class GlassStack : GlassPanel {

    private readonly GlassScroller _scroller = new() { Dock = DockStyle.Fill };
    private readonly Panel _body;
    private readonly bool _card;
    private readonly Dictionary<Control, int> _heights = [];
    private readonly HashSet<Control> _hidden = [];
    private bool _busy;

    public GlassStack(bool card) {
        _card = card;
        _body = card ? new HudCard() : new GlassPanel();
        _scroller.Controls.Add(_body);
        _scroller.Swap(_body, 0);
        _scroller.ClientSizeChanged += (_, _) => Arrange();
        Controls.Add(_scroller);
    }

    public IEnumerable<Control> Rows => _body.Controls.Cast<Control>();

    public void Add(Control row, int heightDip) {
        _heights[row] = heightDip;
        row.Enter += (_, _) => _scroller.Reveal(row);
        _body.Controls.Add(row);
        Arrange();
    }

    /// <summary>Takes the row out and disposes it.</summary>
    public void Remove(Control row) {
        _heights.Remove(row);
        _hidden.Remove(row);
        row.Dispose();
        Arrange();
    }

    public void Clear() {
        foreach (Control row in Rows.ToList()) {
            row.Dispose();
        }
        _heights.Clear();
        _hidden.Clear();
        Arrange();
    }

    /// <summary>Shows only the rows that pass, without rebuilding them.</summary>
    public void Filter(Func<Control, bool> show) {
        _hidden.Clear();
        foreach (Control row in Rows) {
            if (!show(row)) {
                _hidden.Add(row);
            }
        }
        Arrange();
    }

    public void Reveal(Control row) => _scroller.Reveal(row);

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        Arrange();
    }

    private void Arrange() {
        if (_busy || !IsHandleCreated) {
            return;
        }
        _busy = true;
        try {
            int padX = _card ? HudTheme.Dip(this, 16) : 0;
            int padY = _card ? HudTheme.Dip(this, 6) : 0;
            int gap = _card ? 1 : HudTheme.Dip(this, 12);
            int width = _scroller.ClientSize.Width;
            int y = padY;
            bool any = false;
            _body.Width = width;
            foreach (Control row in Rows) {
                bool show = !_hidden.Contains(row);
                row.Visible = show;
                if (!show) {
                    continue;
                }
                if (any) {
                    y += gap;
                }
                int h = HudTheme.Dip(this, _heights[row]);
                row.SetBounds(padX, y, Math.Max(10, width - padX * 2), h);
                y += h;
                any = true;
            }
            _body.Height = any ? y + padY : 0;
            _body.Invalidate(true);
            _scroller.SetContentHeight(_body.Height);
        } finally {
            _busy = false;
        }
    }
}
