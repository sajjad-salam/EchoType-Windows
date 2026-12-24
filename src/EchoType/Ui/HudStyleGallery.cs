using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace EchoType.Ui;

/// <summary>
/// The Listening pill picker: one animated tile per <see cref="HudStyle"/>, each drawing the
/// real pill (same renderer as the HUD) with a made-up voice, in the dark or light tone.
/// Click a tile to choose it.
/// </summary>
internal sealed class HudStyleGallery : Control {

    public const int Columns = 2;
    public const int TileHeightDip = 104;
    public const int GapDip = 12;

    /// <summary>Height in dips the gallery needs for every style.</summary>
    public static int HeightDip {
        get {
            int rows = (HudLooks.All.Length + Columns - 1) / Columns;
            return rows * TileHeightDip + (rows - 1) * GapDip + 12;
        }
    }

    private readonly System.Windows.Forms.Timer _tick;
    private readonly float[] _bars = new float[32];
    private float _smoothed;
    private float _time;
    private int _hover = -1;
    private HudStyle _selected = HudStyle.Classic;
    private bool _light;
    private Font? _miniFont;
    private float _miniFontScale;
    private readonly Font _nameFont = HudTheme.Font(9.5f, FontStyle.Bold);

    public event Action<HudStyle>? StyleChosen;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public HudStyle Selected {
        get => _selected;
        set {
            if (_selected != value) {
                _selected = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Light {
        get => _light;
        set {
            if (_light != value) {
                _light = value;
                Invalidate();
            }
        }
    }

    public HudStyleGallery() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint
            | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        _tick = new System.Windows.Forms.Timer { Interval = 33 };
        _tick.Tick += (_, _) => Step();
        _tick.Start();
    }

    private void Step() {
        // Only animate while the Settings page is actually on screen.
        if (!Visible || !IsHandleCreated || FindForm() is not { Visible: true, WindowState: not FormWindowState.Minimized }) {
            return;
        }
        _time += 0.033f;
        float words = MathF.Max(0, MathF.Sin(_time * 2.1f) + 0.3f);
        float syllables = 0.55f + 0.45f * MathF.Abs(MathF.Sin(_time * 9f));
        HudTheme.StepWave(_bars, ref _smoothed, Math.Clamp(words * syllables * 0.85f, 0, 1), _time);
        Invalidate();
    }

    private Rectangle TileRect(int index) {
        int gap = HudTheme.Dip(this, GapDip);
        int w = (Width - gap * (Columns - 1)) / Columns;
        int h = HudTheme.Dip(this, TileHeightDip);
        int col = index % Columns;
        int row = index / Columns;
        var r = new Rectangle(col * (w + gap), HudTheme.Dip(this, 6) + row * (h + gap), w, h);
        return Loc.Mirror(r, Width);
    }

    private int HitTest(Point p) {
        for (int i = 0; i < HudLooks.All.Length; i++) {
            if (TileRect(i).Contains(p)) {
                return i;
            }
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        int hit = HitTest(e.Location);
        if (hit != _hover) {
            _hover = hit;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e) {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e) {
        base.OnMouseClick(e);
        int hit = HitTest(e.Location);
        if (hit >= 0) {
            Focus();
            Choose(HudLooks.All[hit]);
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        int i = Array.IndexOf(HudLooks.All, _selected);
        int step = e.KeyCode switch {
            Keys.Right => Loc.Rtl ? -1 : 1,
            Keys.Left => Loc.Rtl ? 1 : -1,
            Keys.Down => Columns,
            Keys.Up => -Columns,
            _ => 0,
        };
        if (step != 0) {
            int next = Math.Clamp(i + step, 0, HudLooks.All.Length - 1);
            if (next != i) {
                Choose(HudLooks.All[next]);
            }
            e.Handled = true;
        }
    }

    protected override void OnGotFocus(EventArgs e) {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e) {
        base.OnLostFocus(e);
        Invalidate();
    }

    private void Choose(HudStyle style) {
        Selected = style;
        StyleChosen?.Invoke(style);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        HudTheme.Prepare(g);
        Glass.PaintBehind(g, this);
        float dpi = HudTheme.DipF(this, 1f);
        for (int i = 0; i < HudLooks.All.Length; i++) {
            DrawTile(g, i, TileRect(i), dpi);
        }
    }

    private void DrawTile(Graphics g, int index, Rectangle tile, float dpi) {
        HudStyle style = HudLooks.All[index];
        bool selected = style == _selected;
        bool hover = index == _hover;
        float radius = 14 * dpi;

        // A small "desktop" behind the pill, dark or light like the tone.
        using (var path = HudTheme.Rounded(new RectangleF(tile.X + 0.5f, tile.Y + 0.5f, tile.Width - 1, tile.Height - 1), radius)) {
            // Liquid glass needs something colourful behind it to show what it does.
            bool vivid = style == HudStyle.Liquid;
            Color top = vivid ? HudTheme.Lerp(HudTheme.Accent, Color.White, _light ? 0.62f : 0.1f) : _light ? Color.FromArgb(236, 240, 246) : Color.FromArgb(40, 44, 56);
            Color bottom = vivid ? HudTheme.Lerp(HudTheme.Accent2, _light ? Color.White : Color.Black, _light ? 0.5f : 0.45f) : _light ? Color.FromArgb(214, 221, 232) : Color.FromArgb(18, 20, 26);
            using (var fill = new LinearGradientBrush(new RectangleF(tile.X, tile.Y - 1, tile.Width, tile.Height + 2), top, bottom, 60f)) {
                g.FillPath(fill, path);
            }
            Color ring = selected ? HudTheme.Accent : hover ? HudTheme.HairlineStrong : HudTheme.Hairline;
            using var pen = new Pen(ring, selected ? 2f * dpi : 1f);
            g.DrawPath(pen, path);
            if (selected && Focused) {
                using var focus = new Pen(Color.FromArgb(70, HudTheme.Accent), 4f * dpi);
                g.DrawPath(focus, path);
            }
        }

        // The pill itself, scaled to fit the tile.
        HudShape shape = HudLooks.Shape(style);
        HudPalette pal = HudLooks.Palette(style, _light);
        float scale = Math.Min((tile.Width - 36 * dpi) / shape.WidthDip, 0.8f * dpi);
        scale = Math.Min(scale, (tile.Height - 44 * dpi) / shape.HeightDip);
        int pw = (int)(shape.WidthDip * scale);
        int ph = (int)(shape.HeightDip * scale);
        var pill = new Rectangle(tile.X + (tile.Width - pw) / 2, tile.Y + (int)(12 * dpi) + (int)((tile.Height - 40 * dpi - ph) / 2), pw, ph);
        float r = HudLooks.Radius(shape, pill, scale);
        var clip = g.Clip;
        using (var tileClip = HudTheme.Rounded(new RectangleF(tile.X, tile.Y, tile.Width, tile.Height), radius)) {
            g.SetClip(tileClip, CombineMode.Intersect);
            HudLooks.DrawSurface(g, pill, r, style, pal, _smoothed, scale);
            HudLooks.DrawListening(g, pill, style, pal, _bars, _smoothed, _time, scale, Loc.T("Listening"), MiniFont(scale / dpi), Loc.Rtl);
            HudLooks.DrawCloseButton(g, HudLooks.CloseRect(pill, ph, scale, Loc.Rtl), pal, false, false, scale);
        }
        g.Clip = clip;

        // Name and a check on the chosen one.
        var nameRect = new Rectangle(tile.X + (int)(14 * dpi), tile.Bottom - (int)(28 * dpi), tile.Width - (int)(28 * dpi), (int)(20 * dpi));
        Color nameColor = _light ? Color.FromArgb(17, 17, 17) : Color.FromArgb(236, 240, 244);
        TextRenderer.DrawText(g, HudLooks.Name(style), _nameFont, nameRect, nameColor,
            Loc.Flags(TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis));
        if (selected) {
            float d = 18 * dpi;
            var badge = new RectangleF(0, nameRect.Top + (nameRect.Height - d) / 2f, d, d);
            badge.X = Loc.Rtl ? tile.X + 12 * dpi : tile.Right - 12 * dpi - d;
            using (var b = new SolidBrush(HudTheme.Accent)) {
                g.FillEllipse(b, badge);
            }
            using var tick = new Pen(HudTheme.OnAccent, 1.8f * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(tick, [
                new PointF(badge.X + d * 0.28f, badge.Y + d * 0.52f),
                new PointF(badge.X + d * 0.44f, badge.Y + d * 0.68f),
                new PointF(badge.X + d * 0.73f, badge.Y + d * 0.36f),
            ]);
        }
    }

    /// <summary>The HUD's 11.5pt label font, shrunk by the tile's scale.</summary>
    private Font MiniFont(float relative) {
        relative = MathF.Round(relative * 20) / 20f;
        if (_miniFont == null || Math.Abs(_miniFontScale - relative) > 0.001f) {
            _miniFont?.Dispose();
            _miniFont = HudTheme.Font(Math.Max(5f, 11.5f * relative), FontStyle.Bold);
            _miniFontScale = relative;
        }
        return _miniFont;
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            _tick.Stop();
            _tick.Dispose();
            _miniFont?.Dispose();
            _nameFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
