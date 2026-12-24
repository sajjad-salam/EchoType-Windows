using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// Small popup for adding one word replacement without opening the full list:
/// opened by the Add word replacement shortcut (pre-filled with the selected word)
/// or the tray menu. Enter saves, Esc cancels.
/// </summary>
internal sealed class QuickWordReplacementForm : GlassDialog {

    private readonly TextBox _from;
    private readonly TextBox _to;
    private readonly Label _status;
    private readonly IReadOnlyList<WordReplacement> _rules;

    public string From => _from.Text.Trim();
    public string To => _to.Text.Trim();

    /// <summary>True when the user clicked "All replacements…" instead of saving.</summary>
    public bool OpenFullList { get; private set; }

    /// <param name="editing">The rule being changed when opened from the full list; then there is no link to it.</param>
    public QuickWordReplacementForm(IReadOnlyList<WordReplacement> rules, string? from, WordReplacement? editing = null, bool inList = false) {
        _rules = rules;

        Text = Loc.T(editing != null ? "Edit rule" : inList ? "Add rule" : "Add word replacement");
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

        _from = new TextBox { Text = from ?? "" };
        _to = new TextBox { Text = editing?.To ?? "" };
        _from.TextChanged += (_, _) => UpdateStatus();
        _status = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, UseMnemonic = false, Margin = new Padding(3, 0, 3, 14) };

        var add = new Button { Text = Loc.T(editing != null ? "Save" : "Add") };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        add.Click += (_, _) => Save();
        AcceptButton = add;
        CancelButton = cancel;

        var column = DialogTheme.Column(380);
        DialogTheme.Field(column, Loc.T("Model writes"), _from);
        DialogTheme.Field(column, Loc.T("Replace with"), _to);
        DialogTheme.Row(column, _status);
        if (!inList) {
            var all = new LinkLabel { Text = Loc.T("All replacements…"), AutoSize = true, Margin = new Padding(3, 0, 3, 14) };
            all.LinkClicked += (_, _) => {
                OpenFullList = true;
                DialogResult = DialogResult.Cancel;
                Close();
            };
            DialogTheme.Row(column, all);
        }
        DialogTheme.Row(column, DialogTheme.Footer(add, cancel));

        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(add);
        UpdateStatus();
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        BringToForeground();
        // A pre-filled word only needs its replacement typed.
        var box = _from.Text.Length > 0 ? _to : _from;
        box.Select();
        box.SelectAll();
    }

    /// <summary>
    /// Opened from a global shortcut while another app is in front, so Windows would
    /// otherwise leave the keyboard with that app. Joining its input queue lets us take focus.
    /// </summary>
    private void BringToForeground() {
        uint ourThread = NativeMethods.GetCurrentThreadId();
        uint fgThread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        bool attached = fgThread != 0 && fgThread != ourThread
            && NativeMethods.AttachThreadInput(ourThread, fgThread, true);
        try {
            Activate();
            NativeMethods.SetForegroundWindow(Handle);
        } finally {
            if (attached) {
                NativeMethods.AttachThreadInput(ourThread, fgThread, false);
            }
        }
    }

    private void UpdateStatus() {
        var existing = WordReplacement.Find(_rules, From);
        _status.Text = existing != null
            ? Loc.F("Already replaced with \"{0}\" — saving updates it.", existing.To)
            : Loc.T("Whole words only. Applied to every transcript before it is pasted.");
    }

    private void Save() {
        if (From.Length == 0) {
            GlassInput.Reject(_from);
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
