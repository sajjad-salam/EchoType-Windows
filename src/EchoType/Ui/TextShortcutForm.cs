using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using EchoType.Input;

namespace EchoType.Ui;

/// <summary>
/// Adds or edits one text shortcut on a single screen: the word you type, the text it becomes,
/// and any images pasted after that text.
/// </summary>
internal sealed class TextShortcutForm : Form {

    private const long MaxImageBytes = 20L * 1024 * 1024;
    private const int MaxReferencedImages = 50;

    private static readonly Regex RemainingImageReference = new(
        @"!\[\[[^\]]+\]\]|!\[[^\]]*\]\([^\)]+\)", RegexOptions.Compiled);

    private readonly TextBox _trigger;
    private readonly TextBox _text;
    private readonly FlowLayoutPanel _thumbs;
    private readonly List<TextShortcutPart> _images;
    private readonly HashSet<string> _taken;

    /// <summary>The finished shortcut; set when the dialog closes with OK.</summary>
    public TextShortcut Result { get; private set; } = new();

    /// <param name="existing">The shortcut to edit, or null for a new one.</param>
    /// <param name="taken">Words the other shortcuts already use.</param>
    public TextShortcutForm(TextShortcut? existing, IEnumerable<string> taken) {
        _taken = new HashSet<string>(taken, StringComparer.InvariantCultureIgnoreCase);
        var content = (existing?.ContentParts() ?? []).Select(p => p.Clone()).ToList();
        _images = content.Where(p => p.IsImage && p.HasContent).ToList();

        Text = Loc.T(existing == null ? "New shortcut" : "Edit shortcut");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(480, 600);
        MinimumSize = new Size(420, 480);
        Padding = new Padding(14);

        _trigger = new TextBox {
            Dock = DockStyle.Fill,
            MaxLength = TextShortcut.MaxTriggerLength,
            Text = existing?.Trigger ?? "",
            AccessibleName = Loc.T("When I type this word"),
        };
        _text = new TextBox {
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            Text = string.Concat(content.Where(p => p.IsText).Select(p => p.Text)).ReplaceLineEndings(),
            AccessibleName = Loc.T("Paste this text"),
        };
        _thumbs = new FlowLayoutPanel {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MaximumSize = new Size(0, 170),
            AutoScroll = true,
            Margin = new Padding(0, 8, 0, 0),
        };

        var addImages = new Button { Text = Loc.T("Add images…"), AutoSize = true };
        var pasteImage = new Button { Text = Loc.T("Paste image"), AutoSize = true };
        addImages.Click += (_, _) => AddImages();
        pasteImage.Click += (_, _) => PasteImage();
        var imageTools = new FlowLayoutPanel {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0, 6, 0, 0),
        };
        imageTools.Controls.Add(addImages);
        imageTools.Controls.Add(pasteImage);

        var save = new Button { Text = Loc.T("Save"), Dock = DockStyle.Fill, Height = 44, Margin = new Padding(0, 14, 0, 0) };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel, Dock = DockStyle.Fill, Height = 40, Margin = new Padding(0, 6, 0, 0) };
        save.Click += (_, _) => Save();
        CancelButton = cancel;
        KeyDown += (_, e) => {
            if (e.Control && e.KeyCode == Keys.Enter) {
                e.Handled = e.SuppressKeyPress = true;
                Save();
            }
        };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(Control control, bool fill = false) {
            layout.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(control, 0, layout.RowCount++);
        }
        layout.RowCount = 0;
        var triggerLabel = FieldLabel("When I type this word");
        var textLabel = FieldLabel("Paste this text");
        Row(triggerLabel);
        Row(_trigger);
        Row(new Label {
            AutoSize = true,
            Text = Loc.T("One short word, then press Space in any app."),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 4, 0, 14),
        });
        Row(textLabel);
        Row(_text, fill: true);
        Row(_thumbs);
        Row(imageTools);
        Row(save);
        Row(cancel);

        Controls.Add(layout);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
        triggerLabel.Font = textLabel.Font = HudTheme.BodyBold;
        _trigger.Font = HudTheme.Caption;
        RenderImages();
    }

    private static Label FieldLabel(string text) => new() {
        AutoSize = true,
        Text = Loc.T(text),
        Margin = new Padding(0, 0, 0, 6),
    };

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        TextBox first = _trigger.TextLength == 0 ? _trigger : _text;
        first.Select();
        first.SelectionStart = first.TextLength;
    }

    /// <summary>One thumbnail per image with a button to take it out; hidden while there are none.</summary>
    private void RenderImages() {
        _thumbs.SuspendLayout();
        foreach (Control old in _thumbs.Controls.Cast<Control>().ToList()) {
            (old.Controls.OfType<PictureBox>().FirstOrDefault()?.Image)?.Dispose();
            old.Dispose();
        }
        int size = HudTheme.Dip(this, 72);
        foreach (var part in _images) {
            var tile = new Panel { Size = new Size(size, size + HudTheme.Dip(this, 40)), BackColor = HudTheme.Paper, Margin = new Padding(0, 0, 8, 4) };
            var picture = new PictureBox { Size = new Size(size, size), SizeMode = PictureBoxSizeMode.Zoom, BackColor = HudTheme.Well };
            try {
                using var stream = new MemoryStream(part.ImageData ?? [], writable: false);
                using var image = Image.FromStream(stream);
                picture.Image = image.GetThumbnailImage(
                    Math.Max(1, (int)(image.Width * Math.Min(1f, size / (float)Math.Max(image.Width, image.Height)))),
                    Math.Max(1, (int)(image.Height * Math.Min(1f, size / (float)Math.Max(image.Width, image.Height)))), null, IntPtr.Zero);
            } catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.ExternalException or OutOfMemoryException) {
                Log.Write("text shortcut thumbnail: " + ex.Message);
            }
            var remove = new Button {
                Text = "✕",
                AccessibleName = Loc.T("Remove"),
                Bounds = new Rectangle(0, size + 2, size, HudTheme.Dip(this, 36)),
            };
            // Deferred: rendering again disposes the button that is being clicked.
            remove.Click += (_, _) => BeginInvoke(() => {
                _images.Remove(part);
                RenderImages();
            });
            tile.Controls.Add(picture);
            tile.Controls.Add(remove);
            _thumbs.Controls.Add(tile);
        }
        _thumbs.Visible = _images.Count > 0;
        DialogTheme.Restyle(this);
        _thumbs.ResumeLayout();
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
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (image) {
                _images.Add(TextShortcutPart.FromImage(SavePng(image), Loc.T("Pasted image")));
            }
            RenderImages();
        } catch (Exception ex) {
            MessageBox.Show(this, Loc.F("Could not add the image: {0}", ex.Message),
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Reject(string message, TextBox field) {
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        field.Select();
    }

    private void Save() {
        string trigger = _trigger.Text.Trim();
        if (trigger.Length == 0) {
            Reject(Loc.T("Write the word you will type."), _trigger);
            return;
        }
        if (!TextShortcut.IsValidTrigger(trigger)) {
            Reject(Loc.F("\"{0}\": a shortcut must be one word without spaces.", trigger), _trigger);
            return;
        }
        if (_taken.Contains(trigger)) {
            Reject(Loc.F("You already have a shortcut called \"{0}\".", trigger), _trigger);
            return;
        }
        string text = _text.Text.ReplaceLineEndings("\n");
        var extracted = ImageReferences.Extract(text, MaxReferencedImages);
        if (extracted.Paths.Count > 0) {
            if (!AddImagePaths(extracted.Paths)) {
                return;
            }
            text = extracted.Remainder;
            _text.Text = text.ReplaceLineEndings();
        }
        if (RemainingImageReference.IsMatch(text)) {
            MessageBox.Show(this, Loc.T("One or more image links could not be found. Add those images directly before saving."),
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var result = new List<TextShortcutPart>();
        if (!string.IsNullOrWhiteSpace(text)) {
            result.Add(TextShortcutPart.FromText(text));
        }
        result.AddRange(_images.Select(p => p.Clone()));
        if (result.Count == 0) {
            Reject(Loc.T("Add text or at least one image."), _text);
            return;
        }
        Result = new TextShortcut { Trigger = trigger, Parts = result };
        Result.Normalize();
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
