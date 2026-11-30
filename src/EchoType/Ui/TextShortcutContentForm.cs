using System.Drawing.Imaging;

namespace EchoType.Ui;

/// <summary>Ordered block editor used by a text shortcut. Image bytes stay in memory until Save.</summary>
internal sealed class TextShortcutContentForm : Form {

    private const long MaxImageBytes = 20L * 1024 * 1024;

    private readonly DataGridView _grid;
    private readonly List<TextShortcutPart> _parts;

    public IReadOnlyList<TextShortcutPart> Result { get; private set; } = [];

    public TextShortcutContentForm(IEnumerable<TextShortcutPart> parts) {
        _parts = parts.Select(p => p.Clone()).ToList();

        Text = Loc.T("Shortcut content");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(760, 500);
        MinimumSize = new Size(580, 380);
        Padding = new Padding(14);

        var title = new Label {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = Loc.T("Arrange text and images in the order they should be pasted"),
            Padding = new Padding(0, 0, 0, 8),
        };
        _grid = new DataGridView {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = true,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            BackgroundColor = SystemColors.Window,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn {
            Name = "kind",
            HeaderText = Loc.T("Type"),
            FillWeight = 18,
            ReadOnly = true,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn {
            Name = "value",
            HeaderText = Loc.T("Content"),
            FillWeight = 82,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True },
        });
        _grid.CellBeginEdit += (_, e) => {
            if (_grid.Rows[e.RowIndex].Tag is TextShortcutPart part && part.IsImage) {
                e.Cancel = true;
            }
        };
        _grid.CellEndEdit += (_, e) => UpdateTextPart(_grid.Rows[e.RowIndex]);
        _grid.EditingControlShowing += (_, e) => {
            if (e.Control is TextBox box) {
                box.Multiline = true;
                box.AcceptsReturn = true;
                box.WordWrap = true;
            }
        };

        var addText = new Button { Text = Loc.T("Add text"), AutoSize = true };
        var addImages = new Button { Text = Loc.T("Add images…"), AutoSize = true };
        var pasteImage = new Button { Text = Loc.T("Paste image"), AutoSize = true };
        var up = new Button { Text = Loc.T("Move up"), AutoSize = true };
        var down = new Button { Text = Loc.T("Move down"), AutoSize = true };
        var remove = new Button { Text = Loc.T("Remove selected"), AutoSize = true };
        addText.Click += (_, _) => AddText();
        addImages.Click += (_, _) => AddImages();
        pasteImage.Click += (_, _) => PasteImage();
        up.Click += (_, _) => MoveSelected(-1);
        down.Click += (_, _) => MoveSelected(1);
        remove.Click += (_, _) => RemoveSelected();

        var tools = new FlowLayoutPanel {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 10, 0, 0),
        };
        tools.Controls.Add(addText);
        tools.Controls.Add(addImages);
        tools.Controls.Add(pasteImage);
        tools.Controls.Add(up);
        tools.Controls.Add(down);
        tools.Controls.Add(remove);

        var save = new Button { Text = Loc.T("Save"), AutoSize = true };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) => Save();
        CancelButton = cancel;
        var actions = new FlowLayoutPanel {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0),
        };
        actions.Controls.Add(cancel);
        actions.Controls.Add(save);

        Controls.Add(_grid);
        Controls.Add(title);
        Controls.Add(tools);
        Controls.Add(actions);
        RenderRows();
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
        DialogTheme.Danger(remove);
    }

    private int InsertIndex() => _grid.CurrentRow is { Index: var i } && i >= 0 ? i + 1 : _parts.Count;

    private void CommitEdits() {
        _grid.EndEdit();
        foreach (DataGridViewRow row in _grid.Rows) {
            UpdateTextPart(row);
        }
    }

    private static void UpdateTextPart(DataGridViewRow row) {
        if (row.Tag is TextShortcutPart { IsText: true } part) {
            part.Text = (row.Cells["value"].Value as string ?? "").ReplaceLineEndings("\n");
        }
    }

    private void RenderRows(int select = -1) {
        _grid.Rows.Clear();
        foreach (var part in _parts) {
            string kind = part.IsImage ? Loc.T("Image") : Loc.T("Text");
            string value = part.IsImage ? ImageDescription(part) : part.Text;
            int index = _grid.Rows.Add(kind, value);
            _grid.Rows[index].Tag = part;
            _grid.Rows[index].Cells["value"].ReadOnly = part.IsImage;
        }
        if (select >= 0 && select < _grid.Rows.Count) {
            _grid.CurrentCell = _grid.Rows[select].Cells["value"];
            _grid.Rows[select].Selected = true;
        }
    }

    private static string ImageDescription(TextShortcutPart part) {
        string name = string.IsNullOrWhiteSpace(part.FileName) ? Loc.T("Image") : part.FileName;
        double kb = (part.ImageData?.Length ?? 0) / 1024d;
        return Loc.F("{0} ({1:0.#} KB, stored with this shortcut)", name, kb);
    }

    private void AddText() {
        CommitEdits();
        int index = InsertIndex();
        _parts.Insert(index, TextShortcutPart.FromText(""));
        RenderRows(index);
        _grid.BeginEdit(true);
    }

    private void AddImages() {
        CommitEdits();
        using var dialog = new OpenFileDialog {
            Title = Loc.T("Add images"),
            Filter = Loc.T("Image files") + "|*.png;*.jpg;*.jpeg;*.gif;*.bmp|" + Loc.T("All files") + "|*.*",
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        int index = InsertIndex();
        foreach (string path in dialog.FileNames) {
            try {
                byte[] png = LoadAsPng(path);
                _parts.Insert(index++, TextShortcutPart.FromImage(png, Path.GetFileName(path)));
            } catch (Exception ex) {
                MessageBox.Show(this, Loc.F("Could not add {0}: {1}", Path.GetFileName(path), ex.Message),
                    Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        RenderRows(Math.Max(0, index - 1));
    }

    private void PasteImage() {
        CommitEdits();
        try {
            if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not Image image) {
                MessageBox.Show(this, Loc.T("The clipboard does not contain an image."),
                    Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (image) {
                byte[] png = SavePng(image);
                int index = InsertIndex();
                _parts.Insert(index, TextShortcutPart.FromImage(png, Loc.T("Pasted image")));
                RenderRows(index);
            }
        } catch (Exception ex) {
            MessageBox.Show(this, Loc.F("Could not add the image: {0}", ex.Message),
                Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static byte[] LoadAsPng(string path) {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length == 0 || info.Length > MaxImageBytes) {
            throw new InvalidOperationException(Loc.T("The image must be 20 MB or smaller."));
        }
        byte[] bytes = File.ReadAllBytes(path);
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: true);
        return SavePng(image);
    }

    private static byte[] SavePng(Image source) {
        if ((long)source.Width * source.Height > 100_000_000L) {
            throw new InvalidOperationException(Loc.T("The image dimensions are too large."));
        }
        using var bitmap = new Bitmap(source);
        using var output = new MemoryStream();
        bitmap.Save(output, ImageFormat.Png);
        if (output.Length > MaxImageBytes) {
            throw new InvalidOperationException(Loc.T("The stored image must be 20 MB or smaller."));
        }
        return output.ToArray();
    }

    private void MoveSelected(int direction) {
        CommitEdits();
        int from = _grid.CurrentRow?.Index ?? -1;
        int to = from + direction;
        if (from < 0 || to < 0 || to >= _parts.Count) {
            return;
        }
        (_parts[from], _parts[to]) = (_parts[to], _parts[from]);
        RenderRows(to);
    }

    private void RemoveSelected() {
        CommitEdits();
        int index = _grid.CurrentRow?.Index ?? -1;
        if (index < 0 || index >= _parts.Count) {
            return;
        }
        _parts.RemoveAt(index);
        RenderRows(Math.Min(index, _parts.Count - 1));
    }

    private void Save() {
        CommitEdits();
        _parts.RemoveAll(p => !p.HasContent);
        if (_parts.Count == 0) {
            MessageBox.Show(this, Loc.T("Add at least one text or image item."),
                Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Result = _parts.Select(p => p.Clone()).ToList();
        DialogResult = DialogResult.OK;
        Close();
    }
}
