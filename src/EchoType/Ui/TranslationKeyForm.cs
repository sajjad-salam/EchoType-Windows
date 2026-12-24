using EchoType.Translation;

namespace EchoType.Ui;

/// <summary>Enter, test or clear a translation provider API key.</summary>
internal sealed class TranslationKeyForm : GlassDialog {

    private readonly TextBox _keyBox;
    private readonly Label _status;
    private readonly Button _test;
    private readonly TranslationProvider _provider;

    public string Result { get; private set; }

    public TranslationKeyForm(TranslationProvider provider, string apiKey) {
        Result = apiKey;
        _provider = provider;
        string name = ApiTranslation.Name(provider);

        Text = Loc.F("{0} API key (translation)", name);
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

        _keyBox = new TextBox { UseSystemPasswordChar = true, Text = apiKey };
        var show = new HudToggleRow { Text = Loc.T("Show key"), Height = 44, Margin = new Padding(3, 0, 0, 6) };
        show.CheckedChanged += (_, _) => _keyBox.UseSystemPasswordChar = !show.Checked;
        _status = new Label { AutoSize = true, Text = " ", ForeColor = SystemColors.GrayText, UseMnemonic = false, Margin = new Padding(3, 0, 3, 10) };

        var save = new Button { Text = Loc.T("Save") };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        _test = new Button { Text = Loc.T("Test") };
        var clear = new Button { Text = Loc.T("Clear") };
        save.Click += (_, _) => {
            Result = _keyBox.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        };
        clear.Click += (_, _) => {
            _keyBox.Text = "";
            _status.Text = " ";
            _keyBox.Select();
        };
        _test.Click += async (_, _) => await TestAsync();
        AcceptButton = save;
        CancelButton = cancel;

        var column = DialogTheme.Column(420);
        DialogTheme.Row(column, new Label {
            AutoSize = true, ForeColor = SystemColors.GrayText, UseMnemonic = false, Margin = new Padding(3, 0, 3, 14),
            Text = Loc.F("Enter your {0} API key, then choose {0} as the translation provider.", name),
        });
        _keyBox.Margin = new Padding(0, 0, 0, 8);
        DialogTheme.Row(column, _keyBox);
        DialogTheme.Row(column, show);
        DialogTheme.Row(column, _status);
        DialogTheme.Row(column, DialogTheme.Footer(_test, clear));
        DialogTheme.Row(column, DialogTheme.Footer(save, cancel));
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    private async Task TestAsync() {
        string key = _keyBox.Text.Trim();
        if (key.Length == 0) {
            _status.ForeColor = HudTheme.InkSoft;
            _status.Text = Loc.T("Enter a key first.");
            return;
        }
        _test.Enabled = false;
        _status.ForeColor = HudTheme.InkSoft;
        _status.Text = Loc.T("Testing…");
        var started = DateTime.UtcNow;
        string? error = null;
        try {
            await ApiTranslation.TranslateAsync(_provider, "مرحبا", "en", key, CancellationToken.None);
        } catch (Exception ex) {
            error = ApiTranslation.ErrorFor(ex, _provider);
        }
        if (IsDisposed) {
            return;
        }
        _test.Enabled = true;
        if (error == null) {
            _status.ForeColor = HudTheme.Positive;
            _status.Text = Loc.F("The key works ({0} ms).", (int)(DateTime.UtcNow - started).TotalMilliseconds);
        } else {
            _status.ForeColor = HudTheme.Negative;
            _status.Text = error;
        }
    }
}
