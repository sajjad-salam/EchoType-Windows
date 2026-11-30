namespace EchoType.Ui;

/// <summary>
/// Edits typed shortcuts. Rich content is opened in a focused editor so multiple images
/// and text blocks have an explicit, predictable order.
/// </summary>
internal sealed class TextShortcutsForm : Form {

    private readonly DataGridView _grid;

    public List<TextShortcut> Result { get; private set; }

    public TextShortcutsForm(IEnumerable<TextShortcut> shortcuts) {
        Result = shortcuts.Select(s => s.Clone()).ToList();

        Text = Loc.T("Text shortcuts");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(760, 480);
        MinimumSize = new Size(560, 360);
        Padding = new Padding(14);

        var title = new Label {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = Loc.T("Type a shortcut in any app and press Space to replace it with its content"),
            Margin = new Padding(0, 0, 0, 4),
        };
        var hint = new Label {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Text = Loc.T("A shortcut is one word. Use Edit content to add text and multiple images in the exact order they should be pasted."),
            Padding = new Padding(0, 6, 0, 0),
        };
        _grid = new DataGridView {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AllowUserToResizeRows = false,
            RowHeadersWidth = 28,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            BackgroundColor = SystemColors.Window,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn {
            Name = "trigger",
            HeaderText = Loc.T("Shortcut"),
            FillWeight = 24,
            MaxInputLength = TextShortcut.MaxTriggerLength,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn {
            Name = "content",
            HeaderText = Loc.T("Content"),
            FillWeight = 58,
            ReadOnly = true,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True },
        });
        _grid.Columns.Add(new DataGridViewButtonColumn {
            Name = "edit",
            HeaderText = "",
            Text = Loc.T("Edit content…"),
            UseColumnTextForButtonValue = true,
            FillWeight = 18,
            MinimumWidth = 112,
        });
        _grid.CellContentClick += (_, e) => {
            if (e.RowIndex >= 0 && e.ColumnIndex == _grid.Columns["edit"]!.Index) {
                EditContent(e.RowIndex);
            }
        };
        _grid.CellDoubleClick += (_, e) => {
            if (e.RowIndex >= 0 && e.ColumnIndex == _grid.Columns["content"]!.Index) {
                EditContent(e.RowIndex);
            }
        };
        foreach (var shortcut in Result) {
            AddRow(shortcut);
        }

        var save = new Button { Text = Loc.T("Save"), AutoSize = true };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var remove = new Button { Text = Loc.T("Remove selected"), AutoSize = true };
        save.Click += (_, _) => Save();
        remove.Click += (_, _) => RemoveSelected();
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 12, 0, 0),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);
        buttons.Controls.Add(remove);

        Controls.Add(_grid);
        Controls.Add(title);
        Controls.Add(hint);
        Controls.Add(buttons);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
        DialogTheme.Danger(remove);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _grid.Select();
        int last = _grid.Rows.Count - 1;
        if (last >= 0) {
            _grid.CurrentCell = _grid.Rows[last].Cells[0];
        }
    }

    private void AddRow(TextShortcut shortcut) {
        shortcut.Normalize();
        int index = _grid.Rows.Add(shortcut.Trigger, Preview(shortcut));
        _grid.Rows[index].Tag = shortcut;
    }

    private void EditContent(int rowIndex) {
        DataGridViewRow row = _grid.Rows[rowIndex];
        if (row.IsNewRow) {
            int created = _grid.Rows.Add("", "");
            row = _grid.Rows[created];
        }
        var shortcut = row.Tag as TextShortcut ?? new TextShortcut {
            Trigger = row.Cells["trigger"].Value as string ?? "",
        };
        using var form = new TextShortcutContentForm(shortcut.ContentParts());
        if (form.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        shortcut.Parts = form.Result.Select(p => p.Clone()).ToList();
        shortcut.Normalize();
        row.Tag = shortcut;
        row.Cells["content"].Value = Preview(shortcut);
    }

    private static string Preview(TextShortcut shortcut) {
        var pieces = new List<string>();
        foreach (var part in shortcut.ContentParts()) {
            if (part.IsImage) {
                string name = string.IsNullOrWhiteSpace(part.FileName) ? Loc.T("Image") : part.FileName;
                pieces.Add("[" + name + "]");
            } else {
                string text = part.Text.Replace("\r", "").Replace("\n", " ↵ ").Trim();
                if (text.Length > 80) {
                    text = text[..77] + "…";
                }
                if (text.Length > 0) {
                    pieces.Add(text);
                }
            }
        }
        return string.Join("  →  ", pieces);
    }

    private void RemoveSelected() {
        var rows = _grid.SelectedCells.Cast<DataGridViewCell>()
            .Select(c => c.OwningRow)
            .Where(r => r is { IsNewRow: false })
            .Distinct()
            .ToList();
        foreach (var row in rows) {
            _grid.Rows.Remove(row!);
        }
    }

    private void Save() {
        _grid.EndEdit();
        var shortcuts = new List<TextShortcut>();
        var seen = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
        foreach (DataGridViewRow row in _grid.Rows) {
            if (row.IsNewRow) {
                continue;
            }
            string trigger = (row.Cells["trigger"].Value as string ?? "").Trim();
            var shortcut = row.Tag as TextShortcut ?? new TextShortcut();
            shortcut.Trigger = trigger;
            shortcut.Normalize();
            if (trigger.Length == 0 || !shortcut.HasContent) {
                continue;
            }
            if (!TextShortcut.IsValidTrigger(trigger)) {
                Reject(row, Loc.F("\"{0}\": a shortcut must be one word without spaces.", trigger));
                return;
            }
            if (!seen.Add(trigger)) {
                Reject(row, Loc.F("\"{0}\" is listed twice.", trigger));
                return;
            }
            shortcuts.Add(shortcut.Clone());
        }
        Result = shortcuts;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void Reject(DataGridViewRow row, string message) {
        _grid.CurrentCell = row.Cells["trigger"];
        MessageBox.Show(this, message, Loc.T("Text shortcuts"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
