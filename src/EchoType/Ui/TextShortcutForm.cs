using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using EchoType.Input;

namespace EchoType.Ui;

/// <summary>Simple text editor with zero or more images that are always pasted after the text.</summary>
internal sealed class TextShortcutContentForm : Form {

    private const long MaxImageBytes = 20L * 1024 * 1024;
    private const int MaxReferencedImages = 50;

    private static readonly Regex RemainingImageReference = new(
        @"!\[\[[^\]]+\]\]|!\[[^\]]*\]\([^\)]+\)", RegexOptions.Compiled);

    private readonly TextBox _text;
    private readonly DataGridView _imagesGrid;
    private readonly List<TextShortcutPart> _images;

    public IReadOnlyList<TextShortcutPart> Result { get; private set; } = [];

    public TextShortcutContentForm(IEnumerable<TextShortcutPart> parts) {
        var content = parts.Select(p => p.Clone()).ToList();
        _images = content.Where(p => p.IsImage && p.HasContent).ToList();

        Text = Loc.T("Shortcut content");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(760, 540);
        MinimumSize = new Size(580, 420);
        Padding = new Padding(14);

        _text = new TextBox {
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsReturn = true,
            AcceptsTab = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            Text = string.Concat(content.Where(p => p.IsText).Select(p => p.Text)),
        };
        _imagesGrid = new DataGridView {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            ReadOnly = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
            MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _imagesGrid.Columns.Add(new DataGridViewTextBoxColumn {
            Name = "name",
            HeaderText = Loc.T("Images pasted after the text"),
            FillWeight = 75,
        });
        _imagesGrid.Columns.Add(new DataGridViewTextBoxColumn {
            Name = "size",
            HeaderText = Loc.T("Size"),
            FillWeight = 25,
        });

        var addImages = new Button { Text = Loc.T("Add multiple images…"), AutoSize = true };
        var pasteImage = new Button { Text = Loc.T("Paste image"), AutoSize = true };
        var remove = new Button { Text = Loc.T("Remove selected"), AutoSize = true };
        addImages.Click += (_, _) => AddImages();
        pasteImage.Click += (_, _) => PasteImage();
        remove.Click += (_, _) => RemoveSelectedImages();
        var imageTools = new FlowLayoutPanel {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
        };
        imageTools.Controls.Add(addImages);
        imageTools.Controls.Add(pasteImage);
        imageTools.Controls.Add(remove);

        var save = new Button { Text = Loc.T("Save"), AutoSize = true };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) => Save();
        CancelButton = cancel;
        var actions = new FlowLayoutPanel {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
        };
        actions.Controls.Add(cancel);
        actions.Controls.Add(save);

        var layout = new TableLayoutPanel {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(0),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 135));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label {
            AutoSize = true,
            Text = Loc.T("Text"),
            Padding = new Padding(0, 0, 0, 6),
        }, 0, 0);
        layout.Controls.Add(_text, 0, 1);
        layout.Controls.Add(new Label {
            AutoSize = true,
            Text = Loc.T("Add image files directly, or paste Obsidian image links in the text. Images are placed after the text."),
            ForeColor = SystemColors.GrayText,
            Padding = new Padding(0, 10, 0, 6),
        }, 0, 2);
        layout.Controls.Add(_imagesGrid, 0, 3);
        layout.Controls.Add(imageTools, 0, 4);
        layout.Controls.Add(new Label {
            AutoSize = true,
            Text = Loc.T("Obsidian links such as ![[image.png]] are converted to stored images when you save."),
            ForeColor = SystemColors.GrayText,
            Padding = new Padding(0, 8, 0, 0),
        }, 0, 5);
        layout.Controls.Add(actions, 0, 6);

        Controls.Add(layout);
        RenderImages();
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
        DialogTheme.Danger(remove);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        _text.Select();
        _text.SelectionStart = _text.TextLength;
    }

    private void RenderImages() {
        _imagesGrid.Rows.Clear();
        foreach (var image in _images) {
            string name = string.IsNullOrWhiteSpace(image.FileName) ? Loc.T("Image") : image.FileName;
            int index = _imagesGrid.Rows.Add(name, Loc.F("{0:0.#} KB", (image.ImageData?.Length ?? 0) / 1024d));
            _imagesGrid.Rows[index].Tag = image;
        }
    }

    private void AddImages() {
        using var dialog = new OpenFileDialog {
            Title = Loc.T("Add images"),
            Filter = Loc.T("Image files") + "|*.png;*.jpg;*.jpeg;*.gif;*.bmp|" + Loc.T("All files") + "|*.*",
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        AddImagePaths(dialog.FileNames);
    }

    private bool AddImagePaths(IEnumerable<string> paths) {
        var pending = new List<TextShortcutPart>();
        foreach (string path in paths) {
            try {
                byte[] png = LoadAsPng(path);
                pending.Add(TextShortcutPart.FromImage(png, Path.GetFileName(path)));
            } catch (Exception ex) {
                MessageBox.Show(this, Loc.F("Could not add {0}: {1}", Path.GetFileName(path), ex.Message),
                    Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
        if (pending.Count == 0) {
            return false;
        }
        _images.AddRange(pending);
        RenderImages();
        return true;
    }

    private void PasteImage() {
        try {
            if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not Image image) {
                MessageBox.Show(this, Loc.T("The clipboard does not contain an image."),
                    Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (image) {
                _images.Add(TextShortcutPart.FromImage(SavePng(image), Loc.T("Pasted image")));
            }
            RenderImages();
        } catch (Exception ex) {
            MessageBox.Show(this, Loc.F("Could not add the image: {0}", ex.Message),
                Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RemoveSelectedImages() {
        var selected = _imagesGrid.SelectedRows.Cast<DataGridViewRow>()
            .Select(r => r.Index)
            .OrderByDescending(i => i)
            .ToList();
        foreach (int index in selected) {
            if (index >= 0 && index < _images.Count) {
                _images.RemoveAt(index);
            }
        }
        RenderImages();
    }

    private void Save() {
        string text = _text.Text.ReplaceLineEndings("\n");
        var extracted = ImageReferences.Extract(text, MaxReferencedImages);
        if (extracted.Paths.Count > 0) {
            if (!AddImagePaths(extracted.Paths)) {
                return;
            }
            text = extracted.Remainder;
            _text.Text = text;
        }
        if (RemainingImageReference.IsMatch(text)) {
            MessageBox.Show(this, Loc.T("One or more image links could not be found. Add those images directly before saving."),
                Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var result = new List<TextShortcutPart>();
        if (!string.IsNullOrWhiteSpace(text)) {
            result.Add(TextShortcutPart.FromText(text));
        }
        result.AddRange(_images.Select(p => p.Clone()));
        if (result.Count == 0) {
            MessageBox.Show(this, Loc.T("Add text or at least one image."),
                Loc.T("Shortcut content"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Result = result;
        DialogResult = DialogResult.OK;
        Close();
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
}
