using EchoType.Hotkey;

namespace EchoType.Ui;

/// <summary>Lists custom commands and opens the add/edit dialog. Every change is saved at once.</summary>
internal sealed class CustomCommandsForm : ListDialog {

    private readonly Settings _settings;
    private readonly HotkeyMonitor _hotkey;
    private readonly Action _onChanged;

    public CustomCommandsForm(Settings settings, HotkeyMonitor hotkey, string modelName, Action onChanged)
        : base(Loc.T("Custom commands"),
            Loc.T(settings.ToggleRecording
                ? "Press a command’s shortcut to start, press it again to stop."
                : "Hold a command’s shortcut to dictate.") + " "
            + Loc.F("A command can be one button or a group of buttons; after dictation EchoType runs a single button or lets you pick. Then it pastes {0}’s reply.", modelName),
            Loc.T("New custom command"), new Size(500, 540)) {
        _settings = settings;
        _hotkey = hotkey;
        _onChanged = onChanged;
        Build();
    }

    protected override (string, string) Empty => (Loc.T("No custom commands yet."), "");

    protected override IEnumerable<(string, string, Action, Action)> Entries() {
        foreach (var cmd in _settings.ActiveCommands) {
            cmd.Normalize();
        }
        return _settings.ActiveCommands.Select(cmd => (cmd.DisplayName,
            HotkeyNames.For(cmd.Chord) + "  ·  " + Preview(cmd),
            (Action)(() => Edit(cmd)),
            (Action)(() => {
                _settings.ActiveCommands.Remove(cmd);
                Persist();
            })));
    }

    protected override void AddNew() => Edit(null);

    private void Edit(CustomCommand? cmd) {
        try {
            using var editor = new CommandEditorForm(cmd?.Clone() ?? new CustomCommand(), _hotkey, _settings);
            if (editor.ShowDialog(this) != DialogResult.OK) {
                return;
            }
            if (cmd == null) {
                _settings.ActiveCommands.Add(editor.Result);
            } else {
                cmd.CopyFrom(editor.Result);
            }
            Persist();
            Rebuild();
        } catch (Exception ex) {
            Log.Write("commands ui: " + (cmd == null ? "add" : "edit") + " failed: " + ex);
            GlassMessage.Show(this, (cmd == null ? "Could not add a custom command: " : "Could not edit that custom command: ") + ex.Message,
                "EchoType", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Persist() {
        _settings.Save();
        _onChanged();
    }

    private static string Preview(CustomCommand cmd) {
        var buttons = cmd.ResolvedButtons;
        if (buttons.Count == 0) {
            return "";
        }
        if (buttons.Count == 1) {
            return PreviewPrompt(buttons[0].Prompt);
        }
        string names = string.Join(", ", buttons.Select(b => b.DisplayName));
        return Loc.F("{0} buttons — {1}", buttons.Count, names);
    }

    private static string PreviewPrompt(string prompt) {
        string oneLine = (prompt ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
        return oneLine.Length <= 80 ? oneLine : oneLine[..80] + "…";
    }
}
