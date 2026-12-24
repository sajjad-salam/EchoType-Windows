using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace EchoType.Ui;

/// <summary>
/// Base of the hand-drawn controls: paints on glass, and drives hover and press with springs
/// so every control reacts to the pointer the same way.
/// </summary>
internal abstract class LiquidControl : Control {

    /// <summary>0–1, follows the pointer entering and leaving.</summary>
    protected readonly Spring Hover = new(0, 0.28f, 1f);
    /// <summary>0–1 while the button is held; overshoots a little on release.</summary>
    protected readonly Spring Press = new(0, 0.30f, 0.55f);
    /// <summary>Where the pointer last was, for the light that follows it.</summary>
    protected PointF Pointer { get; private set; }
    protected bool Pressed { get; private set; }

    protected LiquidControl() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable
            | ControlStyles.UserPaint, true);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    /// <summary>Starts (or keeps) this control's animation running.</summary>
    protected void Animate() => Animator.Start(this, dt => {
        bool more = StepSprings(dt);
        Invalidate();
        return more;
    });

    /// <summary>Advances every spring; true while any still moves.</summary>
    protected virtual bool StepSprings(float dt) => Hover.Step(dt) | Press.Step(dt);

    protected override void OnMouseEnter(EventArgs e) {
        base.OnMouseEnter(e);
        Hover.Target = 1;
        Animate();
    }

    protected override void OnMouseLeave(EventArgs e) {
        base.OnMouseLeave(e);
        Hover.Target = 0;
        Animate();
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        Pointer = e.Location;
        if (Hover.Value > 0) {
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) {
            Pointer = e.Location;
            Pressed = true;
            Press.Target = 1;
            if (CanSelect) {
                Focus();
            }
            Animate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        ReleasePress();
    }

    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if (!Capture) {
            ReleasePress();
        }
    }

    private void ReleasePress() {
        if (Pressed) {
            Pressed = false;
            Press.Target = 0;
            Animate();
        }
    }

    /// <summary>A quick squash for keyboard activation, which has no press and release.</summary>
    protected void Nudge() {
        Press.Velocity = 9;
        Press.Target = 0;
        Animate();
    }

    protected override void OnGotFocus(EventArgs e) {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e) {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e) {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e) {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        Glass.PaintBehind(e.Graphics, this);
        Draw(e.Graphics);
    }

    protected abstract void Draw(Graphics g);

    protected void DrawFocusRing(Graphics g, RectangleF r, float radius) {
        if (Focused && ShowFocusCues) {
            using var path = HudTheme.Rounded(r, radius);
            using var pen = new Pen(HudTheme.Accent, HudTheme.DipF(this, 2f));
            g.DrawPath(pen, path);
        }
    }

    protected static RectangleF Scaled(RectangleF r, float x, float y) =>
        new(r.X + r.Width * (1 - x) / 2f, r.Y + r.Height * (1 - y) / 2f, r.Width * x, r.Height * y);
}

/// <summary>A sheet of glass holding a stack of settings rows.</summary>
internal sealed class HudCard : Panel, IGlassHost {

    /// <summary>Hairlines in the gaps between stacked rows.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Dividers { get; set; } = true;

    /// <summary>A card in the accent colour (the Home hero) instead of clear glass.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Inked { get; set; }

    /// <summary>No glass of its own: just the rows (a lone button).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Bare { get; set; }

    public HudCard() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
    }

    public int Radius => HudTheme.Dip(this, Inked ? 26 : 22);

    public void PaintGlass(Graphics g) {
        Glass.PaintBehind(g, this);
        var sheet = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        if (Bare || sheet.Width < 8 || sheet.Height < 8) {
            return;
        }
        if (Inked) {
            Glass.DrawAccent(g, sheet, Radius);
            using var path = HudTheme.Rounded(sheet, Radius);
            Glass.Glow(g, path, new PointF(Loc.Rtl ? Width * 0.85f : Width * 0.15f, -Height * 0.2f), Height * 1.7f, Color.White, 54);
        } else {
            Glass.Draw(g, sheet, Radius);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        PaintGlass(e.Graphics);
        if (!Dividers) {
            return;
        }
        using var line = new SolidBrush(Color.FromArgb(HudTheme.IsDark ? 26 : 20, HudTheme.Ink));
        Control? previous = null;
        foreach (Control child in Controls) {
            if (!child.Visible) {
                continue;
            }
            if (previous != null && child.Top > previous.Bottom) {
                e.Graphics.FillRectangle(line, child.Left, previous.Bottom, child.Width, child.Top - previous.Bottom);
            }
            previous = child;
        }
    }
}

internal sealed class HudButton : LiquidControl {

    public enum Kind {
        Ghost,
        Primary,
        Danger,
        /// <summary>Light pill for the accent card (the Home hero).</summary>
        Inverse,
    }

    private Kind _kind = Kind.Ghost;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Kind StyleKind {
        get => _kind;
        set {
            _kind = value;
            Invalidate();
        }
    }

    public HudButton() {
        Height = 38;
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            Nudge();
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void Draw(Graphics g) =>
        Paint(g, this, _kind, Text, Font, Hover.Value, Press.Value, Pointer, Focused && ShowFocusCues);

    /// <summary>The one button look, shared with the dialogs' standard buttons (<see cref="DialogTheme"/>).</summary>
    public static new void Paint(Graphics g, Control c, Kind kind, string text, Font font, float hover, float press, PointF pointer, bool focusRing) {
        // Two dips of headroom so the bounce on release isn't clipped.
        float room = HudTheme.DipF(c, 2);
        var rect = new RectangleF(room, room, c.Width - room * 2 - 1, c.Height - room * 2 - 1);
        float shrink = Math.Min(0.06f, 7f / Math.Max(1, rect.Width));
        rect = new RectangleF(rect.X + rect.Width * shrink * press / 2, rect.Y + rect.Height * 0.07f * press / 2,
            rect.Width * (1 - shrink * press), rect.Height * (1 - 0.07f * press));
        if (rect.Width < 4 || rect.Height < 4) {
            return;
        }
        float radius = rect.Height / 2;
        float glow = Math.Clamp(hover * 0.5f + press * 0.5f, 0, 1);
        using var path = HudTheme.Rounded(rect, radius);
        Color ink;
        switch (kind) {
            case Kind.Primary:
                Glass.DrawAccent(g, rect, radius, 0.06f * Math.Clamp(hover, 0, 1), c.Enabled ? 1 : 0.45f);
                Glass.Glow(g, path, pointer, rect.Height * 1.8f, Color.White, (int)(80 * glow));
                ink = HudTheme.OnAccent;
                break;
            case Kind.Inverse:
                using (var fill = new SolidBrush(Color.FromArgb(HudTheme.OnAccent.R > 128 ? 236 : 226, HudTheme.OnAccent))) {
                    g.FillPath(fill, path);
                }
                Glass.Glow(g, path, pointer, rect.Height * 2f, HudTheme.Accent, (int)(46 * glow));
                ink = HudTheme.Accent;
                break;
            case Kind.Danger:
                using (var fill = new SolidBrush(Color.FromArgb(HudTheme.IsDark ? 44 : 26, HudTheme.Negative))) {
                    g.FillPath(fill, path);
                }
                Glass.Glow(g, path, pointer, rect.Height * 1.8f, HudTheme.Negative, (int)(60 * glow));
                Glass.Rim(g, rect, radius, 0.6f);
                ink = HudTheme.Negative;
                break;
            default:
                Glass.Draw(g, rect, radius, HudTheme.IsDark ? 1.3f : 1.15f);
                Glass.Glow(g, path, pointer, rect.Height * 1.8f, HudTheme.IsDark ? Color.White : HudTheme.Accent, (int)((HudTheme.IsDark ? 56 : 48) * glow));
                ink = HudTheme.Ink;
                break;
        }
        if (focusRing) {
            var ring = RectangleF.Inflate(rect, -room, -room);
            using var ringPath = HudTheme.Rounded(ring, ring.Height / 2);
            using var pen = new Pen(Color.FromArgb(150, kind is Kind.Primary ? HudTheme.OnAccent : HudTheme.Accent), 1.5f);
            g.DrawPath(pen, ringPath);
        }
        if (!c.Enabled) {
            ink = Color.FromArgb(255, HudTheme.Lerp(ink, kind == Kind.Primary ? HudTheme.Accent : HudTheme.Surface, 0.5f));
        }
        TextRenderer.DrawText(g, text, font, c.ClientRectangle, ink,
            Loc.Flags(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis));
    }
}

internal sealed class HudToggleRow : LiquidControl {

    private readonly Spring _knob = new(0, 0.36f, 0.68f);
    private bool _checked;

    public event EventHandler? CheckedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Description { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked {
        get => _checked;
        set => SetChecked(value, notify: true);
    }

    public void SetSilent(bool value) => SetChecked(value, notify: false);

    public HudToggleRow() {
        Height = 44;
    }

    private void SetChecked(bool value, bool notify) {
        if (_checked == value) {
            return;
        }
        _checked = value;
        _knob.Target = value ? 1 : 0;
        if (IsHandleCreated && Visible) {
            Animate();
        } else {
            _knob.Snap(_knob.Target);
        }
        if (notify) {
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override bool StepSprings(float dt) => base.StepSprings(dt) | _knob.Step(dt);

    protected override void OnMouseUp(MouseEventArgs e) {
        bool toggle = Pressed && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
        base.OnMouseUp(e);
        if (toggle) {
            Checked = !_checked;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            Nudge();
            Checked = !_checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <summary>Height the label needs in a row <paramref name="width"/> wide.</summary>
    public int MeasureHeight(int width) =>
        HudTheme.MeasureRowText(Text, Description, width - HudTheme.Dip(this, 52 + 4 + 14));

    protected override void Draw(Graphics g) {
        float trackW = HudTheme.DipF(this, 52);
        float trackH = HudTheme.DipF(this, 26);
        // Room at the edge for the thumb, which swells past the track while held.
        float inset = HudTheme.DipF(this, 4);
        var track = Loc.Mirror(new RectangleF(Width - trackW - inset, (Height - trackH) / 2f, trackW, trackH), Width);
        var label = Loc.Mirror(new Rectangle(0, 0, Math.Max(0, (int)(Width - trackW - inset - HudTheme.Dip(this, 14))), Height), Width);
        HudTheme.DrawRowText(g, label, Text, Description);

        float on = Math.Clamp(_knob.Value, 0, 1);
        using (var path = HudTheme.Rounded(track, trackH / 2)) {
            using (var fill = new SolidBrush(HudTheme.ToggleOff)) {
                g.FillPath(fill, path);
            }
            if (on > 0.01f) {
                using var lit = new LinearGradientBrush(RectangleF.Inflate(track, 1, 1),
                    Color.FromArgb((int)(255 * on), HudTheme.Accent), Color.FromArgb((int)(255 * on), HudTheme.Accent2), 0f);
                g.FillPath(lit, path);
            }
        }

        // The thumb: a capsule that stretches with speed and turns to clear glass under the finger.
        float press = Math.Clamp(Press.Value, 0, 1);
        float stretch = Math.Min(0.35f, MathF.Abs(_knob.Velocity) * 0.035f);
        float pad = HudTheme.DipF(this, 2.5f);
        float w = HudTheme.DipF(this, 30);
        float h = trackH - pad * 2;
        float travel = trackW - pad * 2 - w;
        float at = Loc.Rtl ? 1 - _knob.Value : _knob.Value;
        var thumb = new RectangleF(track.X + pad + travel * at, track.Y + pad, w, h);
        thumb = Scaled(thumb, 1 + stretch + 0.14f * press, 1 - stretch * 0.25f + 0.36f * press);
        thumb.X = Math.Clamp(thumb.X, 0.5f, Math.Max(0.5f, Width - thumb.Width - 1.5f));
        float r = thumb.Height / 2;
        using (var shadow = HudTheme.Rounded(new RectangleF(thumb.X, thumb.Y + HudTheme.DipF(this, 1.5f), thumb.Width, thumb.Height), r))
        using (var brush = new SolidBrush(Color.FromArgb(34, 0, 0, 0))) {
            g.FillPath(brush, shadow);
        }
        using (var path = HudTheme.Rounded(thumb, r)) {
            // White on a graphite accent would vanish: use the accent's own text colour there.
            Color solid = HudTheme.Lerp(Color.White, HudTheme.OnAccent, on);
            using var fill = new SolidBrush(Color.FromArgb((int)(255 - 120 * press), solid));
            g.FillPath(fill, path);
            using var rim = new Pen(Color.FromArgb((int)(40 + 150 * press), Color.White), 1f);
            g.DrawPath(rim, path);
        }
        DrawFocusRing(g, RectangleF.Inflate(track, inset * 0.6f, inset * 0.6f), trackH / 2 + inset * 0.6f);
    }
}

internal sealed class HudSegmented : LiquidControl {

    private static Font? _arabicItemFont;
    private static Font ArabicItemFont => _arabicItemFont ??= HudTheme.ContentFont(9.5f, "ع", FontStyle.Bold);

    /// <summary>The thumb's position, in items.</summary>
    private readonly Spring _slide = new(0, 0.38f, 0.72f);
    private string[] _items = [];
    private int _index;
    private int _hover = -1;
    private bool _dragging;
    private float _grab;

    public event EventHandler? SelectedIndexChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string[] Items {
        get => _items;
        set {
            _items = value ?? [];
            if (_index >= _items.Length) {
                _index = Math.Max(0, _items.Length - 1);
            }
            _slide.Snap(_index);
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex {
        get => _index;
        set => SetIndex(value, notify: true);
    }

    public void SetSilent(int value) => SetIndex(value, notify: false);

    public HudSegmented() {
        Height = 40;
    }

    private void SetIndex(int value, bool notify) {
        if (_items.Length == 0) {
            return;
        }
        value = Math.Clamp(value, 0, _items.Length - 1);
        if (!_dragging) {
            _slide.Target = value;
            if (IsHandleCreated && Visible) {
                Animate();
            } else {
                _slide.Snap(value);
            }
        }
        if (_index == value) {
            return;
        }
        _index = value;
        if (notify) {
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
        Invalidate();
    }

    protected override bool StepSprings(float dt) => base.StepSprings(dt) | _slide.Step(dt);

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        if (_dragging) {
            // The thumb follows the pointer through the same spring, so it trails like liquid.
            _slide.Target = Math.Clamp(PositionAt(e.X) - _grab, 0, _items.Length - 1);
            Animate();
            return;
        }
        int next = Hit(e.X);
        if (next != _hover) {
            _hover = next;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e) {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) {
            return;
        }
        int hit = Hit(e.X);
        if (hit == _index) {
            // Pressing the current item picks the thumb up; it can be dragged to another one.
            _dragging = true;
            _grab = PositionAt(e.X) - _index;
        } else if (hit >= 0) {
            SelectedIndex = hit;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        bool drop = _dragging;
        _dragging = false;
        base.OnMouseUp(e);
        if (drop) {
            SelectedIndex = (int)MathF.Round(_slide.Target);
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if (_dragging && !Capture) {
            _dragging = false;
            SetIndex(_index, notify: false);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        // Arabic lays the items out right to left, so the arrows swap too.
        int step = Loc.Rtl ? -1 : 1;
        if (e.KeyCode == Keys.Left) {
            SelectedIndex = _index - step;
            e.Handled = true;
        } else if (e.KeyCode == Keys.Right) {
            SelectedIndex = _index + step;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    /// <summary>Visual slot of item <paramref name="i"/> (reversed for right-to-left).</summary>
    private float Slot(float i) => Loc.Rtl ? _items.Length - 1 - i : i;

    private float Pad => HudTheme.DipF(this, 5);

    /// <summary>The position under <paramref name="x"/> in items; whole numbers are item centres.</summary>
    private float PositionAt(int x) {
        float slot = (Width - Pad * 2) / Math.Max(1, _items.Length);
        return Slot((x - Pad) / slot - 0.5f);
    }

    private int Hit(int x) {
        if (_items.Length == 0 || Width <= 0) {
            return -1;
        }
        int i = (int)MathF.Round(PositionAt(x));
        return i < 0 || i >= _items.Length ? -1 : i;
    }

    protected override void Draw(Graphics g) {
        if (_items.Length == 0) {
            return;
        }
        // The track sits inside the bounds so the lifted thumb can swell over its edge.
        float edge = HudTheme.DipF(this, 2);
        var track = new RectangleF(edge, edge, Width - edge * 2 - 1, Height - edge * 2 - 1);
        using (var path = HudTheme.Rounded(track, track.Height / 2))
        using (var fill = new SolidBrush(Color.FromArgb(HudTheme.IsDark ? 26 : 20, HudTheme.Ink))) {
            g.FillPath(fill, path);
        }

        float pad = Pad;
        float slot = (Width - pad * 2) / _items.Length;
        float press = Math.Clamp(Press.Value, -0.3f, 1.1f);
        float stretch = Math.Min(0.24f, MathF.Abs(_slide.Velocity) * 0.022f);
        var thumb = new RectangleF(pad + Slot(_slide.Value) * slot, pad, slot, Height - pad * 2 - 1);
        thumb = Scaled(thumb, 1 + stretch + 0.03f * press, 1 - stretch * 0.4f + 0.18f * press);
        thumb.X = Math.Clamp(thumb.X, 0.5f, Math.Max(0.5f, Width - thumb.Width - 1.5f));
        float radius = thumb.Height / 2f;
        using (var shadowPath = HudTheme.Rounded(new RectangleF(thumb.X, thumb.Y + HudTheme.DipF(this, 1.5f), thumb.Width, thumb.Height), radius))
        using (var shadow = new SolidBrush(Color.FromArgb(HudTheme.IsDark ? 50 : 22, 0, 0, 0))) {
            g.FillPath(shadow, shadowPath);
        }
        Glass.Draw(g, thumb, radius, HudTheme.IsDark ? 2.6f : 1.6f);

        for (int i = 0; i < _items.Length; i++) {
            var cell = new Rectangle((int)Math.Round(pad + Slot(i) * slot), 0, (int)Math.Round(slot), Height);
            Color color = HudTheme.Lerp(i == _hover ? HudTheme.Ink : HudTheme.InkSoft, HudTheme.Ink,
                1 - Math.Clamp(MathF.Abs(_slide.Value - i), 0, 1));
            // Items may be in either script (e.g. "English | العربية"); pick a font that fits each.
            Font font = ArabicFont.HasArabic(_items[i]) && !Loc.Arabic ? ArabicItemFont : HudTheme.SmallBold;
            TextRenderer.DrawText(g, _items[i], font, cell, color,
                Loc.Flags(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis));
        }
        DrawFocusRing(g, track, track.Height / 2);
    }
}

internal sealed class HudHotkeyRow : LiquidControl {

    private bool _capturing;
    private float _pulse;

    public event EventHandler? CaptureRequested;
    public event EventHandler? ClearRequested;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Optional { get; set; } = true;

    /// <summary>Accepts a 1–3 key combination instead of a single key.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool MultiKey { get; set; }

    /// <summary>Keys pressed so far while capturing (multi-key rows); null shows "Listening".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? CapturePreview { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Capturing {
        get => _capturing;
        set {
            _capturing = value;
            Animate();
        }
    }

    public HudHotkeyRow() {
        Height = 56;
    }

    protected override bool StepSprings(float dt) {
        // A slow pulse while waiting for keys, so it is clear the row is listening.
        _pulse = _capturing ? _pulse + dt : 0;
        return base.StepSprings(dt) | _capturing;
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) {
            return;
        }
        if (Optional && ClearBounds().Contains(e.Location)) {
            ClearRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        CaptureRequested?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            CaptureRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        } else if (Optional && e.KeyCode == Keys.Delete) {
            ClearRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    // Chip (the key) on the trailing side: right for English, left for Arabic.
    private Rectangle ChipBounds() {
        int w = Math.Min(HudTheme.Dip(this, 168), Width / 2);
        int h = HudTheme.Dip(this, 34);
        return Loc.Mirror(new Rectangle(Width - w, (Height - h) / 2, w, h), Width);
    }

    private Rectangle ClearBounds() {
        var chip = ChipBounds();
        int size = HudTheme.Dip(this, 18);
        int inset = HudTheme.Dip(this, 8);
        int x = Loc.Rtl ? chip.Left + inset : chip.Right - size - inset;
        return new Rectangle(x, chip.Top + (chip.Height - size) / 2, size, size);
    }

    protected override void Draw(Graphics g) {
        var chip = ChipBounds();
        int gap = HudTheme.Dip(this, 12);
        var label = Loc.Rtl
            ? new Rectangle(chip.Right + gap, 0, Math.Max(0, Width - chip.Right - gap), Height)
            : new Rectangle(0, 0, Math.Max(0, chip.Left - gap), Height);
        HudTheme.DrawRowText(g, label, Title,
            _capturing ? Loc.T(MultiKey ? "Press up to 3 keys…" : "Press a key…") : null, HudTheme.Info);

        // A glass keycap; it fills with the accent and breathes while listening for keys.
        var cap = Scaled(new RectangleF(chip.X + 0.5f, chip.Y + 0.5f, chip.Width - 1, chip.Height - 1),
            1 - 0.03f * Press.Value, 1 - 0.07f * Press.Value);
        float radius = cap.Height / 2;
        using (var path = HudTheme.Rounded(cap, radius)) {
            if (_capturing) {
                Glass.DrawAccent(g, cap, radius, 0.08f + 0.08f * MathF.Sin(_pulse * 5f));
            } else {
                Glass.Draw(g, cap, radius, HudTheme.IsDark ? 1.2f : 1.1f);
                Glass.Glow(g, path, Pointer, cap.Height * 1.8f, HudTheme.IsDark ? Color.White : HudTheme.Accent, (int)(40 * Hover.Value));
            }
        }
        DrawFocusRing(g, cap, radius);

        string text = _capturing
            ? CapturePreview ?? Loc.T("Listening")
            : (string.IsNullOrWhiteSpace(Value) ? Loc.T("(none)") : Value);
        var textRect = chip;
        if (Optional && !_capturing) {
            int clearRoom = HudTheme.Dip(this, 22);
            textRect.Width -= clearRoom;
            if (Loc.Rtl) {
                textRect.X += clearRoom;
            }
        }
        TextRenderer.DrawText(g, text, Font, textRect,
            _capturing ? HudTheme.OnAccent : HudTheme.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        if (Optional && !_capturing) {
            var clear = ClearBounds();
            using var pen = new Pen(HudTheme.InkMuted, 1.4f);
            g.DrawLine(pen, clear.Left + 4, clear.Top + 4, clear.Right - 4, clear.Bottom - 4);
            g.DrawLine(pen, clear.Right - 4, clear.Top + 4, clear.Left + 4, clear.Bottom - 4);
        }
    }
}

internal sealed class HudCaptionButton : LiquidControl {

    public enum Glyph {
        Minimize,
        Maximize,
        Close,
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Glyph Icon { get; set; }

    public HudCaptionButton() {
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Size = new Size(36, 28);
    }

    protected override void Draw(Graphics g) {
        float hover = Math.Clamp(Hover.Value, 0, 1);
        float d = Math.Min(Width, Height) - 1;
        var disc = Scaled(new RectangleF((Width - d) / 2f, (Height - d) / 2f, d - 1, d - 1), 1 - 0.1f * Press.Value, 1 - 0.1f * Press.Value);
        Color tint = Icon == Glyph.Close ? HudTheme.Lerp(HudTheme.Ink, HudTheme.Negative, hover) : HudTheme.Ink;
        using (var fill = new SolidBrush(Color.FromArgb((int)(16 + 22 * hover), tint))) {
            g.FillEllipse(fill, disc);
        }
        using var pen = new Pen(HudTheme.Lerp(HudTheme.InkSoft, tint, hover), HudTheme.DipF(this, 1.6f)) {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        float cx = disc.X + disc.Width / 2;
        float cy = disc.Y + disc.Height / 2;
        float s = disc.Width * 0.16f;
        if (Icon == Glyph.Minimize) {
            g.DrawLine(pen, cx - s, cy, cx + s, cy);
        } else if (Icon == Glyph.Maximize) {
            using var box = HudTheme.Rounded(new RectangleF(cx - s, cy - s, s * 2, s * 2), s * 0.4f);
            g.DrawPath(pen, box);
        } else {
            g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
            g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
        }
    }
}

internal sealed class HudCommandList : Control {

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<(string Name, string Shortcut)> Items { get; set; } = [];

    /// <summary>Rows shown before the last one becomes "+N more".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int MaxRows { get; set; } = 6;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string EmptyText { get; set; } = "No custom commands yet.";

    public HudCommandList() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        Height = 48;
    }

    public void Reload(IReadOnlyList<(string Name, string Shortcut)> items) {
        Items = items;
        int row = HudTheme.Dip(this, 28);
        Height = items.Count == 0 ? HudTheme.Dip(this, 28) : Math.Min(items.Count, MaxRows) * row + HudTheme.Dip(this, 4);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        Glass.PaintBehind(e.Graphics, this);
        if (Items.Count == 0) {
            TextRenderer.DrawText(e.Graphics, Loc.T(EmptyText), HudTheme.Small, ClientRectangle,
                HudTheme.InkMuted, Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding));
            return;
        }
        int row = HudTheme.Dip(this, 28);
        int shown = Math.Min(Items.Count, MaxRows);
        for (int i = 0; i < shown; i++) {
            var (name, shortcut) = Items[i];
            if (i == MaxRows - 1 && Items.Count > MaxRows) {
                name = Loc.F("+{0} more", Items.Count - MaxRows + 1);
                shortcut = "";
            }
            var y = i * row;
            TextRenderer.DrawText(e.Graphics, name, HudTheme.BodyBold,
                Loc.Mirror(new Rectangle(0, y, Width / 2, row), Width), HudTheme.Ink,
                Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding));
            TextRenderer.DrawText(e.Graphics, shortcut, HudTheme.Small,
                Loc.Mirror(new Rectangle(Width / 2, y, Width / 2, row), Width), HudTheme.InkMuted,
                Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding));
        }
    }
}

/// <summary>
/// A settings row: title and optional description on the leading side, one control
/// (segmented, button, combo box) on the trailing side.
/// </summary>
internal sealed class HudSettingRow : Control, IGlassHost {

    // Nothing of its own behind the trailing control: the card shows through.
    public void PaintGlass(Graphics g) => Glass.PaintBehind(g, this);

    private Control? _trailing;
    private int _trailingWidthDip;
    private int _trailingHeightDip;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Description { get; set; }

    /// <summary>Colour of <see cref="Description"/> (e.g. red for a failed health check); null = muted.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? DescriptionColor { get; set; }

    public HudSettingRow() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        Height = 56;
    }

    /// <summary>
    /// Puts <paramref name="control"/> on the trailing side. A height of 0 keeps the
    /// control's own height (combo boxes size themselves to their font).
    /// </summary>
    public void SetTrailing(Control control, int widthDip, int heightDip = 36) {
        _trailing = control;
        _trailingWidthDip = widthDip;
        _trailingHeightDip = heightDip;
        Controls.Add(control);
        if (heightDip == 0) {
            // Drop-downs only settle on their height once shown; centre them again then.
            control.VisibleChanged += (_, _) => {
                if (control.Visible && IsHandleCreated) {
                    BeginInvoke(PerformLayout);
                }
            };
        }
        PerformLayout();
    }

    private int TrailingWidth(int rowWidth) =>
        _trailing == null ? 0 : Math.Min(HudTheme.Dip(this, _trailingWidthDip), rowWidth * 3 / 5);

    /// <summary>Wide choices go under their label when the row is as narrow as a phone.</summary>
    private bool Stacked(int rowWidth) =>
        _trailing != null && _trailingWidthDip >= 220 && rowWidth < HudTheme.Dip(this, _trailingWidthDip + 260);

    private int TrailingHeight() =>
        _trailing == null ? 0 : _trailingHeightDip > 0 ? HudTheme.Dip(this, _trailingHeightDip) : _trailing.Height;

    private int LabelWidth(int rowWidth) {
        // A hidden button (nothing to fix) gives its room back to the text.
        int w = Stacked(rowWidth) || _trailing is { Visible: false } && Visible ? 0 : TrailingWidth(rowWidth);
        return Math.Max(0, rowWidth - w - (w > 0 ? HudTheme.Dip(this, 16) : 0));
    }

    /// <summary>Height this row needs when <paramref name="width"/> wide.</summary>
    public int MeasureHeight(int width) {
        int text = HudTheme.MeasureRowText(Title, Description, LabelWidth(width));
        return Stacked(width) ? text + HudTheme.Dip(this, 8) + TrailingHeight() : text;
    }

    protected override void OnLayout(LayoutEventArgs levent) {
        base.OnLayout(levent);
        if (_trailing == null) {
            return;
        }
        int h = TrailingHeight();
        if (Stacked(Width)) {
            _trailing.Bounds = new Rectangle(0, Height - h - HudTheme.Dip(this, 10), Width, h);
            return;
        }
        int w = TrailingWidth(Width);
        _trailing.Bounds = Loc.Mirror(new Rectangle(Width - w, (Height - h) / 2, w, h), Width);
    }

    protected override void OnPaint(PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        Glass.PaintBehind(e.Graphics, this);
        int height = Stacked(Width) ? Height - TrailingHeight() - HudTheme.Dip(this, 10) : Height;
        var label = Loc.Mirror(new Rectangle(0, 0, LabelWidth(Width), height), Width);
        HudTheme.DrawRowText(e.Graphics, label, Title, Description, DescriptionColor);
    }
}

/// <summary>Small heading above a group of cards.</summary>
internal sealed class HudSectionLabel : Control {

    public HudSectionLabel() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        Height = 30;
    }

    protected override void OnPaint(PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        Glass.PaintBehind(e.Graphics, this);
        var text = new Rectangle(HudTheme.Dip(this, 4), 0, Math.Max(0, Width - HudTheme.Dip(this, 8)), Height - HudTheme.Dip(this, 10));
        TextRenderer.DrawText(e.Graphics, Text, HudTheme.SmallBold, Loc.Mirror(text, Width), HudTheme.InkMuted,
            Loc.Flags(TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix));
    }
}

/// <summary>
/// One tab in the main window's bottom bar: an icon over a label, like a phone app. The bar
/// draws the capsule behind the current tab, so it can glide from one to the next.
/// </summary>
internal sealed class HudNavItem : LiquidControl {

    private static readonly Font? BigIcons = HudTheme.Icons is { } f ? new Font(f.FontFamily, 15f, FontStyle.Regular, GraphicsUnit.Point) : null;

    private readonly Spring _lit = new(0, 0.3f, 1f);
    private bool _selected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected {
        get => _selected;
        set {
            _selected = value;
            _lit.Target = value ? 1 : 0;
            Animate();
        }
    }

    public HudNavItem() {
        AccessibleRole = AccessibleRole.PageTab;
    }

    protected override bool StepSprings(float dt) => base.StepSprings(dt) | _lit.Step(dt);

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void Draw(Graphics g) {
        var rect = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        float radius = HudTheme.DipF(this, 20);
        float hover = Math.Clamp(Hover.Value, 0, 1);
        if (!_selected && hover > 0.01f) {
            using var path = HudTheme.Rounded(rect, radius);
            using var fill = new SolidBrush(Color.FromArgb((int)(14 * hover), HudTheme.Ink));
            g.FillPath(fill, path);
        }
        DrawFocusRing(g, RectangleF.Inflate(rect, -1, -1), radius);

        float lit = Math.Clamp(_lit.Value, 0, 1);
        // On dark glass the accent is too deep for a thin glyph; lift it.
        Color accent = HudTheme.IsDark ? HudTheme.Lerp(HudTheme.Accent, Color.White, 0.45f) : HudTheme.Accent;
        Color ink = HudTheme.Lerp(HudTheme.Lerp(HudTheme.InkSoft, HudTheme.Ink, hover), accent, lit);
        int labelH = HudTheme.Dip(this, 20);
        int labelTop = Height - labelH - HudTheme.Dip(this, 6);
        if (BigIcons != null && Glyph.Length > 0) {
            TextRenderer.DrawText(g, Glyph, BigIcons, new Rectangle(0, HudTheme.Dip(this, 5), Width, labelTop - HudTheme.Dip(this, 5)), ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        TextRenderer.DrawText(g, Text, HudTheme.Tiny, new Rectangle(0, labelTop, Width, labelH), ink,
            Loc.Flags(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix));
    }
}

/// <summary>A row that opens something: icon, title, a short description and a chevron.</summary>
internal sealed class HudLinkRow : LiquidControl {

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Description { get; set; }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            Nudge();
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private int Lead => HudTheme.Dip(this, 50);
    private int Trail => HudTheme.Dip(this, 26);

    /// <summary>Height the label needs in a row <paramref name="width"/> wide.</summary>
    public int MeasureHeight(int width) => HudTheme.MeasureRowText(Text, Description, width - Lead - Trail);

    protected override void Draw(Graphics g) {
        float size = HudTheme.DipF(this, 36);
        var tile = Scaled(Loc.Mirror(new RectangleF(0, (Height - size) / 2, size, size), Width), 1 - 0.06f * Press.Value, 1 - 0.06f * Press.Value);
        Glass.DrawAccent(g, tile, HudTheme.DipF(this, 11), 0.10f * Math.Clamp(Hover.Value, 0, 1));
        if (HudTheme.Icons is { } icons) {
            TextRenderer.DrawText(g, Glyph, icons, Rectangle.Round(tile), HudTheme.OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        HudTheme.DrawRowText(g, Loc.Mirror(new Rectangle(Lead, 0, Math.Max(0, Width - Lead - Trail), Height), Width), Text, Description);

        float s = HudTheme.DipF(this, 4.5f);
        float dir = Loc.Rtl ? -1 : 1;
        float x = Loc.Rtl ? HudTheme.DipF(this, 10) : Width - HudTheme.DipF(this, 10);
        x += dir * 2 * Math.Clamp(Hover.Value, 0, 1);
        using var pen = new Pen(HudTheme.InkMuted, HudTheme.DipF(this, 1.7f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, [new PointF(x - dir * s, Height / 2f - s), new PointF(x, Height / 2f), new PointF(x - dir * s, Height / 2f + s)]);
        DrawFocusRing(g, new RectangleF(1, 1, Width - 3, Height - 3), HudTheme.DipF(this, 12));
    }
}

/// <summary>One text shortcut: the word you type, what it becomes, and a bin. Click anywhere else to edit.</summary>
internal sealed class HudTextShortcutRow : LiquidControl {

    /// <summary>The preview is the app's own wording, so it reads in the interface's direction.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool InterfaceText { get; set; }

    private readonly string _trigger;
    private readonly string _preview;
    private bool _overDelete;
    private readonly Font _triggerFont;
    private readonly Font _previewFont;

    public event EventHandler? EditRequested;
    public event EventHandler? DeleteRequested;

    public HudTextShortcutRow(string trigger, string preview) {
        _trigger = trigger;
        _preview = preview;
        _triggerFont = FontFor(trigger, FontStyle.Bold);
        _previewFont = FontFor(preview, FontStyle.Regular);
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = trigger + ": " + preview;
    }

    // Shared by every row: the list is rebuilt whenever a shortcut changes.
    private static readonly Dictionary<(bool Arabic, FontStyle Style), Font> Fonts = [];

    private static Font FontFor(string text, FontStyle style) {
        var key = (ArabicFont.HasArabic(text), style);
        return Fonts.TryGetValue(key, out Font? font) ? font : Fonts[key] = HudTheme.ContentFont(10f, text, style);
    }

    /// <summary>Reads in the text's own direction, but always starts beside the word.</summary>
    private TextFormatFlags PreviewFlags(TextFormatFlags flags) {
        // With RightToLeft set, GDI swaps the meaning of Left and Right.
        bool rtl = InterfaceText ? Loc.Rtl : ArabicFont.StartsRightToLeft(_preview) || Loc.Rtl && !_preview.Any(char.IsLetter);
        flags |= rtl ? TextFormatFlags.RightToLeft : 0;
        return Loc.Rtl ? flags | TextFormatFlags.Right : flags;
    }

    private Rectangle DeleteBounds() {
        int size = HudTheme.Dip(this, 36);
        return Loc.Mirror(new Rectangle(Width - size, (Height - size) / 2, size, size), Width);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        _overDelete = DeleteBounds().Contains(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        bool click = Pressed && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
        base.OnMouseUp(e);
        if (click) {
            (DeleteBounds().Contains(e.Location) ? DeleteRequested : EditRequested)?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            EditRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        } else if (e.KeyCode == Keys.Delete) {
            DeleteRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void Draw(Graphics g) {
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        int textW = TextRenderer.MeasureText(g, _trigger, _triggerFont, Size.Empty, flags & ~(TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding)).Width;
        int chipW = Math.Clamp(textW + HudTheme.Dip(this, 28), HudTheme.Dip(this, 64), Math.Max(HudTheme.Dip(this, 64), Width / 2));
        int chipH = HudTheme.Dip(this, 34);
        var chip = Loc.Mirror(new Rectangle(0, (Height - chipH) / 2, chipW, chipH), Width);
        Glass.DrawAccent(g, Scaled(chip, 1 - 0.03f * Press.Value, 1 - 0.05f * Press.Value), chipH / 2f, 0.08f * Math.Clamp(Hover.Value, 0, 1));
        TextRenderer.DrawText(g, _trigger, _triggerFont, Rectangle.Inflate(chip, -HudTheme.Dip(this, 8), 0), HudTheme.OnAccent,
            flags | TextFormatFlags.HorizontalCenter | (ArabicFont.StartsRightToLeft(_trigger) ? TextFormatFlags.RightToLeft : 0));

        int left = chipW + HudTheme.Dip(this, 14);
        var bin = DeleteBounds();
        var text = Loc.Mirror(new Rectangle(left, 0, Math.Max(0, Width - left - bin.Width - HudTheme.Dip(this, 8)), Height), Width);
        TextRenderer.DrawText(g, _preview, _previewFont, text, HudTheme.Ink, PreviewFlags(flags));

        bool hot = _overDelete && Hover.Target > 0;
        if (hot) {
            using var fill = new SolidBrush(Color.FromArgb(30, HudTheme.Negative));
            g.FillEllipse(fill, bin);
        }
        if (HudTheme.Icons is { } icons) {
            TextRenderer.DrawText(g, "\uE74D", icons, bin, hot ? HudTheme.Negative : HudTheme.InkMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        DrawFocusRing(g, new RectangleF(1, 1, Width - 3, Height - 3), HudTheme.DipF(this, 12));
    }
}

/// <summary>The round back arrow beside a page's title.</summary>
internal sealed class HudBackButton : LiquidControl {

    public HudBackButton() {
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = Loc.T("Back");
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void Draw(Graphics g) {
        var disc = Scaled(new RectangleF(1, 1, Width - 3, Height - 3), 1 - 0.08f * Press.Value, 1 - 0.08f * Press.Value);
        Glass.Draw(g, disc, disc.Height / 2, 1.2f + 0.5f * Math.Clamp(Hover.Value, 0, 1));
        float s = HudTheme.DipF(this, 5.5f);
        float dir = Loc.Rtl ? -1 : 1;
        float x = disc.X + disc.Width / 2 - dir * s / 2;
        float y = disc.Y + disc.Height / 2;
        using var pen = new Pen(HudTheme.Ink, HudTheme.DipF(this, 2f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, [new PointF(x + dir * s, y - s), new PointF(x, y), new PointF(x + dir * s, y + s)]);
        DrawFocusRing(g, disc, disc.Height / 2);
    }
}
