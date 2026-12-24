namespace EchoType.Ui;

/// <summary>
/// The find-and-replace rules for text produced by every EchoType workflow.
/// Rules match whole words or phrases, ignoring case, before text is pasted.
/// </summary>
internal sealed class WordReplacementsForm : ListDialog {

    public List<WordReplacement> Result { get; }

    public WordReplacementsForm(IEnumerable<WordReplacement> rules)
        : base(Loc.T("Find & replace"),
            Loc.T("Correct names, dialect words, or phrases automatically before EchoType pastes your text."),
            Loc.T("Add rule"), new Size(480, 580), Loc.T("Search rules…")) {
        Result = rules.Select(r => new WordReplacement { From = r.From, To = r.To }).ToList();
        Build();
    }

    protected override bool PreviewIsInterface => false;

    protected override (string, string) Empty =>
        (Loc.T("No rules yet"), Loc.T("No replacement rules yet. Add one to get started."));

    protected override IEnumerable<(string, string, Action, Action)> Entries() =>
        Result.Select(rule => (rule.From,
            rule.To.Length > 0 ? rule.To : Loc.T("(removed from the text)"),
            (Action)(() => Edit(rule)),
            (Action)(() => Result.Remove(rule))));

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.Control && e.KeyCode == Keys.F) {
            Search!.Select();
            Search.SelectAll();
            e.SuppressKeyPress = true;
        } else if (e.Control && e.KeyCode == Keys.N) {
            AddNew();
            e.SuppressKeyPress = true;
        }
        base.OnKeyDown(e);
    }

    protected override void AddNew() => Edit(null);

    private void Edit(WordReplacement? rule) {
        var others = Result.Where(r => !ReferenceEquals(r, rule)).ToList();
        using var form = new QuickWordReplacementForm(others, rule?.From, rule, inList: true);
        if (form.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        if (rule != null && WordReplacement.Find(others, form.From) == null) {
            rule.From = form.From;
            rule.To = form.To;
        } else {
            // The word already had another rule: that one takes the new text.
            if (rule != null) {
                Result.Remove(rule);
            }
            WordReplacement.AddOrUpdate(Result, form.From, form.To);
        }
        Changed = true;
        Search!.Clear();
        Rebuild();
    }
}
