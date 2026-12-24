using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EchoType.Ui;

/// <summary>
/// Something other controls sit on: it can paint its own background into a child's graphics,
/// already moved to its own coordinates.
/// </summary>
internal interface IGlassHost {
    void PaintGlass(Graphics g);
}

/// <summary>
/// The liquid glass material. Windows with glass have a wallpaper of soft colour clouds;
/// panels are a translucent tint over it with light caught on the rim. WinForms children are
/// opaque, so each one paints whatever is behind it first (<see cref="PaintBehind"/>).
/// </summary>
internal static class Glass {

    private sealed class Wall : IDisposable {
        public Bitmap? Image;
        public Color[]? Palette;
        public void Dispose() => Image?.Dispose();
    }

    private static readonly ConditionalWeakTable<Form, Wall> Walls = [];

    private static Color A(int alpha, Color c) => Color.FromArgb(Math.Clamp(alpha, 0, 255), c);

    // ── Backdrop ──────────────────────────────────────────────

    /// <summary>Fills <paramref name="control"/> with what is behind it.</summary>
    public static void PaintBehind(Graphics g, Control control) {
        if (control.Parent is IGlassHost host) {
            var state = g.Save();
            g.TranslateTransform(-control.Left, -control.Top);
            host.PaintGlass(g);
            g.Restore(state);
        } else if (control.Parent is { BackColor.A: 0 } clear) {
            // A plain layout panel: look through it.
            var state = g.Save();
            g.TranslateTransform(-control.Left, -control.Top);
            PaintBehind(g, clear);
            g.Restore(state);
        } else {
            g.Clear(Color.FromArgb(255, control.Parent?.BackColor ?? HudTheme.Paper));
        }
    }

    /// <summary>The window's wallpaper, in client coordinates.</summary>
    public static void PaintWallpaper(Graphics g, Form form) {
        Size size = form.ClientSize;
        if (size.Width < 1 || size.Height < 1) {
            return;
        }
        Wall wall = Walls.GetValue(form, f => {
            var created = new Wall();
            f.Disposed += (_, _) => created.Dispose();
            return created;
        });
        if (wall.Image == null || wall.Image.Size != size || !ReferenceEquals(wall.Palette, HudTheme.Palette)) {
            wall.Image?.Dispose();
            wall.Image = Render(size, HudTheme.Palette, HudTheme.Dip(form, 70));
            wall.Palette = HudTheme.Palette;
        }
        var state = g.Save();
        // Exact pixels: with the half-pixel offset used for shapes, the copy's top and left
        // edges would blend with black.
        g.PixelOffsetMode = PixelOffsetMode.None;
        g.SmoothingMode = SmoothingMode.None;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        var visible = Rectangle.Intersect(Rectangle.Ceiling(g.VisibleClipBounds), new Rectangle(Point.Empty, size));
        if (visible.Width > 0 && visible.Height > 0) {
            g.DrawImage(wall.Image, visible, visible, GraphicsUnit.Pixel);
        }
        g.Restore(state);
    }

    // Where each cloud sits, as a share of the window, and how far it reaches.
    private static readonly (float X, float Y, float R)[] CloudSpots = [
        (0.06f, 0.30f, 0.62f), (0.98f, 0.16f, 0.58f), (0.78f, 1.02f, 0.66f), (0.24f, 1.00f, 0.50f),
    ];

    /// <summary>
    /// Clouds blended on a coarse grid, then enlarged with a little dither so dark gradients
    /// don't band. The top edge fades to the page colour to meet the title bar.
    /// </summary>
    internal static Bitmap Render(Size size, Color[] palette, int fadeTop) {
        const int cell = 16;
        int gw = size.Width / cell + 2;
        int gh = size.Height / cell + 2;
        var grid = new float[gw * gh * 3];
        Color page = palette[(int)Role.Paper];
        for (int y = 0; y < gh; y++) {
            for (int x = 0; x < gw; x++) {
                float px = x * cell / (float)size.Width;
                float py = y * cell / (float)size.Height;
                float r = page.R, gr = page.G, b = page.B;
                float top = fadeTop <= 0 ? 1 : Math.Clamp(y * cell / (float)fadeTop, 0, 1);
                for (int i = 0; i < CloudSpots.Length; i++) {
                    var (cx, cy, reach) = CloudSpots[i];
                    float d = MathF.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) / reach;
                    float w = Math.Clamp(1 - d, 0, 1);
                    w = w * w * (3 - 2 * w) * 0.9f * top;
                    Color c = palette[(int)Role.Cloud1 + i];
                    r += (c.R - r) * w;
                    gr += (c.G - gr) * w;
                    b += (c.B - b) * w;
                }
                int at = (y * gw + x) * 3;
                grid[at] = r;
                grid[at + 1] = gr;
                grid[at + 2] = b;
            }
        }

        var bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try {
            IntPtr scan = data.Scan0;
            int stride = data.Stride;
            Parallel.For(0, size.Height, () => new int[size.Width], (y, _, row) => {
                int gy = y / cell;
                float fy = (y % cell) / (float)cell;
                for (int x = 0; x < row.Length; x++) {
                    int gx = x / cell;
                    float fx = (x % cell) / (float)cell;
                    int p = (gy * gw + gx) * 3;
                    int q = p + gw * 3;
                    float dither = Bayer[(y & 3) * 4 + (x & 3)];
                    int argb = 255;
                    for (int k = 0; k < 3; k++) {
                        float a = grid[p + k] + (grid[p + 3 + k] - grid[p + k]) * fx;
                        float c = grid[q + k] + (grid[q + 3 + k] - grid[q + k]) * fx;
                        argb = (argb << 8) | Math.Clamp((int)(a + (c - a) * fy + dither), 0, 255);
                    }
                    row[x] = argb;
                }
                Marshal.Copy(row, 0, scan + y * stride, row.Length);
                return row;
            }, _ => { });
        } finally {
            bitmap.UnlockBits(data);
        }
        return bitmap;
    }

    private static readonly float[] Bayer =
        new[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }.Select(v => (v + 0.5f) / 16f).ToArray();

    // ── Material ──────────────────────────────────────────────

    /// <summary>
    /// A sheet of glass. <paramref name="strength"/> 1 is a card; higher is brighter and more
    /// solid (thumbs, the selected page).
    /// </summary>
    public static void Draw(Graphics g, RectangleF r, float radius, float strength = 1f) {
        if (r.Width < 2 || r.Height < 2) {
            return;
        }
        int alpha = HudTheme.IsDark ? (int)(19 * strength) : (int)(Math.Min(1f, 0.56f * strength) * 255);
        using var path = HudTheme.Rounded(r, radius);
        using (var fill = new SolidBrush(A(alpha, Color.White))) {
            g.FillPath(fill, path);
        }
        Rim(g, r, radius, 1f);
    }

    /// <summary>Light caught on the edge: bright at the top left, faint in between, a glint at the bottom right.</summary>
    public static void Rim(Graphics g, RectangleF r, float radius, float strength) {
        if (r.Width < 2 || r.Height < 2) {
            return;
        }
        bool dark = HudTheme.IsDark;
        if (!dark) {
            using var outline = HudTheme.Rounded(r, radius);
            using var line = new Pen(A((int)(20 * strength), HudTheme.Ink), 1f);
            g.DrawPath(line, outline);
        }
        var inner = dark ? r : RectangleF.Inflate(r, -1, -1);
        if (inner.Width < 2 || inner.Height < 2) {
            return;
        }
        using var path = HudTheme.Rounded(inner, Math.Max(1, radius - (dark ? 0 : 1)));
        // A diagonal that follows the shape: long cards would otherwise be lit only at the corner.
        using var brush = new LinearGradientBrush(
            new PointF(inner.Left, inner.Top - 1), new PointF(inner.Left + inner.Height * 0.5f, inner.Bottom + 1), Color.White, Color.White) {
            WrapMode = WrapMode.TileFlipXY,
            InterpolationColors = new ColorBlend {
                Colors = dark
                    ? [A((int)(92 * strength), Color.White), A((int)(26 * strength), Color.White), A((int)(54 * strength), Color.White)]
                    : [A((int)(255 * strength), Color.White), A((int)(120 * strength), Color.White), A((int)(220 * strength), Color.White)],
                Positions = [0f, 0.5f, 1f],
            },
        };
        using var pen = new Pen(brush, 1f);
        g.DrawPath(pen, path);
    }

    /// <summary>A soft shadow around (never under) a sheet of glass.</summary>
    public static void Shadow(Graphics g, RectangleF r, float radius, float dip) {
        var clip = g.VisibleClipBounds;
        if (RectangleF.Inflate(r, -radius, 0).Contains(clip) || !RectangleF.Inflate(r, 10 * dip, 12 * dip).IntersectsWith(clip)) {
            return;
        }
        int rings = Math.Max(4, (int)(7 * dip));
        float peak = HudTheme.IsDark ? 26 : 9;
        for (int i = 1; i <= rings; i++) {
            var ring = RectangleF.Inflate(r, i, i);
            ring.Offset(0, 1.5f * dip);
            float fade = 1 - i / (rings + 1f);
            using var path = HudTheme.Rounded(ring, radius + i);
            using var pen = new Pen(A((int)(peak * fade * fade), Color.Black), 1.6f);
            g.DrawPath(pen, path);
        }
    }

    /// <summary>The accent material: a gradient with a soft sheen on the top half.</summary>
    public static void DrawAccent(Graphics g, RectangleF r, float radius, float light = 0, float opacity = 1) {
        if (r.Width < 2 || r.Height < 2) {
            return;
        }
        int alpha = (int)(255 * opacity);
        Color from = A(alpha, HudTheme.Lerp(HudTheme.Accent, Color.White, light));
        Color to = A(alpha, HudTheme.Lerp(HudTheme.Accent2, Color.White, light));
        using var path = HudTheme.Rounded(r, radius);
        using (var fill = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), from, to, 20f)) {
            g.FillPath(fill, path);
        }
        var inner = RectangleF.Inflate(r, -0.5f, -0.5f);
        using var rim = HudTheme.Rounded(inner, Math.Max(1, radius - 0.5f));
        using var shine = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), A((int)(120 * opacity), Color.White), A((int)(18 * opacity), Color.White), 90f);
        using var pen = new Pen(shine, 1f);
        g.DrawPath(pen, rim);
    }

    /// <summary>A spot of light under the pointer, clipped to <paramref name="shape"/>.</summary>
    public static void Glow(Graphics g, GraphicsPath shape, PointF at, float radius, Color color, int alpha) {
        if (alpha <= 0 || radius < 1) {
            return;
        }
        using var spot = new GraphicsPath();
        spot.AddEllipse(at.X - radius, at.Y - radius, radius * 2, radius * 2);
        using var brush = new PathGradientBrush(spot) {
            CenterPoint = at,
            CenterColor = A(alpha, color),
            SurroundColors = [A(0, color)],
        };
        var state = g.Save();
        g.SetClip(shape, CombineMode.Intersect);
        g.FillPath(brush, spot);
        g.Restore(state);
    }
}

/// <summary>A see-through panel: shows what is behind it plus whatever <see cref="Decorate"/> draws.</summary>
internal class GlassPanel : Panel, IGlassHost {

    /// <summary>Drawn between the backdrop and the children, in this panel's coordinates.</summary>
    public event Action<Graphics>? Decorate;

    public GlassPanel() {
        SetStyle(ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
    }

    public virtual void PaintGlass(Graphics g) {
        Glass.PaintBehind(g, this);
        Decorate?.Invoke(g);
    }

    protected override void OnPaintBackground(PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        PaintGlass(e.Graphics);
    }
}
