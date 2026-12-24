using System.Reflection;
using System.Runtime.CompilerServices;
using EchoType.Native;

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

    public static void Apply(GlassDialog form) {
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.BackColor = HudTheme.Paper;
        form.ForeColor = HudTheme.Ink;
        form.Font = HudTheme.BodyText;
        form.KeyPreview = true;

        StyleChildren(form, form);
        form.Dress();
        form.HandleCreated += (_, _) => HudTheme.ApplyChrome(form, paper: true);
        form.Shown += (_, _) => {
            HudTheme.ApplyChrome(form, paper: true);
            form.Invalidate(true);
        };
    }

    /// <summary>Styles controls added after <see cref="Apply"/> (e.g. a wizard's next step).</summary>
    public static void Restyle(Form form) => StyleChildren(form, form);

    public static void Primary(Button button) => Dress(button, HudButton.Kind.Primary);

    public static void Ghost(Button button) => Dress(button, HudButton.Kind.Ghost);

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
                skin.Hover.Value, skin.Press.Value, skin.Pointer, button.Focused && FocusCues?.GetValue(button) is true);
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
        // A copy: text boxes and lists move into a frame of their own on the way.
        foreach (Control control in parent.Controls.Cast<Control>().ToList()) {
            switch (control) {
                case DataGridView grid:
                    StyleGrid(grid);
                    Buffer(grid);
                    if (grid.Parent is not GlassFrame) {
                        Wrap(grid, new GlassFrame(grid));
                    }
                    continue;
                case LiquidControl or GlassInput or HudSettingRow:
                    // Draw themselves in the theme's colours already.
                    continue;
                case Button button:
                    StyleButton(form, button);
                    break;
                case TextBoxBase text:
                    text.BackColor = HudTheme.Surface;
                    text.ForeColor = HudTheme.Ink;
                    ThemeNative(text);
                    if (text is TextBox box) {
                        Wrap(box, new GlassInput(box));
                    }
                    break;
                case GlassComboBox:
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
                    list.BorderStyle = BorderStyle.None;
                    list.IntegralHeight = false;
                    ThemeNative(list);
                    if (list.Parent is not GlassFrame) {
                        Wrap(list, new GlassFrame(list));
                    }
                    break;
                case LinkLabel link:
                    link.BackColor = Color.Transparent;
                    link.LinkBehavior = LinkBehavior.HoverUnderline;
                    link.LinkColor = HudTheme.Info;
                    link.ActiveLinkColor = HudTheme.Ink;
                    link.VisitedLinkColor = HudTheme.Info;
                    break;
                case Label label:
                    label.BackColor = Color.Transparent;
                    if (label.ForeColor == SystemColors.GrayText) {
                        label.ForeColor = HudTheme.InkSoft;
                        label.Font = HudTheme.Small;
                    }
                    break;
                case IGlassHost:
                    break;
                case Panel panel:
                    if (panel is TableLayoutPanel { ColumnCount: 1, ColumnStyles.Count: 0, Dock: DockStyle.Fill } table) {
                        // As wide as the dialog, not as its widest field.
                        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    }
                    // The wallpaper shows through every plain layout panel.
                    panel.BackColor = Color.Transparent;
                    Buffer(panel);
                    break;
            }

            if (control is not TextBoxBase && control.HasChildren) {
                StyleChildren(form, control);
            }
        }
    }

    /// <summary>Puts <paramref name="wrapper"/> where <paramref name="inner"/> was, with it inside.</summary>
    private static void Wrap(Control inner, Control wrapper) {
        if (inner.Parent is not { } parent) {
            return;
        }
        int index = parent.Controls.GetChildIndex(inner);
        var table = parent as TableLayoutPanel;
        var cell = table?.GetCellPosition(inner) ?? default;
        int span = table?.GetColumnSpan(inner) ?? 1;
        wrapper.Dock = wrapper is GlassFrame ? DockStyle.Fill : inner.Dock;
        wrapper.Anchor = wrapper.Dock == DockStyle.None ? inner.Anchor : wrapper.Anchor;
        wrapper.Margin = inner.Margin;
        wrapper.Location = inner.Location;
        wrapper.Width = inner.Width;
        if (inner is not TextBox { Multiline: false }) {
            wrapper.Height = inner.Height;
        }
        wrapper.TabIndex = inner.TabIndex;
        inner.Margin = new Padding(0);
        if (inner is TextBox) {
            inner.Dock = DockStyle.None;
        }
        parent.Controls.Remove(inner);
        wrapper.Controls.Add(inner);
        if (table != null) {
            table.Controls.Add(wrapper, cell.Column, cell.Row);
            table.SetColumnSpan(wrapper, span);
        } else {
            parent.Controls.Add(wrapper);
        }
        parent.Controls.SetChildIndex(wrapper, index);
    }

    /// <summary>True once the keyboard is used to move around; a click alone shows no focus ring.</summary>
    private static readonly PropertyInfo? FocusCues =
        typeof(Control).GetProperty("ShowFocusCues", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly PropertyInfo? DoubleBuffered =
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>Standard containers flicker while the dialog is resized without this.</summary>
    private static void Buffer(Control control) => DoubleBuffered?.SetValue(control, true);

    // ── Building blocks for the dialogs ───────────────────────

    /// <summary>One column of labelled fields; give it <see cref="Field"/>s and a <see cref="Footer"/>.</summary>
    public static TableLayoutPanel Column(int widthDip = 0) {
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 0, AutoSize = widthDip > 0 };
        table.ColumnStyles.Add(widthDip > 0 ? new ColumnStyle(SizeType.Absolute, widthDip) : new ColumnStyle(SizeType.Percent, 100));
        return table;
    }

    public static void Row(TableLayoutPanel table, Control control, bool fill = false) {
        table.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        control.Dock = DockStyle.Fill;
        table.Controls.Add(control, 0, table.RowCount++);
    }

    /// <summary>A bold label over <paramref name="control"/>, with an optional soft line under it.</summary>
    public static Label? Field(TableLayoutPanel table, string label, Control control, string? hint = null, bool fill = false) {
        Row(table, new Label { Text = label, AutoSize = true, Font = HudTheme.BodyBold, UseMnemonic = false, Margin = new Padding(3, 0, 3, 7) });
        control.Margin = new Padding(0, 0, 0, hint == null ? 16 : 6);
        Row(table, control, fill);
        if (hint == null) {
            return null;
        }
        var note = new Label { Text = hint, AutoSize = true, ForeColor = SystemColors.GrayText, UseMnemonic = false, Margin = new Padding(3, 0, 3, 16) };
        Row(table, note);
        return note;
    }

    /// <summary>Where a dialog says what is wrong; takes no room while empty.</summary>
    public static Label ErrorLine() {
        var line = new Label {
            AutoSize = true, Visible = false, Font = HudTheme.SmallBold, ForeColor = HudTheme.Negative,
            UseMnemonic = false, Margin = new Padding(3, 0, 3, 10),
        };
        line.TextChanged += (_, _) => line.Visible = line.Text.Length > 0;
        return line;
    }

    /// <summary>A drop-down menu in the theme's colours, with rounded corners.</summary>
    public static void StyleMenu(ContextMenuStrip menu) {
        Loc.ApplyTo(menu);
        menu.ShowImageMargin = false;
        menu.Font = HudTheme.BodyText;
        menu.BackColor = HudTheme.Surface;
        menu.Renderer = new MenuRenderer();
        foreach (ToolStripItem item in menu.Items) {
            item.ForeColor = item.Enabled ? HudTheme.Ink : HudTheme.InkMuted;
            item.Padding = new Padding(4, 5, 4, 5);
        }
        menu.HandleCreated += (_, _) => {
            int round = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(menu.Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        };
    }

    private sealed class MenuRenderer : ToolStripRenderer {

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(HudTheme.Surface);

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if (!e.Item.Selected || !e.Item.Enabled) {
                return;
            }
            HudTheme.Prepare(e.Graphics);
            using var path = HudTheme.Rounded(new RectangleF(4, 1, e.Item.Width - 8, e.Item.Height - 2), 8);
            using var fill = new SolidBrush(HudTheme.Selection);
            e.Graphics.FillPath(fill, path);
        }
    }

    /// <summary>Wide buttons side by side, the main one first.</summary>
    public static TableLayoutPanel Footer(params Button[] buttons) {
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = buttons.Length, Margin = new Padding(0, 4, 0, 0) };
        for (int i = 0; i < buttons.Length; i++) {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / buttons.Length));
            buttons[i].AutoSize = false; // would grow with the row, and the row with it
            buttons[i].Dock = DockStyle.Fill;
            buttons[i].Height = 46;
            buttons[i].Margin = new Padding(i == 0 ? 0 : 5, 0, i == buttons.Length - 1 ? 0 : 5, 0);
            row.Controls.Add(buttons[i], i, 0);
        }
        return row;
    }

    private static void StyleButton(Form form, Button button) {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.FlatAppearance.BorderSize = 0;
        button.Padding = new Padding(14, 5, 14, 5);
        button.MinimumSize = new Size(0, Scale(form, 40));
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
        grid.ColumnHeadersHeight = 40;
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
            BackColor = HudTheme.Surface,
        };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(grid.ColumnHeadersDefaultCellStyle) {
            BackColor = HudTheme.Surface,
            ForeColor = HudTheme.InkMuted,
            SelectionBackColor = HudTheme.Surface,
            SelectionForeColor = HudTheme.InkMuted,
            Padding = new Padding(10, 7, 10, 7),
            Font = HudTheme.SmallBold,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
        };
    }

    private static int Scale(Control control, int value) => HudTheme.Dip(control, value);
}
