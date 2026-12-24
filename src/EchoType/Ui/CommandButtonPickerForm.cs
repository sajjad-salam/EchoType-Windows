namespace EchoType.Ui;

/// <summary>
/// Small always-on-top chooser shown after dictation when a custom command
/// has more than one action button. Completes <see cref="Completion"/> with
/// the chosen button, or null if the user cancels.
/// </summary>
internal sealed class CommandButtonPickerForm : GlassDialog {

    private readonly TaskCompletionSource<CommandButton?> _tcs;
    private readonly IReadOnlyList<CommandButton> _buttons;
    private bool _completed;

    public Task<CommandButton?> Completion => _tcs.Task;

    protected override bool FadesOut => false;

    public CommandButtonPickerForm(
        string commandName,
        IReadOnlyList<CommandButton> buttons,
        TaskCompletionSource<CommandButton?> tcs) {
        _buttons = buttons;
        _tcs = tcs;

        Text = string.IsNullOrWhiteSpace(commandName) ? Loc.T("Choose an action") : commandName.Trim();
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        KeyPreview = true;
        Padding = new Padding(14);
        ClientSize = new Size(360, 96 + Math.Min(buttons.Count, CustomCommand.MaxButtons) * 54);

        var list = new GlassStack(card: false);
        for (int i = 0; i < buttons.Count; i++) {
            var button = buttons[i];
            var pick = new Button { Text = (i + 1) + "   " + button.DisplayName };
            pick.Click += (_, _) => Complete(button);
            list.Add(pick, 42);
            if (i == 0) {
                AcceptButton = pick;
            }
        }
        var column = DialogTheme.Column();
        DialogTheme.Row(column, new Label {
            AutoSize = true, ForeColor = SystemColors.GrayText, UseMnemonic = false, Margin = new Padding(3, 0, 3, 12),
            Text = Loc.F("Choose a button. Esc cancels. Number keys 1–{0} also work.", Math.Min(9, buttons.Count)),
        });
        DialogTheme.Row(column, list, fill: true);
        Controls.Add(column);

        KeyDown += OnKeyDown;
        FormClosed += (_, _) => {
            if (_completed) {
                return;
            }
            _completed = true;
            _tcs.TrySetResult(null);
        };
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
    }

    public void PlaceNearCursor() {
        var screen = Screen.FromPoint(Cursor.Position);
        var area = screen.WorkingArea;
        int x = Cursor.Position.X + 16;
        int y = Cursor.Position.Y + 16;
        if (x + Width > area.Right) {
            x = area.Right - Width - 8;
        }
        if (y + Height > area.Bottom) {
            y = area.Bottom - Height - 8;
        }
        Location = new Point(Math.Max(area.Left + 8, x), Math.Max(area.Top + 8, y));
    }

    public void Dismiss() => Complete(null);

    private void OnKeyDown(object? sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Escape) {
            Complete(null);
            e.Handled = true;
            return;
        }
        int digit = e.KeyCode switch {
            Keys.D1 or Keys.NumPad1 => 1,
            Keys.D2 or Keys.NumPad2 => 2,
            Keys.D3 or Keys.NumPad3 => 3,
            Keys.D4 or Keys.NumPad4 => 4,
            Keys.D5 or Keys.NumPad5 => 5,
            Keys.D6 or Keys.NumPad6 => 6,
            Keys.D7 or Keys.NumPad7 => 7,
            Keys.D8 or Keys.NumPad8 => 8,
            Keys.D9 or Keys.NumPad9 => 9,
            _ => 0,
        };
        if (digit > 0 && digit <= _buttons.Count) {
            Complete(_buttons[digit - 1]);
            e.Handled = true;
        }
    }

    private void Complete(CommandButton? button) {
        if (_completed) {
            return;
        }
        _completed = true;
        _tcs.TrySetResult(button);
        if (!IsDisposed) {
            Close();
        }
    }
}
