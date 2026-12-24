namespace EchoType.Ui;

/// <summary>
/// The spoken workspace modes: each has the shortcut EchoType presses and the words that mean
/// it. A test field shows which mode a phrase would trigger.
/// </summary>
internal sealed class WorkspaceModesForm : ListDialog {

    private readonly TextBox _testBox;
    private readonly Label _testResult;

    public List<WorkspaceMode> Result { get; private set; }

    public WorkspaceModesForm(IEnumerable<WorkspaceMode> modes)
        : base(Loc.T("Workspace modes"),
            Loc.T("Say a mode, like \"وضع البرمجة\" or \"coding mode\", and EchoType presses its shortcut instead of pasting."),
            Loc.T("Add mode"), new Size(500, 620)) {
        Result = modes.Select(Clone).ToList();
        _testBox = new TextBox { PlaceholderText = Loc.T("Try a phrase, e.g. ابدأ البرمجة"), Margin = new Padding(0) };
        _testBox.TextChanged += (_, _) => UpdateTest();
        // Always one line tall, so the list doesn't move while typing.
        _testResult = new Label { AutoSize = true, Text = " ", Font = HudTheme.Small, UseMnemonic = false, Margin = new Padding(3, 5, 3, 6) };
        var defaults = new LinkLabel { Text = Loc.T("Restore defaults"), AutoSize = true, Margin = new Padding(3, 0, 3, 12) };
        defaults.LinkClicked += (_, _) => {
            if (GlassMessage.Show(this, Loc.T("Restore the original modes? Your own modes will be replaced."), Loc.T("Restore defaults"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) {
                return;
            }
            Result = WorkspaceMode.Defaults().ToList();
            Changed = true;
            Rebuild();
            UpdateTest();
        };
        Build(_testBox, _testResult, defaults);
    }

    private static WorkspaceMode Clone(WorkspaceMode m) =>
        new() { Name = m.Name, Shortcut = m.Shortcut, Keywords = [.. m.Keywords] };

    protected override (string, string) Empty => (Loc.T("No modes yet"), "");

    protected override IEnumerable<(string, string, Action, Action)> Entries() =>
        Result.Select(mode => (mode.Name,
            mode.Shortcut + (mode.Keywords.Count > 0 ? "  ·  " + string.Join(", ", mode.Keywords) : ""),
            (Action)(() => Edit(mode)),
            (Action)(() => { Result.Remove(mode); UpdateTest(); })));

    protected override void AddNew() => Edit(null);

    private void Edit(WorkspaceMode? mode) {
        using var form = new WorkspaceModeForm(mode, Result.Where(m => !ReferenceEquals(m, mode)).Select(m => m.Name));
        if (form.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        if (mode == null) {
            Result.Add(form.Result);
        } else {
            Result[Result.IndexOf(mode)] = form.Result;
        }
        Changed = true;
        Rebuild();
        UpdateTest();
    }

    private void UpdateTest() {
        string phrase = _testBox.Text.Trim();
        var match = phrase.Length == 0 ? null : WorkspaceMode.Match(phrase, Result);
        _testResult.ForeColor = match == null ? HudTheme.InkSoft : HudTheme.Positive;
        _testResult.Text = phrase.Length == 0 ? " "
            : match == null ? Loc.T("→ no mode (would paste as text)")
            : "→ " + match.Name + " (" + match.Shortcut + ")";
    }
}

/// <summary>Adds or edits one workspace mode.</summary>
internal sealed class WorkspaceModeForm : GlassDialog {

    private readonly TextBox _name;
    private readonly TextBox _shortcut;
    private readonly TextBox _keywords;
    private readonly Label _error;
    private readonly HashSet<string> _taken;

    public WorkspaceMode Result { get; private set; } = new();

    public WorkspaceModeForm(WorkspaceMode? mode, IEnumerable<string> taken) {
        _taken = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        Text = Loc.T(mode == null ? "Add mode" : "Edit mode");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 470);

        _name = new TextBox { Text = mode?.Name ?? "" };
        _shortcut = new TextBox { Text = mode?.Shortcut ?? "", PlaceholderText = "Ctrl+Shift+F6" };
        _keywords = new TextBox { Text = string.Join(", ", mode?.Keywords ?? []), Multiline = true, AcceptsReturn = false };
        _error = DialogTheme.ErrorLine();
        foreach (var box in new[] { _name, _shortcut, _keywords }) {
            box.TextChanged += (_, _) => _error.Text = "";
        }
        var save = new Button { Text = Loc.T("Save") };
        save.Click += (_, _) => Save();
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        AcceptButton = save;
        CancelButton = cancel;

        var column = DialogTheme.Column();
        DialogTheme.Field(column, Loc.T("Mode name"), _name);
        DialogTheme.Field(column, Loc.T("Shortcut to press"), _shortcut, Loc.T("Example: Ctrl+Shift+F6"));
        DialogTheme.Field(column, Loc.T("Words that mean it"), _keywords,
            Loc.T("Words or short phrases, comma separated, in any language. The mode name counts too."), fill: true);
        DialogTheme.Row(column, _error);
        DialogTheme.Row(column, DialogTheme.Footer(save, cancel));
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _name.Select();
        _name.SelectionStart = _name.TextLength;
    }

    private void Reject(TextBox box, string message) {
        _error.Text = message;
        GlassInput.Reject(box);
    }

    private void Save() {
        string name = _name.Text.Trim();
        if (name.Length == 0) {
            Reject(_name, Loc.T("Write a name for this mode."));
            return;
        }
        if (_taken.Contains(name)) {
            Reject(_name, Loc.F("You already have a mode called \"{0}\".", name));
            return;
        }
        string shortcut = WorkspaceMode.FormatShortcut(_shortcut.Text.Trim());
        if (shortcut.Length == 0) {
            Reject(_shortcut, Loc.F("\"{0}\": shortcut \"{1}\" is not valid. Use e.g. Ctrl+Shift+F6.", name, _shortcut.Text.Trim()));
            return;
        }
        Result = new WorkspaceMode {
            Name = name,
            Shortcut = shortcut,
            Keywords = _keywords.Text.Split([',', '،', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToList(),
        };
        DialogResult = DialogResult.OK;
        Close();
    }
}
