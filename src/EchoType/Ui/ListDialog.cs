namespace EchoType.Ui;

/// <summary>
/// A dialog around one list, like the Shortcuts tab: click a row to edit it, the bin takes it
/// out, a button adds one. Changes are kept as they are made; there is nothing to save.
/// </summary>
internal abstract class ListDialog : GlassDialog {

    protected readonly GlassStack List = new(card: true);
    /// <summary>Null when the dialog has no search field.</summary>
    protected readonly TextBox? Search;
    private readonly Button _add;
    private readonly Button _done;
    private readonly TableLayoutPanel _column = DialogTheme.Column();

    /// <summary>Set after any change: the dialog then closes with OK however it is closed.</summary>
    protected bool Changed { get; set; }

    protected ListDialog(string title, string about, string addLabel, Size size, string? searchHint = null) {
        Text = title;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = size;
        MinimumSize = new Size(400, 420);

        DialogTheme.Row(_column, new Label {
            Text = about, AutoSize = true, ForeColor = SystemColors.GrayText, UseMnemonic = false, Margin = new Padding(3, 0, 3, 14),
        });
        if (searchHint != null) {
            Search = new TextBox { PlaceholderText = searchHint, Margin = new Padding(0, 0, 0, 12) };
            Search.TextChanged += (_, _) => Rebuild();
            DialogTheme.Row(_column, Search);
        }
        List.Margin = new Padding(0, 0, 0, 14);
        DialogTheme.Row(_column, List, fill: true);
        _add = new Button { Text = "+  " + addLabel };
        _add.Click += (_, _) => AddNew();
        _done = new Button { Text = Loc.T("Done"), DialogResult = DialogResult.Cancel };
        CancelButton = _done;
    }

    /// <summary>Finishes the layout. <paramref name="extras"/> go under the list, over the buttons.</summary>
    protected void Build(params Control[] extras) {
        foreach (var extra in extras) {
            DialogTheme.Row(_column, extra);
        }
        DialogTheme.Row(_column, DialogTheme.Footer(_add, _done));
        Controls.Add(_column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(_add);
        Rebuild();
    }

    protected abstract void AddNew();

    /// <summary>One entry per row, in order.</summary>
    protected abstract IEnumerable<(string Name, string Preview, Action Edit, Action Delete)> Entries();

    /// <summary>False when the previews are the user's own words, in either language.</summary>
    protected virtual bool PreviewIsInterface => true;

    protected abstract (string Title, string Text) Empty { get; }

    protected void Rebuild() {
        string q = Search?.Text.Trim() ?? "";
        List.Clear();
        bool any = false, shown = false;
        foreach (var (name, preview, edit, delete) in Entries()) {
            any = true;
            if (q.Length > 0 && !name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                && !preview.Contains(q, StringComparison.CurrentCultureIgnoreCase)) {
                continue;
            }
            shown = true;
            var row = new HudTextShortcutRow(name, preview) { InterfaceText = PreviewIsInterface };
            // Deferred: a change rebuilds the list, which disposes the row being clicked.
            row.EditRequested += (_, _) => BeginInvoke(edit);
            row.DeleteRequested += (_, _) => BeginInvoke(() => {
                if (GlassMessage.ConfirmDelete(this, Loc.F("Delete “{0}”?", name))) {
                    delete();
                    Changed = true;
                    Rebuild();
                }
            });
            List.Add(row, 58);
        }
        if (!shown) {
            var (title, text) = any ? (Loc.T("No matches"), "") : Empty;
            List.Add(new HudSettingRow { Title = title, Description = text }, 68);
        }
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        ActiveControl = Search ?? (Control)_add;
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (Changed) {
            DialogResult = DialogResult.OK;
        }
        base.OnFormClosing(e);
    }
}
