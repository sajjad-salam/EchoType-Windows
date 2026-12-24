using System.Drawing.Drawing2D;
using System.Drawing.Text;
using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// Visual identity of EchoType: the floating HUD's own colours, the current theme's colours
/// for the windows (<see cref="AppThemes"/>), fonts, and small drawing helpers. The glass
/// material itself lives in <see cref="Glass"/>.
/// </summary>
internal static class HudTheme {

    public static readonly Color Window = Color.FromArgb(255, 10, 11, 13);
    public static readonly Color Sidebar = Color.FromArgb(255, 14, 15, 18);
    public static readonly Color Pill = Color.FromArgb(246, 14, 14, 16);
    public static readonly Color Card = Color.FromArgb(255, 18, 20, 24);
    public static readonly Color Border = Color.FromArgb(48, 255, 255, 255);
    public static readonly Color Title = Color.FromArgb(210, 214, 220);
    public static readonly Color Body = Color.FromArgb(236, 240, 244);
    public static readonly Color Muted = Color.FromArgb(148, 156, 168);
    public static readonly Color Teal = Color.FromArgb(255, 94, 226, 210);
    public static readonly Color Blue = Color.FromArgb(255, 147, 197, 253);
    public static readonly Color Mint = Color.FromArgb(255, 110, 231, 180);
    public static readonly Color Amber = Color.FromArgb(255, 251, 191, 86);
    public static readonly Color Red = Color.FromArgb(255, 248, 113, 113);
    public static readonly Color ListenDot = Color.FromArgb(255, 255, 92, 92);
    public static readonly Color Track = Color.FromArgb(255, 32, 36, 42);
    public static readonly Color HoverFill = Color.FromArgb(28, 255, 255, 255);
    public static readonly Color PressFill = Color.FromArgb(42, 255, 255, 255);
    public static readonly Color Divider = Color.FromArgb(255, 30, 33, 38);

    // ── The current theme's colours (see AppThemes) ──

    /// <summary>One colour per <see cref="Role"/>. Replaced, never edited, when the theme changes.</summary>
    public static Color[] Palette { get; private set; } = AppThemes.All[0].Palette;
    public static bool IsDark { get; private set; }

    public static void SetPalette(Color[] palette, bool dark) {
        Palette = palette;
        IsDark = dark;
    }

    public static Color Paper => Palette[(int)Role.Paper];
    public static Color PaperSide => Palette[(int)Role.PaperSide];
    public static Color Surface => Palette[(int)Role.Surface];
    public static Color Well => Palette[(int)Role.Well];
    public static Color WellHover => Palette[(int)Role.WellHover];
    public static Color Hairline => Palette[(int)Role.Hairline];
    public static Color HairlineStrong => Palette[(int)Role.HairlineStrong];
    public static Color Rule => Palette[(int)Role.Rule];
    public static Color Ink => Palette[(int)Role.Ink];
    public static Color InkSoft => Palette[(int)Role.InkSoft];
    public static Color InkMuted => Palette[(int)Role.InkMuted];
    public static Color ToggleOff => Palette[(int)Role.ToggleOff];
    public static Color Accent => Palette[(int)Role.Accent];
    public static Color Accent2 => Palette[(int)Role.Accent2];
    public static Color OnAccent => Palette[(int)Role.OnAccent];
    public static Color OnAccentMuted => Palette[(int)Role.OnAccentMuted];
    public static Color Positive => Palette[(int)Role.Positive];
    public static Color Caution => Palette[(int)Role.Caution];
    public static Color Negative => Palette[(int)Role.Negative];
    public static Color NegativeWash => Palette[(int)Role.NegativeWash];
    public static Color Info => Palette[(int)Role.Info];
    public static Color InfoWash => Palette[(int)Role.InfoWash];
    public static Color Selection => Palette[(int)Role.Selection];
    public static Color Alternating => Palette[(int)Role.Alternating];

    public const int PillRadiusDip = 18;
    public const int ControlRadiusDip = 11;
    public const int CaptionHeightDip = 64;

    public static readonly Font Hero = Font(21f, FontStyle.Bold);
    public static readonly Font Display = Font(16f, FontStyle.Bold);
    public static readonly Font Caption = Font(13.5f, FontStyle.Bold);
    public static readonly Font Section = Font(10.5f, FontStyle.Bold);
    public static readonly Font BodyText = Font(10f);
    public static readonly Font BodyBold = Font(10f, FontStyle.Bold);
    public static readonly Font Small = Font(9.5f);
    public static readonly Font SmallBold = Font(9.5f, FontStyle.Bold);
    public static readonly Font Tiny = Font(8.5f);

    /// <summary>Segoe Fluent Icons (Windows 11) or Segoe MDL2 Assets (Windows 10); null when neither is installed.</summary>
    public static readonly Font? Icons = IconFont(12f);

    public static Color NoticeAccent(OverlayKind kind) => kind switch {
        OverlayKind.Success => Mint,
        OverlayKind.Warning => Amber,
        OverlayKind.Error => Red,
        _ => Blue,
    };

    public static Color PhaseAccent(AppPhase phase, bool loggedIn, bool online, bool pageReady) {
        if (!online) {
            return Amber;
        }
        if (!loggedIn) {
            return Red;
        }
        return phase switch {
            AppPhase.Listening => ListenDot,
            AppPhase.Transcribing or AppPhase.ChoosingAction or AppPhase.Generating => Blue,
            AppPhase.Waking or AppPhase.Engaging => Amber,
            _ => pageReady ? Teal : Title,
        };
    }

    /// <summary>The phase colour on paper: the same meaning as <see cref="PhaseAccent"/>, dark enough for a light page.</summary>
    public static Color PaperAccent(AppPhase phase, bool loggedIn, bool online, bool pageReady) {
        if (!online) {
            return Caution;
        }
        if (!loggedIn) {
            return Negative;
        }
        return phase switch {
            AppPhase.Listening => Negative,
            AppPhase.Transcribing or AppPhase.ChoosingAction or AppPhase.Generating => Info,
            AppPhase.Waking or AppPhase.Engaging => Caution,
            _ => pageReady ? Positive : InkMuted,
        };
    }

    public static string PhaseLabel(AppPhase phase, bool loggedIn, bool online, bool pageReady) {
        if (!online) {
            return Loc.T("Offline");
        }
        if (!loggedIn) {
            return Loc.T("Logged out");
        }
        return Loc.T(phase switch {
            AppPhase.Listening => "Listening",
            AppPhase.Transcribing => "Transcribing",
            AppPhase.ChoosingAction => "Choose an action",
            AppPhase.Generating => "Waiting for reply",
            AppPhase.Waking => "Waking up",
            AppPhase.Engaging => "Starting",
            _ => pageReady ? "Ready" : "Loading",
        });
    }

    /// <summary>
    /// The HUD typeface: Segoe UI Variable, or IBM Plex Arabic when the interface is Arabic.
    /// </summary>
    public static Font Font(float size, FontStyle style = FontStyle.Regular) {
        if (Loc.Arabic && ArabicFont.Create(size, style) is { } arabic) {
            return arabic;
        }
        return LatinFont(size, style);
    }

    /// <summary>
    /// Font for user content (transcripts, model replies): IBM Plex Arabic when the text
    /// contains Arabic, otherwise the HUD font.
    /// </summary>
    public static Font ContentFont(float size, string? text, FontStyle style = FontStyle.Regular) {
        if (ArabicFont.HasArabic(text) && ArabicFont.Create(size, style) is { } arabic) {
            return arabic;
        }
        return Font(size, style);
    }

    private static Font LatinFont(float size, FontStyle style) {
        try {
            // The Display optical size for headings, Text for everything else.
            return new Font(size >= 14f ? "Segoe UI Variable Display" : "Segoe UI Variable Text", size, style, GraphicsUnit.Point);
        } catch (ArgumentException) {
            return new Font("Segoe UI", size, style, GraphicsUnit.Point);
        }
    }

    private static Font? IconFont(float size) {
        foreach (string name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" }) {
            var font = new Font(name, size, FontStyle.Regular, GraphicsUnit.Point);
            // GDI+ silently substitutes a default font when the family is missing.
            if (string.Equals(font.Name, name, StringComparison.OrdinalIgnoreCase)) {
                return font;
            }
            font.Dispose();
        }
        return null;
    }

    /// <summary>
    /// The label side of a settings row: a title, and an optional muted description
    /// under it, centered vertically in <paramref name="area"/>.
    /// </summary>
    public static void DrawRowText(Graphics g, Rectangle area, string title, string? description, Color? descriptionColor = null) {
        const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        if (string.IsNullOrEmpty(description)) {
            TextRenderer.DrawText(g, title, BodyText, area, Ink, Loc.Flags(flags | TextFormatFlags.VerticalCenter));
            return;
        }
        int titleH = TextRenderer.MeasureText(g, string.IsNullOrEmpty(title) ? "Ag" : title, BodyText, Size.Empty, flags).Height;
        const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int descH = TextRenderer.MeasureText(g, description, Tiny, new Size(Math.Max(1, area.Width), 0), wrap).Height;
        int gap = 2;
        int top = area.Top + Math.Max(0, (area.Height - titleH - descH - gap) / 2);
        TextRenderer.DrawText(g, title, BodyText, new Rectangle(area.Left, top, area.Width, titleH), Ink, Loc.Flags(flags));
        TextRenderer.DrawText(g, description, Tiny, new Rectangle(area.Left, top + titleH + gap, area.Width, descH),
            descriptionColor ?? InkMuted, Loc.Flags(wrap));
    }

    /// <summary>The height <see cref="DrawRowText"/> needs when the description wraps at <paramref name="width"/>.</summary>
    public static int MeasureRowText(string title, string? description, int width) {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int h = TextRenderer.MeasureText(string.IsNullOrEmpty(title) ? "Ag" : title, BodyText, Size.Empty, flags | TextFormatFlags.SingleLine).Height;
        return string.IsNullOrEmpty(description) ? h
            : h + 2 + TextRenderer.MeasureText(description, Tiny, new Size(Math.Max(1, width), 0), flags | TextFormatFlags.WordBreak).Height;
    }

    public static int Dip(Control control, int value) {
        int dpi = control.IsHandleCreated ? control.DeviceDpi : 96;
        return (int)Math.Round(value * dpi / 96.0);
    }

    public static float DipF(Control control, float value) {
        int dpi = control.IsHandleCreated ? control.DeviceDpi : 96;
        return value * dpi / 96f;
    }

    public static void Prepare(Graphics g) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    public static void DrawPill(Graphics g, Rectangle pill, int radius) {
        using var path = Rounded(pill, radius);
        using var fill = new SolidBrush(Pill);
        using var border = new Pen(Border, 1f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
    }

    /// <summary>A solid card with a hairline border.</summary>
    public static void DrawCard(Graphics g, Rectangle pill, int radius) {
        using var path = Rounded(pill, radius);
        using var fill = new SolidBrush(Surface);
        using var border = new Pen(Hairline, 1f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
    }

    public static void DrawShadow(Graphics g, Rectangle pill, int radius) {
        for (int i = 10; i >= 1; i--) {
            var r = pill;
            r.Inflate(i, i);
            r.Offset(0, i / 2);
            int alpha = Math.Max(4, 16 - i);
            using var path = Rounded(r, radius + i);
            using var brush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(brush, path);
        }
    }

    public static void DrawAccentStripe(Graphics g, Rectangle pill, Color accent, int dip) {
        float pad = Math.Max(2, dip * 14 / 18f);
        var stripe = new RectangleF(pill.Left + dip * 8 / 18f, pill.Top + pad, Math.Max(3, dip * 4 / 18f), pill.Height - pad * 2);
        using var path = Rounded(stripe, Math.Max(1.2f, dip * 2 / 18f));
        using var brush = new SolidBrush(accent);
        g.FillPath(brush, path);
    }

    public static void DrawWave(Graphics g, Rectangle bounds, float[] bars, Color accent, float dip) {
        if (bounds.Width < 16 || bounds.Height < 8 || bars.Length == 0) {
            return;
        }
        float gap = Math.Max(1.4f, 2.2f * dip / 18f);
        float barW = Math.Max(2f * dip / 18f, (bounds.Width - gap * (bars.Length - 1)) / bars.Length);
        float mid = bounds.Top + bounds.Height / 2f;
        float minH = Math.Max(1.6f, 1.8f * dip / 18f);
        float maxH = bounds.Height * 0.48f;
        float span = Math.Max(6f, maxH - minH);
        using var fill = new SolidBrush(Color.FromArgb(230, accent.R, accent.G, accent.B));
        using var dim = new SolidBrush(Color.FromArgb(70, 210, 220, 224));
        for (int i = 0; i < bars.Length; i++) {
            float h = minH + Math.Clamp(bars[i], 0, 1) * span;
            float x = bounds.Left + i * (barW + gap);
            var rect = new RectangleF(x, mid - h, barW, h * 2);
            using var path = Rounded(rect, barW / 2f);
            g.FillPath(bars[i] > 0.12f ? fill : dim, path);
        }
    }

    /// <summary>The frame length the wave's follow speeds were tuned for.</summary>
    private const float WaveStep = 0.031f;

    /// <summary>Rescales a per-frame follow factor to the real frame length.</summary>
    private static float Follow(float perStep, float dt) => 1 - MathF.Pow(1 - perStep, dt / WaveStep);

    public static void StepWave(float[] bars, ref float smoothed, float incoming, float time, float dt = WaveStep) {
        incoming = Math.Clamp(incoming, 0, 1);
        float follow = incoming > smoothed ? 0.55f : 0.22f;
        smoothed += (incoming - smoothed) * Follow(follow, dt);

        int n = bars.Length;
        for (int i = 0; i < n; i++) {
            float t = n == 1 ? 0.5f : i / (float)(n - 1);
            float envelope = 0.38f + 0.62f * MathF.Sin(t * MathF.PI);
            float flicker = 1f;
            if (smoothed > 0.03f) {
                // Independent oscillators so bars bounce with voice, not a traveling crest.
                float f = 10f + (i * 13 % 10) * 1.7f;
                flicker = 0.58f + 0.42f * MathF.Sin(time * f);
            }
            float target = envelope * smoothed * flicker;
            float lerp = incoming > 0.04f ? 0.5f : 0.2f;
            bars[i] += (Math.Clamp(target, 0f, 1f) - bars[i]) * Follow(lerp, dt);
        }
    }

    /// <summary>
    /// Drives the bars from a real voice spectrum (one value per bar, low to high
    /// frequency). <paramref name="smoothed"/> tracks overall loudness for the glow.
    /// </summary>
    public static void StepSpectrum(float[] bars, ref float smoothed, float[] spectrum, float level, float dt = WaveStep) {
        level = Math.Clamp(level, 0, 1);
        smoothed += (level - smoothed) * Follow(level > smoothed ? 0.55f : 0.22f, dt);
        int n = Math.Min(bars.Length, spectrum.Length);
        for (int i = 0; i < n; i++) {
            float target = Math.Clamp(spectrum[i], 0f, 1f);
            bars[i] += (target - bars[i]) * Follow(target > bars[i] ? 0.6f : 0.24f, dt);
        }
    }

    public static GraphicsPath Rounded(Rectangle rect, int radius) =>
        Rounded(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), radius);

    public static GraphicsPath Rounded(RectangleF rect, float radius) {
        var path = new GraphicsPath();
        float d = Math.Max(0.1f, radius * 2);
        if (d > rect.Width) {
            d = rect.Width;
        }
        if (d > rect.Height) {
            d = rect.Height;
        }
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static float EaseOutCubic(float t) => 1 - MathF.Pow(1 - t, 3);

    public static int Lerp(int a, int b, float t) => a + (int)((b - a) * t);

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static Color Lerp(Color a, Color b, float t) {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    /// <summary>Dark scrollbars and drop-down lists for a standard control in a dark theme.</summary>
    public static void ApplyNativeTheme(Control control) {
        try {
            NativeMethods.SetWindowTheme(control.Handle, IsDark ? (control is ComboBox ? "DarkMode_CFD" : "DarkMode_Explorer") : null, null);
        } catch (EntryPointNotFoundException) {
            // Cosmetic only.
        }
    }

    /// <summary>Rounded DWM corners and border; <paramref name="paper"/> picks the theme's frame.</summary>
    public static void ApplyChrome(Form form, bool paper = false) {
        if (!form.IsHandleCreated) {
            return;
        }
        try {
            int round = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                form.Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            static int ColorRef(Color c) => c.R | c.G << 8 | c.B << 16;
            void Set(int attribute, int value) =>
                NativeMethods.DwmSetWindowAttribute(form.Handle, attribute, ref value, sizeof(int));
            Set(NativeMethods.DWMWA_BORDER_COLOR, paper ? ColorRef(HairlineStrong) : 0x00181412);
            Set(NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, !paper || IsDark ? 1 : 0);
            if (paper) {
                // The title bar takes the page colour so the glass runs to the top edge (Windows 11).
                Set(NativeMethods.DWMWA_CAPTION_COLOR, ColorRef(Paper));
                Set(NativeMethods.DWMWA_TEXT_COLOR, ColorRef(Ink));
            }
        } catch (DllNotFoundException) {
            // Older Windows without dwmapi extras — CS_DROPSHADOW still applies.
        } catch (EntryPointNotFoundException) {
            // Attribute added in a later DWM — ignore.
        }
    }
}
