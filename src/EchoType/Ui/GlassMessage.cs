namespace EchoType.Ui;

/// <summary>
/// The app's own message box: an icon, the text and one to three wide buttons, on glass.
/// Same call as <see cref="MessageBox"/>, plus a name for the confirming button.
/// </summary>
internal sealed class GlassMessage : GlassDialog {

    private const int WidthDip = 380;
    private readonly Button _default;

    public static DialogResult Show(string text, string caption = "EchoType",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None) =>
        Show(null, text, caption, buttons, icon);

    public static DialogResult Show(IWin32Window? owner, string text, string caption = "EchoType",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None) {
        using var form = new GlassMessage(text, caption, icon, buttons switch {
            MessageBoxButtons.OKCancel => [("OK", DialogResult.OK), ("Cancel", DialogResult.Cancel)],
            MessageBoxButtons.YesNo => [("Yes", DialogResult.Yes), ("No", DialogResult.No)],
            MessageBoxButtons.YesNoCancel => [("Yes", DialogResult.Yes), ("No", DialogResult.No), ("Cancel", DialogResult.Cancel)],
            _ => [("OK", DialogResult.OK)],
        }, danger: false);
        return form.ShowDialog(owner);
    }

    /// <summary>Asks before something is lost. Enter cancels; only the red button confirms.</summary>
    public static bool ConfirmDelete(IWin32Window? owner, string text, string caption = "EchoType") {
        using var form = new GlassMessage(text, caption, MessageBoxIcon.Error,
            [("Delete", DialogResult.Yes), ("Cancel", DialogResult.Cancel)], danger: true);
        return form.ShowDialog(owner) == DialogResult.Yes;
    }

    private GlassMessage(string text, string caption, MessageBoxIcon icon, (string Label, DialogResult Result)[] choices, bool danger) {
        Text = caption;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ControlBox = false; // no title row: the caption is part of the message
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Dock = DockStyle.Fill };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, WidthDip));
        if (icon != MessageBoxIcon.None) {
            var (glyph, color) = icon switch {
                MessageBoxIcon.Error when danger => ("\uE74D", HudTheme.Negative),
                MessageBoxIcon.Error => ("\uE783", HudTheme.Negative),
                MessageBoxIcon.Warning => ("\uE7BA", HudTheme.Caution),
                MessageBoxIcon.Question => ("\uE897", HudTheme.Info),
                _ => ("\uE946", HudTheme.Info),
            };
            layout.Controls.Add(new Badge(glyph, color) { Size = new Size(52, 52), Anchor = AnchorStyles.Top, Margin = new Padding(0, 4, 0, 14) });
        }
        if (caption != "EchoType") {
            layout.Controls.Add(Line(caption, HudTheme.Caption, HudTheme.Ink, 6));
        }
        layout.Controls.Add(Line(text, HudTheme.BodyText, caption == "EchoType" ? HudTheme.Ink : HudTheme.InkSoft, 22));

        var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = choices.Length, Margin = new Padding(0) };
        var made = new List<Button>();
        foreach (var (label, result) in choices) {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / choices.Length));
            var button = new Button {
                Text = Loc.T(label), DialogResult = result, Dock = DockStyle.Fill, Height = 44,
                Margin = new Padding(made.Count == 0 ? 0 : 4, 0, made.Count == choices.Length - 1 ? 0 : 4, 0),
            };
            made.Add(button);
            row.Controls.Add(button);
        }
        layout.Controls.Add(row);
        Controls.Add(layout);

        _default = danger ? made[^1] : made[0];
        AcceptButton = _default;
        CancelButton = made[^1];
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        if (danger) {
            DialogTheme.Danger(made[0]);
            DialogTheme.Ghost(made[^1]);
        } else {
            DialogTheme.Primary(made[0]);
        }
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        Activate();
        _default.Select();
    }

    private static Label Line(string text, Font font, Color color, int below) => new() {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(WidthDip, 0),
        Anchor = AnchorStyles.Top,
        TextAlign = ContentAlignment.TopCenter,
        Font = font,
        ForeColor = color,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, below),
    };

    /// <summary>A tinted disc with an icon.</summary>
    private sealed class Badge(string glyph, Color color) : Control {

        private static readonly Font? Big = HudTheme.Icons is { } f ? new Font(f.FontFamily, 17f, FontStyle.Regular, GraphicsUnit.Point) : null;

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e) {
            HudTheme.Prepare(e.Graphics);
            Glass.PaintBehind(e.Graphics, this);
            var disc = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var fill = new SolidBrush(Color.FromArgb(HudTheme.IsDark ? 46 : 30, color))) {
                e.Graphics.FillEllipse(fill, disc);
            }
            Glass.Rim(e.Graphics, disc, disc.Height / 2, 0.6f);
            if (Big != null) {
                TextRenderer.DrawText(e.Graphics, glyph, Big, ClientRectangle, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
