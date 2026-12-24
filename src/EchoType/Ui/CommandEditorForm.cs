using EchoType.Hotkey;

namespace EchoType.Ui;

/// <summary>Add/edit a custom command: recording key plus one or more action buttons.</summary>
internal sealed class CommandEditorForm : GlassDialog {

    private readonly Settings _settings;
    private readonly HotkeyMonitor _hotkey;
    private readonly TextBox _nameBox;
    private readonly TextBox _hotkeyBox;
    private readonly GlassStack _actions = new(card: false);
    private readonly Label _error;
    private readonly Button _addAction;
    private HotkeyChord _chord;

    public CustomCommand Result { get; }

    public CommandEditorForm(
        CustomCommand draft,
        HotkeyMonitor hotkey,
        Settings settings) {
        Result = draft;
        _settings = settings;
        _hotkey = hotkey;
        _chord = draft.Chord;
        draft.Normalize();

        Text = string.IsNullOrWhiteSpace(draft.Name) ? Loc.T("New custom command") : Loc.T("Edit custom command");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(560, 720);
        MinimumSize = new Size(440, 560);

        _nameBox = new TextBox { Text = draft.Name };
        _hotkeyBox = new TextBox {
            ReadOnly = true,
            Text = HotkeyLabel(_chord),
            TextAlign = HorizontalAlignment.Center,
            Font = HudTheme.BodyBold,
        };
        _hotkeyBox.GotFocus += (_, _) => {
            _hotkeyBox.BackColor = HudTheme.InfoWash;
            _hotkey.CaptureMaxKeys = HotkeyChord.MaxKeys;
            _hotkey.CaptureKeys = true;
            if (_chord.IsEmpty) {
                _hotkeyBox.Text = Loc.T("Press up to 3 keys…");
            }
        };
        _hotkeyBox.LostFocus += (_, _) => {
            _hotkey.CaptureKeys = false;
            _hotkey.CaptureMaxKeys = 1;
            _hotkeyBox.BackColor = HudTheme.Surface;
            _hotkeyBox.Text = HotkeyLabel(_chord);
        };
        _error = DialogTheme.ErrorLine();
        _nameBox.TextChanged += (_, _) => _error.Text = "";
        _hotkeyBox.TextChanged += (_, _) => _error.Text = "";

        _addAction = new Button { Text = "+  " + Loc.T("Add button"), Height = 42, Margin = new Padding(0, 0, 0, 12) };
        _addAction.Click += (_, _) => AddAction(new CommandButton(), focus: true);

        var save = new Button { Text = Loc.T("Save") };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        save.Click += (_, _) => TrySave();
        AcceptButton = save;
        CancelButton = cancel;

        var column = DialogTheme.Column();
        DialogTheme.Field(column, Loc.T("Name"), _nameBox);
        DialogTheme.Field(column, settings.ToggleRecording ? Loc.T("Recording shortcut") : Loc.T("Hold-to-talk shortcut"), _hotkeyBox,
            settings.ToggleRecording
                ? Loc.T("Click the box, then press one, two, or three keys (for example F8, Ctrl+Space, or Ctrl+Shift+Space). That shortcut is reserved while EchoType runs.")
                : Loc.T("Click the box, then hold one, two, or three keys (for example F8, Ctrl+Space, or Ctrl+Shift+Space). That shortcut is reserved while EchoType runs."));
        DialogTheme.Field(column, Loc.T("Buttons"), _actions,
            Loc.T("A command can be one button or a group. After you dictate, EchoType runs a single button immediately, or shows the group so you can pick. The transcription is appended after each prompt. Put {transcript} anywhere to place it yourself. Highlighted text is included automatically (or use {selection})."),
            fill: true);
        DialogTheme.Row(column, _addAction);
        DialogTheme.Row(column, _error);
        DialogTheme.Row(column, DialogTheme.Footer(save, cancel));
        Controls.Add(column);

        var seed = draft.Buttons.Count > 0 ? draft.Buttons : [new CommandButton { Prompt = draft.Prompt }];
        foreach (var button in seed) {
            AddAction(button, focus: false);
        }
        SyncAddEnabled();
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    private List<ActionRow> ActionRows => _actions.Rows.OfType<ActionRow>().ToList();

    private void AddAction(CommandButton button, bool focus) {
        if (ActionRows.Count >= CustomCommand.MaxButtons) {
            return;
        }
        var row = new ActionRow(button, RemoveAction);
        _actions.Add(row, ActionRow.HeightDip);
        SyncAddEnabled();
        if (focus) {
            DialogTheme.Restyle(this);
            _error.Text = "";
            row.FocusName();
        }
    }

    private void RemoveAction(ActionRow row) {
        if (ActionRows.Count <= 1) {
            _error.Text = Loc.T("A command needs at least one button.");
            return;
        }
        // Deferred: this disposes the button that is being clicked.
        BeginInvoke(() => {
            _actions.Remove(row);
            SyncAddEnabled();
        });
    }

    private void SyncAddEnabled() {
        var rows = ActionRows;
        _addAction.Enabled = rows.Count < CustomCommand.MaxButtons;
        for (int i = 0; i < rows.Count; i++) {
            rows[i].SetIndex(i + 1);
        }
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _hotkey.ChordCaptured += OnChordCaptured;
        _nameBox.Select();
    }

    protected override void OnFormClosed(FormClosedEventArgs e) {
        _hotkey.CaptureKeys = false;
        _hotkey.CaptureMaxKeys = 1;
        _hotkey.ChordCaptured -= OnChordCaptured;
        base.OnFormClosed(e);
    }

    private void OnChordCaptured(HotkeyChord chord) {
        if (IsDisposed || chord.IsEmpty) {
            return;
        }
        _chord = chord;
        _hotkeyBox.Text = HotkeyNames.For(_chord);
    }

    private void RejectHotkey(string message) {
        // Taking the focus rewrites the box, which clears the message; so the message goes last.
        GlassInput.Reject(_hotkeyBox);
        _error.Text = message;
    }

    private void TrySave() {
        if (_chord.IsEmpty) {
            RejectHotkey(Loc.T("Press a recording shortcut first (one to three keys)."));
            return;
        }
        string? conflict = HotkeyConflicts.Message(_chord, _settings, Result.Chord);
        if (conflict != null) {
            RejectHotkey(conflict);
            return;
        }

        var buttons = new List<CommandButton>();
        foreach (var row in ActionRows) {
            var button = row.ToButton();
            if (string.IsNullOrWhiteSpace(button.Prompt)) {
                _error.Text = Loc.T("Each button needs a prompt to send with the transcription.");
                row.RejectPrompt();
                return;
            }
            buttons.Add(button);
        }
        if (buttons.Count == 0) {
            _error.Text = Loc.T("Add at least one button.");
            return;
        }

        Result.Name = _nameBox.Text.Trim();
        Result.SetChord(_chord);
        Result.Buttons = buttons;
        Result.Prompt = buttons[0].Prompt;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static string HotkeyLabel(HotkeyChord chord) =>
        chord.IsEmpty ? Loc.T("Click here, then press up to 3 keys") : HotkeyNames.For(chord);

    /// <summary>One button of the command on its own card: a label and the prompt it sends.</summary>
    private sealed class ActionRow : GlassPanel {

        public const int HeightDip = 236;

        private readonly Label _title;
        private readonly TextBox _nameBox;
        private readonly TextBox _promptBox;
        private readonly string _id;

        public ActionRow(CommandButton button, Action<ActionRow> remove) {
            _id = string.IsNullOrEmpty(button.Id) ? Guid.NewGuid().ToString("N") : button.Id;
            Padding = new Padding(16, 10, 16, 14);
            Decorate += g => Glass.Draw(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), HudTheme.DipF(this, 20));

            _title = new Label { AutoSize = true, Text = Loc.T("Button"), Font = HudTheme.BodyBold, Anchor = AnchorStyles.Left | AnchorStyles.Right };
            var removeButton = new Button { Text = Loc.T("Remove"), AutoSize = true, Margin = new Padding(0) };
            removeButton.Click += (_, _) => remove(this);
            var header = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 8) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(_title, 0, 0);
            header.Controls.Add(removeButton, 1, 0);

            _nameBox = new TextBox { Text = button.Name, PlaceholderText = Loc.T("Label"), AccessibleName = Loc.T("Label"), Margin = new Padding(0, 0, 0, 8) };
            _promptBox = new TextBox {
                Multiline = true, AcceptsReturn = true, Text = button.Prompt.ReplaceLineEndings(),
                PlaceholderText = Loc.T("Prompt"), AccessibleName = Loc.T("Prompt"), Margin = new Padding(0),
            };
            var column = DialogTheme.Column();
            DialogTheme.Row(column, header);
            DialogTheme.Row(column, _nameBox);
            DialogTheme.Row(column, _promptBox, fill: true);
            Controls.Add(column);
        }

        public void SetIndex(int index) => _title.Text = Loc.F("Button {0}", index);

        public void FocusName() => _nameBox.Select();

        public void RejectPrompt() => GlassInput.Reject(_promptBox);

        public CommandButton ToButton() => new() {
            Id = _id,
            Name = _nameBox.Text.Trim(),
            Prompt = _promptBox.Text.TrimEnd(),
        };
    }
}
