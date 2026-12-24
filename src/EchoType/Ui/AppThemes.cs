using Microsoft.Win32;

namespace EchoType.Ui;

/// <summary>Every colour a window uses, by meaning. A theme is one colour per role.</summary>
internal enum Role {
    Paper, PaperSide, Surface, Well, WellHover, Hairline, HairlineStrong, Rule,
    Ink, InkSoft, InkMuted, ToggleOff,
    Accent, Accent2, OnAccent, OnAccentMuted,
    Positive, Caution, Negative, NegativeWash, Info, InfoWash,
    Selection, Alternating,
    /// <summary>The colour clouds behind the glass.</summary>
    Cloud1, Cloud2, Cloud3, Cloud4,
}

/// <summary>
/// A theme in seed form: the page colour, the two ends of the accent gradient and the
/// colour clouds the glass floats over. Text, wells and hairlines are derived from these.
/// </summary>
internal sealed record AppTheme(string Id, string Name, bool Dark, Color Base, Color Accent, Color Accent2, Color[] Clouds) {

    private Color[]? _palette;

    /// <summary>One colour per <see cref="Role"/>.</summary>
    public Color[] Palette => _palette ??= Build();

    private Color[] Build() {
        var c = new Color[Enum.GetValues<Role>().Length];
        void Set(Role role, Color color) => c[(int)role] = Color.FromArgb(255, color);
        Color Mix(Color a, Color b, float t) => HudTheme.Lerp(a, b, t);

        Color ink = Dark ? Mix(Color.FromArgb(244, 246, 250), Accent, 0.04f) : Mix(Color.FromArgb(17, 17, 17), Accent, 0.12f);
        Color lift = Dark ? Color.White : ink;
        Color surface = Dark ? Mix(Base, Color.White, 0.08f) : Color.White;
        Set(Role.Paper, Base);
        Set(Role.PaperSide, Mix(Base, lift, 0.03f));
        Set(Role.Surface, surface);
        Set(Role.Well, Mix(Base, lift, Dark ? 0.13f : 0.05f));
        Set(Role.WellHover, Mix(Base, lift, Dark ? 0.19f : 0.09f));
        Set(Role.Hairline, Mix(Base, lift, Dark ? 0.16f : 0.09f));
        Set(Role.HairlineStrong, Mix(Base, lift, Dark ? 0.26f : 0.17f));
        Set(Role.Rule, Mix(Base, lift, Dark ? 0.13f : 0.06f));
        Set(Role.Ink, ink);
        Set(Role.InkSoft, Mix(ink, Base, Dark ? 0.14f : 0.20f));
        Set(Role.InkMuted, Mix(ink, Base, Dark ? 0.24f : 0.29f));
        Set(Role.ToggleOff, Mix(Base, lift, Dark ? 0.26f : 0.16f));

        Color onAccent = Luminance(Accent) > 0.32f ? Color.FromArgb(18, 18, 22) : Color.White;
        Set(Role.Accent, Accent);
        Set(Role.Accent2, Accent2);
        Set(Role.OnAccent, onAccent);
        Set(Role.OnAccentMuted, Mix(onAccent, Accent, 0.16f));

        Color negative = Dark ? Color.FromArgb(252, 129, 129) : Color.FromArgb(200, 30, 30);
        Color info = Dark ? Color.FromArgb(125, 180, 255) : Color.FromArgb(37, 99, 235);
        Set(Role.Positive, Dark ? Color.FromArgb(82, 224, 136) : Color.FromArgb(17, 122, 56));
        Set(Role.Caution, Dark ? Color.FromArgb(251, 196, 60) : Color.FromArgb(168, 84, 4));
        Set(Role.Negative, negative);
        Set(Role.NegativeWash, Mix(surface, negative, Dark ? 0.16f : 0.09f));
        Set(Role.Info, info);
        Set(Role.InfoWash, Mix(surface, info, Dark ? 0.24f : 0.11f));
        Set(Role.Selection, Mix(surface, Accent, Dark ? 0.32f : 0.15f));
        Set(Role.Alternating, Mix(surface, Base, 0.35f));
        for (int i = 0; i < 4; i++) {
            Set(Role.Cloud1 + i, Mix(Clouds[i % Clouds.Length], Base, Dark ? 0.28f : 0f));
        }
        return c;
    }

    internal static float Luminance(Color c) {
        static float Channel(int v) {
            float f = v / 255f;
            return f <= 0.03928f ? f / 12.92f : MathF.Pow((f + 0.055f) / 1.055f, 2.4f);
        }
        return 0.2126f * Channel(c.R) + 0.7152f * Channel(c.G) + 0.0722f * Channel(c.B);
    }
}

/// <summary>
/// The app's themes, and switching between them: every open window cross-fades to the new
/// colours. "auto" follows the Windows light/dark setting.
/// </summary>
internal static class AppThemes {

    public const string Auto = "auto";

    private static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

    public static readonly AppTheme[] All = [
        new("crystal", "Crystal", false, C(236, 241, 250), C(0, 102, 224), C(92, 72, 220),
            [C(166, 203, 255), C(214, 190, 255), C(168, 234, 240), C(255, 206, 226)]),
        new("paper", "Paper", false, C(250, 249, 247), C(17, 17, 17), C(58, 58, 62),
            [C(243, 235, 220), C(234, 238, 244), C(250, 240, 228), C(240, 238, 230)]),
        new("ocean", "Ocean", false, C(228, 243, 248), C(0, 108, 134), C(14, 94, 168),
            [C(146, 218, 236), C(160, 200, 252), C(186, 244, 230), C(150, 214, 250)]),
        new("mint", "Mint", false, C(234, 246, 239), C(12, 112, 76), C(13, 104, 120),
            [C(174, 238, 200), C(214, 245, 182), C(168, 232, 226), C(196, 240, 210)]),
        new("lavender", "Lavender", false, C(242, 238, 251), C(106, 66, 210), C(150, 52, 186),
            [C(212, 194, 255), C(245, 200, 242), C(194, 208, 255), C(226, 206, 255)]),
        new("sakura", "Sakura", false, C(252, 239, 243), C(192, 34, 96), C(160, 46, 150),
            [C(255, 196, 214), C(255, 220, 202), C(232, 200, 252), C(255, 208, 226)]),
        new("sunset", "Sunset", false, C(254, 242, 232), C(186, 60, 10), C(188, 28, 80),
            [C(255, 204, 158), C(255, 186, 188), C(255, 228, 162), C(255, 200, 176)]),
        new("midnight", "Midnight", true, C(13, 16, 28), C(44, 104, 232), C(108, 76, 226),
            [C(28, 60, 146), C(76, 42, 146), C(14, 88, 122), C(42, 46, 140)]),
        new("graphite", "Graphite", true, C(22, 22, 24), C(236, 236, 241), C(190, 192, 202),
            [C(58, 60, 67), C(42, 44, 52), C(66, 62, 64), C(50, 52, 58)]),
        new("aurora", "Aurora", true, C(12, 14, 28), C(122, 76, 236), C(14, 122, 134),
            [C(90, 42, 172), C(14, 118, 120), C(28, 72, 172), C(110, 36, 130)]),
        new("abyss", "Deep Sea", true, C(6, 19, 29), C(6, 116, 144), C(22, 88, 190),
            [C(6, 92, 114), C(14, 62, 136), C(10, 118, 108), C(8, 70, 120)]),
        new("forest", "Forest", true, C(12, 22, 17), C(18, 124, 72), C(74, 114, 20),
            [C(20, 92, 56), C(60, 92, 26), C(10, 82, 82), C(30, 100, 50)]),
        new("ember", "Ember", true, C(26, 14, 12), C(206, 62, 20), C(196, 28, 78),
            [C(142, 52, 22), C(122, 26, 52), C(130, 90, 22), C(150, 40, 40)]),
    ];

    /// <summary>The saved choice: a theme id, or <see cref="Auto"/>.</summary>
    public static string SelectedId { get; private set; } = Auto;

    public static string ParseId(string? id) {
        string wanted = (id ?? "").Trim().ToLowerInvariant();
        return All.Any(t => t.Id == wanted) ? wanted : Auto;
    }

    public static AppTheme Resolve(string id) =>
        All.FirstOrDefault(t => t.Id == id) ?? Find(HudLooks.SystemUsesLight() ? "crystal" : "midnight");

    private static AppTheme Find(string id) => All.First(t => t.Id == id);

    /// <summary>Call once at startup, before any window exists.</summary>
    public static void Init(string? id) {
        SelectedId = ParseId(id);
        AppTheme theme = Resolve(SelectedId);
        HudTheme.SetPalette(theme.Palette, theme.Dark);
    }

    /// <summary>Keeps "auto" in step while EchoType runs.</summary>
    public static void FollowWindows(Action changed) {
        SystemEvents.UserPreferenceChanged += (_, e) => {
            if (e.Category == UserPreferenceCategory.General && SelectedId == Auto
                && Resolve(Auto).Dark != HudTheme.IsDark) {
                changed();
            }
        };
    }

    // ── Cross-fade ────────────────────────────────────────────

    /// <summary>The new theme is fully in place (after the cross-fade).</summary>
    public static event Action? Changed;

    private static readonly object FadeKey = new();

    // Controls keep their colours as plain values, so remember which role each one plays.
    private static readonly Role[] BackRoles = [Role.Paper, Role.PaperSide, Role.Surface, Role.Well, Role.InfoWash, Role.NegativeWash];
    private static readonly Role[] ForeRoles = [Role.Ink, Role.InkSoft, Role.InkMuted, Role.Info, Role.Positive, Role.Negative, Role.Caution];

    private sealed record Painted(Control Control, Role? Back, Role? Fore);

    public static void Switch(string id) {
        SelectedId = ParseId(id);
        AppTheme theme = Resolve(SelectedId);
        Color[] from = HudTheme.Palette;
        Color[] to = theme.Palette;
        Animator.Stop(FadeKey);
        if (ReferenceEquals(from, to)) {
            return;
        }
        var painted = new List<Painted>();
        var forms = Application.OpenForms.Cast<Form>().Where(f => f is not StatusOverlay && !f.IsDisposed).ToList();
        foreach (Form form in forms) {
            Collect(form, from, painted);
        }

        void Frame(Color[] palette, bool dark) {
            HudTheme.SetPalette(palette, dark);
            foreach (var p in painted) {
                if (p.Control.IsDisposed) {
                    continue;
                }
                if (p.Back is { } back) {
                    p.Control.BackColor = palette[(int)back];
                }
                if (p.Fore is { } fore) {
                    p.Control.ForeColor = palette[(int)fore];
                }
            }
            foreach (Form form in forms) {
                if (!form.IsDisposed && form.Visible) {
                    HudTheme.ApplyChrome(form, paper: true);
                    form.Invalidate(true);
                }
            }
        }

        void Finish() {
            Frame(to, theme.Dark);
            foreach (Form form in forms) {
                if (!form.IsDisposed) {
                    DialogTheme.RefreshNative(form);
                }
            }
            Changed?.Invoke();
        }

        bool wasDark = HudTheme.IsDark;
        if (Animator.Reduced || !forms.Any(f => f.Visible)) {
            Finish();
            return;
        }
        float t = 0;
        Animator.Start(FadeKey, dt => {
            t += dt / 0.38f;
            if (t >= 1) {
                Finish();
                return false;
            }
            float eased = t * t * (3 - 2 * t);
            var mixed = new Color[to.Length];
            for (int i = 0; i < to.Length; i++) {
                mixed[i] = HudTheme.Lerp(from[i], to[i], eased);
            }
            Frame(mixed, eased < 0.5f ? wasDark : theme.Dark);
            return true;
        });
    }

    private static void Collect(Control control, Color[] from, List<Painted> into) {
        Role? Match(Role[] roles, Color color) {
            foreach (Role role in roles) {
                if (from[(int)role].ToArgb() == color.ToArgb()) {
                    return role;
                }
            }
            return null;
        }
        Role? back = Match(BackRoles, control.BackColor);
        Role? fore = Match(ForeRoles, control.ForeColor);
        if (back != null || fore != null) {
            into.Add(new Painted(control, back, fore));
        }
        foreach (Control child in control.Controls) {
            Collect(child, from, into);
        }
    }
}
