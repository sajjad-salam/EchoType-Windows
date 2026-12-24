using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace EchoType.Ui;

/// <summary>Shape and wave of the pill that slides up while you dictate.</summary>
internal enum HudStyle {
    Classic,
    Aurora,
    Glass,
    Neon,
    Minimal,
    Dots,
    Liquid,
}

/// <summary>Dark, light, whatever Windows uses for apps, or the app's own theme.</summary>
internal enum HudTone {
    Dark,
    Light,
    System,
    Theme,
}

internal enum HudWave {
    Bars,
    Curve,
    Lines,
    Dots,
}

/// <param name="RadiusDip">Corner radius; -1 makes a capsule (radius = half the height).</param>
internal sealed record HudShape(int WidthDip, int HeightDip, int RadiusDip, bool Label, HudWave Wave, int WaveWidthDip);

/// <summary>Every colour one style needs in one tone.</summary>
internal sealed record HudPalette(
    Color FillTop,
    Color FillBottom,
    Color Border,
    Color Text,
    Color Muted,
    Color Dot,
    Color[] Wave,
    Color WaveDim,
    Color Track,
    Color ProgressFrom,
    Color ProgressTo,
    Color Done,
    Color CloseFill,
    Color CloseRing,
    Color CloseGlyph,
    Color Highlight,
    Color Glow,
    int ShadowAlpha);

/// <summary>
/// Draws the Listening pill (surface, dot, label, wave, ✕) for every <see cref="HudStyle"/>
/// in a dark or light tone. Shared by the real HUD (<see cref="StatusOverlay"/>) and the
/// picker in the EchoType window, so what you pick is exactly what slides up.
/// All sizes are in dips and multiplied by <c>scale</c> (pixels per dip).
/// </summary>
internal static class HudLooks {

    public const int CloseSizeDip = 28;

    public static readonly HudStyle[] All = [HudStyle.Liquid, .. Enum.GetValues<HudStyle>().Where(s => s != HudStyle.Liquid)];

    public static string Id(HudStyle style) => style.ToString().ToLowerInvariant();

    public static HudStyle ParseStyle(string? id) =>
        Enum.TryParse(id, ignoreCase: true, out HudStyle s) && Enum.IsDefined(s) ? s : HudStyle.Classic;

    public static HudTone ParseTone(string? id) =>
        Enum.TryParse(id, ignoreCase: true, out HudTone t) && Enum.IsDefined(t) ? t : HudTone.Dark;

    public static string Name(HudStyle style) => style switch {
        HudStyle.Liquid => Loc.T("Liquid Glass"),
        HudStyle.Aurora => Loc.T("Aurora"),
        HudStyle.Glass => Loc.T("Glass"),
        HudStyle.Neon => Loc.T("Neon"),
        HudStyle.Minimal => Loc.T("Minimal"),
        HudStyle.Dots => Loc.T("Dots"),
        _ => Loc.T("Classic"),
    };

    /// <summary>True when Windows apps use the light theme (Settings → Personalization → Colors).</summary>
    public static bool SystemUsesLight() {
        try {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v != 0;
        } catch {
            return false;
        }
    }

    public static bool IsLight(HudTone tone) => tone switch {
        HudTone.Light => true,
        HudTone.System => SystemUsesLight(),
        HudTone.Theme => !HudTheme.IsDark,
        _ => false,
    };

    public static HudShape Shape(HudStyle style) => style switch {
        HudStyle.Liquid => new HudShape(388, 60, -1, true, HudWave.Bars, 172),
        HudStyle.Aurora => new HudShape(404, 62, 22, true, HudWave.Bars, 180),
        HudStyle.Glass => new HudShape(384, 58, -1, true, HudWave.Curve, 172),
        HudStyle.Neon => new HudShape(404, 62, 16, true, HudWave.Lines, 184),
        HudStyle.Minimal => new HudShape(232, 46, -1, false, HudWave.Bars, 0),
        HudStyle.Dots => new HudShape(372, 58, -1, true, HudWave.Dots, 170),
        _ => new HudShape(392, 62, 18, true, HudWave.Bars, 172),
    };

    public static float Radius(HudShape shape, RectangleF pill, float scale) =>
        shape.RadiusDip < 0 ? Math.Min(pill.Height / 2f, 30f * scale) : shape.RadiusDip * scale;

    // ── Palettes ───────────────────────────────────────────────

    private static Color C(int r, int g, int b, int a = 255) => Color.FromArgb(a, r, g, b);

    public static HudPalette Palette(HudStyle style, bool light) => (style, light) switch {
        // Coloured by the app theme; the fill is only the tint over the refracted screen.
        (HudStyle.Liquid, false) => new HudPalette(
            C(30, 32, 40, 150), C(16, 17, 24, 170), C(255, 255, 255, 90),
            C(250, 251, 253), C(206, 210, 220), C(255, 92, 92),
            [Color.White, HudTheme.Lerp(HudTheme.Accent, Color.White, 0.55f), HudTheme.Lerp(HudTheme.Accent2, Color.White, 0.45f)], C(255, 255, 255, 80),
            C(255, 255, 255, 48), HudTheme.Lerp(HudTheme.Accent, Color.White, 0.35f), HudTheme.Lerp(HudTheme.Accent2, Color.White, 0.55f), C(110, 231, 180),
            C(255, 255, 255, 34), C(255, 255, 255, 60), C(244, 246, 250),
            C(255, 255, 255, 44), HudTheme.Accent, 9),
        (HudStyle.Liquid, true) => new HudPalette(
            C(255, 255, 255, 150), C(244, 247, 252, 175), C(255, 255, 255, 235),
            C(18, 20, 28), C(70, 76, 90), C(225, 40, 40),
            [HudTheme.IsDark ? C(17, 17, 17) : HudTheme.Accent, HudTheme.IsDark ? C(70, 70, 80) : HudTheme.Accent2], C(20, 24, 40, 60),
            C(15, 23, 42, 34), HudTheme.Accent, HudTheme.Accent2, C(17, 122, 56),
            C(15, 23, 42, 20), C(15, 23, 42, 30), C(40, 44, 56),
            C(255, 255, 255, 120), HudTheme.Accent, 8),

        (HudStyle.Aurora, false) => new HudPalette(
            C(22, 20, 38, 248), C(12, 12, 22, 248), C(255, 255, 255, 30),
            C(240, 238, 255), C(160, 156, 190), C(244, 114, 182),
            [C(167, 139, 250), C(96, 165, 250), C(94, 234, 212)], C(150, 140, 200, 70),
            C(255, 255, 255, 30), C(167, 139, 250), C(94, 234, 212), C(110, 231, 180),
            C(255, 255, 255, 22), C(255, 255, 255, 46), C(226, 224, 245),
            C(255, 255, 255, 18), C(139, 92, 246), 18),
        (HudStyle.Aurora, true) => new HudPalette(
            C(255, 255, 255, 250), C(245, 242, 255, 250), C(124, 58, 237, 40),
            C(30, 27, 55), C(110, 105, 140), C(219, 39, 119),
            [C(124, 58, 237), C(37, 99, 235), C(13, 148, 136)], C(124, 110, 180, 60),
            C(124, 58, 237, 24), C(124, 58, 237), C(13, 148, 136), C(22, 163, 74),
            C(124, 58, 237, 14), C(124, 58, 237, 50), C(60, 50, 100),
            C(255, 255, 255, 0), C(139, 92, 246), 12),

        (HudStyle.Glass, false) => new HudPalette(
            C(40, 44, 56, 205), C(16, 18, 26, 215), C(255, 255, 255, 64),
            C(246, 248, 252), C(170, 178, 192), C(255, 107, 107),
            [C(125, 211, 252), C(255, 255, 255)], C(200, 210, 230, 70),
            C(255, 255, 255, 34), C(125, 211, 252), C(255, 255, 255), C(110, 231, 180),
            C(255, 255, 255, 26), C(255, 255, 255, 60), C(236, 240, 246),
            C(255, 255, 255, 46), C(125, 211, 252), 14),
        (HudStyle.Glass, true) => new HudPalette(
            C(255, 255, 255, 228), C(236, 242, 250, 222), C(255, 255, 255, 200),
            C(20, 28, 40), C(96, 108, 124), C(239, 68, 68),
            [C(14, 165, 233), C(59, 130, 246)], C(100, 116, 139, 60),
            C(15, 23, 42, 22), C(14, 165, 233), C(59, 130, 246), C(22, 163, 74),
            C(15, 23, 42, 12), C(15, 23, 42, 40), C(40, 50, 64),
            C(255, 255, 255, 160), C(56, 189, 248), 12),

        (HudStyle.Neon, false) => new HudPalette(
            C(10, 10, 18, 250), C(6, 6, 12, 250), C(34, 211, 238, 120),
            C(236, 254, 255), C(140, 160, 175), C(244, 63, 94),
            [C(34, 211, 238), C(232, 121, 249), C(129, 140, 248)], C(34, 211, 238, 50),
            C(34, 211, 238, 30), C(34, 211, 238), C(232, 121, 249), C(74, 222, 128),
            C(34, 211, 238, 18), C(34, 211, 238, 90), C(207, 250, 254),
            C(255, 255, 255, 0), C(34, 211, 238), 20),
        (HudStyle.Neon, true) => new HudPalette(
            C(250, 252, 255, 250), C(240, 246, 255, 250), C(8, 145, 178, 110),
            C(12, 30, 44), C(80, 100, 120), C(225, 29, 72),
            [C(8, 145, 178), C(192, 38, 211), C(79, 70, 229)], C(8, 145, 178, 50),
            C(8, 145, 178, 26), C(8, 145, 178), C(192, 38, 211), C(22, 163, 74),
            C(8, 145, 178, 14), C(8, 145, 178, 70), C(12, 60, 80),
            C(255, 255, 255, 0), C(8, 145, 178), 12),

        (HudStyle.Minimal, false) => new HudPalette(
            C(20, 21, 24, 250), C(20, 21, 24, 250), C(255, 255, 255, 28),
            C(236, 240, 244), C(148, 156, 168), C(52, 211, 153),
            [C(110, 231, 183)], C(200, 210, 220, 60),
            C(255, 255, 255, 30), C(96, 165, 250), C(110, 231, 183), C(110, 231, 183),
            C(255, 255, 255, 20), C(255, 255, 255, 40), C(220, 224, 230),
            C(255, 255, 255, 0), C(52, 211, 153), 16),
        (HudStyle.Minimal, true) => new HudPalette(
            C(255, 255, 255, 252), C(255, 255, 255, 252), C(15, 23, 42, 26),
            C(17, 17, 17), C(110, 110, 116), C(16, 185, 129),
            [C(17, 17, 17)], C(17, 17, 17, 40),
            C(15, 23, 42, 20), C(37, 99, 235), C(16, 185, 129), C(22, 163, 74),
            C(15, 23, 42, 10), C(15, 23, 42, 34), C(40, 40, 44),
            C(255, 255, 255, 0), C(16, 185, 129), 12),

        (HudStyle.Dots, false) => new HudPalette(
            C(24, 20, 18, 250), C(16, 13, 12, 250), C(255, 255, 255, 30),
            C(250, 244, 238), C(176, 164, 152), C(251, 113, 133),
            [C(251, 146, 60), C(251, 191, 36), C(253, 224, 71)], C(255, 230, 210, 34),
            C(255, 255, 255, 30), C(251, 146, 60), C(251, 191, 36), C(163, 230, 53),
            C(255, 255, 255, 22), C(255, 255, 255, 46), C(240, 230, 220),
            C(255, 255, 255, 0), C(251, 146, 60), 18),
        (HudStyle.Dots, true) => new HudPalette(
            C(255, 252, 248, 252), C(255, 246, 238, 252), C(234, 88, 12, 40),
            C(40, 24, 12), C(130, 110, 96), C(225, 29, 72),
            [C(234, 88, 12), C(217, 119, 6), C(202, 138, 4)], C(120, 80, 50, 34),
            C(234, 88, 12, 22), C(234, 88, 12), C(217, 119, 6), C(22, 163, 74),
            C(234, 88, 12, 12), C(234, 88, 12, 50), C(90, 50, 20),
            C(255, 255, 255, 0), C(234, 88, 12), 12),

        (_, true) => new HudPalette(
            C(255, 255, 255, 252), C(250, 250, 250, 252), C(15, 23, 42, 30),
            C(17, 17, 17), C(110, 110, 116), C(239, 68, 68),
            [C(17, 17, 17)], C(17, 17, 17, 40),
            C(15, 23, 42, 22), C(37, 99, 235), C(13, 148, 136), C(22, 163, 74),
            C(15, 23, 42, 10), C(15, 23, 42, 34), C(40, 40, 44),
            C(255, 255, 255, 0), C(239, 68, 68), 12),
        _ => new HudPalette(
            HudTheme.Pill, HudTheme.Pill, HudTheme.Border,
            HudTheme.Body, HudTheme.Muted, HudTheme.ListenDot,
            [Color.White], C(210, 220, 224, 70),
            C(255, 255, 255, 34), HudTheme.Blue, HudTheme.Teal, HudTheme.Mint,
            C(255, 255, 255, 24), HudTheme.Border, HudTheme.Title,
            C(255, 255, 255, 0), C(255, 88, 88), 16),
    };

    /// <summary>A colour along the palette's wave gradient, <paramref name="t"/> in 0–1.</summary>
    public static Color WaveAt(HudPalette p, float t) {
        Color[] c = p.Wave;
        if (c.Length == 1) {
            return c[0];
        }
        t = Math.Clamp(t, 0, 1) * (c.Length - 1);
        int i = Math.Min((int)t, c.Length - 2);
        float f = t - i;
        return Color.FromArgb(
            (int)(c[i].A + (c[i + 1].A - c[i].A) * f),
            (int)(c[i].R + (c[i + 1].R - c[i].R) * f),
            (int)(c[i].G + (c[i + 1].G - c[i].G) * f),
            (int)(c[i].B + (c[i + 1].B - c[i].B) * f));
    }

    private static Color Alpha(Color c, int a) => Color.FromArgb(Math.Clamp(a, 0, 255), c.R, c.G, c.B);

    // ── Surface ───────────────────────────────────────────────

    /// <summary>Shadow, glow, fill, highlight and border of the pill.</summary>
    public static void DrawSurface(Graphics g, RectangleF pill, float radius, HudStyle style, HudPalette p, float level, float scale, LiquidLens? lens = null) {
        // Soft drop shadow.
        int steps = Math.Max(4, (int)(10 * scale));
        for (int i = steps; i >= 1; i--) {
            var r = new RectangleF(pill.X - i, pill.Y - i + i / 2f, pill.Width + i * 2, pill.Height + i * 2);
            int alpha = Math.Max(3, p.ShadowAlpha - i);
            using var shadowPath = HudTheme.Rounded(r, radius + i);
            using var shadow = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(shadow, shadowPath);
        }

        // A coloured halo that breathes with your voice.
        if (style is HudStyle.Aurora or HudStyle.Neon) {
            float strength = 0.35f + 0.65f * Math.Clamp(level, 0, 1);
            for (int i = 6; i >= 1; i--) {
                float grow = i * 1.6f * scale;
                var r = new RectangleF(pill.X - grow, pill.Y - grow, pill.Width + grow * 2, pill.Height + grow * 2);
                using var haloPath = HudTheme.Rounded(r, radius + grow);
                using var halo = new SolidBrush(Alpha(p.Glow, (int)((style == HudStyle.Neon ? 9 : 7) * strength * (7 - i))));
                g.FillPath(halo, haloPath);
            }
        }

        if (style == HudStyle.Liquid && lens != null) {
            lens.Draw(g, pill, radius, p, scale);
            return;
        }

        using var path = HudTheme.Rounded(new RectangleF(pill.X, pill.Y, pill.Width, pill.Height), radius);
        if (p.FillTop == p.FillBottom) {
            using var fill = new SolidBrush(p.FillTop);
            g.FillPath(fill, path);
        } else {
            using var fill = new LinearGradientBrush(
                new RectangleF(pill.X, pill.Y - 1, pill.Width, pill.Height + 2), p.FillTop, p.FillBottom, LinearGradientMode.Vertical);
            g.FillPath(fill, path);
        }

        // Glass: a bright sheen across the top half.
        if (p.Highlight.A > 0) {
            var top = new RectangleF(pill.X, pill.Y, pill.Width, pill.Height * 0.55f);
            using var sheen = new LinearGradientBrush(
                new RectangleF(top.X, top.Y - 1, top.Width, top.Height + 2), p.Highlight, Alpha(p.Highlight, 0), LinearGradientMode.Vertical);
            var clip = g.Clip;
            g.SetClip(path, CombineMode.Intersect);
            g.FillRectangle(sheen, top);
            g.Clip = clip;
        }

        float borderW = Math.Max(1f, (style is HudStyle.Aurora or HudStyle.Neon ? 1.4f : 1f) * scale);
        if (style == HudStyle.Aurora && p.Wave.Length > 1) {
            using var grad = new LinearGradientBrush(
                new RectangleF(pill.X - 1, pill.Y, pill.Width + 2, pill.Height), p.Wave[0], p.Wave[^1], LinearGradientMode.Horizontal) {
                InterpolationColors = new ColorBlend {
                    Colors = p.Wave.Select(c => Alpha(c, 170)).ToArray(),
                    Positions = Enumerable.Range(0, p.Wave.Length).Select(i => i / (float)(p.Wave.Length - 1)).ToArray(),
                },
            };
            using var pen = new Pen(grad, borderW);
            g.DrawPath(pen, path);
        } else {
            using var pen = new Pen(p.Border, borderW);
            g.DrawPath(pen, path);
        }
    }

    /// <summary>
    /// Text for the pills. They are see-through bitmaps, where GDI text (TextRenderer) loses its
    /// smooth edges; GDI+ blends properly. Takes the same flags.
    /// </summary>
    public static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color color, TextFormatFlags flags) {
        bool rtl = (flags & TextFormatFlags.RightToLeft) != 0;
        bool right = (flags & TextFormatFlags.Right) != 0;
        using var format = new StringFormat(StringFormat.GenericTypographic) {
            // Near is the side reading starts from.
            Alignment = right == rtl ? StringAlignment.Near : StringAlignment.Far,
            LineAlignment = (flags & TextFormatFlags.VerticalCenter) != 0 ? StringAlignment.Center : StringAlignment.Near,
            Trimming = (flags & TextFormatFlags.EndEllipsis) != 0 ? StringTrimming.EllipsisCharacter : StringTrimming.None,
        };
        format.FormatFlags &= ~StringFormatFlags.LineLimit;
        if (rtl) {
            format.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
        }
        if ((flags & TextFormatFlags.WordBreak) == 0) {
            format.FormatFlags |= StringFormatFlags.NoWrap;
        }
        var hint = g.TextRenderingHint;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using (var brush = new SolidBrush(color)) {
            g.DrawString(text, font, brush, bounds, format);
        }
        g.TextRenderingHint = hint;
    }

    // ── Listening content ─────────────────────────────────────

    /// <summary>The ✕ at the trailing edge, centred in the first <paramref name="rowHeight"/> pixels.</summary>
    public static Rectangle CloseRect(Rectangle pill, int rowHeight, float scale, bool rtl) {
        int size = (int)Math.Round(CloseSizeDip * scale);
        if (rowHeight < size + 8 * scale) {
            size = Math.Max((int)(20 * scale), rowHeight - (int)(16 * scale));
        }
        var r = new Rectangle(pill.Right - (int)(12 * scale) - size, pill.Top + (rowHeight - size) / 2, size, size);
        return Mirror(r, pill, rtl);
    }

    private static Rectangle Mirror(Rectangle r, Rectangle pill, bool rtl) =>
        rtl ? new Rectangle(pill.Left + pill.Right - r.Right, r.Y, r.Width, r.Height) : r;

    /// <summary>[dot] Listening  [wave]  [✕ space] — mirrored for right-to-left.</summary>
    public static void DrawListening(Graphics g, Rectangle pill, HudStyle style, HudPalette p, float[] bars, float level,
        float time, float scale, string title, Font font, bool rtl) {
        HudShape shape = Shape(style);
        float pad = (shape.Label ? 18 : 16) * scale;
        var dotBox = Mirror(new Rectangle((int)(pill.Left + pad), pill.Top + pill.Height / 2 - (int)(5 * scale),
            (int)(10 * scale), (int)(10 * scale)), pill, rtl);
        float cx = dotBox.Left + dotBox.Width / 2f;
        float cy = pill.Top + pill.Height / 2f;
        float pulse = 0.55f + 0.45f * MathF.Sin(time * 5.5f);
        float glow = 6 * scale + 3 * scale * pulse + 6 * scale * level * pulse;
        using (var glowBrush = new SolidBrush(Alpha(p.Dot, (int)(40 + 50 * level)))) {
            g.FillEllipse(glowBrush, cx - glow, cy - glow, glow * 2, glow * 2);
        }
        using (var dot = new SolidBrush(p.Dot)) {
            float d = 4.5f * scale;
            g.FillEllipse(dot, cx - d, cy - d, d * 2, d * 2);
        }

        float closeSpace = (12 + CloseSizeDip + 12) * scale;
        int waveRight = (int)(pill.Right - closeSpace);
        int waveLeft;
        if (shape.Label) {
            waveLeft = waveRight - (int)(shape.WaveWidthDip * scale);
            int labelLeft = (int)(pill.Left + pad + 18 * scale);
            var labelBounds = Mirror(new Rectangle(labelLeft, pill.Top,
                Math.Max((int)(60 * scale), waveLeft - (int)(8 * scale) - labelLeft), pill.Height), pill, rtl);
            DrawText(g, title, font, labelBounds, p.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding
                | (rtl ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : TextFormatFlags.Left));
        } else {
            waveLeft = (int)(pill.Left + pad + 22 * scale);
        }
        int inset = (int)((pill.Height >= 56 * scale ? 14 : 11) * scale);
        var wave = Mirror(new Rectangle(waveLeft, pill.Top + inset, Math.Max(16, waveRight - waveLeft), pill.Height - inset * 2), pill, rtl);
        DrawWave(g, wave, bars, shape.Wave, p, time, scale);
    }

    public static void DrawCloseButton(Graphics g, Rectangle close, HudPalette p, bool hover, bool pressed, float scale) {
        if (close.IsEmpty) {
            return;
        }
        var r = new RectangleF(close.X + 0.5f, close.Y + 0.5f, close.Width - 1, close.Height - 1);
        Color fill = pressed ? Alpha(HudTheme.Red, 90) : hover ? Alpha(HudTheme.Red, 56) : p.CloseFill;
        using (var brush = new SolidBrush(fill)) {
            g.FillEllipse(brush, r);
        }
        using (var ring = new Pen(hover ? Alpha(HudTheme.Red, 150) : p.CloseRing, 1f)) {
            g.DrawEllipse(ring, r);
        }
        float s = r.Width * 0.17f;
        float cx = r.Left + r.Width / 2f;
        float cy = r.Top + r.Height / 2f;
        using var pen = new Pen(hover ? HudTheme.Red : p.CloseGlyph, 1.6f * scale) {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
        g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
    }

    // ── Waves ─────────────────────────────────────────────────

    public static void DrawWave(Graphics g, Rectangle bounds, float[] bars, HudWave kind, HudPalette p, float time, float scale) {
        if (bounds.Width < 16 || bounds.Height < 8 || bars.Length == 0) {
            return;
        }
        switch (kind) {
            case HudWave.Curve:
                DrawCurve(g, bounds, bars, p, time, scale);
                break;
            case HudWave.Lines:
                DrawLines(g, bounds, bars, p, time, scale);
                break;
            case HudWave.Dots:
                DrawDots(g, bounds, bars, p, scale);
                break;
            default:
                DrawBars(g, bounds, bars, p, scale);
                break;
        }
    }

    /// <summary>The bar height at <paramref name="t"/> (0–1), interpolated between bars.</summary>
    private static float Sample(float[] bars, float t) {
        float x = Math.Clamp(t, 0, 1) * (bars.Length - 1);
        int i = Math.Min((int)x, bars.Length - 1);
        int j = Math.Min(i + 1, bars.Length - 1);
        float f = x - i;
        return Math.Clamp(bars[i] + (bars[j] - bars[i]) * f, 0, 1);
    }

    /// <summary>Rounded bars mirrored around the middle, coloured along the gradient.</summary>
    private static void DrawBars(Graphics g, Rectangle bounds, float[] bars, HudPalette p, float scale) {
        int n = bars.Length;
        float gap = Math.Max(1.4f, 2.2f * scale);
        float barW = Math.Max(2f * scale, (bounds.Width - gap * (n - 1)) / n);
        float mid = bounds.Top + bounds.Height / 2f;
        float minH = Math.Max(1.6f, 1.8f * scale);
        float span = Math.Max(6f, bounds.Height * 0.48f - minH);
        using var dim = new SolidBrush(p.WaveDim);
        for (int i = 0; i < n; i++) {
            float v = Math.Clamp(bars[i], 0, 1);
            float h = minH + v * span;
            float x = bounds.Left + i * (barW + gap);
            var rect = new RectangleF(x, mid - h, barW, h * 2);
            using var path = HudTheme.Rounded(rect, barW / 2f);
            if (v > 0.12f) {
                Color c = WaveAt(p, n == 1 ? 0 : i / (float)(n - 1));
                using var fill = new SolidBrush(Alpha(c, (int)(c.A * 0.9f)));
                g.FillPath(fill, path);
            } else {
                g.FillPath(dim, path);
            }
        }
    }

    /// <summary>A smooth mirrored ribbon through the bar heights.</summary>
    private static void DrawCurve(Graphics g, Rectangle bounds, float[] bars, HudPalette p, float time, float scale) {
        const int points = 28;
        float mid = bounds.Top + bounds.Height / 2f;
        float span = bounds.Height * 0.47f;
        var top = new PointF[points];
        var bottom = new PointF[points];
        for (int i = 0; i < points; i++) {
            float t = i / (float)(points - 1);
            float taper = MathF.Max(0f, MathF.Sin(t * MathF.PI));
            float idle = 0.05f + 0.03f * MathF.Sin(time * 3f + t * 9f);
            float h = (Sample(bars, t) * 0.92f + idle) * taper * span + 0.8f * scale;
            float x = bounds.Left + t * bounds.Width;
            top[i] = new PointF(x, mid - h);
            bottom[points - 1 - i] = new PointF(x, mid + h);
        }
        using var path = new GraphicsPath();
        path.AddCurve(top, 0.5f);
        path.AddCurve(bottom, 0.5f);
        path.CloseFigure();
        Color a = p.Wave[0];
        Color b = p.Wave[^1];
        var box = new RectangleF(bounds.Left - 1, bounds.Top, bounds.Width + 2, bounds.Height);
        using (var fill = new LinearGradientBrush(box, Alpha(a, 120), Alpha(b, 120), LinearGradientMode.Horizontal)) {
            g.FillPath(fill, path);
        }
        using (var stroke = new LinearGradientBrush(box, Alpha(a, 235), Alpha(b, 235), LinearGradientMode.Horizontal))
        using (var pen = new Pen(stroke, Math.Max(1f, 1.4f * scale)) { LineJoin = LineJoin.Round }) {
            g.DrawPath(pen, path);
        }
        using var centre = new Pen(Alpha(b, 90), Math.Max(1f, 1f * scale));
        g.DrawLine(centre, bounds.Left, mid, bounds.Right, mid);
    }

    /// <summary>Three glowing sine lines whose height follows the voice.</summary>
    private static void DrawLines(Graphics g, Rectangle bounds, float[] bars, HudPalette p, float time, float scale) {
        const int points = 56;
        float mid = bounds.Top + bounds.Height / 2f;
        float span = bounds.Height * 0.46f;
        float[] freq = [2.2f, 3.1f, 1.6f];
        float[] speed = [4.2f, -3.3f, 2.6f];
        float[] amp = [1f, 0.7f, 0.5f];
        for (int line = p.Wave.Length - 1; line >= 0; line--) {
            int k = line % freq.Length;
            var pts = new PointF[points];
            for (int i = 0; i < points; i++) {
                float t = i / (float)(points - 1);
                // Sin(π) is a hair below 0 in float; Pow of a negative is NaN and draws a stray line.
                float taper = MathF.Pow(MathF.Max(0f, MathF.Sin(t * MathF.PI)), 1.4f);
                float a = (Sample(bars, t) * 0.95f + 0.07f) * amp[k] * taper * span;
                float y = mid + a * MathF.Sin(t * MathF.PI * 2 * freq[k] + time * speed[k] + line * 1.3f);
                pts[i] = new PointF(bounds.Left + t * bounds.Width, y);
            }
            Color c = p.Wave[line];
            using (var glow = new Pen(Alpha(c, 50), 5.5f * scale) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) {
                g.DrawCurve(glow, pts, 0.5f);
            }
            using var pen = new Pen(Alpha(c, 240), Math.Max(1.2f, 1.7f * scale)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawCurve(pen, pts, 0.5f);
        }
    }

    /// <summary>A dot matrix: columns light up from the middle with the voice.</summary>
    private static void DrawDots(Graphics g, Rectangle bounds, float[] bars, HudPalette p, float scale) {
        const int rows = 5;
        float pitch = Math.Max(4f, Math.Min(bounds.Height / (float)rows, 7.5f * scale));
        int cols = Math.Max(4, (int)(bounds.Width / pitch));
        float dot = pitch * 0.62f;
        float mid = bounds.Top + bounds.Height / 2f;
        float left = bounds.Left + (bounds.Width - cols * pitch) / 2f;
        using var dim = new SolidBrush(p.WaveDim);
        for (int c = 0; c < cols; c++) {
            float t = cols == 1 ? 0.5f : c / (float)(cols - 1);
            float v = Sample(bars, t);
            float lit = v * (rows / 2f + 0.5f); // half-rows lit above and below the middle
            Color col = WaveAt(p, t);
            for (int r = 0; r < rows; r++) {
                int fromMid = Math.Abs(r - rows / 2);
                float on = Math.Clamp(lit - fromMid + (fromMid == 0 ? 0.6f : 0), 0, 1);
                float size = dot * (0.55f + 0.45f * on);
                float x = left + c * pitch + (pitch - size) / 2f;
                float y = mid + (r - rows / 2) * pitch - size / 2f;
                if (on > 0.05f) {
                    using var b = new SolidBrush(Alpha(col, (int)(70 + 185 * on)));
                    g.FillEllipse(b, x, y, size, size);
                } else {
                    g.FillEllipse(dim, x, y, size, size);
                }
            }
        }
    }
}
