namespace EchoType.Ui;

/// <summary>Edit the prompt Auto Clean sends ahead of every dictation.</summary>
internal sealed class CleanPromptForm : GlassDialog {

    private readonly TextBox _promptBox;
    private readonly Label _error;

    public string Result { get; private set; }

    public CleanPromptForm(string prompt, string modelName) {
        Result = prompt;

        Text = Loc.T("Auto Clean prompt");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(560, 480);
        MinimumSize = new Size(440, 400);

        _promptBox = new TextBox {
            Multiline = true,
            AcceptsReturn = true,
            Text = prompt.Replace("\r\n", "\n").Replace("\n", "\r\n"),
        };
        _error = DialogTheme.ErrorLine();
        _promptBox.TextChanged += (_, _) => _error.Text = "";

        var save = new Button { Text = Loc.T("Save") };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        var reset = new LinkLabel { Text = Loc.T("Reset to default"), AutoSize = true, Margin = new Padding(3, 0, 3, 14) };
        save.Click += (_, _) => TrySave();
        reset.LinkClicked += (_, _) => {
            _promptBox.Text = Settings.DefaultAutoCleanPrompt;
            _promptBox.Select();
        };
        CancelButton = cancel;

        var column = DialogTheme.Column();
        DialogTheme.Field(column, Loc.F("Prompt sent to {0}", modelName), _promptBox,
            Loc.T("The transcription is appended after this prompt, and the model's reply is pasted "
                + "instead of the raw transcript. Any language works."), fill: true);
        DialogTheme.Row(column, _error);
        DialogTheme.Row(column, reset);
        DialogTheme.Row(column, DialogTheme.Footer(save, cancel));
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _promptBox.Select();
        _promptBox.SelectionStart = _promptBox.TextLength;
    }

    private void TrySave() {
        string prompt = _promptBox.Text.Trim();
        if (prompt.Length == 0) {
            _error.Text = Loc.T("The prompt can't be empty. Use Reset to default to restore it.");
            GlassInput.Reject(_promptBox);
            return;
        }
        Result = prompt;
        DialogResult = DialogResult.OK;
        Close();
    }
}
