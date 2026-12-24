using System.Runtime.CompilerServices;

namespace EchoType.Ui;

/// <summary>
/// Shared visual and interaction treatment for settings and editor dialogs.
/// Keeping this in one place prevents each feature from drifting back to the
/// default WinForms look and makes new settings screens consistent by default.
/// </summary>
internal static class DialogTheme {

    /// <summary>How a standard button is drawn, and its hover and press springs.</summary>
    private sealed class Skin {
        public HudButton.Kind Kind;
        public readonly Spring Hover = new(0, 0.28f, 1f);
        public readonly Spring Press = new(0, 0.30f, 0.55f);
        public PointF Pointer;
    }

    private static readonly ConditionalWeakTable<Button, Skin> Skins = [];

    public static void Apply(Form form) {
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.BackColor = HudTheme.Paper;
        form.ForeColor = HudTheme.Ink;
        form.Font = HudTheme.BodyText;
        form.Padding = ScalePadding(form, form.Padding.All <= 14 ? 24 : form.Padding.All);
        form.KeyPreview = true;

        StyleChildren(form, form);
        Animator.Entrance(form);
        form.HandleCreated += (_, _) => HudTheme.ApplyChrome(form, paper: true);
        form.Shown += (_, _) => {
            HudTheme.ApplyChrome(form, paper: true);
            form.Invalidate(true);
        };
    }

    /// <summary>Styles controls added after <see cref="Apply"/> (e.g. a wizard's next step).</summary>
    public static void Restyle(Form form) => StyleChildren(form, form);

    public static void Primary(Button button) => Dress(button, HudButton.Kind.Primary);

    public static void Danger(Button button) => Dress(button, HudButton.Kind.Danger);

    /// <summary>
    /// Draws a standard button as the main window's glass pill, springs included, while
    /// keeping its native behaviour (default button, mnemonics, accessibility).
    /// </summary>
    private static void Dress(Button button, HudButton.Kind kind) {
        if (Skins.TryGetValue(button, out Skin? known)) {
            known.Kind = kind;
            button.Invalidate();
            return;
        }
        var skin = new Skin { Kind = kind };
        Skins.Add(button, skin);
        void Animate() => Animator.Start(button, dt => {
            bool more = skin.Hover.Step(dt) | skin.Press.Step(dt);
            button.Invalidate();
            return more;
        });
        button.MouseEnter += (_, _) => { skin.Hover.Target = 1; Animate(); };
        button.MouseLeave += (_, _) => { skin.Hover.Target = 0; skin.Press.Target = 0; Animate(); };
        button.MouseDown += (_, _) => { skin.Press.Target = 1; Animate(); };
        button.MouseUp += (_, _) => { skin.Press.Target = 0; Animate(); };
        button.MouseMove += (_, e) => { skin.Pointer = e.Location; button.Invalidate(); };
        button.Paint += (_, e) => {
            HudTheme.Prepare(e.Graphics);
            Glass.PaintBehind(e.Graphics, button);
            HudButton.Paint(e.Graphics, button, skin.Kind, button.Text.Replace("&&", "&"), HudTheme.SmallBold,
                skin.Hover.Value, skin.Press.Value, skin.Pointer, button.Focused);
        };
    }

    /// <summary>Re-applies what standard controls copy from the theme, after it changed.</summary>
    public static void RefreshNative(Control parent) {
        foreach (Control control in parent.Controls) {
            if (control is DataGridView grid) {
                StyleGrid(grid);
            } else if (control is TextBoxBase or ListBox or ComboBox && control.IsHandleCreated) {
                HudTheme.ApplyNativeTheme(control);
            }
            RefreshNative(control);
        }
    }

    /// <summary>Dark scrollbars where the theme needs them, as soon as the control has a window.</summary>
    private static void ThemeNative(Control control) {
        if (control.IsHandleCreated) {
            HudTheme.ApplyNativeTheme(control);
        } else {
            control.HandleCreated += (_, _) => HudTheme.ApplyNativeTheme(control);
        }
    }

    public static Label Heading(string text) => new() {
        Text = text,
        AutoSize = true,
        Font = HudTheme.Display,
        ForeColor = HudTheme.Ink,
        Margin = new Padding(0, 0, 0, 6),
    };

    public static Label SupportingText(string text) => new() {
        Text = text,
        AutoSize = true,
        Font = HudTheme.Small,
        ForeColor = HudTheme.InkSoft,
        MaximumSize = new Size(760, 0),
        Margin = new Padding(0),
    };

    private static void StyleChildren(Form form, Control parent) {
        foreach (Control control in parent.Controls) {
            switch (control) {
                case DataGridView grid:
                    StyleGrid(grid);
                    foreach (Control bar in grid.Controls) {
                        ThemeNative(bar);
                    }
                    break;
                case Button button:
                    StyleButton(form, button);
                    break;
                case TextBoxBase text:
                    text.BackColor = HudTheme.Surface;
                    text.ForeColor = HudTheme.Ink;
                    text.BorderStyle = BorderStyle.FixedSingle;
                    ThemeNative(text);
                    break;
                case ComboBox combo:
                    combo.BackColor = HudTheme.Surface;
                    combo.ForeColor = HudTheme.Ink;
                    combo.FlatStyle = FlatStyle.Flat;
                    ThemeNative(combo);
                    break;
                case ListBox list:
                    list.BackColor = HudTheme.Surface;
                    list.ForeColor = HudTheme.Ink;
                    list.BorderStyle = BorderStyle.FixedSingle;
                    list.IntegralHeight = false;
                    ThemeNative(list);
                    break;
                case LinkLabel link:
                    link.LinkColor = HudTheme.Info;
                    link.ActiveLinkColor = HudTheme.Ink;
                    link.VisitedLinkColor = HudTheme.Info;
                    break;
                case Label label when label.ForeColor == SystemColors.GrayText:
                    label.ForeColor = HudTheme.InkSoft;
                    label.Font = HudTheme.Small;
                    break;
                case FlowLayoutPanel flow:
                    flow.BackColor = HudTheme.Paper;
                    break;
                case TableLayoutPanel table:
                    table.BackColor = HudTheme.Paper;
                    break;
                case Panel panel:
                    panel.BackColor = HudTheme.Paper;
                    break;
            }

            if (control.HasChildren) {
                StyleChildren(form, control);
            }
        }
    }

    private static void StyleButton(Form form, Button button) {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.FlatAppearance.BorderSize = 0;
        button.Padding = new Padding(14, 5, 14, 5);
        button.MinimumSize = new Size(0, Scale(form, 36));
        button.Cursor = Cursors.Hand;

        if (!Skins.TryGetValue(button, out _)) {
            Dress(button, ReferenceEquals(form.AcceptButton, button) ? HudButton.Kind.Primary : HudButton.Kind.Ghost);
        }
    }

    private static void StyleGrid(DataGridView grid) {
        grid.BackgroundColor = HudTheme.Surface;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = HudTheme.Hairline;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersHeight = 42;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowHeadersVisible = false;
        grid.RowTemplate.Height = 40;
        grid.DefaultCellStyle = new DataGridViewCellStyle(grid.DefaultCellStyle) {
            BackColor = HudTheme.Surface,
            ForeColor = HudTheme.Ink,
            SelectionBackColor = HudTheme.Selection,
            SelectionForeColor = HudTheme.Ink,
            Padding = new Padding(10, 5, 10, 5),
            Font = HudTheme.BodyText,
        };
        // Only the background: alternating-row styles outrank column styles, so copying the
        // grid default here would also force WrapMode=False onto every other row and turn
        // a column's multi-line editor single-line (pasted text then stops at the first line).
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle {
            BackColor = HudTheme.Alternating,
        };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(grid.ColumnHeadersDefaultCellStyle) {
            BackColor = HudTheme.Well,
            ForeColor = HudTheme.InkSoft,
            SelectionBackColor = HudTheme.Well,
            SelectionForeColor = HudTheme.InkSoft,
            Padding = new Padding(10, 7, 10, 7),
            Font = HudTheme.SmallBold,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
        };
    }

    private static Padding ScalePadding(Control control, int value) {
        int scaled = HudTheme.Dip(control, value);
        return new Padding(scaled);
    }

    private static int Scale(Control control, int value) => HudTheme.Dip(control, value);
}
