using EchoType.Hotkey;

namespace EchoType.Ui;

/// <summary>Assigns tap keys that switch the transcription model.</summary>
internal sealed class ModelShortcutsForm : GlassDialog {

    private readonly Settings _settings;
    private readonly HotkeyMonitor _hotkey;
    private readonly TextBox _chatgptBox;
    private readonly TextBox _geminiBox;
    private readonly Label _error = DialogTheme.ErrorLine();
    private int _chatgptVk;
    private int _geminiVk;

    public ModelShortcutsForm(Settings settings, HotkeyMonitor hotkey) {
        _settings = settings;
        _hotkey = hotkey;
        _chatgptVk = settings.ChatGptSwitchVk;
        _geminiVk = settings.GeminiSwitchVk;

        Text = Loc.T("EchoType — Model shortcuts");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(14);

        _chatgptBox = CaptureBox(() => _chatgptVk);
        _geminiBox = CaptureBox(() => _geminiVk);
        WireCapture(_chatgptBox, vk => {
            _chatgptVk = vk;
            _chatgptBox.Text = HotkeyLabel(vk);
        });
        WireCapture(_geminiBox, vk => {
            _geminiVk = vk;
            _geminiBox.Text = HotkeyLabel(vk);
        });

        var save = new Button { Text = Loc.T("Save"), AutoSize = true };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) => TrySave();
        AcceptButton = save;
        CancelButton = cancel;

        var column = DialogTheme.Column(440);
        DialogTheme.Field(column, Loc.T("Switch to ChatGPT"),
            WithClear(_chatgptBox, () => {
                _chatgptVk = 0;
                _chatgptBox.Text = HotkeyLabel(0);
            }),
            Loc.T("Click the box, then press the key. A tap switches to ChatGPT. Clear removes the shortcut."));
        DialogTheme.Field(column, Loc.T("Switch to Gemini"),
            WithClear(_geminiBox, () => {
                _geminiVk = 0;
                _geminiBox.Text = HotkeyLabel(0);
            }),
            Loc.T("Click the box, then press the key. A tap switches to Gemini. Custom commands keep using whichever model is selected."));
        DialogTheme.Row(column, _error);
        DialogTheme.Row(column, DialogTheme.Footer(save, cancel));
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    private TextBox CaptureBox(Func<int> current) => new() {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        Text = HotkeyLabel(current()),
    };

    private void WireCapture(TextBox box, Action<int> assign) {
        box.GotFocus += (_, _) => {
            box.BackColor = HudTheme.InfoWash;
            _hotkey.CaptureKeys = true;
            if ((box == _chatgptBox ? _chatgptVk : _geminiVk) == 0) {
                box.Text = Loc.T("Press a key…");
            }
        };
        box.LostFocus += (_, _) => {
            _hotkey.CaptureKeys = false;
            box.BackColor = HudTheme.Surface;
            box.Text = HotkeyLabel(box == _chatgptBox ? _chatgptVk : _geminiVk);
        };
        box.Tag = assign;
    }

    private static TableLayoutPanel WithClear(TextBox field, Action clear) {
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        field.Margin = new Padding(0);
        row.Controls.Add(field, 0, 0);
        var button = new Button { Text = Loc.T("Clear"), AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(6, 0, 6, 0) };
        button.Click += (_, _) => clear();
        row.Controls.Add(button, 1, 0);
        return row;
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _hotkey.KeyCaptured += OnKeyCaptured;
        _chatgptBox.Select();
    }

    protected override void OnFormClosed(FormClosedEventArgs e) {
        _hotkey.CaptureKeys = false;
        _hotkey.KeyCaptured -= OnKeyCaptured;
        base.OnFormClosed(e);
    }

    private void OnKeyCaptured(uint vk) {
        if (IsDisposed || vk == 0) {
            return;
        }
        if (_chatgptBox.Focused && _chatgptBox.Tag is Action<int> assignChat) {
            assignChat((int)vk);
            return;
        }
        if (_geminiBox.Focused && _geminiBox.Tag is Action<int> assignGemini) {
            assignGemini((int)vk);
        }
    }

    private void TrySave() {
        _error.Text = "";
        if (_chatgptVk != 0 && _chatgptVk == _geminiVk) {
            GlassInput.Reject(_chatgptBox);
            _error.Text = Loc.T("ChatGPT and Gemini cannot share the same shortcut.");
            return;
        }

        int[] ignore = [_settings.ChatGptSwitchVk, _settings.GeminiSwitchVk];
        if (ShowConflict(_chatgptVk, ignore, _chatgptBox)
            || ShowConflict(_geminiVk, ignore, _geminiBox)) {
            return;
        }

        _settings.ChatGptSwitchVk = _chatgptVk;
        _settings.GeminiSwitchVk = _geminiVk;
        DialogResult = DialogResult.OK;
        Close();
    }

    private bool ShowConflict(int vk, int[] ignore, TextBox focus) {
        string? message = HotkeyConflicts.Message(vk, _settings, ignore);
        if (message == null) {
            return false;
        }
        GlassInput.Reject(focus);
        _error.Text = message;
        return true;
    }

    private static string HotkeyLabel(int vk) =>
        vk <= 0 ? Loc.T("Click here, then press a key (or Clear)") : HotkeyNames.For(vk);
}
