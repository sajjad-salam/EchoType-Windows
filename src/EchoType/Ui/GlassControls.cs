using System.ComponentModel;
using System.Drawing.Drawing2D;
using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// Scrolls one tall child with momentum and a rubber-band at the ends, with a thin indicator
/// instead of a Windows scrollbar. The wallpaper stays still, so the glass changes as it moves.
/// </summary>
internal sealed class GlassScroller : GlassPanel {

    private readonly Spring _offset = new(0, 0.30f, 1f, rest: 0.2f);
    /// <summary>How far a new page still has to travel into place.</summary>
    private readonly Spring _enter = new(0, 0.42f, 0.80f, rest: 0.2f);
    private readonly Spring _barAlpha = new(0, 0.35f, 1f);
    private readonly ScrollBarThumb _bar;
    private Control? _content;
    private int _contentHeight;
    private float _barIdle;

    public GlassScroller() {
        _bar = new ScrollBarThumb(this) { Visible = false };
        Controls.Add(_bar);
    }

    private int MaxOffset => Math.Max(0, _contentHeight - Height);

    /// <summary>Shows <paramref name="content"/> from its top, sliding in from below (or above).</summary>
    public void Swap(Control content, int direction) {
        _content = content;
        _offset.Snap(0);
        _enter.Snap(0);
        if (direction != 0 && !Animator.Reduced) {
            _enter.Value = direction * HudTheme.Dip(this, 44);
            Run();
        }
        Place();
    }

    /// <summary>Call after laying the content out.</summary>
    public void SetContentHeight(int height) {
        _contentHeight = height;
        if (_offset.Target > MaxOffset) {
            _offset.Target = MaxOffset;
            Run();
        }
        Place();
    }

    public void ScrollBy(float pixels) {
        float target = _offset.Target + pixels;
        float clamped = Math.Clamp(target, 0, MaxOffset);
        if (target != clamped && !Animator.Reduced) {
            // Past the end: push against the spring and let it pull back.
            _offset.Velocity += (target - clamped) * 5f;
        }
        _offset.Target = clamped;
        Run();
    }

    private void ScrollTo(float offset, bool animate) {
        offset = Math.Clamp(offset, 0, MaxOffset);
        if (animate) {
            _offset.Target = offset;
        } else {
            _offset.Snap(offset);
            Place();
        }
        Run();
    }

    /// <summary>Scrolls just far enough to show <paramref name="control"/>.</summary>
    public void Reveal(Control control) {
        if (_content == null || !_content.Contains(control)) {
            return;
        }
        int top = _content.PointToClient(control.PointToScreen(Point.Empty)).Y;
        int margin = HudTheme.Dip(this, 24);
        if (top - margin < _offset.Target) {
            ScrollTo(top - margin, animate: true);
        } else if (top + control.Height + margin > _offset.Target + Height) {
            ScrollTo(top + control.Height + margin - Height, animate: true);
        }
    }

    private void Run() {
        _barIdle = 0;
        Animator.Start(this, Step);
    }

    private bool Step(float dt) {
        bool moving = _offset.Step(dt) | _enter.Step(dt);
        Place();
        // The indicator lingers a moment after the last movement, then fades.
        bool hold = moving || _bar.Busy;
        _barIdle = hold ? 0 : _barIdle + dt;
        _barAlpha.Target = MaxOffset > 0 && _barIdle < 0.9f ? 1 : 0;
        bool fading = _barAlpha.Step(dt);
        _bar.Fade(Math.Clamp(_barAlpha.Value, 0, 1));
        return hold || fading || _barAlpha.Target > 0;
    }

    private void Place() {
        if (_content == null) {
            return;
        }
        int top = (int)MathF.Round(_enter.Value - _offset.Value);
        if (_content.Top != top) {
            _content.Top = top;
            // The pixels that moved carry the old backdrop with them.
            _content.Invalidate(true);
        }
        PlaceBar();
    }

    private void PlaceBar() {
        if (MaxOffset <= 0) {
            _bar.Visible = false;
            return;
        }
        int pad = HudTheme.Dip(this, 6);
        int track = Height - pad * 2;
        float share = Height / (float)_contentHeight;
        float at = _offset.Value / MaxOffset;
        // Squeezes against the end while rubber-banding.
        float over = at < 0 ? -at : at > 1 ? at - 1 : 0;
        int h = Math.Max(HudTheme.Dip(this, 28), (int)(track * share * (1 - Math.Min(0.5f, over * 4))));
        int y = pad + (int)((track - h) * Math.Clamp(at, 0, 1));
        int w = HudTheme.Dip(this, 10);
        _bar.Bounds = new Rectangle(Loc.Rtl ? HudTheme.Dip(this, 4) : Width - w - HudTheme.Dip(this, 4), y, w, h);
    }

    protected override void OnMouseWheel(MouseEventArgs e) {
        base.OnMouseWheel(e);
        ScrollBy(-e.Delta / 120f * HudTheme.Dip(this, 96));
        if (e is HandledMouseEventArgs handled) {
            handled.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        // Coming near the edge brings the indicator back so it can be grabbed.
        int edge = HudTheme.Dip(this, 20);
        if (MaxOffset > 0 && (Loc.Rtl ? e.X < edge : e.X > Width - edge)) {
            Run();
        }
    }

    private sealed class ScrollBarThumb : LiquidControl {

        private readonly GlassScroller _owner;
        private float _alpha;
        private int _grabY;
        private float _grabOffset;

        public ScrollBarThumb(GlassScroller owner) {
            _owner = owner;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Default;
        }

        public bool Busy => Pressed || Hover.Target > 0;

        public void Fade(float alpha) {
            bool show = alpha > 0.01f;
            if (show != Visible) {
                Visible = show;
                if (show) {
                    BringToFront();
                }
            }
            if (alpha != _alpha) {
                _alpha = alpha;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) {
            base.OnMouseEnter(e);
            _owner.Run();
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            _grabY = PointToScreen(e.Location).Y;
            _grabOffset = _owner._offset.Value;
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if (Pressed) {
                float track = Math.Max(1, _owner.Height - HudTheme.Dip(this, 12) - Height);
                _owner.ScrollTo(_grabOffset + (PointToScreen(e.Location).Y - _grabY) / track * _owner.MaxOffset, animate: false);
            }
        }

        protected override void Draw(Graphics g) {
            float w = HudTheme.DipF(this, 4 + 3 * Math.Clamp(Hover.Value, 0, 1));
            var r = new RectangleF((Width - w) / 2f, 1, w, Height - 2);
            using var path = HudTheme.Rounded(r, w / 2);
            using var fill = new SolidBrush(Color.FromArgb((int)(120 * _alpha), HudTheme.Ink));
            g.FillPath(fill, path);
        }
    }
}

/// <summary>A drop-down list drawn as a glass capsule. The wheel scrolls the page, not the choice.</summary>
internal sealed class GlassComboBox : ComboBox {

    private bool _hover;

    public GlassComboBox() {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        HudTheme.ApplyNativeTheme(this);
    }

    protected override void OnMouseEnter(EventArgs e) {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) {
        base.OnMouseLeave(e);
        _hover = false;
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e) {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e) {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnSelectedIndexChanged(EventArgs e) {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }

    protected override void WndProc(ref Message m) {
        if (m.Msg == NativeMethods.WM_MOUSEWHEEL && !DroppedDown && Parent != null) {
            NativeMethods.SendMessageW(Parent.Handle, m.Msg, m.WParam, m.LParam);
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        HudTheme.Prepare(g);
        Glass.PaintBehind(g, this);
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        Glass.Draw(g, r, r.Height / 2, HudTheme.IsDark ? (_hover ? 1.7f : 1.3f) : (_hover ? 1.5f : 1.15f));
        if (Focused && ShowFocusCues) {
            using var path = HudTheme.Rounded(r, r.Height / 2);
            using var ring = new Pen(HudTheme.Accent, HudTheme.DipF(this, 2));
            g.DrawPath(ring, path);
        }
        int pad = HudTheme.Dip(this, 14);
        int arrow = HudTheme.Dip(this, 24);
        var text = Loc.Mirror(new Rectangle(pad, 0, Math.Max(0, Width - pad - arrow - HudTheme.Dip(this, 6)), Height), Width);
        TextRenderer.DrawText(g, SelectedItem?.ToString() ?? "", Font, text, HudTheme.Ink,
            Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding));
        float s = HudTheme.DipF(this, 3.5f);
        float cx = Loc.Rtl ? arrow / 2f + HudTheme.DipF(this, 3) : Width - arrow / 2f - HudTheme.DipF(this, 3);
        float cy = Height / 2f;
        using var pen = new Pen(HudTheme.InkSoft, HudTheme.DipF(this, 1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, [new PointF(cx - s, cy - s / 2), new PointF(cx, cy + s / 2), new PointF(cx + s, cy - s / 2)]);
    }
}

/// <summary>A number with − and + ends, like the iOS stepper; the number itself can be typed.</summary>
internal sealed class GlassStepper : LiquidControl {

    private readonly TextBox _box;
    private readonly System.Windows.Forms.Timer _repeat;
    private int _value;
    private int _direction;

    public event EventHandler? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum { get; set; } = 100;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Increment { get; set; } = 1;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value {
        get => _value;
        set {
            value = Math.Clamp(value, Minimum, Maximum);
            _box.Text = value.ToString();
            if (value != _value) {
                _value = value;
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public GlassStepper() {
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        _box = new TextBox {
            BorderStyle = BorderStyle.None,
            AutoSize = false,
            TextAlign = HorizontalAlignment.Center,
            BackColor = HudTheme.Surface,
            ForeColor = HudTheme.Ink,
            Font = HudTheme.BodyBold,
            MaxLength = 7,
        };
        _box.Leave += (_, _) => Commit();
        _box.KeyDown += (_, e) => {
            if (e.KeyCode == Keys.Enter) {
                Commit();
            } else if (e.KeyCode is Keys.Up or Keys.Down) {
                Commit();
                Value += e.KeyCode == Keys.Up ? Increment : -Increment;
            } else {
                return;
            }
            e.Handled = e.SuppressKeyPress = true;
        };
        Controls.Add(_box);
        Height = 36;
        _repeat = new System.Windows.Forms.Timer();
        _repeat.Tick += (_, _) => {
            _repeat.Interval = 60;
            Value += _direction * Increment;
        };
    }

    private void Commit() => Value = int.TryParse(_box.Text, out int typed) ? typed : _value;

    private int EndWidth => HudTheme.Dip(this, 36);

    protected override void OnLayout(LayoutEventArgs levent) {
        base.OnLayout(levent);
        int h = _box.Font.Height + 4;
        _box.SetBounds(EndWidth, (Height - h) / 2, Math.Max(10, Width - EndWidth * 2), h);
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) {
            return;
        }
        Commit();
        _direction = e.X < EndWidth ? -1 : e.X >= Width - EndWidth ? 1 : 0;
        if (_direction != 0) {
            Value += _direction * Increment;
            _repeat.Interval = 380;
            _repeat.Start();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        _repeat.Stop();
    }

    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if (!Capture) {
            _repeat.Stop();
        }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            _repeat.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void Draw(Graphics g) {
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        // Solid, because the text box inside can't be see-through.
        GlassField.PaintSolid(g, r);
        using (var path = HudTheme.Rounded(r, r.Height / 2)) {
            Glass.Glow(g, path, Pointer, r.Height, HudTheme.IsDark ? Color.White : HudTheme.Accent,
                (int)(24 * Hover.Value + 40 * Math.Clamp(Press.Value, 0, 1)));
        }
        float s = HudTheme.DipF(this, 5) * (1 - 0.15f * Press.Value);
        float cy = Height / 2f;
        float left = EndWidth / 2f + 1;
        float right = Width - EndWidth / 2f - 1;
        using var pen = new Pen(HudTheme.InkSoft, HudTheme.DipF(this, 1.7f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, left - s, cy, left + s, cy);
        g.DrawLine(pen, right - s, cy, right + s, cy);
        g.DrawLine(pen, right, cy - s, right, cy + s);
    }
}

/// <summary>A capsule around a borderless text box, with a magnifier.</summary>
internal sealed class GlassField : GlassPanel {

    private readonly TextBox _box;

    public GlassField(TextBox box) {
        _box = box;
        box.BorderStyle = BorderStyle.None;
        box.AutoSize = false; // the automatic height clips descenders
        Controls.Add(box);
        Cursor = Cursors.IBeam;
        Click += (_, _) => box.Focus();
        box.GotFocus += (_, _) => Invalidate();
        box.LostFocus += (_, _) => Invalidate();
        Decorate += Draw;
    }

    public static void PaintSolid(Graphics g, RectangleF r) {
        using var path = HudTheme.Rounded(r, r.Height / 2);
        using (var fill = new SolidBrush(HudTheme.Surface)) {
            g.FillPath(fill, path);
        }
        Glass.Rim(g, r, r.Height / 2, 1f);
    }

    private void Draw(Graphics g) {
        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        PaintSolid(g, r);
        if (_box.Focused) {
            using var path = HudTheme.Rounded(r, r.Height / 2);
            using var ring = new Pen(Color.FromArgb(170, HudTheme.Accent), HudTheme.DipF(this, 1.6f));
            g.DrawPath(ring, path);
        }
        float d = HudTheme.DipF(this, 9);
        float x = Loc.Rtl ? Width - HudTheme.DipF(this, 14) - d : HudTheme.DipF(this, 14);
        float y = (Height - d) / 2f - HudTheme.DipF(this, 1);
        using var pen = new Pen(HudTheme.InkMuted, HudTheme.DipF(this, 1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(pen, x, y, d, d);
        g.DrawLine(pen, x + d * 0.86f, y + d * 0.86f, x + d * 1.25f, y + d * 1.25f);
    }

    protected override void OnLayout(LayoutEventArgs levent) {
        base.OnLayout(levent);
        int lead = HudTheme.Dip(this, 34);
        int trail = HudTheme.Dip(this, 14);
        int h = _box.Font.Height + 4;
        _box.Bounds = Loc.Mirror(new Rectangle(lead, (Height - h) / 2, Math.Max(10, Width - lead - trail), h), Width);
    }
}

/// <summary>Theme picker: a small window in each theme's real colours. Click one to switch.</summary>
internal sealed class ThemeGallery : LiquidControl {

    private const int Columns = 4;
    private const int TileHeightDip = 108;
    private const int GapDip = 12;

    private static readonly string[] Ids = [AppThemes.Auto, .. AppThemes.All.Select(t => t.Id)];

    private readonly Spring[] _lift = Ids.Select(_ => new Spring(0, 0.32f, 0.6f)).ToArray();
    private readonly Bitmap?[] _previews = new Bitmap?[Ids.Length];
    private int _hot = -1;
    private string _selected = AppThemes.Auto;

    public event Action<string>? ThemeChosen;

    public static int HeightDip {
        get {
            int rows = (Ids.Length + Columns - 1) / Columns;
            return rows * TileHeightDip + (rows - 1) * GapDip + 20;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Selected {
        get => _selected;
        set {
            _selected = value;
            Invalidate();
        }
    }

    protected override bool StepSprings(float dt) {
        bool more = base.StepSprings(dt);
        foreach (Spring s in _lift) {
            more |= s.Step(dt);
        }
        return more;
    }

    private Rectangle TileRect(int index) {
        int gap = HudTheme.Dip(this, GapDip);
        int w = (Width - gap * (Columns - 1)) / Columns;
        int h = HudTheme.Dip(this, TileHeightDip);
        return Loc.Mirror(new Rectangle(index % Columns * (w + gap), HudTheme.Dip(this, 10) + index / Columns * (h + gap), w, h), Width);
    }

    private int HitTest(Point p) {
        for (int i = 0; i < Ids.Length; i++) {
            if (TileRect(i).Contains(p)) {
                return i;
            }
        }
        return -1;
    }

    private void SetHot(int index) {
        if (index == _hot) {
            return;
        }
        _hot = index;
        for (int i = 0; i < _lift.Length; i++) {
            _lift[i].Target = i == index ? 1 : 0;
        }
        Animate();
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        SetHot(HitTest(e.Location));
    }

    protected override void OnMouseLeave(EventArgs e) {
        base.OnMouseLeave(e);
        SetHot(-1);
    }

    protected override void OnMouseClick(MouseEventArgs e) {
        base.OnMouseClick(e);
        int hit = HitTest(e.Location);
        if (hit >= 0) {
            Choose(hit);
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        int step = e.KeyCode switch {
            Keys.Right => Loc.Rtl ? -1 : 1,
            Keys.Left => Loc.Rtl ? 1 : -1,
            Keys.Down => Columns,
            Keys.Up => -Columns,
            _ => 0,
        };
        int next = Array.IndexOf(Ids, _selected) + step;
        if (step != 0 && next >= 0 && next < Ids.Length) {
            Choose(next);
            e.Handled = true;
        }
    }

    private void Choose(int index) {
        _lift[index].Velocity -= 7;
        Selected = Ids[index];
        Animate();
        ThemeChosen?.Invoke(Ids[index]);
    }

    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e);
        ClearPreviews();
    }

    private void ClearPreviews() {
        for (int i = 0; i < _previews.Length; i++) {
            _previews[i]?.Dispose();
            _previews[i] = null;
        }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            ClearPreviews();
        }
        base.Dispose(disposing);
    }

    protected override void Draw(Graphics g) {
        float dip = HudTheme.DipF(this, 1);
        for (int i = 0; i < Ids.Length; i++) {
            Rectangle tile = TileRect(i);
            var mock = new Rectangle(tile.X, tile.Y, tile.Width, tile.Height - (int)(26 * dip));
            float scale = 1 + 0.035f * _lift[i].Value;
            var shown = Scaled(RectangleF.Inflate(mock, -3 * dip, -3 * dip), scale, scale);
            float radius = 14 * dip;
            _previews[i] ??= RenderPreview(i, mock.Size, dip);
            using (var path = HudTheme.Rounded(shown, radius)) {
                using (var brush = new TextureBrush(_previews[i]!, WrapMode.Clamp)) {
                    brush.TranslateTransform(shown.X, shown.Y);
                    brush.ScaleTransform(shown.Width / mock.Width, shown.Height / mock.Height);
                    g.FillPath(brush, path);
                }
                using var edge = new Pen(Color.FromArgb(HudTheme.IsDark ? 60 : 36, HudTheme.Ink), 1f);
                g.DrawPath(edge, path);
            }
            bool selected = Ids[i] == _selected;
            if (selected) {
                using var ringPath = HudTheme.Rounded(RectangleF.Inflate(shown, 2.5f * dip, 2.5f * dip), radius + 2.5f * dip);
                using var ring = new Pen(HudTheme.IsDark ? HudTheme.Lerp(HudTheme.Accent, Color.White, 0.35f) : HudTheme.Accent, (Focused ? 3f : 2f) * dip);
                g.DrawPath(ring, ringPath);
            }
            string name = Ids[i] == AppThemes.Auto ? Loc.T("Match Windows") : Loc.T(AppThemes.Resolve(Ids[i]).Name);
            TextRenderer.DrawText(g, name, selected ? HudTheme.SmallBold : HudTheme.Small,
                new Rectangle(tile.X, tile.Bottom - (int)(22 * dip), tile.Width, (int)(20 * dip)),
                selected ? HudTheme.Ink : HudTheme.InkSoft,
                Loc.Flags(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding));
        }
    }

    /// <summary>The theme's wallpaper with a tiny sidebar, hero and rows. "Match Windows" is half and half.</summary>
    private static Bitmap RenderPreview(int index, Size size, float dip) {
        if (Ids[index] != AppThemes.Auto) {
            return Mock(AppThemes.Resolve(Ids[index]), size, dip);
        }
        Bitmap light = Mock(AppThemes.Resolve("crystal"), size, dip);
        using Bitmap dark = Mock(AppThemes.Resolve("midnight"), size, dip);
        using var g = Graphics.FromImage(light);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var half = new TextureBrush(dark);
        g.FillPolygon(half, [new PointF(size.Width * 0.62f, 0), new PointF(size.Width, 0),
            new PointF(size.Width, size.Height), new PointF(size.Width * 0.38f, size.Height)]);
        return light;
    }

    private static Bitmap Mock(AppTheme theme, Size size, float dip) {
        Color[] p = theme.Palette;
        Bitmap image = Glass.Render(size, p, 0);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color sheet = Color.FromArgb(theme.Dark ? 30 : 160, Color.White);
        void Block(float x, float y, float w, float h, float r, Color c) {
            using var path = HudTheme.Rounded(new RectangleF(x, y, w, h), r);
            using var fill = new SolidBrush(c);
            g.FillPath(fill, path);
        }
        float m = 9 * dip;
        float side = size.Width * 0.26f;
        Block(m, m, side, size.Height - m * 2, 6 * dip, sheet);
        Block(m + 4 * dip, m + 5 * dip, side - 8 * dip, 7 * dip, 3.5f * dip, Color.FromArgb(theme.Dark ? 70 : 230, Color.White));
        Block(m + 6 * dip, m + 17 * dip, side - 16 * dip, 3 * dip, 1.5f * dip, Color.FromArgb(90, p[(int)Role.Ink]));
        Block(m + 6 * dip, m + 25 * dip, side - 20 * dip, 3 * dip, 1.5f * dip, Color.FromArgb(90, p[(int)Role.Ink]));
        float x = m * 2 + side;
        float w = size.Width - x - m;
        float hero = (size.Height - m * 2) * 0.46f;
        using (var path = HudTheme.Rounded(new RectangleF(x, m, w, hero), 7 * dip))
        using (var fill = new LinearGradientBrush(new RectangleF(x - 1, m - 1, w + 2, hero + 2), p[(int)Role.Accent], p[(int)Role.Accent2], 20f)) {
            g.FillPath(fill, path);
        }
        Block(x + 7 * dip, m + hero / 2 - 2 * dip, w * 0.4f, 4 * dip, 2 * dip, Color.FromArgb(220, p[(int)Role.OnAccent]));
        float y = m + hero + 6 * dip;
        Block(x, y, w, size.Height - y - m, 7 * dip, sheet);
        Block(x + 7 * dip, y + (size.Height - y - m) / 2 - 2 * dip, w * 0.34f, 3.5f * dip, 1.7f * dip, Color.FromArgb(120, p[(int)Role.Ink]));
        Block(x + w - 21 * dip, y + (size.Height - y - m) / 2 - 4 * dip, 14 * dip, 8 * dip, 4 * dip, p[(int)Role.Accent]);
        return image;
    }
}
