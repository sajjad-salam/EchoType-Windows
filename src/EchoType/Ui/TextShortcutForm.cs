using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using EchoType.Input;

namespace EchoType.Ui;

/// <summary>
/// Adds or edits one text shortcut on a single screen: the word you type, the text it becomes,
/// and any images pasted after that text.
/// </summary>
internal sealed class TextShortcutForm : GlassDialog {

    private const long MaxImageBytes = 20L * 1024 * 1024;
    private const int MaxReferencedImages = 50;

    private static readonly Regex RemainingImageReference = new(
        @"!\[\[[^\]]+\]\]|!\[[^\]]*\]\([^\)]+\)", RegexOptions.Compiled);

    private readonly TextBox _trigger;
    private readonly TextBox _text;
    private readonly FlowLayoutPanel _thumbs;
    private readonly Label _error;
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
        ClientSize = new Size(460, 580);
        MinimumSize = new Size(400, 500);

        _trigger = new TextBox {
            MaxLength = TextShortcut.MaxTriggerLength,
            Text = existing?.Trigger ?? "",
            Font = HudTheme.Caption,
            AccessibleName = Loc.T("When I type this word"),
        };
        _text = new TextBox {
            Multiline = true,
            AcceptsReturn = true,
            WordWrap = true,
            Text = string.Concat(content.Where(p => p.IsText).Select(p => p.Text)).ReplaceLineEndings(),
            AccessibleName = Loc.T("Paste this text"),
        };
        _thumbs = new FlowLayoutPanel {
            AutoSize = true,
            MaximumSize = new Size(0, 176),
            AutoScroll = true,
            Margin = new Padding(0, 0, 0, 10),
            Visible = false,
        };
        _error = DialogTheme.ErrorLine();
        _trigger.TextChanged += (_, _) => _error.Text = "";
        _text.TextChanged += (_, _) => _error.Text = "";

        var addImages = new Button { Text = Loc.T("Add images…") };
        var pasteImage = new Button { Text = Loc.T("Paste image") };
        addImages.Click += (_, _) => AddImages();
        pasteImage.Click += (_, _) => PasteImage();
        var save = new Button { Text = Loc.T("Save") };
        var cancel = new Button { Text = Loc.T("Cancel"), DialogResult = DialogResult.Cancel };
        save.Click += (_, _) => Save();
        CancelButton = cancel;
        KeyDown += (_, e) => {
            if (e.Control && e.KeyCode == Keys.Enter) {
                e.Handled = e.SuppressKeyPress = true;
                Save();
            }
        };

        var column = DialogTheme.Column();
        DialogTheme.Field(column, Loc.T("When I type this word"), _trigger, Loc.T("One short word, then press Space in any app."));
        DialogTheme.Field(column, Loc.T("Paste this text"), _text, fill: true);
        _text.Margin = new Padding(0, 0, 0, 10);
        DialogTheme.Row(column, _thumbs);
        DialogTheme.Row(column, DialogTheme.Footer(addImages, pasteImage));
        _error.Margin = new Padding(3, 10, 3, 0);
        DialogTheme.Row(column, _error);
        var footer = DialogTheme.Footer(save, cancel);
        footer.Margin = new Padding(0, 14, 0, 0);
        DialogTheme.Row(column, footer);
        Controls.Add(column);
        Loc.ApplyTo(this);
        DialogTheme.Apply(this);
        DialogTheme.Primary(save);
    }

    protected override void OnLoad(EventArgs e) {
        base.OnLoad(e);
        RenderImages();
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        TextBox first = _trigger.TextLength == 0 ? _trigger : _text;
        first.Select();
        first.SelectionStart = first.TextLength;
    }

    /// <summary>One thumbnail per image, with a cross to take it out; hidden while there are none.</summary>
    private void RenderImages() {
        _thumbs.SuspendLayout();
        foreach (Control old in _thumbs.Controls.Cast<Control>().ToList()) {
            old.Dispose();
        }
        int size = HudTheme.Dip(this, 76);
        foreach (var part in _images) {
            var tile = new ImageTile(part.ImageData ?? [], size) {
                Size = new Size(size, size),
                Margin = new Padding(0, 0, HudTheme.Dip(this, 10), HudTheme.Dip(this, 8)),
                AccessibleName = Loc.T("Remove"),
            };
            // Deferred: rendering again disposes the tile that is being clicked.
            tile.RemoveRequested += (_, _) => BeginInvoke(() => {
                _images.Remove(part);
                RenderImages();
            });
            _thumbs.Controls.Add(tile);
        }
        _thumbs.Visible = _images.Count > 0;
        _thumbs.ResumeLayout();
    }

    /// <summary>A rounded thumbnail; the cross in its corner (or Delete) removes the image.</summary>
    private sealed class ImageTile : LiquidControl {

        private readonly Bitmap? _picture;

        public event EventHandler? RemoveRequested;

        public ImageTile(byte[] data, int size) {
            try {
                using var stream = new MemoryStream(data, writable: false);
                using var image = Image.FromStream(stream);
                // Cropped to a square around the middle.
                float scale = Math.Max(size / (float)image.Width, size / (float)image.Height);
                float w = image.Width * scale, h = image.Height * scale;
                var picture = new Bitmap(size, size);
                using var g = Graphics.FromImage(picture);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(image, (size - w) / 2, (size - h) / 2, w, h);
                _picture = picture;
            } catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.ExternalException or OutOfMemoryException) {
                Log.Write("text shortcut thumbnail: " + ex.Message);
            }
        }

        private RectangleF Cross() {
            float d = HudTheme.DipF(this, 24);
            float inset = HudTheme.DipF(this, 6);
            return Loc.Mirror(new RectangleF(Width - d - inset, inset, d, d), Width);
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            bool hit = Pressed && e.Button == MouseButtons.Left && Cross().Contains(e.Location);
            base.OnMouseUp(e);
            if (hit) {
                RemoveRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyCode is Keys.Delete or Keys.Back) {
                RemoveRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g) {
            float shrink = 1 - 0.04f * Press.Value;
            var r = Scaled(new RectangleF(2, 2, Width - 5, Height - 5), shrink, shrink);
            float radius = HudTheme.DipF(this, 14);
            using (var path = HudTheme.Rounded(r, radius)) {
                using (var well = new SolidBrush(HudTheme.Well)) {
                    g.FillPath(well, path);
                }
                if (_picture != null) {
                    using var brush = new TextureBrush(_picture, WrapMode.Clamp);
                    g.FillPath(brush, path);
                }
            }
            Glass.Rim(g, r, radius, 0.8f);
            DrawFocusRing(g, r, radius);
            var cross = Cross();
            using (var disc = new SolidBrush(Color.FromArgb((int)(140 + 70 * Math.Clamp(Hover.Value, 0, 1)), 20, 20, 24))) {
                g.FillEllipse(disc, cross);
            }
            float s = cross.Width * 0.17f;
            float cx = cross.X + cross.Width / 2, cy = cross.Y + cross.Height / 2;
            using var pen = new Pen(Color.White, HudTheme.DipF(this, 1.7f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
            g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                _picture?.Dispose();
            }
            base.Dispose(disposing);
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
                _error.Text = Loc.F("Could not add {0}: {1}", Path.GetFileName(path), ex.Message);
                return false;
            }
        }
        if (pending.Count == 0) {
            return false;
        }
        _error.Text = "";
        _images.AddRange(pending);
        RenderImages();
        return true;
    }

    private void PasteImage() {
        try {
            if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not Image image) {
                _error.Text = Loc.T("The clipboard does not contain an image.");
                return;
            }
            using (image) {
                _images.Add(TextShortcutPart.FromImage(SavePng(image), Loc.T("Pasted image")));
            }
            RenderImages();
        } catch (Exception ex) {
            _error.Text = Loc.F("Could not add the image: {0}", ex.Message);
        }
    }

    private void Reject(string message, TextBox field) {
        _error.Text = message;
        GlassInput.Reject(field);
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
            _error.Text = Loc.T("One or more image links could not be found. Add those images directly before saving.");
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
