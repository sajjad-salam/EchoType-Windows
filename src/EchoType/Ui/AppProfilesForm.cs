using System.Diagnostics;
using EchoType.Translation;

namespace EchoType.Ui;

/// <summary>
/// The per-app profiles: groups of apps (process names) with optional overrides for
/// Auto Enter, Auto Clean, the cleaning prompt and the Translate language.
/// </summary>
internal sealed class AppProfilesForm : ListDialog {

    private const string IraqiChatPrompt =
        "Clean up this dictated chat message. It is in Iraqi Arabic dialect and may mix in English words: "
        + "keep the Iraqi dialect words and spelling exactly as spoken — do not convert them to Modern Standard Arabic. "
        + "Remove filler words, repeated words and false starts; if I corrected myself keep only the final version; "
        + "add light punctuation. Keep it short and casual like a chat message. "
        + "Reply with ONLY the cleaned text, no quotes, no explanation.";

    private readonly string _globalPrompt;
    private readonly string _modelName;

    public List<AppProfile> Result { get; }

    public AppProfilesForm(IEnumerable<AppProfile> profiles, string globalPrompt, string modelName)
        : base(Loc.T("Per-app profiles"),
            Loc.T("Override Auto Enter, Auto Clean and the Translate language for the app you start dictating in"),
            Loc.T("Add profile"), new Size(500, 560)) {
        Result = profiles.Select(Clone).ToList();
        _globalPrompt = globalPrompt;
        _modelName = modelName;
        var examples = new LinkLabel { Text = Loc.T("Add examples"), AutoSize = true, Margin = new Padding(3, 0, 3, 12) };
        examples.LinkClicked += (_, _) => AddExamples();
        Build(examples);
    }

    private static AppProfile Clone(AppProfile p) => new() {
        Apps = [.. p.Apps],
        PressEnter = p.PressEnter,
        AutoClean = p.AutoClean,
        CleanPrompt = p.CleanPrompt,
        TranslateTo = p.TranslateTo,
    };

    protected override (string, string) Empty => (Loc.T("No profiles yet"), Loc.T("Every app uses your main settings."));

    protected override IEnumerable<(string, string, Action, Action)> Entries() =>
        Result.Select(p => (p.DisplayName, Describe(p), (Action)(() => Edit(p)), (Action)(() => Result.Remove(p))));

    private static string Describe(AppProfile p) {
        var parts = new List<string>();
        if (p.PressEnter is { } enter) {
            parts.Add(Loc.T("Auto Enter") + ": " + Loc.T(enter ? "On" : "Off"));
        }
        if (p.AutoClean is { } clean) {
            parts.Add(Loc.T("Auto Clean") + ": " + Loc.T(clean ? "On" : "Off"));
        }
        if (GoogleTranslation.Languages.FirstOrDefault(l => l.Code == p.TranslateTo).Name is { } language) {
            parts.Add(Loc.T("Translate to") + ": " + language);
        }
        return parts.Count == 0 ? Loc.T("Same as main settings") : string.Join("  ·  ", parts);
    }

    protected override void AddNew() => Edit(null);

    private void Edit(AppProfile? profile) {
        using var form = new AppProfileForm(profile ?? new AppProfile(), profile == null, _globalPrompt, _modelName);
        if (form.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        if (profile == null) {
            Result.Add(form.Result);
        } else {
            Result[Result.IndexOf(profile)] = form.Result;
        }
        Changed = true;
        Rebuild();
    }

    private void AddExamples() {
        Result.Add(new AppProfile {
            Apps = ["Telegram", "WhatsApp"],
            PressEnter = true,
            AutoClean = true,
            CleanPrompt = IraqiChatPrompt,
        });
        Result.Add(new AppProfile {
            Apps = ["Code", "Obsidian"],
            PressEnter = false,
            AutoClean = false,
        });
        foreach (var profile in Result) {
            profile.Normalize();
        }
        Changed = true;
        Rebuild();
    }
}

/// <summary>Adds or edits one per-app profile.</summary>
internal sealed class AppProfileForm : GlassDialog {

    private readonly string _globalPrompt;
    private readonly string _modelName;
    private readonly TextBox _apps;
    private readonly HudSegmented _enter;
    private readonly HudSegmented _clean;
    private readonly GlassComboBox _translate;
    private readonly HudSettingRow _promptRow;
    private readonly Label _error;
    private string _prompt;

    public AppProfile Result { get; private set; } = new();

    public AppProfileForm(AppProfile profile, bool isNew, string globalPrompt, string modelName) {
        _globalPrompt = globalPrompt;
        _modelName = modelName;
        _prompt = profile.CleanPrompt;

        Text = Loc.T(isNew ? "Add profile" : "Edit profile");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _apps = new TextBox { Text = profile.DisplayName, PlaceholderText = "Telegram, WhatsApp" };
        _error = DialogTheme.ErrorLine();
        _apps.TextChanged += (_, _) => _error.Text = "";
        var addApp = new Button { Text = Loc.T("Add running app ▾"), AutoSize = true, Margin = new Padding(0, 0, 0, 16) };
        addApp.Click += (_, _) => ShowRunningApps(addApp);
        string[] choices = [Loc.T("Global"), Loc.T("On"), Loc.T("Off")];
        _enter = new HudSegmented { Items = choices };
        _enter.SetSilent(ToIndex(profile.PressEnter));
        _clean = new HudSegmented { Items = choices };
        _clean.SetSilent(ToIndex(profile.AutoClean));
        var editPrompt = new HudButton { Text = Loc.T("Edit…"), Font = HudTheme.SmallBold };
        editPrompt.Click += (_, _) => EditPrompt();
        _promptRow = new HudSettingRow { Title = Loc.T("Cleaning prompt"), Height = 58, Margin = new Padding(3, 0, 0, 14) };
        _promptRow.SetTrailing(editPrompt, 110);
        ShowPrompt();
        _translate = new GlassComboBox { Font = HudTheme.BodyText, ItemHeight = 30 };
        _translate.Items.Add(Loc.T("Global"));
        foreach (var (_, name) in GoogleTranslation.Languages) {
            _translate.Items.Add(name);
        }
        _translate.SelectedIndex = 1 + GoogleTranslation.Languages.ToList().FindIndex(l => l.Code == profile.TranslateTo);

        var save = new Button { Text = Loc.T("Save") };
        save.Click += (_, _) => Save();
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        AcceptButton = save;
        CancelButton = cancel;

        var column = DialogTheme.Column(400);
        DialogTheme.Field(column, Loc.T("Apps"), _apps,
            Loc.T("App names, comma separated. If two profiles list the same app, the first one wins."));
        DialogTheme.Row(column, addApp);
        DialogTheme.Field(column, Loc.T("Auto Enter"), _enter);
        DialogTheme.Field(column, Loc.T("Auto Clean"), _clean);
        DialogTheme.Row(column, _promptRow);
        DialogTheme.Field(column, Loc.T("Translate to"), _translate);
        DialogTheme.Row(column, _error);
        DialogTheme.Row(column, DialogTheme.Footer(save, cancel));
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    private static int ToIndex(bool? value) => value switch { null => 0, true => 1, false => 2 };

    private static bool? FromIndex(int index) => index switch { 1 => true, 2 => false, _ => null };

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _apps.Select();
        _apps.SelectionStart = _apps.TextLength;
    }

    private void ShowPrompt() {
        _promptRow.Description = _prompt.Length == 0 ? Loc.T("(global prompt)") : Shorten(_prompt);
        _promptRow.Invalidate();
    }

    private static string Shorten(string text) {
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= 60 ? text : text[..59] + "…";
    }

    private void EditPrompt() {
        using var form = new CleanPromptForm(_prompt.Length > 0 ? _prompt : _globalPrompt, _modelName);
        if (form.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        // Saving the global prompt unchanged keeps this profile following later global edits.
        _prompt = form.Result == _globalPrompt.Trim() ? "" : form.Result;
        if (_prompt.Length > 0 && _clean.SelectedIndex == 0) {
            _clean.SelectedIndex = 1;
        }
        ShowPrompt();
    }

    private void ShowRunningApps(Control anchor) {
        var menu = new ContextMenuStrip();
        foreach (string name in RunningAppNames()) {
            menu.Items.Add(name, null, (_, _) => AddApp(name));
        }
        if (menu.Items.Count == 0) {
            menu.Items.Add(new ToolStripMenuItem(Loc.T("No apps with windows found")) { Enabled = false });
        }
        DialogTheme.StyleMenu(menu);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(anchor, new Point(0, anchor.Height));
    }

    private static List<string> RunningAppNames() {
        int self = Environment.ProcessId;
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses()) {
            using (p) {
                try {
                    if (p.Id != self && p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle.Length > 0
                        && p.ProcessName is not ("explorer" or "ApplicationFrameHost" or "TextInputHost")) {
                        names.Add(p.ProcessName);
                    }
                } catch {
                    // Exited or access denied — skip.
                }
            }
        }
        return [.. names];
    }

    private void AddApp(string name) {
        var apps = SplitApps(_apps.Text);
        if (!apps.Contains(name, StringComparer.OrdinalIgnoreCase)) {
            apps.Add(name);
            _apps.Text = string.Join(", ", apps);
        }
    }

    private static List<string> SplitApps(string? text) =>
        (text ?? "").Split(new[] { ',', '،', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(AppProfile.NormalizeApp)
            .Where(a => a.Length > 0)
            .ToList();

    private void Save() {
        var profile = new AppProfile {
            Apps = SplitApps(_apps.Text),
            PressEnter = FromIndex(_enter.SelectedIndex),
            AutoClean = FromIndex(_clean.SelectedIndex),
            CleanPrompt = _prompt,
            TranslateTo = _translate.SelectedIndex > 0 ? GoogleTranslation.Languages[_translate.SelectedIndex - 1].Code : "",
        };
        profile.Normalize();
        if (profile.Apps.Count == 0) {
            _error.Text = Loc.T("Add at least one app.");
            GlassInput.Reject(_apps);
            return;
        }
        Result = profile;
        DialogResult = DialogResult.OK;
        Close();
    }
}
