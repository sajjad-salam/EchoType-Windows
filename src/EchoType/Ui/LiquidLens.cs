using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EchoType.Ui;

/// <summary>
/// The Liquid Glass pill's material: what is on screen behind it, blurred and bent at the
/// rounded edge the way a thick piece of glass bends light, then tinted and lit.
/// The screen is copied once, just before the pill appears; nothing is stored or sent anywhere.
/// </summary>
internal sealed class LiquidLens : IDisposable {

    private const int Shrink = 3;

    private readonly int[] _pixels;
    private readonly int _width;
    private readonly int _height;
    private Bitmap? _image;
    private int[] _row = [];

    /// <summary>The part of the screen that was copied, in screen pixels.</summary>
    public Rectangle Area { get; }

    /// <summary>Where the pill's window is now, so the glass shows the right spot while it moves.</summary>
    public Point WindowOrigin { get; set; }

    private LiquidLens(Rectangle area, int[] pixels, int width, int height) {
        Area = area;
        _pixels = pixels;
        _width = width;
        _height = height;
    }

    /// <summary>Copies and blurs <paramref name="area"/>; null when Windows won't allow it (e.g. a secure screen).</summary>
    public static LiquidLens? Capture(Rectangle area) {
        try {
            int w = Math.Max(2, area.Width / Shrink);
            int h = Math.Max(2, area.Height / Shrink);
            using var full = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(full)) {
                g.CopyFromScreen(area.Location, Point.Empty, area.Size);
            }
            using var small = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(small)) {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(full, new Rectangle(0, 0, w, h));
            }
            var pixels = new int[w * h];
            var data = small.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            small.UnlockBits(data);
            // Two box passes look close to a real blur and cost next to nothing at this size.
            var scratch = new int[pixels.Length];
            for (int pass = 0; pass < 2; pass++) {
                Blur(pixels, scratch, w, h, 1, w, 2);
                Blur(scratch, pixels, h, w, w, 1, 2);
            }
            return new LiquidLens(area, pixels, w, h);
        } catch (Exception ex) {
            Log.Write("hud: no backdrop for the glass: " + ex.Message);
            return null;
        }
    }

    /// <summary>One box blur along lines of <paramref name="length"/> pixels spaced <paramref name="step"/> apart.</summary>
    private static void Blur(int[] from, int[] to, int length, int lines, int step, int lineStep, int radius) {
        int count = radius * 2 + 1;
        for (int line = 0; line < lines; line++) {
            int start = line * lineStep;
            int r = 0, g = 0, b = 0;
            for (int i = -radius; i <= radius; i++) {
                int c = from[start + Math.Clamp(i, 0, length - 1) * step];
                r += c >> 16 & 255;
                g += c >> 8 & 255;
                b += c & 255;
            }
            for (int i = 0; i < length; i++) {
                to[start + i * step] = r / count << 16 | g / count << 8 | b / count;
                int add = from[start + Math.Min(length - 1, i + radius + 1) * step];
                int drop = from[start + Math.Max(0, i - radius) * step];
                r += (add >> 16 & 255) - (drop >> 16 & 255);
                g += (add >> 8 & 255) - (drop >> 8 & 255);
                b += (add & 255) - (drop & 255);
            }
        }
    }

    public void Draw(Graphics g, RectangleF pill, float radius, HudPalette p, float scale) {
        var box = Rectangle.Ceiling(RectangleF.Inflate(pill, 1, 1));
        if (box.Width < 4 || box.Height < 4) {
            return;
        }
        if (_image == null || _image.Size != box.Size) {
            _image?.Dispose();
            _image = new Bitmap(box.Width, box.Height, PixelFormat.Format32bppArgb);
            _row = new int[box.Width];
        }
        radius = Math.Min(radius, Math.Min(pill.Width, pill.Height) / 2);
        float cx = pill.X + pill.Width / 2 - box.X;
        float cy = pill.Y + pill.Height / 2 - box.Y;
        float hw = pill.Width / 2 - radius;
        float hh = pill.Height / 2 - radius;
        float bezel = Math.Min(16 * scale, pill.Height * 0.42f);
        float originX = WindowOrigin.X + box.X - Area.X;
        float originY = WindowOrigin.Y + box.Y - Area.Y;
        bool light = p.Text.R < 128;

        var data = _image.LockBits(new Rectangle(Point.Empty, box.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try {
            for (int y = 0; y < box.Height; y++) {
                float along = Math.Clamp((y + 0.5f - (pill.Y - box.Y)) / pill.Height, 0, 1);
                float tint = (p.FillTop.A + (p.FillBottom.A - p.FillTop.A) * along) / 255f;
                float tr = p.FillTop.R + (p.FillBottom.R - p.FillTop.R) * along;
                float tg = p.FillTop.G + (p.FillBottom.G - p.FillTop.G) * along;
                float tb = p.FillTop.B + (p.FillBottom.B - p.FillTop.B) * along;
                for (int x = 0; x < box.Width; x++) {
                    // Distance in from the rounded edge, and which way the edge faces.
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float qx = MathF.Abs(dx) - hw;
                    float qy = MathF.Abs(dy) - hh;
                    float ox = Math.Max(qx, 0);
                    float oy = Math.Max(qy, 0);
                    float corner = MathF.Sqrt(ox * ox + oy * oy);
                    float inside = radius - corner - Math.Min(Math.Max(qx, qy), 0);
                    float cover = Math.Clamp(inside + 0.5f, 0, 1);
                    if (cover <= 0) {
                        _row[x] = 0;
                        continue;
                    }
                    float nx, ny;
                    if (corner > 0.001f) {
                        nx = ox / corner * MathF.Sign(dx);
                        ny = oy / corner * MathF.Sign(dy);
                    } else if (qx > qy) {
                        (nx, ny) = (MathF.Sign(dx), 0);
                    } else {
                        (nx, ny) = (0, MathF.Sign(dy));
                    }

                    // The bezel curves away: the closer to the rim, the further in the light comes from.
                    float t = Math.Clamp(1 - inside / bezel, 0, 1);
                    float bend = t * t * bezel * 1.7f;
                    float sx = originX + x - nx * bend;
                    float sy = originY + y - ny * bend;
                    // Colours split very slightly at the rim.
                    float split = t * t * 1.6f * scale;
                    Sample(sx - nx * split, sy - ny * split, out float r, out _, out _);
                    Sample(sx, sy, out _, out float gr, out _);
                    Sample(sx + nx * split, sy + ny * split, out _, out _, out float b);

                    // Livelier colour behind the tint, as real glass has.
                    float grey = 0.3f * r + 0.59f * gr + 0.11f * b;
                    r = grey + (r - grey) * 1.35f;
                    gr = grey + (gr - grey) * 1.35f;
                    b = grey + (b - grey) * 1.35f;
                    r += (tr - r) * tint;
                    gr += (tg - gr) * tint;
                    b += (tb - b) * tint;

                    // Light from the top left: a bright rim there, a softer one opposite.
                    float facing = -(nx * 0.45f + ny * 0.89f);
                    float rim = Math.Clamp(1 - MathF.Abs(inside - 0.9f * scale) / (1.1f * scale), 0, 1);
                    float shine = rim * (0.22f + 0.62f * Math.Max(0, facing) + 0.34f * Math.Max(0, -facing))
                        + t * t * t * (light ? 0.24f : 0.12f) * Math.Max(0, facing);
                    if (light) {
                        // White on white disappears; a faint dark line keeps the edge readable.
                        float line = Math.Clamp(1 - inside / (0.9f * scale), 0, 1) * 0.12f;
                        r *= 1 - line;
                        gr *= 1 - line;
                        b *= 1 - line;
                    }
                    shine = Math.Min(shine, 1);
                    r += (255 - r) * shine;
                    gr += (255 - gr) * shine;
                    b += (255 - b) * shine;
                    _row[x] = (int)(cover * 255) << 24 | Byte(r) << 16 | Byte(gr) << 8 | Byte(b);
                }
                Marshal.Copy(_row, 0, data.Scan0 + y * data.Stride, box.Width);
            }
        } finally {
            _image.UnlockBits(data);
        }
        var state = g.Save();
        g.PixelOffsetMode = PixelOffsetMode.None;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImage(_image, box, new Rectangle(Point.Empty, box.Size), GraphicsUnit.Pixel);
        g.Restore(state);
    }

    private static int Byte(float v) => Math.Clamp((int)v, 0, 255);

    /// <summary>Bilinear read of the blurred copy at a full-size position.</summary>
    private void Sample(float x, float y, out float r, out float g, out float b) {
        x = Math.Clamp(x / Shrink - 0.5f, 0, _width - 1.001f);
        y = Math.Clamp(y / Shrink - 0.5f, 0, _height - 1.001f);
        int ix = (int)x;
        int iy = (int)y;
        float fx = x - ix;
        float fy = y - iy;
        int at = iy * _width + ix;
        int c00 = _pixels[at], c10 = _pixels[at + 1], c01 = _pixels[at + _width], c11 = _pixels[at + _width + 1];
        float w00 = (1 - fx) * (1 - fy), w10 = fx * (1 - fy), w01 = (1 - fx) * fy, w11 = fx * fy;
        r = (c00 >> 16 & 255) * w00 + (c10 >> 16 & 255) * w10 + (c01 >> 16 & 255) * w01 + (c11 >> 16 & 255) * w11;
        g = (c00 >> 8 & 255) * w00 + (c10 >> 8 & 255) * w10 + (c01 >> 8 & 255) * w01 + (c11 >> 8 & 255) * w11;
        b = (c00 & 255) * w00 + (c10 & 255) * w10 + (c01 & 255) * w01 + (c11 & 255) * w11;
    }

    public void Dispose() => _image?.Dispose();
}
