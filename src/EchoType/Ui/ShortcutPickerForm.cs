using EchoType.Hotkey;

namespace EchoType.Ui;

/// <summary>
/// Captures a reserved shortcut, or clears it. Single-key mode is used for Auto Enter,
/// Ask model, and the model window; chord mode (1–3 keys) for Translate.
/// </summary>
internal sealed class ShortcutPickerForm : GlassDialog {

    private readonly Settings _settings;
    private readonly HotkeyMonitor _hotkey;
    private readonly int _ignoreVk;
    private readonly bool _chordMode;
    private readonly HotkeyChord _ignoreChord;
    private readonly TextBox _hotkeyBox;
    private readonly Label _error;
    private int _hotkeyVk;
    private HotkeyChord _chord;

    public int HotkeyVk => _hotkeyVk;

    /// <summary>The captured shortcut in chord mode (empty when cleared).</summary>
    public HotkeyChord Chord => _chord;

    /// <summary>Chord mode: one to three keys pressed together, e.g. Ctrl+Shift+T.</summary>
    public ShortcutPickerForm(
        HotkeyChord currentChord,
        HotkeyMonitor hotkey,
        Settings settings,
        string title,
        string fieldLabel,
        string hint)
        : this(0, hotkey, settings, 0, title, fieldLabel, hint, chordMode: true, currentChord: currentChord) {
    }

    public ShortcutPickerForm(
        int currentVk,
        HotkeyMonitor hotkey,
        Settings settings,
        int ignoreVk = 0,
        string? title = null,
        string? fieldLabel = null,
        string? hint = null)
        : this(currentVk, hotkey, settings, ignoreVk, title, fieldLabel, hint, chordMode: false, currentChord: default) {
    }

    private ShortcutPickerForm(
        int currentVk,
        HotkeyMonitor hotkey,
        Settings settings,
        int ignoreVk,
        string? title,
        string? fieldLabel,
        string? hint,
        bool chordMode,
        HotkeyChord currentChord) {
        _settings = settings;
        _hotkey = hotkey;
        _ignoreVk = ignoreVk != 0 ? ignoreVk : currentVk;
        _hotkeyVk = currentVk;
        _chordMode = chordMode;
        _chord = currentChord;
        _ignoreChord = currentChord;

        Text = title ?? Loc.T("EchoType — Auto Enter shortcut");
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

        _hotkeyBox = new TextBox {
            Dock = DockStyle.Top,
            ReadOnly = true,
            TextAlign = HorizontalAlignment.Center,
            Font = HudTheme.Caption,
            Text = CurrentLabel(),
        };
        _hotkeyBox.GotFocus += (_, _) => {
            _hotkeyBox.BackColor = HudTheme.InfoWash;
            if (_chordMode) {
                _hotkey.ResetCapture();
                _hotkey.CaptureMaxKeys = HotkeyChord.MaxKeys;
            }
            _hotkey.CaptureKeys = true;
            if (_chordMode ? _chord.IsEmpty : _hotkeyVk == 0) {
                _hotkeyBox.Text = _chordMode ? Loc.T("Press up to 3 keys…") : Loc.T("Press a key…");
            }
        };
        _hotkeyBox.LostFocus += (_, _) => {
            _hotkey.CaptureKeys = false;
            _hotkey.CaptureMaxKeys = 1;
            _hotkeyBox.BackColor = HudTheme.Surface;
            _hotkeyBox.Text = CurrentLabel();
        };

        _error = DialogTheme.ErrorLine();
        _hotkeyBox.TextChanged += (_, _) => _error.Text = "";

        var save = new Button { Text = Loc.T("Save"), AutoSize = true };
        var clear = new Button { Text = Loc.T("Clear"), AutoSize = true };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) => TrySave();
        clear.Click += (_, _) => {
            _hotkeyVk = 0;
            _chord = default;
            _hotkeyBox.Text = CurrentLabel();
        };
        AcceptButton = save;
        CancelButton = cancel;

        var column = DialogTheme.Column(420);
        DialogTheme.Field(column, fieldLabel ?? Loc.T("Toggle key"), _hotkeyBox,
            hint ?? Loc.T("Click the box, then press the key that should turn Auto Enter on or off. EchoType reserves that key while it is running. Clear removes the shortcut."));
        DialogTheme.Row(column, _error);
        DialogTheme.Row(column, DialogTheme.Footer(save, clear, cancel));
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        if (_chordMode) {
            _hotkey.ChordCaptured += OnChordCaptured;
        } else {
            _hotkey.KeyCaptured += OnKeyCaptured;
        }
        _hotkeyBox.Select();
    }

    protected override void OnFormClosed(FormClosedEventArgs e) {
        _hotkey.CaptureKeys = false;
        _hotkey.CaptureMaxKeys = 1;
        _hotkey.KeyCaptured -= OnKeyCaptured;
        _hotkey.ChordCaptured -= OnChordCaptured;
        base.OnFormClosed(e);
    }

    private void OnKeyCaptured(uint vk) {
        if (IsDisposed || vk == 0) {
            return;
        }
        _hotkeyVk = (int)vk;
        _hotkeyBox.Text = HotkeyNames.For(_hotkeyVk);
    }

    private void OnChordCaptured(HotkeyChord chord) {
        if (IsDisposed || chord.IsEmpty) {
            return;
        }
        _chord = chord;
        _hotkeyBox.Text = HotkeyNames.For(_chord);
    }

    private void TrySave() {
        string? conflict = _chordMode
            ? HotkeyConflicts.Message(_chord, _settings, _ignoreChord)
            : HotkeyConflicts.Message(_hotkeyVk, _settings, _ignoreVk);
        if (conflict != null) {
            // The message last: taking the focus rewrites the box, which clears it.
            GlassInput.Reject(_hotkeyBox);
            _error.Text = conflict;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private string CurrentLabel() {
        if (_chordMode) {
            return _chord.IsEmpty ? Loc.T("Click here, then press up to 3 keys (or Clear)") : HotkeyNames.For(_chord);
        }
        return _hotkeyVk <= 0 ? Loc.T("Click here, then press a key (or Clear)") : HotkeyNames.For(_hotkeyVk);
    }
}
