using EchoType.Health;
using EchoType.Hotkey;
using EchoType.Native;
using EchoType.Translation;

namespace EchoType.Ui;

internal enum AppShortcut {
    Dictation,
    SecondDictation,
    AskModel,
    Translate,
    TranslateSelection,
    AddWordReplacement,
    PressEnter,
    AutoClean,
    ModelWindow,
    ChatGptWindow,
    GeminiWindow,
    ClaudeWindow,
    ChatGpt,
    Gemini,
    Claude,
    PasteLast,
    CancelProcessing,
    ActionPalette,
}

internal interface IAppWindowHost {
    Settings Settings { get; }
    HotkeyMonitor Hotkey { get; }
    AppPhase Phase { get; }
    bool LoggedIn { get; }
    bool Online { get; }
    bool PageReady { get; }
    string ModelName { get; }
    string CleanModelName { get; }
    bool CleanWindowVisible { get; }
    void SetAutoClean(bool value);
    void SetCleanModel(TranscriptionProvider provider);
    void ToggleCleanWindow();
    void EditCleanPrompt();
    string AskModelName { get; }
    bool AskWindowVisible { get; }
    void SetAskModel(TranscriptionProvider provider);
    void ToggleAskWindow();
    void EditTranslationKey(TranslationProvider provider);
    void EditWordReplacements();
    /// <summary>Opens the editor for a shortcut, or for a new one when null.</summary>
    void EditTextShortcut(TextShortcut? shortcut);
    void DeleteTextShortcut(TextShortcut shortcut);
    void SetTextShortcutsEnabled(bool value);
    void EditWorkspaceModes();
    void EditAppProfiles();
    bool LoginWindowVisible { get; }
    float MicLevel { get; }
    /// <summary>Fills the live voice spectrum (0–1 per bar); false when none is available.</summary>
    bool CopyMicSpectrum(float[] dest);
    string StatusText { get; }
    /// <summary>Saves the interface language ("en" / "ar") and restarts EchoType to apply it.</summary>
    void SetUiLanguage(string code);
    void SetShowAskReplyWindow(bool value);
    event Action? UiChanged;
    void SelectModel(TranscriptionProvider provider);
    void SelectFastestModel();
    void OpenModel(TranscriptionProvider provider);
    void SetToggleRecording(bool toggle);
    void SetMuteOthers(bool value);
    void SetRecordingSoundsEnabled(bool value);
    void SetLongDictation(bool value);
    void SetTranslateLanguage(string code);
    void SetTranslateSelectionLanguage(string code);
    void SetPressEnterAfterPaste(bool value);
    void SetKeepTranscriptOnClipboard(bool value);
    void SetStartWithWindows(bool value);
    bool TrySetShortcut(AppShortcut shortcut, int vk);
    bool TrySetTranslateChord(HotkeyChord chord);
    bool TrySetTranslateSelectionChord(HotkeyChord chord);
    bool TrySetAddWordReplacementChord(HotkeyChord chord);
    bool TrySetDictationChord(HotkeyChord chord);
    bool TrySetSecondDictationChord(HotkeyChord chord);
    void ToggleLoginWindow();
    void OpenCommands();
    void OpenLog();
    void Quit();

    // Health card and setup wizard
    IReadOnlyList<EchoType.Health.HealthItem> Health { get; }
    void FixHealth(string id);
    void ShowSetupWizard();
    // History
    void OpenHistory();
    void SetHistoryEnabled(bool value);
    void SetHistoryLimit(int limit);
    bool TrySetPasteLastChord(HotkeyChord chord);
    // Cancel a stuck transcription
    bool TrySetCancelProcessingChord(HotkeyChord chord);
    void SetCancelOnDoubleRightClick(bool value);
    // Action palette and spoken prefixes
    bool TrySetActionPaletteChord(HotkeyChord chord);
    void SetVoicePrefixes(bool value);
    // Reliability and updates
    void SetAutoFailover(bool value);
    string UpdateStatus { get; }
    bool UpdateAvailable { get; }
    bool UpdateBusy { get; }
    void CheckForUpdates();
    void InstallUpdate();
    void SkipUpdate();
    void SetCheckForUpdates(bool value);
    void SetRemoteSelectors(bool value);
    // Advanced options and settings transfer
    void SetTranslationProvider(TranslationProvider provider);
    void SetProgressPillHideMs(int ms);
    void SetAppTheme(string id);
    void SetHudStyle(HudStyle style);
    void SetHudTone(HudTone tone);
    void PreviewHud();
    void OpenConfigFolder();
    void OpenSoundsFolder();
    void ExportSettings();
    void ImportSettings();
}

/// <summary>
/// Main EchoType window, laid out like a phone app: one narrow column of glass cards and a
/// floating bar of five tabs at the bottom. Tools and Settings are lists whose rows open a
/// page of their own, one level deep, with a back arrow.
/// </summary>
internal sealed class AppWindow : Form, IGlassHost {

    private const int TabBarHeightDip = 92;
    private const int HeaderHeightDip = 92;
    private const int PagePadDip = 20;
    /// <summary>Content stays a readable column when the window is widened.</summary>
    private const int MaxContentDip = 680;

    // Segoe Fluent Icons / MDL2 Assets code points.
    private const string GlyphHome = "\uE80F";
    private const string GlyphText = "\uE8D2";
    private const string GlyphTools = "\uE74C";
    private const string GlyphKeyboard = "\uE765";
    private const string GlyphSettings = "\uE713";
    private const string GlyphClean = "\uE8E6";
    private const string GlyphChat = "\uE8BD";
    private const string GlyphGlobe = "\uE774";
    private const string GlyphCommand = "\uE756";
    private const string GlyphReplace = "\uE8AB";
    private const string GlyphWorkspace = "\uE7C4";
    private const string GlyphHistory = "\uE81C";
    private const string GlyphMic = "\uE720";
    private const string GlyphPaste = "\uE77F";
    private const string GlyphApps = "\uE71D";
    private const string GlyphWindows = "\uE8A7";
    private const string GlyphAppearance = "\uE790";
    private const string GlyphUpdate = "\uE895";
    private const string GlyphAdvanced = "\uE90F";

    /// <summary>Health card rows in display order; rows the host doesn't report are hidden.</summary>
    private static readonly (string Id, string Title)[] HealthIds = [
        ("mic", "Microphone"), ("webview", "WebView2 runtime"),
        ("chatgpt", "ChatGPT"), ("gemini", "Gemini"), ("claude", "Claude"),
        ("clean", "Cleaning model"), ("ask", "Ask model"),
    ];

    /// <summary>The tab to open on when the window is created again.</summary>
    private static int _lastTab;

    private readonly IAppWindowHost _host;
    private readonly Icon _appIcon = new(typeof(Program), "AppIcon.ico");
    private readonly GlassPanel _tabBar;
    private readonly GlassPanel _header;
    private readonly GlassScroller _scrollHost;
    private readonly List<Page> _pages = [];
    private readonly Dictionary<Control, int> _rowHeights = [];
    private readonly HudCard _statusCard;
    private readonly HudButton _loginButton;
    private readonly HudSegmented _modelSeg;
    private readonly HudSegmented _modeSeg;
    private readonly HudHotkeyRow _dictationKey;
    private readonly HudHotkeyRow _secondDictationKey;
    private readonly HudToggleRow _cleanToggle;
    private readonly HudSegmented _cleanSeg;
    private readonly HudHotkeyRow _cleanKey;
    private readonly HudButton _cleanWindowButton;
    private readonly HudSegmented _askSeg;
    private readonly HudHotkeyRow _askModelKey;
    private readonly HudToggleRow _askPopupToggle;
    private readonly HudButton _askWindowButton;
    private readonly HudHotkeyRow _translateKey;
    private readonly HudHotkeyRow _translateSelectionKey;
    private readonly HudHotkeyRow _addWordKey;
    private readonly ComboBox _translateLanguage;
    private readonly ComboBox _translateSelectionLanguage;
    private readonly ComboBox _translationProvider;
    private readonly HudButton _groqKeyButton;
    private readonly HudButton _geminiKeyButton;
    private readonly HudHotkeyRow _chatgptKey;
    private readonly HudHotkeyRow _geminiKey;
    private readonly HudHotkeyRow _claudeKey;
    private readonly HudHotkeyRow _enterKey;
    private readonly HudHotkeyRow _windowKey;
    private readonly HudHotkeyRow _chatgptWindowKey;
    private readonly HudHotkeyRow _geminiWindowKey;
    private readonly HudHotkeyRow _claudeWindowKey;
    private readonly HudCommandList _commands;
    private readonly HudToggleRow _muteToggle;
    private readonly HudToggleRow _recordingSoundsToggle;
    private readonly HudToggleRow _longDictationToggle;
    private readonly HudToggleRow _textShortcutsToggle;
    private readonly HudSectionLabel _shortcutsLabel;
    private readonly HudCard _shortcutsCard;
    private readonly Page _shortcutsPage;
    private readonly Page _settingsPage;
    private readonly HudBackButton _back;
    /// <summary>What the shortcut rows were last built from.</summary>
    private List<(TextShortcut Item, string Trigger, string Preview)> _shortcutsShown = [];
    /// <summary>The first thing that needs fixing, on Home; the card hides when all is well.</summary>
    private readonly HudSectionLabel _problemLabel;
    private readonly HudCard _problemCard;
    private readonly HudSettingRow _problemRow;
    private readonly HudButton _problemButton;
    private string _problemId = "";
    private readonly HudToggleRow _enterToggle;
    private readonly HudToggleRow _clipboardToggle;
    private readonly HudToggleRow _startupToggle;
    private readonly HudSegmented _languageSeg;
    private readonly Dictionary<string, HudSettingRow> _healthRows = [];
    private readonly Dictionary<string, HudButton> _healthButtons = [];
    /// <summary>Rows currently left out of their card's layout (e.g. health checks that don't apply).</summary>
    private readonly HashSet<Control> _collapsed = [];
    private readonly System.Windows.Forms.Timer _healthTick;
    private readonly HudToggleRow _historyToggle;
    private readonly GlassStepper _historyLimit;
    private readonly HudHotkeyRow _pasteLastKey;
    private readonly HudHotkeyRow _cancelKey;
    private readonly HudToggleRow _cancelRightClickToggle;
    private readonly HudHotkeyRow _paletteKey;
    private readonly HudToggleRow _voicePrefixToggle;
    private readonly HudSettingRow _updateRow;
    private readonly HudButton _updateButton;
    private readonly HudSettingRow _skipUpdateRow;
    private readonly HudToggleRow _updatesToggle;
    private readonly HudToggleRow _remoteSelectorsToggle;
    private readonly HudToggleRow _failoverToggle;
    private readonly GlassStepper _pillMs;
    private readonly HudSegmented _hudToneSeg;
    private readonly HudStyleGallery _hudGallery;
    private readonly ThemeGallery _themeGallery;
    private readonly TextBox _search;
    private readonly GlassField _searchField;
    private readonly ListBox _searchResults;
    private readonly List<SearchEntry> _searchIndex = [];
    private readonly Dictionary<HudCard, Page> _cardPage = [];
    private List<SearchEntry> _searchShown = [];

    /// <summary>A searchable setting: its words, the page it lives on and the row to scroll to.</summary>
    private sealed record SearchEntry(string Title, string? Description, Page Page, Control Row);
    private readonly string _version;
    private readonly float[] _spectrum = new float[24];
    private readonly System.Windows.Forms.Timer _tick;
    private readonly float[] _bars = new float[24];

    private HudHotkeyRow? _capturing;
    private Page? _page;
    private List<Page> Tabs => _pages.Where(p => p.Parent == null).ToList();
    private float _time;
    private float _smoothed;
    private long _tickedAt;
    /// <summary>Left edge of the capsule behind the current tab; glides between tabs.</summary>
    private readonly Spring _navSlide = new(-1, 0.42f, 0.74f, rest: 0.1f);
    /// <summary>0–1 as a new page's title arrives.</summary>
    private readonly Spring _titleIn = new(1, 0.40f, 0.85f);
    private bool _syncing;
    private bool _layingOut;
    private bool _trayHintShown;
    private int _dragX;
    private int _dragY;
    private bool _dragging;

    private sealed class Page {
        /// <summary>This page's tab in the bottom bar; null for a page opened from a list.</summary>
        public HudNavItem? Nav { get; init; }
        /// <summary>Where the back arrow leads; null for a tab.</summary>
        public Page? Parent { get; init; }
        public required GlassPanel Body { get; init; }
        public required string Title { get; init; }
        public required string Subtitle { get; init; }
        public List<Control> Blocks { get; } = [];
    }

    public AppWindow(IAppWindowHost host) {
        _host = host;
        _version = typeof(AppWindow).Assembly.GetName().Version?.ToString(3) ?? "";

        Text = "EchoType";
        Icon = _appIcon;
        // Keep the native Windows frame. It provides reliable close/minimize hit
        // targets, DPI handling, snapping, keyboard access and accessibility.
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ShowInTaskbar = true;
        MinimumSize = new Size(400, 560);
        Size = new Size(500, 860);
        BackColor = HudTheme.Paper;
        ForeColor = HudTheme.Ink;
        DoubleBuffered = true;
        KeyPreview = true;
        Font = HudTheme.BodyText;

        _tabBar = new GlassPanel {
            Dock = DockStyle.Bottom,
            Height = TabBarHeightDip,
            BackColor = HudTheme.PaperSide,
            TabIndex = 2,
        };
        _tabBar.Decorate += PaintTabBar;
        HookDrag(_tabBar);

        _header = new GlassPanel {
            Dock = DockStyle.Top,
            Height = HeaderHeightDip,
            BackColor = HudTheme.Paper,
            TabIndex = 0,
        };
        _header.Paint += OnHeaderPaint;
        HookDrag(_header);

        _scrollHost = new GlassScroller {
            Dock = DockStyle.Fill,
            BackColor = HudTheme.Paper,
            TabIndex = 1,
        };
        _scrollHost.ClientSizeChanged += (_, _) => Relayout();

        // ── Home ──────────────────────────────────────────────
        var home = AddTab(GlyphHome, Loc.T("Home"), Loc.T("Speak, and it is typed for you."));
        _statusCard = AddCard(home);
        _statusCard.Dividers = false;
        _statusCard.Inked = true;
        _statusCard.Paint += OnStatusCardPaint;
        _loginButton = MakeButton(Loc.T("Open window"), HudButton.Kind.Inverse);
        _loginButton.Click += (_, _) => _host.ToggleLoginWindow();
        _statusCard.Controls.Add(_loginButton);

        _problemLabel = AddSection(home, Loc.T("Needs your attention"));
        _problemCard = AddCard(home);
        _problemButton = MakeButton(Loc.T("Open"), HudButton.Kind.Primary);
        _problemButton.Click += (_, _) => {
            _host.FixHealth(_problemId);
            SyncHealth();
        };
        _problemRow = new HudSettingRow();
        _problemRow.SetTrailing(_problemButton, 150);
        AddRowControl(_problemCard, _problemRow, 62);

        AddSection(home, Loc.T("Dictation"));
        var dictation = AddCard(home);
        _modeSeg = new HudSegmented { Items = [Loc.T("Hold to talk"), Loc.T("Press to start/stop")] };
        _modeSeg.SelectedIndexChanged += (_, _) => {
            if (!_syncing) {
                _host.SetToggleRecording(_modeSeg.SelectedIndex == 1);
            }
        };
        AddRow(dictation, Loc.T("Recording mode"), null, _modeSeg, 300);
        _modelSeg = TranscriptionModelSegmented();
        AddRow(dictation, Loc.T("Transcription model"), null, _modelSeg, 300);
        _enterToggle = AddToggle(dictation, Loc.T("Press Enter after paste"), null,
            toggle => _host.SetPressEnterAfterPaste(toggle.Checked));
        var homeLinks = AddCard(home);
        AddLink(homeLinks, GlyphHistory, Loc.T("History"), Loc.T("Search, copy, paste again or fix a misheard word."), () => _host.OpenHistory());

        // ── Shortcuts ─────────────────────────────────────────
        _shortcutsPage = AddTab(GlyphText, Loc.T("Shortcuts"), Loc.T("Type the word, press Space, and its text is pasted."));
        var newCard = AddCard(_shortcutsPage);
        newCard.Bare = true;
        var newShortcut = MakeButton("+  " + Loc.T("New shortcut"), HudButton.Kind.Primary);
        newShortcut.Font = HudTheme.BodyBold;
        newShortcut.Click += (_, _) => _host.EditTextShortcut(null);
        AddRowControl(newCard, newShortcut, 54);
        IndexRow(newCard, newShortcut, Loc.T("New shortcut"), Loc.T("Text shortcuts"));
        _shortcutsLabel = AddSection(_shortcutsPage, Loc.T("Your shortcuts"));
        _shortcutsCard = AddCard(_shortcutsPage);
        var shortcutOptions = AddCard(_shortcutsPage);
        _textShortcutsToggle = AddToggle(shortcutOptions, Loc.T("Expand text shortcuts"),
            Loc.T("Turn off to type these words normally."),
            toggle => _host.SetTextShortcutsEnabled(toggle.Checked));

        // ── Tools ─────────────────────────────────────────────
        var tools = AddTab(GlyphTools, Loc.T("Tools"), Loc.T("Extra things EchoType can do with your words."));
        var smart = AddCard(tools);
        var cleanPage = AddSubPage(tools, Loc.T("Auto Clean"), Loc.T("A second model tidies each transcript before it is pasted."));
        AddLink(smart, GlyphClean, cleanPage, Loc.T("Removes filler words and fixes mistakes."));
        var askPage = AddSubPage(tools, Loc.T("Ask model"), Loc.T("Answers what you say with the Ask shortcut."));
        AddLink(smart, GlyphChat, askPage, Loc.T("Ask a question by voice."));
        var translate = AddSubPage(tools, Loc.T("Translate"), Loc.T("Your speech, or text you select."));
        AddLink(smart, GlyphGlobe, translate, Loc.T("Your speech, or text you select."));
        AddSection(tools, Loc.T("Your lists"));
        var lists = AddCard(tools);
        AddLink(lists, GlyphReplace, Loc.T("Find & replace"), Loc.T("Correct words or phrases in every transcript."), () => _host.EditWordReplacements());
        AddLink(lists, GlyphCommand, Loc.T("Custom commands"), Loc.T("Your own prompts, run on what you dictate."), () => _host.OpenCommands());
        AddLink(lists, GlyphWorkspace, Loc.T("Workspace modes"), Loc.T("Say a word to press a shortcut."), () => _host.EditWorkspaceModes());

        var clean = AddCard(cleanPage);
        _cleanToggle = AddToggle(clean, Loc.T("Auto Clean dictation"), null,
            toggle => _host.SetAutoClean(toggle.Checked));
        _cleanSeg = ModelSegmented(provider => _host.SetCleanModel(provider));
        AddRow(clean, Loc.T("Cleaning model"), Loc.T("Also runs your custom commands."), _cleanSeg, 300);
        var cleanPrompt = MakeButton(Loc.T("Edit…"), HudButton.Kind.Ghost);
        cleanPrompt.Click += (_, _) => _host.EditCleanPrompt();
        AddRow(clean, Loc.T("Cleaning prompt"), Loc.T("The instructions sent with each transcript."), cleanPrompt, 120);
        _cleanWindowButton = MakeButton(Loc.T("Open window"), HudButton.Kind.Ghost);
        _cleanWindowButton.Click += (_, _) => _host.ToggleCleanWindow();
        AddRow(clean, Loc.T("Model window"), Loc.T("Sign in, or watch the cleaning model work."), _cleanWindowButton, 190);

        var ask = AddCard(askPage);
        _askSeg = ModelSegmented(provider => _host.SetAskModel(provider));
        AddRow(ask, Loc.T("Ask model"), null, _askSeg, 300);
        _askPopupToggle = AddToggle(ask, Loc.T("Show Ask model replies in a popup"),
            Loc.T("When off, the reply is pasted into the field you started in."),
            toggle => _host.SetShowAskReplyWindow(toggle.Checked));
        _askWindowButton = MakeButton(Loc.T("Open window"), HudButton.Kind.Ghost);
        _askWindowButton.Click += (_, _) => _host.ToggleAskWindow();
        AddRow(ask, Loc.T("Model window"), Loc.T("Sign in, or continue the conversation."), _askWindowButton, 190);

        var translateCard = AddCard(translate);
        _translateLanguage = MakeLanguageCombo(code => _host.SetTranslateLanguage(code));
        AddRow(translateCard, Loc.T("Translate speech to"), null, _translateLanguage, 200, heightDip: 0);
        _translateSelectionLanguage = MakeLanguageCombo(code => _host.SetTranslateSelectionLanguage(code));
        AddRow(translateCard, Loc.T("Translate selection to"), null, _translateSelectionLanguage, 200, heightDip: 0);
        _translationProvider = MakeTranslateCombo();
        foreach (TranslationProvider provider in Enum.GetValues<TranslationProvider>()) {
            _translationProvider.Items.Add(ApiTranslation.Name(provider));
        }
        _translationProvider.SelectedIndexChanged += (_, _) => {
            if (!_syncing && _translationProvider.SelectedIndex >= 0) {
                _host.SetTranslationProvider((TranslationProvider)_translationProvider.SelectedIndex);
            }
        };
        AddRow(translateCard, Loc.T("Translation provider"), null, _translationProvider, 200, heightDip: 0);
        _groqKeyButton = MakeButton(Loc.T("Add key…"), HudButton.Kind.Ghost);
        _groqKeyButton.Click += (_, _) => _host.EditTranslationKey(TranslationProvider.Groq);
        AddRow(translateCard, Loc.T("Groq API key"), null, _groqKeyButton, 150);
        _geminiKeyButton = MakeButton(Loc.T("Add key…"), HudButton.Kind.Ghost);
        _geminiKeyButton.Click += (_, _) => _host.EditTranslationKey(TranslationProvider.Gemini);
        AddRow(translateCard, Loc.T("Gemini API key"), null, _geminiKeyButton, 150);

        // ── Keys: every keyboard shortcut, and nowhere else ───
        var keys = AddTab(GlyphKeyboard, Loc.T("Keys"), Loc.T("Click a key to change it. ✕ removes it."));
        AddSection(keys, Loc.T("Dictation"));
        var dictationKeys = AddCard(keys);
        _dictationKey = AddHotkey(dictationKeys, Loc.T("Dictation key"), AppShortcut.Dictation, optional: false);
        _dictationKey.MultiKey = true;
        _secondDictationKey = AddHotkey(dictationKeys, Loc.T("Second dictation key"), AppShortcut.SecondDictation);
        _secondDictationKey.MultiKey = true;
        _askModelKey = AddHotkey(dictationKeys, Loc.T("Ask model"), AppShortcut.AskModel);
        AddSection(keys, Loc.T("Cancel"));
        var cancelKeys = AddCard(keys);
        _cancelKey = AddHotkey(cancelKeys, Loc.T("Cancel processing"), AppShortcut.CancelProcessing);
        _cancelKey.MultiKey = true;
        _cancelRightClickToggle = AddToggle(cancelKeys, Loc.T("Double right-click to cancel"),
            Loc.T("Stops a transcription that is stuck. Works anywhere, only while EchoType is processing."),
            toggle => _host.SetCancelOnDoubleRightClick(toggle.Checked));
        AddSection(keys, Loc.T("Text"));
        var textKeys = AddCard(keys);
        _translateKey = AddHotkey(textKeys, Loc.T("Translate speech"), AppShortcut.Translate);
        _translateKey.MultiKey = true;
        _translateSelectionKey = AddHotkey(textKeys, Loc.T("Translate selection"), AppShortcut.TranslateSelection);
        _translateSelectionKey.MultiKey = true;
        _addWordKey = AddHotkey(textKeys, Loc.T("Add word replacement"), AppShortcut.AddWordReplacement);
        _addWordKey.MultiKey = true;
        _pasteLastKey = AddHotkey(textKeys, Loc.T("Paste last result"), AppShortcut.PasteLast);
        _pasteLastKey.MultiKey = true;
        AddSection(keys, Loc.T("Turn on or off"));
        var switchKeys = AddCard(keys);
        _cleanKey = AddHotkey(switchKeys, Loc.T("Auto Clean on/off"), AppShortcut.AutoClean);
        _enterKey = AddHotkey(switchKeys, Loc.T("Auto Enter on/off"), AppShortcut.PressEnter);
        _paletteKey = AddHotkey(switchKeys, Loc.T("Action palette"), AppShortcut.ActionPalette);
        _paletteKey.MultiKey = true;
        AddSection(keys, Loc.T("Models"));
        var modelKeys = AddCard(keys);
        _chatgptKey = AddHotkey(modelKeys, Loc.T("Switch to ChatGPT"), AppShortcut.ChatGpt);
        _geminiKey = AddHotkey(modelKeys, Loc.T("Switch to Gemini"), AppShortcut.Gemini);
        _claudeKey = AddHotkey(modelKeys, Loc.T("Switch to Claude"), AppShortcut.Claude);
        _windowKey = AddHotkey(modelKeys, Loc.T("Open model window"), AppShortcut.ModelWindow);
        _chatgptWindowKey = AddHotkey(modelKeys, Loc.T("ChatGPT window"), AppShortcut.ChatGptWindow);
        _geminiWindowKey = AddHotkey(modelKeys, Loc.T("Gemini window"), AppShortcut.GeminiWindow);
        _claudeWindowKey = AddHotkey(modelKeys, Loc.T("Claude window"), AppShortcut.ClaudeWindow);
        AddSection(keys, Loc.T("Custom commands"));
        var commandKeys = AddCard(keys);
        _commands = new HudCommandList { MaxRows = 40 };
        commandKeys.Controls.Add(_commands);

        // ── Settings ──────────────────────────────────────────
        var settings = _settingsPage = AddTab(GlyphSettings, Loc.T("Settings"), "");
        var groups = AddCard(settings);
        var dictationPage = AddSubPage(settings, Loc.T("Dictation"), Loc.T("Sounds, long recordings and pasting."));
        AddLink(groups, GlyphMic, dictationPage, Loc.T("Sounds, long recordings and pasting."));
        var modelsPage = AddSubPage(settings, Loc.T("Models"), Loc.T("Sign in, and check that everything works."));
        AddLink(groups, GlyphWindows, modelsPage, Loc.T("Sign in, and check that everything works."));
        var looks = AddSubPage(settings, Loc.T("Appearance"), Loc.T("Themes, and the pill you see while you speak."));
        AddLink(groups, GlyphAppearance, looks, Loc.T("Themes, and the pill you see while you speak."));
        AddLink(groups, GlyphApps, Loc.T("Per-app profiles"), Loc.T("Auto Enter, Auto Clean and Translate per app."), () => _host.EditAppProfiles());
        var updatesPage = AddSubPage(settings, Loc.T("Updates"), Loc.F("Version {0}", _version));
        AddLink(groups, GlyphUpdate, updatesPage, Loc.F("Version {0}", _version));
        var advanced = AddSubPage(settings, Loc.T("Advanced"), Loc.T("Backup, history, files and setup."));
        AddLink(groups, GlyphAdvanced, advanced, Loc.T("Backup, history, files and setup."));

        AddSection(settings, Loc.T("App"));
        var about = AddCard(settings);
        // Each name in its own language so it can be found whatever the current UI is.
        _languageSeg = new HudSegmented { Items = ["English", "العربية"] };
        _languageSeg.SelectedIndexChanged += (_, _) => {
            if (!_syncing) {
                _host.SetUiLanguage(_languageSeg.SelectedIndex == 1 ? Loc.ArabicCode : Loc.English);
            }
        };
        AddRow(about, Loc.T("Interface language") + (Loc.Arabic ? "" : " · اللغة"), Loc.T("EchoType restarts to apply it."), _languageSeg, 200);
        _startupToggle = AddToggle(about, Loc.T("Start EchoType with Windows"), null,
            toggle => _host.SetStartWithWindows(toggle.Checked));
        var quit = MakeButton(Loc.T("Quit"), HudButton.Kind.Danger);
        quit.Click += (_, _) => _host.Quit();
        AddRow(about, Loc.T("Quit EchoType"), Loc.T("Stops dictation and removes the tray icon."), quit, 120);

        // Settings › Dictation
        var recordingCard = AddCard(dictationPage);
        _recordingSoundsToggle = AddToggle(recordingCard, Loc.T("Recording sounds"),
            Loc.T("Play chimes when recording starts, is cut off, or its result is ready."),
            toggle => _host.SetRecordingSoundsEnabled(toggle.Checked));
        _muteToggle = AddToggle(recordingCard, Loc.T("Pause or mute other apps while dictating"), null,
            toggle => _host.SetMuteOthers(toggle.Checked));
        _longDictationToggle = AddToggle(recordingCard, Loc.T("Long dictation"),
            Loc.T("If the model cuts the recording off while you're still talking, EchoType restarts it and pastes everything as one text."),
            toggle => _host.SetLongDictation(toggle.Checked));
        _clipboardToggle = AddToggle(recordingCard, Loc.T("Keep transcript on clipboard"), null,
            toggle => _host.SetKeepTranscriptOnClipboard(toggle.Checked));
        _voicePrefixToggle = AddToggle(recordingCard, Loc.T("Spoken shortcuts"),
            Loc.T("Start with \"ask …\" / \"اسأل …\" or \"translate …\" / \"ترجم …\" to route a dictation."),
            toggle => _host.SetVoicePrefixes(toggle.Checked));

        // Settings › Models
        AddSection(modelsPage, Loc.T("Model windows"));
        var models = AddCard(modelsPage);
        AddModelLauncher(models, TranscriptionProvider.ChatGpt, "ChatGPT");
        AddModelLauncher(models, TranscriptionProvider.Gemini, "Gemini");
        AddModelLauncher(models, TranscriptionProvider.Claude, "Claude");
        _failoverToggle = AddToggle(models, Loc.T("Switch models when one stops working"),
            Loc.T("Signed out or page changed? EchoType moves to another signed-in model."),
            toggle => _host.SetAutoFailover(toggle.Checked));
        AddSection(modelsPage, Loc.T("Health"));
        var health = AddCard(modelsPage);
        foreach (var (id, title) in HealthIds) {
            string captured = id;
            var fix = MakeButton(Loc.T("Open"), HudButton.Kind.Ghost);
            fix.Click += (_, _) => {
                _host.FixHealth(captured);
                SyncHealth();
            };
            _healthRows[id] = AddRow(health, Loc.T(title), Loc.T("Checking…"), fix, 150);
            _healthButtons[id] = fix;
        }

        // Settings › Appearance
        AddSection(looks, Loc.T("Theme"));
        var themeCard = AddCard(looks);
        _themeGallery = new ThemeGallery();
        _themeGallery.ThemeChosen += id => _host.SetAppTheme(id);
        AddRowControl(themeCard, _themeGallery, ThemeGallery.HeightDip);
        IndexRow(themeCard, _themeGallery, Loc.T("Theme"),
            Loc.T("Match Windows") + " " + string.Join(' ', AppThemes.All.Select(t => Loc.T(t.Name))) + " " + Loc.T("Dark") + " " + Loc.T("Light"));

        AddSection(looks, Loc.T("Listening pill"));
        var pillCard = AddCard(looks);
        _hudToneSeg = new HudSegmented { Items = [Loc.T("Dark"), Loc.T("Light"), Loc.T("Windows"), Loc.T("App theme")] };
        _hudToneSeg.SelectedIndexChanged += (_, _) => {
            if (!_syncing) {
                _host.SetHudTone(_hudToneSeg.SelectedIndex switch {
                    1 => HudTone.Light,
                    2 => HudTone.System,
                    3 => HudTone.Theme,
                    _ => HudTone.Dark,
                });
            }
        };
        AddRow(pillCard, Loc.T("Pill colours"), Loc.T("The pill that slides up from the bottom while you speak."), _hudToneSeg, 340);
        _hudGallery = new HudStyleGallery();
        _hudGallery.StyleChosen += style => _host.SetHudStyle(style);
        AddRowControl(pillCard, _hudGallery, HudStyleGallery.HeightDip);
        IndexRow(pillCard, _hudGallery, Loc.T("Listening pill design"), Loc.T("Liquid Glass, Classic, Aurora, Glass, Neon, Minimal, Dots"));
        var previewButton = MakeButton(Loc.T("Show preview"), HudButton.Kind.Ghost);
        previewButton.Click += (_, _) => _host.PreviewHud();
        AddRow(pillCard, Loc.T("Preview"), Loc.T("Slides the pill up for a few seconds."), previewButton, 150);

        // Settings › Updates
        var updates = AddCard(updatesPage);
        _updateButton = MakeButton(Loc.T("Check now"), HudButton.Kind.Ghost);
        _updateButton.Click += (_, _) => {
            if (_host.UpdateAvailable) {
                _host.InstallUpdate();
            } else {
                _host.CheckForUpdates();
            }
        };
        _updateRow = AddRow(updates, Loc.T("EchoType updates"), "", _updateButton, 160);
        var skip = MakeButton(Loc.T("Skip this version"), HudButton.Kind.Ghost);
        skip.Click += (_, _) => _host.SkipUpdate();
        _skipUpdateRow = AddRow(updates, Loc.T("Not now"), Loc.T("No reminder until a newer version comes out."), skip, 180);
        _updatesToggle = AddToggle(updates, Loc.T("Check for updates automatically"), Loc.T("Once a day, from GitHub Releases."),
            toggle => _host.SetCheckForUpdates(toggle.Checked));
        _remoteSelectorsToggle = AddToggle(updates, Loc.T("Download page fixes"),
            Loc.T("When ChatGPT, Gemini or Claude change their page, a fix reaches you without a new version."),
            toggle => _host.SetRemoteSelectors(toggle.Checked));

        // Settings › Advanced
        AddSection(advanced, Loc.T("Backup"));
        var backup = AddCard(advanced);
        var export = MakeButton(Loc.T("Export…"), HudButton.Kind.Ghost);
        export.Click += (_, _) => _host.ExportSettings();
        AddRow(backup, Loc.T("Export settings"), Loc.T("Commands, word fixes, shortcuts and options in one file (no API key)."), export, 130);
        var import = MakeButton(Loc.T("Import…"), HudButton.Kind.Ghost);
        import.Click += (_, _) => _host.ImportSettings();
        AddRow(backup, Loc.T("Import settings"), Loc.T("Merge a file exported on another PC or shared by a friend."), import, 130);
        AddSection(advanced, Loc.T("History"));
        var historyCard = AddCard(advanced);
        _historyToggle = AddToggle(historyCard, Loc.T("Keep history"),
            Loc.T("Stored only on this PC (%APPDATA%\\EchoType\\history.json)."),
            toggle => _host.SetHistoryEnabled(toggle.Checked));
        _historyLimit = MakeNumber(10, 5000, 10, value => _host.SetHistoryLimit(value));
        AddRow(historyCard, Loc.T("Entries to keep"), Loc.T("The oldest are removed first."), _historyLimit, 150);
        AddSection(advanced, Loc.T("Files & setup"));
        var files = AddCard(advanced);
        var setup = MakeButton(Loc.T("Run setup"), HudButton.Kind.Ghost);
        setup.Click += (_, _) => _host.ShowSetupWizard();
        AddRow(files, Loc.T("Setup"), Loc.T("Microphone, sign-in, recording mode and a test dictation."), setup, 140);
        var openLog = MakeButton(Loc.T("Open log"), HudButton.Kind.Ghost);
        openLog.Click += (_, _) => _host.OpenLog();
        AddRow(files, Loc.T("Diagnostics log"), Loc.T("Open the log when something goes wrong."), openLog, 140);
        var sounds = MakeButton(Loc.T("Open folder"), HudButton.Kind.Ghost);
        sounds.Click += (_, _) => _host.OpenSoundsFolder();
        AddRow(files, Loc.T("Custom sounds"), Loc.T("Put start.wav and done.wav here, then restart EchoType."), sounds, 140);
        var config = MakeButton(Loc.T("Open folder"), HudButton.Kind.Ghost);
        config.Click += (_, _) => _host.OpenConfigFolder();
        AddRow(files, Loc.T("Configuration folder"), Loc.T("config.json, selectors.json and history.json."), config, 140);
        _pillMs = MakeNumber(0, 600_000, 100, value => _host.SetProgressPillHideMs(value));
        AddRow(files, Loc.T("Progress pill time (ms)"),
            Loc.T("How long the Translate selection pill stays up. 0 keeps it until the work ends."), _pillMs, 150);

        _back = new HudBackButton { Visible = false };
        _back.Click += (_, _) => GoBack();
        _header.Controls.Add(_back);

        // Search box on the Settings tab: finds any setting by its words and jumps to it.
        _search = new TextBox {
            BackColor = HudTheme.Surface,
            ForeColor = HudTheme.Ink,
            Font = HudTheme.BodyText,
            PlaceholderText = Loc.T("Search settings…"),
            RightToLeft = Loc.Rtl ? RightToLeft.Yes : RightToLeft.No,
        };
        _search.TextChanged += (_, _) => UpdateSearch();
        _search.KeyDown += OnSearchKeyDown;
        _search.Leave += (_, _) => BeginInvoke(() => {
            if (_searchResults is { Focused: false } results) {
                results.Visible = false;
            }
        });
        _searchField = new GlassField(_search);
        _header.Controls.Add(_searchField);
        _header.Resize += (_, _) => PlaceHeader();
        _searchResults = new ListBox {
            Visible = false,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = HudTheme.Surface,
            ForeColor = HudTheme.Ink,
            Font = HudTheme.BodyText,
            IntegralHeight = false,
            RightToLeft = Loc.Rtl ? RightToLeft.Yes : RightToLeft.No,
        };
        _searchResults.MouseClick += (_, e) => {
            int i = _searchResults.IndexFromPoint(e.Location);
            if (i >= 0) {
                JumpTo(i);
            }
        };
        _searchResults.KeyDown += (_, e) => {
            if (e.KeyCode == Keys.Enter) {
                JumpTo(_searchResults.SelectedIndex);
                e.Handled = true;
            } else if (e.KeyCode == Keys.Escape) {
                _searchResults.Visible = false;
                _search.Select();
                e.Handled = true;
            }
        };
        _searchResults.Leave += (_, _) => _searchResults.Visible = false;
        Controls.Add(_searchResults);

        // Dock order: the tab bar and the header first, the page fills the rest.
        Controls.Add(_scrollHost);
        Controls.Add(_header);
        Controls.Add(_tabBar);

        _tick = new System.Windows.Forms.Timer { Interval = Animator.FrameMs };
        _tick.Tick += (_, _) => OnTick();
        // Model pages sign in, load and break on their own; refresh the Health card while it shows.
        _healthTick = new System.Windows.Forms.Timer { Interval = 2000 };
        _healthTick.Tick += (_, _) => {
            if (Visible && _page is { } page && (page == _pages[0] || page == modelsPage)) {
                SyncHealth();
            }
        };

        // A theme change starts by syncing with the old colours; catch up at the end.
        AppThemes.Changed += OnHostChanged;
        Animator.Entrance(this);
        host.UiChanged += OnHostChanged;
        Load += (_, _) => {
            HudTheme.ApplyChrome(this, paper: true);
            SizeLikePhone();
            ApplyChromeMetrics();
            ShowPage(Tabs[Math.Clamp(_lastTab, 0, Tabs.Count - 1)]);
            try {
                SyncFromHost();
            } catch (Exception ex) {
                // An error here would skip the fade-in and leave the window fully transparent.
                Log.Write("ui: first window refresh failed: " + ex);
            }
            _tick.Start();
            _healthTick.Start();
            PlaceHeader();
        };
        Resize += (_, _) => {
            Relayout();
            _header.Invalidate();
        };
        Deactivate += (_, _) => StopCapture();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e) {
        base.OnDpiChanged(e);
        ApplyChromeMetrics();
        Relayout();
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        HudTheme.ApplyChrome(this, paper: true);
        Relayout();
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        HudTheme.ApplyChrome(this, paper: true);
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (e.CloseReason == CloseReason.UserClosing) {
            e.Cancel = true;
            StopCapture();
            Hide();
            if (!_trayHintShown) {
                _trayHintShown = true;
                StatusOverlay.ShowNotice(
                    Loc.T("Still running in the tray. Double-click the icon to open EchoType again."));
            }
        }
        base.OnFormClosing(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e) {
        base.OnMouseWheel(e);
        // The wheel over the tab bar or header scrolls the page as well.
        if (e is not HandledMouseEventArgs { Handled: true }) {
            _scrollHost.ScrollBy(-e.Delta / 120f * HudTheme.Dip(this, 96));
        }
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Escape && _capturing != null) {
            StopCapture();
            e.Handled = true;
        } else if (e.Control && e.KeyCode == Keys.F && _capturing == null) {
            ShowPage(_settingsPage);
            _search.Select();
            _search.SelectAll();
            e.Handled = true;
        } else if ((e.KeyCode == Keys.Escape && !_search.Focused && !_searchResults.Focused || e.Alt && e.KeyCode == (Loc.Rtl ? Keys.Right : Keys.Left))
            && _page?.Parent != null) {
            GoBack();
            e.Handled = true;
        } else if (e.Control && e.KeyCode == Keys.Tab && _capturing == null) {
            // Ctrl+Tab / Ctrl+Shift+Tab step through the tabs.
            var tabs = Tabs;
            ShowPage(tabs[(tabs.IndexOf(TabOf(_page) ?? tabs[0]) + (e.Shift ? tabs.Count - 1 : 1)) % tabs.Count]);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            _host.UiChanged -= OnHostChanged;
            AppThemes.Changed -= OnHostChanged;
            _host.Hotkey.KeyCaptured -= OnKeyCaptured;
            _host.Hotkey.ChordCaptured -= OnChordCaptured;
            _host.Hotkey.ChordReleased -= OnChordReleased;
            _tick.Dispose();
            _healthTick.Dispose();
        }
        base.Dispose(disposing);
        if (disposing) {
            _appIcon.Dispose();
        }
    }

    public void Reveal() {
        if (IsDisposed) {
            return;
        }
        if (WindowState == FormWindowState.Minimized) {
            WindowState = FormWindowState.Normal;
        }
        Show();
        Activate();
        NativeMethods.SetForegroundWindow(Handle);
    }

    /// <summary>Opens the tab with the text shortcuts (tray menu).</summary>
    public void ShowTextShortcuts() => ShowPage(_shortcutsPage);

    private void OnHostChanged() {
        if (IsDisposed) {
            return;
        }
        if (InvokeRequired) {
            BeginInvoke(OnHostChanged);
            return;
        }
        SyncFromHost();
    }

    private void SyncFromHost() {
        _syncing = true;
        try {
            var s = _host.Settings;
            _modelSeg.SetSilent(s.FastestTranscriptionModel ? 0
                : s.TranscriptionProvider == TranscriptionProvider.Gemini ? 1 : 2);
            _cleanToggle.SetSilent(s.AutoClean);
            _cleanSeg.SetSilent(ProviderIndex(s.CleanProvider));
            _cleanWindowButton.Text = Loc.F(_host.CleanWindowVisible ? "Close {0} window" : "Open {0} window", _host.CleanModelName);
            _askSeg.SetSilent(ProviderIndex(s.AskProvider));
            _askWindowButton.Text = Loc.F(_host.AskWindowVisible ? "Close {0} window" : "Open {0} window", _host.AskModelName);
            _modeSeg.SetSilent(s.ToggleRecording ? 1 : 0);
            _muteToggle.SetSilent(s.MuteOtherAppsWhileDictating);
            _recordingSoundsToggle.SetSilent(s.RecordingSoundsEnabled);
            _longDictationToggle.SetSilent(s.LongDictation);
            _textShortcutsToggle.SetSilent(s.TextShortcutsEnabled);
            SyncTextShortcuts(s.TextShortcuts);
            _enterToggle.SetSilent(s.PressEnterAfterPaste);
            _clipboardToggle.SetSilent(s.KeepTranscriptOnClipboard);
            _startupToggle.SetSilent(s.StartWithWindows);
            _askPopupToggle.SetSilent(s.ShowAskReplyWindow);
            _historyToggle.SetSilent(s.HistoryEnabled);
            SetNumberSilent(_historyLimit, s.HistoryLimit);
            _voicePrefixToggle.SetSilent(s.VoicePrefixes);
            _translationProvider.SelectedIndex = (int)s.TranslationProvider;
            _updatesToggle.SetSilent(s.CheckForUpdates);
            _remoteSelectorsToggle.SetSilent(s.RemoteSelectors);
            _failoverToggle.SetSilent(s.AutoFailover);
            _cancelRightClickToggle.SetSilent(s.CancelOnDoubleRightClick);
            HudTone hudTone = HudLooks.ParseTone(s.HudToneName);
            _hudToneSeg.SetSilent(hudTone switch { HudTone.Light => 1, HudTone.System => 2, HudTone.Theme => 3, _ => 0 });
            _themeGallery.Selected = AppThemes.ParseId(s.AppThemeName);
            _hudGallery.Light = HudLooks.IsLight(hudTone);
            _hudGallery.Selected = HudLooks.ParseStyle(s.HudStyleName);
            _updateRow.Description = _host.UpdateStatus;
            _updateRow.Invalidate();
            _updateButton.Text = _host.UpdateAvailable ? Loc.T("Install update") : Loc.T("Check now");
            _updateButton.Enabled = !_host.UpdateBusy;
            SetCollapsed(_skipUpdateRow, !_host.UpdateAvailable, relayout: false);
            SetNumberSilent(_pillMs, s.ProgressPillHideMs);
            if (_capturing != _cancelKey) {
                _cancelKey.Value = HotkeyNames.For(s.CancelProcessingChord);
            }
            if (_capturing != _pasteLastKey) {
                _pasteLastKey.Value = HotkeyNames.For(s.PasteLastChord);
            }
            if (_capturing != _paletteKey) {
                _paletteKey.Value = HotkeyNames.For(s.ActionPaletteChord);
            }
            SyncHealth(relayout: false);
            _languageSeg.SetSilent(Loc.Arabic ? 1 : 0);
            if (_capturing != _dictationKey) {
                _dictationKey.Value = HotkeyNames.For(s.DictationChord);
            }
            if (_capturing != _secondDictationKey) {
                _secondDictationKey.Value = HotkeyNames.For(s.SecondDictationChord);
            }
            _askModelKey.Value = HotkeyLabel(s.AskModelVk);
            if (_capturing != _translateKey) {
                _translateKey.Value = HotkeyNames.For(s.TranslateChord);
            }
            if (_capturing != _translateSelectionKey) {
                _translateSelectionKey.Value = HotkeyNames.For(s.TranslateSelectionChord);
            }
            if (_capturing != _addWordKey) {
                _addWordKey.Value = HotkeyNames.For(s.AddWordReplacementChord);
            }
            _translateLanguage.SelectedIndex = IndexOfLanguage(_translateLanguage, s.TranslateTargetLanguage);
            _translateSelectionLanguage.SelectedIndex = IndexOfLanguage(_translateSelectionLanguage, s.TranslateSelectionTargetLanguage);
            _groqKeyButton.Text = Loc.T(ApiTranslation.ConfiguredKey(s, TranslationProvider.Groq).Length > 0 ? "Change…" : "Add key…");
            _geminiKeyButton.Text = Loc.T(ApiTranslation.ConfiguredKey(s, TranslationProvider.Gemini).Length > 0 ? "Change…" : "Add key…");
            _chatgptKey.Value = HotkeyLabel(s.ChatGptSwitchVk);
            _geminiKey.Value = HotkeyLabel(s.GeminiSwitchVk);
            _claudeKey.Value = HotkeyLabel(s.ClaudeSwitchVk);
            _enterKey.Value = HotkeyLabel(s.PressEnterToggleVk);
            _cleanKey.Value = HotkeyLabel(s.AutoCleanToggleVk);
            _windowKey.Value = HotkeyLabel(s.OpenModelWindowVk);
            _chatgptWindowKey.Value = HotkeyLabel(s.OpenChatGptWindowVk);
            _geminiWindowKey.Value = HotkeyLabel(s.OpenGeminiWindowVk);
            _claudeWindowKey.Value = HotkeyLabel(s.OpenClaudeWindowVk);
            foreach (var row in new[] { _dictationKey, _secondDictationKey, _askModelKey, _translateKey, _translateSelectionKey, _addWordKey, _pasteLastKey, _cancelKey, _paletteKey, _chatgptKey, _geminiKey, _claudeKey, _enterKey, _cleanKey, _windowKey, _chatgptWindowKey, _geminiWindowKey, _claudeWindowKey }) {
                row.Invalidate();
            }
            _loginButton.Text = !_host.Online ? Loc.T("Retry connection")
                : _host.LoginWindowVisible ? Loc.F("Close {0} window", _host.ModelName)
                : _host.LoggedIn ? Loc.F("Open {0} window", _host.ModelName)
                : Loc.F("Log in to {0}", _host.ModelName);
            _commands.Reload(s.ActiveCommands.Select(c => {
                c.Normalize();
                return (c.DisplayName, HotkeyNames.For(c.Chord));
            }).ToList());
            _statusCard.Invalidate();
            _tabBar.Invalidate();
            Relayout();
        } finally {
            _syncing = false;
        }
    }

    private void OnTick() {
        if (IsDisposed || !Visible) {
            return;
        }
        long now = Environment.TickCount64;
        float dt = Math.Clamp((now - _tickedAt) / 1000f, 0.005f, 0.06f);
        _tickedAt = now;
        _time += dt;
        if (_host.Phase == AppPhase.Listening) {
            if (_host.CopyMicSpectrum(_spectrum)) {
                HudTheme.StepSpectrum(_bars, ref _smoothed, _spectrum, _host.MicLevel, dt);
            } else {
                HudTheme.StepWave(_bars, ref _smoothed, _host.MicLevel, _time, dt);
            }
            _statusCard.Invalidate();
        } else if (_smoothed > 0.01f) {
            _smoothed *= MathF.Pow(0.86f, dt / 0.031f);
            Array.Clear(_bars);
            _statusCard.Invalidate();
        }
    }

    // ── Painting ──────────────────────────────────────────────

    /// <summary>The floating bar and the capsule behind the current tab.</summary>
    private void PaintTabBar(Graphics g) {
        var tabs = Tabs;
        if (tabs.Count == 0) {
            return;
        }
        float dip = HudTheme.DipF(this, 1);
        var nav = tabs[0].Nav!;
        float inset = 6 * dip;
        float left = tabs.Min(t => t.Nav!.Left);
        float right = tabs.Max(t => t.Nav!.Right);
        var sheet = new RectangleF(left - inset, nav.Top - inset, right - left + inset * 2, nav.Height + inset * 2);
        float radius = 26 * dip;
        Glass.Shadow(g, sheet, radius, dip);
        Glass.Draw(g, sheet, radius, HudTheme.IsDark ? 1.2f : 1.1f);
        if (_navSlide.Value < 0) {
            return;
        }
        // Stretches along its path while it moves, like a drop.
        float speed = Math.Min(14 * dip, MathF.Abs(_navSlide.Velocity) * 0.012f);
        var capsule = new RectangleF(_navSlide.Value + 0.5f - speed / 2, nav.Top + 0.5f, nav.Width - 1 + speed, nav.Height - 1);
        capsule.Inflate(0, -speed * 0.22f);
        Glass.Shadow(g, capsule, 20 * dip, dip * 0.6f);
        Glass.Draw(g, capsule, 20 * dip, HudTheme.IsDark ? 2.4f : 1.6f);
    }

    /// <summary>The form is the bottom of the glass stack: the wallpaper.</summary>
    public void PaintGlass(Graphics g) => Glass.PaintWallpaper(g, this);

    protected override void OnPaintBackground(PaintEventArgs e) => PaintGlass(e.Graphics);

    private void OnHeaderPaint(object? sender, PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        if (_page is not { } page) {
            return;
        }
        int w = _header.Width;
        int pad = ColumnLeft(w) + HudTheme.Dip(this, 4);
        int left = pad + (page.Parent == null ? 0 : HudTheme.Dip(this, 52));
        bool subtitle = page != _settingsPage;
        const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        // GDI text has no opacity, so the fade is a blend from the page colour.
        float shown = Math.Clamp(_titleIn.Value, 0, 1);
        int slide = (int)((1 - _titleIn.Value) * HudTheme.Dip(this, 18));
        TextRenderer.DrawText(e.Graphics, page.Title, HudTheme.Hero,
            Loc.Mirror(new Rectangle(left + slide, HudTheme.Dip(this, subtitle ? 10 : 2), Math.Max(0, w - left - pad), HudTheme.Dip(this, 42)), w),
            HudTheme.Lerp(HudTheme.Paper, HudTheme.Ink, shown), Loc.Flags(flags | TextFormatFlags.VerticalCenter));
        if (subtitle) {
            TextRenderer.DrawText(e.Graphics, page.Subtitle, HudTheme.Small,
                Loc.Mirror(new Rectangle(left + slide * 2, HudTheme.Dip(this, 52), Math.Max(0, w - left - pad), HudTheme.Dip(this, 24)), w),
                HudTheme.Lerp(HudTheme.Paper, HudTheme.InkMuted, shown), Loc.Flags(flags));
        }
    }

    private void OnStatusCardPaint(object? sender, PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        int cw = _statusCard.Width;
        int left = HudTheme.Dip(this, 28);
        int trailing = cw - left;
        int area = _loginButton.Top;
        bool listening = _host.Phase == AppPhase.Listening;
        int waveWidth = HudTheme.Dip(this, 132);
        int textWidth = Math.Max(0, trailing - left - (listening ? waveWidth + HudTheme.Dip(this, 16) : 0));

        string phase = HudTheme.PhaseLabel(_host.Phase, _host.LoggedIn, _host.Online, _host.PageReady);
        string body = !_host.Online ? Loc.T("No internet")
            : !_host.LoggedIn ? _host.ModelName + " · " + Loc.T("Sign in to dictate")
            : _host.StatusText;
        int chipH = HudTheme.Dip(this, 18);
        int titleH = HudTheme.Dip(this, 36);
        int bodyH = HudTheme.Dip(this, 20);
        int gap = HudTheme.Dip(this, 6);
        int top = (area - chipH - gap - titleH - bodyH) / 2 + HudTheme.Dip(this, 4);
        const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        // Status line: a coloured dot and the model, like a small eyebrow above the phase.
        Color accent = HudTheme.PhaseAccent(_host.Phase, _host.LoggedIn, _host.Online, _host.PageReady);
        float dotR = HudTheme.DipF(this, 4);
        float dotX = left + dotR;
        if (Loc.Rtl) {
            dotX = cw - dotX;
        }
        float dotY = top + chipH / 2f;
        using (var glow = new SolidBrush(Color.FromArgb(60, accent))) {
            float g = dotR * (listening ? 2.2f + 0.6f * MathF.Sin(_time * 5.5f) : 2f);
            e.Graphics.FillEllipse(glow, dotX - g, dotY - g, g * 2, g * 2);
        }
        using (var dot = new SolidBrush(accent)) {
            e.Graphics.FillEllipse(dot, dotX - dotR, dotY - dotR, dotR * 2, dotR * 2);
        }
        int eyebrowLeft = left + HudTheme.Dip(this, 18);
        TextRenderer.DrawText(e.Graphics, _host.ModelName, HudTheme.SmallBold,
            Loc.Mirror(new Rectangle(eyebrowLeft, top, Math.Max(0, textWidth - HudTheme.Dip(this, 18)), chipH), cw),
            HudTheme.OnAccentMuted, Loc.Flags(flags | TextFormatFlags.VerticalCenter));

        TextRenderer.DrawText(e.Graphics, phase, HudTheme.Hero,
            Loc.Mirror(new Rectangle(left, top + chipH + gap, textWidth, titleH), cw),
            HudTheme.OnAccent, Loc.Flags(flags));
        TextRenderer.DrawText(e.Graphics, body, HudTheme.Small,
            Loc.Mirror(new Rectangle(left, top + chipH + gap + titleH, textWidth, bodyH), cw),
            HudTheme.OnAccentMuted, Loc.Flags(flags));

        if (listening) {
            int waveH = HudTheme.Dip(this, 40);
            var wave = Loc.Mirror(new Rectangle(trailing - waveWidth, (area - waveH) / 2, waveWidth, waveH), cw);
            HudTheme.DrawWave(e.Graphics, wave, _bars, HudTheme.OnAccent, HudTheme.DipF(this, 18));
        }
    }

    // ── Dragging the window by its glass ────────────────────────

    private void HookDrag(Control surface) {
        surface.MouseDown += OnDragMouseDown;
        surface.MouseMove += OnDragMouseMove;
        surface.MouseUp += (_, _) => _dragging = false;
    }

    private void OnDragMouseDown(object? sender, MouseEventArgs e) {
        if (e.Button != MouseButtons.Left || WindowState == FormWindowState.Maximized) {
            return;
        }
        _dragging = true;
        _dragX = e.X;
        _dragY = e.Y;
    }

    private void OnDragMouseMove(object? sender, MouseEventArgs e) {
        if (!_dragging) {
            return;
        }
        Location = new Point(Location.X + e.X - _dragX, Location.Y + e.Y - _dragY);
    }

    // ── Layout ────────────────────────────────────────────────

    /// <summary>A tall phone-like window, as large as the screen allows.</summary>
    private void SizeLikePhone() {
        var screen = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(HudTheme.Dip(this, 400), Math.Min(screen.Height, HudTheme.Dip(this, 560)));
        Size = new Size(HudTheme.Dip(this, 500), Math.Min(screen.Height - HudTheme.Dip(this, 24), HudTheme.Dip(this, 860)));
        Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + (screen.Height - Height) / 2);
    }

    /// <summary>Leading edge of the content column in a surface <paramref name="width"/> wide.</summary>
    private int ColumnLeft(int width) =>
        Math.Max(HudTheme.Dip(this, PagePadDip), (width - HudTheme.Dip(this, MaxContentDip)) / 2);

    private void ApplyChromeMetrics() {
        _tabBar.Height = HudTheme.Dip(this, TabBarHeightDip);
        _header.Height = HudTheme.Dip(this, HeaderHeightDip);
        foreach (var combo in new[] { _translateLanguage, _translateSelectionLanguage, _translationProvider }) {
            combo.ItemHeight = HudTheme.Dip(this, 30);
        }
    }

    private static Page? TabOf(Page? page) => page?.Parent ?? page;

    private void GoBack() {
        if (_page?.Parent is { } parent) {
            ShowPage(parent);
        }
    }

    private void ShowPage(Page page) {
        StopCapture();
        var tabs = Tabs;
        Page tab = TabOf(page)!;
        int direction = _page == null || page == _page ? 0
            : page.Parent == _page ? 1
            : _page.Parent == page ? -1
            : Math.Sign(tabs.IndexOf(tab) - tabs.IndexOf(TabOf(_page)!));
        bool changed = _page != null && page != _page;
        bool focusLost = _page != null && page != _page && _page.Body.ContainsFocus;
        _page = page;
        _lastTab = tabs.IndexOf(tab);
        foreach (var t in tabs) {
            t.Nav!.Selected = t == tab;
        }
        _scrollHost.SuspendLayout();
        _scrollHost.Swap(page.Body, direction);
        page.Body.Visible = true;
        foreach (var p in _pages) {
            if (p != page) {
                p.Body.Visible = false;
            }
        }
        _scrollHost.ResumeLayout();
        _back.Visible = page.Parent != null;
        _searchField.Visible = page == _settingsPage;
        _searchResults.Visible = false;
        if (focusLost) {
            ActiveControl = page.Parent != null ? _back : tab.Nav;
        }
        Relayout();
        if (changed) {
            _titleIn.Snap(0);
            _titleIn.Target = 1;
            _navSlide.Target = tab.Nav!.Left;
            Animator.Start(_tabBar, StepPageChange);
        }
        _header.Invalidate();
    }

    private bool StepPageChange(float dt) {
        bool moving = _navSlide.Step(dt);
        bool title = _titleIn.Step(dt);
        if (moving) {
            // Children repaint too: the capsule passes behind the tabs.
            _tabBar.Invalidate(invalidateChildren: true);
        }
        _header.Invalidate();
        return moving || title;
    }

    private void Relayout() {
        if (_page is not { } page || _layingOut) {
            return;
        }
        _layingOut = true;
        try {
            var tabs = Tabs;
            int edge = ColumnLeft(_tabBar.Width) - HudTheme.Dip(this, 2);
            int slot = (_tabBar.Width - edge * 2) / tabs.Count;
            int navH = HudTheme.Dip(this, 60);
            for (int i = 0; i < tabs.Count; i++) {
                var bounds = Loc.Mirror(new Rectangle(edge + i * slot, HudTheme.Dip(this, 12), slot, navH), _tabBar.Width);
                if (tabs[i].Nav!.Bounds != bounds) {
                    tabs[i].Nav!.Bounds = bounds;
                    _tabBar.Invalidate(invalidateChildren: true);
                }
            }
            int at = TabOf(page)!.Nav!.Left;
            if (_navSlide.Value < 0 || _navSlide.Settled) {
                _navSlide.Snap(at);
            } else {
                _navSlide.Target = at;
            }
            int width = _scrollHost.Width;
            int height = LayoutPage(page, width);
            page.Body.SetBounds(0, 0, width, Math.Max(height, _scrollHost.Height), BoundsSpecified.X | BoundsSpecified.Size);
            _scrollHost.SetContentHeight(height);
        } finally {
            _layingOut = false;
        }
    }

    /// <summary>Stacks the page's section labels and cards; returns the content height.</summary>
    private int LayoutPage(Page page, int width) {
        int pad = ColumnLeft(width);
        int inner = Math.Max(HudTheme.Dip(this, 280), width - pad * 2);
        int y = 0;
        bool first = true;
        foreach (var block in page.Blocks) {
            bool show = !_collapsed.Contains(block);
            block.Visible = show;
            if (!show) {
                continue;
            }
            if (block is HudSectionLabel) {
                int h = HudTheme.Dip(this, first ? 28 : 44);
                block.SetBounds(pad, y, inner, h);
                y += h;
            } else if (block is HudCard card) {
                card.Width = inner;
                if (card == _statusCard) {
                    LayoutStatusCard();
                } else {
                    LayoutCard(card);
                }
                card.Location = new Point(pad, y);
                y += card.Height + HudTheme.Dip(this, 12);
                card.Invalidate();
            }
            first = false;
        }
        return y + HudTheme.Dip(this, 12);
    }

    private void LayoutStatusCard() {
        int pad = HudTheme.Dip(this, 20);
        int h = HudTheme.Dip(this, 44);
        _statusCard.Height = HudTheme.Dip(this, 184);
        _loginButton.Bounds = new Rectangle(pad, _statusCard.Height - h - HudTheme.Dip(this, 18), _statusCard.Width - pad * 2, h);
    }

    /// <summary>Stacks a card's rows full width, a hairline gap between each.</summary>
    private void LayoutCard(HudCard card) {
        int padX = card.Bare ? 0 : HudTheme.Dip(this, 18);
        int padY = card.Bare ? 0 : HudTheme.Dip(this, 4);
        int gap = Math.Max(1, HudTheme.Dip(this, 1));
        int inner = Math.Max(40, card.Width - padX * 2);
        int y = padY;
        foreach (Control child in card.Controls) {
            bool show = !_collapsed.Contains(child);
            child.Visible = show;
            if (!show) {
                continue;
            }
            int h = _rowHeights.TryGetValue(child, out int dip) ? HudTheme.Dip(this, dip) : child.Height;
            // Long descriptions wrap; the row grows with them.
            int text = child switch {
                HudToggleRow row => row.MeasureHeight(inner),
                HudSettingRow row => row.MeasureHeight(inner),
                HudLinkRow row => row.MeasureHeight(inner),
                _ => 0,
            };
            h = Math.Max(h, text + HudTheme.Dip(this, 22));
            if (child is HudCommandList) {
                // Breathing room above and below the list.
                h += HudTheme.Dip(this, 12);
            }
            child.SetBounds(padX, y, inner, h);
            y += h + gap;
        }
        card.Height = Math.Max(padY * 2, y - gap + padY);
    }

    // ── Building blocks ───────────────────────────────────────

    /// <summary>A page with a tab of its own in the bottom bar.</summary>
    private Page AddTab(string glyph, string title, string subtitle) {
        var nav = new HudNavItem { Glyph = glyph, Text = title };
        _tabBar.Controls.Add(nav);
        var page = NewPage(title, subtitle, nav, null);
        nav.Click += (_, _) => ShowPage(page);
        return page;
    }

    /// <summary>A page opened from a row on <paramref name="parent"/>.</summary>
    private Page AddSubPage(Page parent, string title, string subtitle) => NewPage(title, subtitle, null, parent);

    private Page NewPage(string title, string subtitle, HudNavItem? nav, Page? parent) {
        var body = new GlassPanel { BackColor = HudTheme.Paper, Visible = false };
        body.Decorate += g => {
            foreach (Control child in body.Controls) {
                if (child is HudCard { Visible: true, Bare: false } card) {
                    Glass.Shadow(g, card.Bounds, card.Radius, HudTheme.DipF(this, 1));
                }
            }
        };
        _scrollHost.Controls.Add(body);
        var page = new Page { Nav = nav, Parent = parent, Body = body, Title = title, Subtitle = subtitle };
        _pages.Add(page);
        return page;
    }

    private static HudSectionLabel AddSection(Page page, string text) {
        var label = new HudSectionLabel { Text = text };
        page.Body.Controls.Add(label);
        page.Blocks.Add(label);
        return label;
    }

    private HudCard AddCard(Page page) {
        var card = new HudCard();
        page.Body.Controls.Add(card);
        page.Blocks.Add(card);
        _cardPage[card] = page;
        return card;
    }

    private void IndexRow(HudCard card, Control row, string title, string? description) {
        if (_cardPage.TryGetValue(card, out Page? page) && !string.IsNullOrWhiteSpace(title)) {
            _searchIndex.Add(new SearchEntry(title, description, page, row));
        }
    }

    private void AddRowControl(HudCard card, Control control, int heightDip) {
        _rowHeights[control] = heightDip;
        card.Controls.Add(control);
        RevealOnFocus(control);
    }

    private HudSettingRow AddRow(HudCard card, string title, string? description, Control trailing, int widthDip, int heightDip = 36) {
        var row = new HudSettingRow { Title = title, Description = description };
        row.SetTrailing(trailing, widthDip, heightDip);
        RevealOnFocus(trailing);
        AddRowControl(card, row, description == null ? 56 : 62);
        IndexRow(card, row, title, description);
        return row;
    }

    /// <summary>Tabbing to a control off screen scrolls it into view.</summary>
    private void RevealOnFocus(Control control) => control.Enter += (_, _) => {
        if (MouseButtons == MouseButtons.None) {
            _scrollHost.Reveal(control);
        }
    };

    private HudHotkeyRow AddHotkey(HudCard card, string title, AppShortcut shortcut, bool optional = true) {
        var row = new HudHotkeyRow {
            Title = title,
            Optional = optional,
            Font = Font,
        };
        row.CaptureRequested += (_, _) => BeginCapture(row, shortcut);
        row.ClearRequested += (_, _) => {
            if (optional) {
                StopCapture();
                _host.TrySetShortcut(shortcut, 0);
            }
        };
        AddRowControl(card, row, 62);
        IndexRow(card, row, title, Loc.T("Shortcut"));
        return row;
    }

    /// <summary>A row that opens a page.</summary>
    private void AddLink(HudCard card, string glyph, Page target, string description) =>
        AddLink(card, glyph, target.Title, description, () => ShowPage(target));

    /// <summary>A row that opens a page or a dialog.</summary>
    private void AddLink(HudCard card, string glyph, string title, string description, Action open) {
        var row = new HudLinkRow { Glyph = glyph, Text = title, Description = description };
        row.Click += (_, _) => open();
        AddRowControl(card, row, 66);
        IndexRow(card, row, title, description);
    }

    private HudToggleRow AddToggle(HudCard card, string text, string? description, Action<HudToggleRow> changed) {
        var row = new HudToggleRow { Text = text, Description = description, Font = Font };
        row.CheckedChanged += (_, _) => {
            if (!_syncing) {
                changed(row);
            }
        };
        AddRowControl(card, row, description == null ? 52 : 62);
        IndexRow(card, row, text, description);
        return row;
    }

    private HudSegmented ModelSegmented(Action<TranscriptionProvider> select) {
        var seg = new HudSegmented { Items = ["ChatGPT", "Gemini", "Claude"] };
        seg.SelectedIndexChanged += (_, _) => {
            if (!_syncing) {
                select(seg.SelectedIndex switch {
                    1 => TranscriptionProvider.Gemini,
                    2 => TranscriptionProvider.Claude,
                    _ => TranscriptionProvider.ChatGpt,
                });
            }
        };
        return seg;
    }

    /// <summary>
    /// Fastest / Gemini / Claude. ChatGPT can't transcribe (TranscriptionProviders.CanTranscribe).
    /// Picking a model turns Fastest off; picking Fastest lets the ready-first model win again.
    /// </summary>
    private HudSegmented TranscriptionModelSegmented() {
        var seg = new HudSegmented { Items = [Loc.T("Fastest"), "Gemini", "Claude"] };
        seg.SelectedIndexChanged += (_, _) => {
            if (_syncing) {
                return;
            }
            switch (seg.SelectedIndex) {
                case 0:
                    _host.SelectFastestModel();
                    break;
                case 1:
                    _host.SelectModel(TranscriptionProvider.Gemini);
                    break;
                default:
                    _host.SelectModel(TranscriptionProvider.Claude);
                    break;
            }
        };
        return seg;
    }

    private void AddModelLauncher(HudCard card, TranscriptionProvider provider, string name) {
        var open = MakeButton(Loc.T("Open"), HudButton.Kind.Ghost);
        open.Click += (_, _) => _host.OpenModel(provider);
        AddRow(card, name, Loc.T("Open this model directly."), open, 150);
    }

    private static int ProviderIndex(TranscriptionProvider provider) => provider switch {
        TranscriptionProvider.Gemini => 1,
        TranscriptionProvider.Claude => 2,
        _ => 0,
    };

    private static HudButton MakeButton(string text, HudButton.Kind kind) {
        return new HudButton {
            Text = text,
            StyleKind = kind,
            Font = HudTheme.SmallBold,
            Height = 36,
        };
    }

    // ── Shortcut capture ──────────────────────────────────────

    private void BeginCapture(HudHotkeyRow row, AppShortcut shortcut) {
        if (_capturing == row) {
            StopCapture();
            return;
        }
        StopCapture();
        _capturing = row;
        row.Capturing = true;
        row.Tag = shortcut;
        _host.Hotkey.ResetCapture();
        if (shortcut is AppShortcut.Translate or AppShortcut.TranslateSelection or AppShortcut.Dictation
            or AppShortcut.SecondDictation or AppShortcut.AddWordReplacement
            or AppShortcut.PasteLast or AppShortcut.ActionPalette or AppShortcut.CancelProcessing) {
            // Dictation and the Translate shortcuts take one to three keys (e.g. Ctrl+Space);
            // they are saved once every key of the combination has been released.
            _host.Hotkey.CaptureMaxKeys = HotkeyChord.MaxKeys;
            _host.Hotkey.ChordCaptured += OnChordCaptured;
            _host.Hotkey.ChordReleased += OnChordReleased;
        } else {
            _host.Hotkey.CaptureMaxKeys = 1;
            _host.Hotkey.KeyCaptured += OnKeyCaptured;
        }
        _host.Hotkey.CaptureKeys = true;
    }

    private void StopCapture() {
        if (_capturing != null) {
            _capturing.Capturing = false;
            _capturing = null;
        }
        _host.Hotkey.CaptureKeys = false;
        _host.Hotkey.CaptureMaxKeys = 1;
        _host.Hotkey.KeyCaptured -= OnKeyCaptured;
        _host.Hotkey.ChordCaptured -= OnChordCaptured;
        _host.Hotkey.ChordReleased -= OnChordReleased;
        _translateKey.CapturePreview = null;
        _translateKey.Value = HotkeyNames.For(_host.Settings.TranslateChord);
        _translateKey.Invalidate();
        _translateSelectionKey.CapturePreview = null;
        _translateSelectionKey.Value = HotkeyNames.For(_host.Settings.TranslateSelectionChord);
        _translateSelectionKey.Invalidate();
        _addWordKey.CapturePreview = null;
        _addWordKey.Value = HotkeyNames.For(_host.Settings.AddWordReplacementChord);
        _addWordKey.Invalidate();
        _dictationKey.CapturePreview = null;
        _dictationKey.Value = HotkeyNames.For(_host.Settings.DictationChord);
        _dictationKey.Invalidate();
        _secondDictationKey.CapturePreview = null;
        _secondDictationKey.Value = HotkeyNames.For(_host.Settings.SecondDictationChord);
        _secondDictationKey.Invalidate();
        _cancelKey.CapturePreview = null;
        _cancelKey.Value = HotkeyNames.For(_host.Settings.CancelProcessingChord);
        _cancelKey.Invalidate();
        _pasteLastKey.CapturePreview = null;
        _pasteLastKey.Value = HotkeyNames.For(_host.Settings.PasteLastChord);
        _pasteLastKey.Invalidate();
        _paletteKey.CapturePreview = null;
        _paletteKey.Value = HotkeyNames.For(_host.Settings.ActionPaletteChord);
        _paletteKey.Invalidate();
    }

    private void OnChordCaptured(HotkeyChord chord) {
        if (IsDisposed || _capturing is not { MultiKey: true } row || chord.IsEmpty) {
            return;
        }
        row.CapturePreview = HotkeyNames.For(chord);
        row.Invalidate();
    }

    private void OnChordReleased(HotkeyChord chord) {
        if (IsDisposed || _capturing is not { MultiKey: true, Tag: AppShortcut shortcut }) {
            return;
        }
        StopCapture();
        if (chord.IsEmpty) {
            return;
        }
        if (shortcut == AppShortcut.Dictation) {
            _host.TrySetDictationChord(chord);
        } else if (shortcut == AppShortcut.SecondDictation) {
            _host.TrySetSecondDictationChord(chord);
        } else if (shortcut == AppShortcut.TranslateSelection) {
            _host.TrySetTranslateSelectionChord(chord);
        } else if (shortcut == AppShortcut.AddWordReplacement) {
            _host.TrySetAddWordReplacementChord(chord);
        } else if (shortcut == AppShortcut.CancelProcessing) {
            _host.TrySetCancelProcessingChord(chord);
        } else if (shortcut == AppShortcut.PasteLast) {
            _host.TrySetPasteLastChord(chord);
        } else if (shortcut == AppShortcut.ActionPalette) {
            _host.TrySetActionPaletteChord(chord);
        } else {
            _host.TrySetTranslateChord(chord);
        }
    }

    private void OnKeyCaptured(uint vk) {
        if (IsDisposed || _capturing is not { Tag: AppShortcut shortcut }) {
            return;
        }
        var row = _capturing;
        StopCapture();
        if (vk == 0 || vk == NativeMethods.VK_ESCAPE) {
            return;
        }
        if (!_host.TrySetShortcut(shortcut, (int)vk)) {
            row.Capturing = false;
        }
    }

    private ComboBox MakeTranslateCombo() {
        var combo = new GlassComboBox {
            MaxDropDownItems = 12,
            ItemHeight = 28,
            BackColor = HudTheme.Surface,
            ForeColor = HudTheme.Ink,
            Font = HudTheme.BodyText,
            RightToLeft = Loc.Rtl ? RightToLeft.Yes : RightToLeft.No,
        };
        combo.DrawItem += OnTranslateComboDrawItem;
        return combo;
    }

    private ComboBox MakeLanguageCombo(Action<string> onPick) {
        var combo = MakeTranslateCombo();
        foreach (var (code, name) in GoogleTranslation.Languages) {
            combo.Items.Add(new LanguageItem(code, name));
        }
        combo.SelectedIndexChanged += (_, _) => {
            if (!_syncing && combo.SelectedItem is LanguageItem item) {
                onPick(item.Code);
            }
        };
        return combo;
    }

    private void OnTranslateComboDrawItem(object? sender, DrawItemEventArgs e) {
        if (e.Index < 0 || sender is not ComboBox combo) {
            return;
        }
        // The hovered list item gets a soft well; the closed box and the rest stay white.
        bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var fill = new SolidBrush(hot ? HudTheme.Well : HudTheme.Surface)) {
            e.Graphics.FillRectangle(fill, e.Bounds);
        }
        var text = Rectangle.Inflate(e.Bounds, -HudTheme.Dip(this, 8), 0);
        TextRenderer.DrawText(e.Graphics, combo.Items[e.Index]?.ToString(), combo.Font, text,
            HudTheme.Ink,
            Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix));
    }

    private static int IndexOfLanguage(ComboBox combo, string code) {
        for (int i = 0; i < combo.Items.Count; i++) {
            if (combo.Items[i] is LanguageItem item
                && string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase)) {
                return i;
            }
        }
        return -1;
    }

    private sealed record LanguageItem(string Code, string Name) {
        public override string ToString() => Name;
    }

    // ── Text shortcuts ────────────────────────────────────

    /// <summary>Rebuilds the list on the Shortcuts tab when a shortcut was added, changed or removed.</summary>
    private void SyncTextShortcuts(List<TextShortcut> shortcuts) {
        var next = shortcuts.Select(s => (s, s.Trigger, PreviewOf(s))).ToList();
        if (next.SequenceEqual(_shortcutsShown) && _shortcutsCard.Controls.Count > 0) {
            return;
        }
        _shortcutsShown = next;
        _shortcutsLabel.Text = shortcuts.Count == 0 ? Loc.T("Your shortcuts") : Loc.T("Your shortcuts") + " (" + shortcuts.Count + ")";
        _shortcutsLabel.Invalidate();
        foreach (Control old in _shortcutsCard.Controls.Cast<Control>().ToList()) {
            _rowHeights.Remove(old);
            old.Dispose();
        }
        foreach (var (item, trigger, preview) in next) {
            var row = new HudTextShortcutRow(trigger, preview);
            // Deferred: saving rebuilds this list, which disposes the row being clicked.
            row.EditRequested += (_, _) => BeginInvoke(() => _host.EditTextShortcut(item));
            row.DeleteRequested += (_, _) => BeginInvoke(() => _host.DeleteTextShortcut(item));
            AddRowControl(_shortcutsCard, row, 58);
        }
        if (next.Count == 0) {
            AddRowControl(_shortcutsCard, new HudSettingRow {
                Title = Loc.T("No shortcuts yet"),
                Description = Loc.T("Click New shortcut to add your first one."),
            }, 66);
        }
    }

    private static string PreviewOf(TextShortcut shortcut) {
        var parts = shortcut.ContentParts();
        string text = string.Join(' ', string.Concat(parts.Where(p => p.IsText).Select(p => p.Text))
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > 120) {
            text = text[..119] + "…";
        }
        int images = parts.Count(p => p.IsImage);
        string count = images == 0 ? "" : images == 1 ? Loc.T("1 image") : Loc.F("{0} images", images);
        return text.Length == 0 ? count : count.Length == 0 ? text : count + " · " + text;
    }

    // ── Health ────────────────────────────────────────────

    private void SyncHealth(bool relayout = true) {
        IReadOnlyList<HealthItem> items;
        try {
            items = _host.Health;
        } catch (Exception ex) {
            Log.Write("health: refresh failed: " + ex.Message);
            return;
        }
        bool changed = false;
        foreach (var (id, row) in _healthRows) {
            var item = items.FirstOrDefault(h => h.Id == id);
            changed |= SetCollapsed(row, item == null, relayout: false);
            if (item == null) {
                continue;
            }
            row.Title = item.Title;
            row.Description = item.Status;
            row.DescriptionColor = item.Level switch {
                HealthLevel.Ok => HudTheme.Positive,
                HealthLevel.Error => HudTheme.Negative,
                HealthLevel.Warning => HudTheme.Caution,
                _ => null,
            };
            var button = _healthButtons[id];
            button.Visible = item.FixLabel != null;
            if (item.FixLabel != null) {
                button.Text = item.FixLabel;
            }
            row.Invalidate();
        }
        // Home only speaks up when something needs doing.
        var problem = items.Where(h => h.Level is HealthLevel.Error or HealthLevel.Warning && h.FixLabel != null)
            .OrderByDescending(h => h.Level).FirstOrDefault();
        changed |= SetCollapsed(_problemLabel, problem == null, relayout: false);
        changed |= SetCollapsed(_problemCard, problem == null, relayout: false);
        if (problem != null) {
            changed |= _problemRow.Description != problem.Status;
            _problemId = problem.Id;
            _problemRow.Title = problem.Title;
            _problemRow.Description = problem.Status;
            _problemRow.DescriptionColor = problem.Level == HealthLevel.Error ? HudTheme.Negative : HudTheme.Caution;
            _problemButton.Text = problem.FixLabel!;
            _problemRow.Invalidate();
        }
        if (changed && relayout) {
            Relayout();
        }
    }

    /// <summary>Hides or shows a row inside its card; true when that changed.</summary>
    private bool SetCollapsed(Control row, bool collapsed, bool relayout = true) {
        bool changed = collapsed ? _collapsed.Add(row) : _collapsed.Remove(row);
        if (changed && relayout && !_layingOut) {
            Relayout();
        }
        return changed;
    }

    // ── Search ────────────────────────────────────────────

    private void PlaceHeader() {
        if (_searchField == null) {
            return;
        }
        int w = _header.Width;
        int pad = ColumnLeft(w);
        int size = HudTheme.Dip(this, 40);
        _back.Bounds = Loc.Mirror(new Rectangle(pad, HudTheme.Dip(this, 12), size, size), w);
        _searchField.Bounds = new Rectangle(pad, HudTheme.Dip(this, 46), w - pad * 2, HudTheme.Dip(this, 38));
    }

    private void UpdateSearch() {
        string q = _search.Text.Trim();
        if (q.Length == 0) {
            _searchResults.Visible = false;
            return;
        }
        var words = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _searchShown = _searchIndex
            .Where(e => words.All(w => (e.Title + " " + e.Description + " " + e.Page.Title)
                .Contains(w, StringComparison.CurrentCultureIgnoreCase)))
            .GroupBy(e => e.Row).Select(g => g.First())
            .Take(12)
            .ToList();
        _searchResults.BeginUpdate();
        _searchResults.Items.Clear();
        foreach (var e in _searchShown) {
            _searchResults.Items.Add(e.Title + "   ·   " + e.Page.Title);
        }
        if (_searchShown.Count == 0) {
            _searchResults.Items.Add(Loc.T("No matching settings"));
        }
        _searchResults.EndUpdate();
        int itemH = _searchResults.ItemHeight;
        int w = _searchField.Width;
        var origin = PointToClient(_header.PointToScreen(_searchField.Location));
        int x = origin.X;
        _searchResults.Bounds = new Rectangle(Math.Max(0, x), origin.Y + _searchField.Height + 4, w,
            Math.Min(12, Math.Max(1, _searchResults.Items.Count)) * itemH + 4);
        _searchResults.Visible = true;
        _searchResults.BringToFront();
        if (_searchShown.Count > 0) {
            _searchResults.SelectedIndex = 0;
        }
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e) {
        if (!_searchResults.Visible) {
            return;
        }
        if (e.KeyCode == Keys.Down && _searchShown.Count > 0) {
            _searchResults.SelectedIndex = Math.Min(_searchShown.Count - 1, _searchResults.SelectedIndex + 1);
            e.Handled = true;
        } else if (e.KeyCode == Keys.Up && _searchShown.Count > 0) {
            _searchResults.SelectedIndex = Math.Max(0, _searchResults.SelectedIndex - 1);
            e.Handled = true;
        } else if (e.KeyCode == Keys.Enter) {
            JumpTo(Math.Max(0, _searchResults.SelectedIndex));
            e.Handled = e.SuppressKeyPress = true;
        } else if (e.KeyCode == Keys.Escape) {
            _search.Text = "";
            _searchResults.Visible = false;
            e.Handled = e.SuppressKeyPress = true;
        }
    }

    /// <summary>Opens the page of search result <paramref name="index"/> and scrolls its row into view.</summary>
    private void JumpTo(int index) {
        if (index < 0 || index >= _searchShown.Count) {
            return;
        }
        var entry = _searchShown[index];
        _searchResults.Visible = false;
        ShowPage(entry.Page);
        _scrollHost.Reveal(entry.Row);
        if (entry.Row is HudSettingRow row && row.Controls.Count > 0 && row.Controls[0].CanFocus) {
            row.Controls[0].Focus();
        } else if (entry.Row is not HudSettingRow && entry.Row.CanFocus) {
            entry.Row.Focus();
        }
    }

    // ── Number inputs ─────────────────────────────────────

    private GlassStepper MakeNumber(int min, int max, int step, Action<int> changed) {
        var box = new GlassStepper { Minimum = min, Maximum = max, Increment = step };
        box.ValueChanged += (_, _) => {
            if (!_syncing) {
                changed(box.Value);
            }
        };
        return box;
    }

    private static void SetNumberSilent(GlassStepper box, int value) {
        if (!box.ContainsFocus) {
            box.Value = value;
        }
    }

    private static string HotkeyLabel(int vk) => vk <= 0 ? Loc.T("(none)") : HotkeyNames.For(vk);
}
