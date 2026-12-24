using System.Collections.Specialized;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// What the Ask model popup shows. <paramref name="Title"/> replaces "Ask {model}" in the
/// caption; <paramref name="KeepLayout"/> shows <paramref name="Text"/> exactly as given
/// (blank lines, indentation, spacing) in a popup wide enough for its longest line;
/// <paramref name="Markdown"/> renders it as formatted text (headings, bold, lists…), the
/// way the model's own page shows it.
/// </summary>
internal sealed record AskReplyContent(
    string ModelName,
    string Question,
    string Text,
    Image? Image,
    int ImageCount,
    IReadOnlyList<string> Videos,
    string DeliveryNote,
    string? Title = null,
    bool KeepLayout = false,
    bool Markdown = false);

/// <summary>
/// Popup with the Ask model's complete reply: the text (copyable, selectable), the
/// generated image (copy or save), and a note when the reply holds a video. Opens
/// without taking focus so the field the reply was pasted into stays active; one
/// popup at a time — a new reply replaces the old one.
/// </summary>
internal sealed partial class AskReplyForm : Form {

    private const int WidthDip = 560;
    private const int MarkdownWidthDip = 640;
    private const int MaxLayoutWidthDip = 960;
    private static AskReplyForm? _current;

    private readonly AskReplyContent _content;
    private readonly Action? _openModelWindow;
    /// <summary>Text zoom the popup opened with (1 = 100%); Ctrl+Scroll changes the live one.</summary>
    private readonly float _initialZoom;
    private readonly Action<float>? _saveZoom;
    private readonly string _text;
    /// <summary>The formatted reply for a Markdown popup, re-applied once the form is laid out.</summary>
    private readonly string? _rtf;
    private readonly Panel _caption;
    private readonly HudCaptionButton _close;
    private readonly Label _question;
    private readonly RichTextBox? _body;
    private readonly PictureBox? _picture;
    private readonly Label? _videoNote;
    private readonly Label _status;
    private readonly FlowLayoutPanel _buttons;
    private readonly HudButton? _copyText;
    private readonly HudButton? _copyImage;
    private readonly System.Windows.Forms.Timer _statusReset;
    private readonly Font _bodyFont;
    private int _dragX;
    private int _dragY;
    private bool _dragging;
    /// <summary>Where the image drag started; null while no drag is pending.</summary>
    private Point? _imageDragStart;
    private bool _imageDragging;
    /// <summary>True once a drag actually started, so the MouseUp after it does not copy.</summary>
    private bool _imageDragged;
    /// <summary>The temp PNG handed to drop targets, reused within one popup.</summary>
    private string? _dragImagePath;

    /// <summary>
    /// Shows <paramref name="content"/>, closing any previous popup. Without
    /// <paramref name="openModelWindow"/> there is no "Open in …" button.
    /// <paramref name="loadZoom"/> gives the text zoom to open with and
    /// <paramref name="saveZoom"/> receives it on close when the user changed it.
    /// </summary>
    public static void ShowReply(
        AskReplyContent content, Action? openModelWindow,
        Func<float>? loadZoom = null, Action<float>? saveZoom = null) {
        try {
            if (_current is { IsDisposed: false } old) {
                old.Close();
            }
            // Read after closing the old popup, which may just have saved a new zoom.
            var form = new AskReplyForm(content, openModelWindow, loadZoom?.Invoke() ?? 1f, saveZoom);
            _current = form;
            form.PlaceNearBottom();
            form.Show();
            NativeMethods.SetWindowPos(
                form.Handle, NativeMethods.HWND_TOPMOST,
                form.Left, form.Top, form.Width, form.Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        } catch (Exception ex) {
            Log.Write("ask popup: show failed: " + ex.Message);
        }
    }

    public static void CloseCurrent() {
        if (_current is { IsDisposed: false } form) {
            form.Close();
        }
        _current = null;
    }

    private AskReplyForm(AskReplyContent content, Action? openModelWindow, float zoom, Action<float>? saveZoom) {
        _content = content;
        _initialZoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        _saveZoom = saveZoom;
        _openModelWindow = openModelWindow;
        _text = content.Markdown ? MarkdownRtf.ToPlainText(CleanText(content.Text))
            : content.KeepLayout ? content.Text : CleanText(content.Text);

        Text = CaptionText;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        BackColor = HudTheme.Surface;
        ForeColor = HudTheme.Ink;
        Font = HudTheme.BodyText;
        // A few pixels of frame around the content take the resize hit-tests (see WndProc).
        Padding = new Padding(ResizeBorder);
        MinimumSize = new Size(MinWidthDip, MinHeightDip);

        _bodyFont = HudTheme.ContentFont(11f, _text);
        // The box zooms _bodyFont itself; this one only sizes the popup for the zoomed text.
        using var measureFont = HudTheme.ContentFont(11f * _initialZoom, _text);
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        int width = content.KeepLayout ? LayoutWidth(_text, measureFont, screen)
            : content.Markdown ? Math.Min(MarkdownWidthDip, screen.Width - 80) : WidthDip;
        Width = width;

        _caption = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = HudTheme.Surface };
        _caption.Paint += OnCaptionPaint;
        _caption.MouseDown += (_, e) => {
            if (e.Button == MouseButtons.Left) {
                _dragging = true;
                _dragX = e.X;
                _dragY = e.Y;
            }
        };
        _caption.MouseMove += (_, e) => {
            if (_dragging) {
                Location = new Point(Left + e.X - _dragX, Top + e.Y - _dragY);
            }
        };
        _caption.MouseUp += (_, _) => _dragging = false;
        // Double-click the title bar: grow to a large reading size, or back.
        _caption.DoubleClick += (_, _) => ToggleExpanded();
        _close = new HudCaptionButton { Icon = HudCaptionButton.Glyph.Close, Size = new Size(36, 28) };
        _close.Click += (_, _) => Close();
        _caption.Controls.Add(_close);
        _caption.Resize += (_, _) => PlaceClose();

        var content_ = new FlowLayoutPanel {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = HudTheme.Surface,
            Padding = new Padding(20 - ResizeBorder, 4, 20 - ResizeBorder, 16),
        };
        _flow = content_;

        int inner = width - 40;
        bool questionRtl = ArabicFont.StartsRightToLeft(content.Question);
        _question = new Label {
            AutoSize = false,
            Width = inner,
            Font = HudTheme.ContentFont(9.5f, content.Question),
            ForeColor = HudTheme.InkMuted,
            BackColor = HudTheme.Surface,
            Text = Truncate(content.Question, 220),
            // With RightToLeft on, WinForms mirrors TextAlign: TopLeft already means "start at the right".
            RightToLeft = questionRtl ? RightToLeft.Yes : RightToLeft.No,
            TextAlign = ContentAlignment.TopLeft,
            Margin = new Padding(0, 0, 0, 8),
            UseMnemonic = false,
        };
        _question.Height = Math.Min(44, TextRenderer.MeasureText(_question.Text, _question.Font,
            new Size(inner, 200), TextFormatFlags.WordBreak).Height + 4);
        content_.Controls.Add(_question);

        if (_text.Length > 0) {
            bool rtl = ArabicFont.StartsRightToLeft(_text);
            _body = new RichTextBox {
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = HudTheme.Surface,
                ForeColor = HudTheme.Ink,
                Font = _bodyFont,
                Width = inner,
                DetectUrls = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
                Margin = new Padding(0, 0, 0, 10),
                Text = _text,
                ShortcutsEnabled = true,
            };
            _body.LinkClicked += (_, e) => OpenUrl(e.LinkText ?? "");
            int textHeight = TextRenderer.MeasureText(_text, measureFont, new Size(inner - 24, 10_000),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.ExpandTabs).Height + 12;
            if (content.Markdown) {
                _rtf = MarkdownRtf.ToRtf(CleanText(content.Text), _bodyFont.Name, _bodyFont.SizeInPoints);
                textHeight = MeasureRtf(_body, _rtf) ?? textHeight;
            }
            int maxText = content.Image != null ? screen.Height / 4 : content.Markdown ? screen.Height * 3 / 5 : screen.Height / 2;
            _body.Height = Math.Clamp(textHeight, 40, Math.Max(120, maxText));
            content_.Controls.Add(_body);
        }

        if (content.Image != null) {
            float scale = Math.Min(1f, Math.Min(inner / (float)content.Image.Width, 340f / content.Image.Height));
            _picture = new PictureBox {
                Image = content.Image,
                SizeMode = PictureBoxSizeMode.Zoom,
                Width = inner,
                Height = Math.Max(80, (int)(content.Image.Height * scale)),
                BackColor = HudTheme.Well,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 0, 10),
            };
            _picture.MouseDown += OnPictureMouseDown;
            _picture.MouseMove += OnPictureMouseMove;
            _picture.MouseUp += OnPictureMouseUp;
            new ToolTip().SetToolTip(_picture, Loc.T("Click to copy the image, or drag it to another app"));
            content_.Controls.Add(_picture);
        }

        if (content.Videos.Count > 0 || (content.ImageCount > 1 && content.Image != null)) {
            string note = content.Videos.Count > 0
                ? Loc.F("The reply contains a video. Open it in the {0} window to play or download it.", content.ModelName)
                : Loc.F("The reply has {0} images; the largest is shown. Open the {1} window to see all of them.",
                    content.ImageCount, content.ModelName);
            _videoNote = new Label {
                AutoSize = false,
                Width = inner,
                Font = HudTheme.Small,
                ForeColor = HudTheme.Caution,
                BackColor = HudTheme.Surface,
                Text = note,
                Margin = new Padding(0, 0, 0, 8),
                UseMnemonic = false,
            };
            _videoNote.Height = TextRenderer.MeasureText(note, _videoNote.Font, new Size(inner, 200), TextFormatFlags.WordBreak).Height + 4;
            content_.Controls.Add(_videoNote);
        }

        _status = new Label {
            AutoSize = false,
            Width = inner,
            Height = 22,
            Font = HudTheme.Small,
            ForeColor = HudTheme.Positive,
            BackColor = HudTheme.Surface,
            Text = content.DeliveryNote,
            Margin = new Padding(0, 0, 0, 6),
            UseMnemonic = false,
        };
        content_.Controls.Add(_status);

        _buttons = new FlowLayoutPanel {
            AutoSize = true,
            WrapContents = true,
            Width = inner,
            MaximumSize = new Size(inner, 0),
            BackColor = HudTheme.Surface,
            Margin = new Padding(0),
        };
        if (_text.Length > 0) {
            _copyText = AddButton(Loc.T("Copy text"), HudButton.Kind.Primary, 120, CopyText);
        }
        if (content.Image != null) {
            _copyImage = AddButton(Loc.T("Copy image"), _text.Length > 0 ? HudButton.Kind.Ghost : HudButton.Kind.Primary, 120, CopyImage);
            AddButton(Loc.T("Save image…"), HudButton.Kind.Ghost, 120, SaveImage);
        }
        foreach (string url in content.Videos.Where(IsWebUrl).Take(1)) {
            AddButton(Loc.T("Open video"), HudButton.Kind.Ghost, 120, () => OpenUrl(url));
        }
        if (_openModelWindow != null) {
            AddButton(Loc.F("Open in {0}", content.ModelName), HudButton.Kind.Ghost, 150, _openModelWindow);
        }
        content_.Controls.Add(_buttons);

        Controls.Add(content_);
        Controls.Add(_caption);

        _statusReset = new System.Windows.Forms.Timer { Interval = 2200 };
        _statusReset.Tick += (_, _) => {
            _statusReset.Stop();
            _status.ForeColor = HudTheme.Positive;
            _status.Text = _content.DeliveryNote;
            if (_copyText != null) {
                _copyText.Text = Loc.T("Copy text");
            }
            if (_copyImage != null) {
                _copyImage.Text = Loc.T("Copy image");
            }
        };

        // Arabic UI: buttons and notes start from the right. Mirrored by hand (not
        // RightToLeftLayout) because the caption is custom-painted. The reply text and
        // question keep their own direction whatever the UI language.
        if (Loc.Rtl) {
            _buttons.FlowDirection = FlowDirection.RightToLeft;
            foreach (var label in new[] { _status, _videoNote }) {
                if (label != null) {
                    label.RightToLeft = RightToLeft.Yes; // TopLeft is mirrored to the right edge
                }
            }
        }

        int contentHeight = content_.Padding.Vertical;
        foreach (Control c in content_.Controls) {
            contentHeight += c.Height + c.Margin.Vertical;
        }
        _buttons.PerformLayout();
        contentHeight += Math.Max(0, _buttons.PreferredSize.Height - _buttons.Height);
        Height = Math.Min(screen.Height - 40, _caption.Height + contentHeight + Padding.Vertical + 2);

        // Corner grip: a visible handle for the resize every edge already supports.
        _grip = new Panel { Size = new Size(18, 18), BackColor = HudTheme.Surface, Cursor = Loc.Rtl ? Cursors.SizeNESW : Cursors.SizeNWSE };
        _grip.Paint += OnGripPaint;
        _grip.MouseDown += (_, e) => {
            if (e.Button == MouseButtons.Left) {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessageW(Handle, NativeMethods.WM_NCLBUTTONDOWN,
                    (IntPtr)(Loc.Rtl ? NativeMethods.HTBOTTOMLEFT : NativeMethods.HTBOTTOMRIGHT), IntPtr.Zero);
            }
        };
        Controls.Add(_grip);
        _grip.BringToFront();

        // The size the user last dragged this kind of popup to wins over the content size.
        if (RememberedSizes.TryGetValue(SizeKey, out Size remembered)) {
            Size = new Size(Math.Min(remembered.Width, screen.Width - 20), Math.Min(remembered.Height, screen.Height - 20));
        }
        if (_body != null) {
            _body.HandleCreated += (_, _) => HudTheme.ApplyNativeTheme(_body);
        }
        Animator.Entrance(this);
        _ready = true;
        Resize += (_, _) => Reflow();
        ResizeEnd += (_, _) => RememberedSizes[SizeKey] = Size;
        Reflow();
    }

    private const int ResizeBorder = 6;
    private const int MinWidthDip = 360;
    private const int MinHeightDip = 220;
    // The range Ctrl+Scroll itself allows in a rich text box.
    private const float MinZoom = 0.1f;
    private const float MaxZoom = 5f;

    /// <summary>Last user-chosen size per popup kind (Ask vs translation), kept while EchoType runs.</summary>
    private static readonly Dictionary<string, Size> RememberedSizes = [];

    private readonly FlowLayoutPanel _flow;
    private readonly Panel _grip;
    private bool _ready;
    private Rectangle? _restoreBounds;

    private string SizeKey => _content.Title != null ? "translate" : "ask";

    /// <summary>Edges and corners resize the borderless popup, like a normal window frame.</summary>
    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if (m.Msg != NativeMethods.WM_NCHITTEST || m.Result != (IntPtr)NativeMethods.HTCLIENT) {
            return;
        }
        long lp = m.LParam.ToInt64();
        var pt = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
        int edge = ResizeBorder + 2;
        bool left = pt.X < edge, right = pt.X >= ClientSize.Width - edge;
        bool top = pt.Y < edge, bottom = pt.Y >= ClientSize.Height - edge;
        int hit = top && left ? NativeMethods.HTTOPLEFT
            : top && right ? NativeMethods.HTTOPRIGHT
            : bottom && left ? NativeMethods.HTBOTTOMLEFT
            : bottom && right ? NativeMethods.HTBOTTOMRIGHT
            : left ? NativeMethods.HTLEFT
            : right ? NativeMethods.HTRIGHT
            : top ? NativeMethods.HTTOP
            : bottom ? NativeMethods.HTBOTTOM
            : NativeMethods.HTCLIENT;
        m.Result = (IntPtr)hit;
    }

    /// <summary>
    /// Fits every block to the current width; the reply text (or, without text, the image)
    /// takes whatever height is left, so a bigger window shows more of the reply.
    /// </summary>
    private void Reflow() {
        if (!_ready || IsDisposed) {
            return;
        }
        _flow.SuspendLayout();
        try {
            int inner = Math.Max(120, _flow.ClientSize.Width - _flow.Padding.Horizontal);
            _question.Width = inner;
            _question.Height = Math.Min(44, TextRenderer.MeasureText(_question.Text, _question.Font,
                new Size(inner, 200), TextFormatFlags.WordBreak).Height + 4);
            if (_videoNote != null) {
                _videoNote.Width = inner;
                _videoNote.Height = TextRenderer.MeasureText(_videoNote.Text, _videoNote.Font,
                    new Size(inner, 200), TextFormatFlags.WordBreak).Height + 4;
            }
            _status.Width = inner;
            _buttons.MaximumSize = new Size(inner, 0);
            _buttons.Width = inner;
            _buttons.PerformLayout();
            if (_body != null) {
                _body.Width = inner;
            }
            if (_picture != null && _content.Image != null) {
                _picture.Width = inner;
                float scale = Math.Min(1f, Math.Min(inner / (float)_content.Image.Width, 340f / _content.Image.Height));
                _picture.Height = Math.Max(80, (int)(_content.Image.Height * scale));
            }
            Control? filler = _body ?? (Control?)_picture;
            if (filler != null) {
                int used = _flow.Padding.Vertical;
                foreach (Control c in _flow.Controls) {
                    if (c != filler) {
                        used += (c == _buttons ? _buttons.PreferredSize.Height : c.Height) + c.Margin.Vertical;
                    }
                }
                filler.Height = Math.Max(60, _flow.ClientSize.Height - used - filler.Margin.Vertical - 2);
            }
        } finally {
            _flow.ResumeLayout(true);
        }
        _grip.Location = Loc.Rtl
            ? new Point(Padding.Left, ClientSize.Height - _grip.Height - Padding.Bottom)
            : new Point(ClientSize.Width - _grip.Width - Padding.Right, ClientSize.Height - _grip.Height - Padding.Bottom);
        Invalidate();
    }

    private void ToggleExpanded() {
        if (_restoreBounds is Rectangle restore) {
            _restoreBounds = null;
            Bounds = restore;
            return;
        }
        _restoreBounds = Bounds;
        var area = Screen.FromControl(this).WorkingArea;
        int w = Math.Min(area.Width - 80, Math.Max(Width, area.Width * 3 / 5));
        int h = area.Height - 80;
        Bounds = new Rectangle(area.Left + (area.Width - w) / 2, area.Top + 40, w, h);
    }

    private void OnGripPaint(object? sender, PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        using var brush = new SolidBrush(HudTheme.InkMuted);
        // Three diagonal rows of dots pointing into the corner.
        for (int row = 0; row < 3; row++) {
            for (int i = 0; i <= row; i++) {
                int x = 14 - (row - i) * 4, y = 14 - i * 4;
                if (Loc.Rtl) x = _grip.Width - x - 2;
                e.Graphics.FillEllipse(brush, x - 1, y - 1, 2.6f, 2.6f);
            }
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
            cp.ExStyle |= (int)NativeMethods.WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        HudTheme.ApplyChrome(this, paper: true);
    }

    protected override void OnLoad(EventArgs e) {
        base.OnLoad(e);
        // Layout (DPI scaling) may have reset the font of the whole box; put the formatting back.
        if (_body != null && _rtf != null) {
            _body.Rtf = _rtf;
        }
        // Last, because changing the font or the text can reset the zoom.
        if (_body != null && _initialZoom != 1f) {
            _body.ZoomFactor = _initialZoom;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        base.OnFormClosing(e);
        // The box handles Ctrl+Scroll natively, so read where it ended up while it still exists.
        if (!e.Cancel && _saveZoom != null && _body is { IsHandleCreated: true }) {
            float zoom = _body.ZoomFactor;
            if (Math.Abs(zoom - _initialZoom) > 0.005f) {
                _saveZoom(zoom);
            }
        }
    }

    /// <summary>
    /// Height of <paramref name="rtf"/> laid out at the box's width: where its last line
    /// sits, plus that line. Null when the box can't say (the caller estimates instead).
    /// </summary>
    private static int? MeasureRtf(RichTextBox box, string rtf) {
        try {
            _ = box.Handle;
            box.Rtf = rtf;
            if (box.TextLength == 0) {
                return null;
            }
            int last = box.GetPositionFromCharIndex(box.TextLength - 1).Y;
            int first = box.GetPositionFromCharIndex(0).Y;
            return last - first + (int)(box.Font.GetHeight() * 1.45f) + 10;
        } catch (Exception ex) {
            Log.Write("ask popup: measure failed: " + ex.Message);
            return null;
        }
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        using var pen = new Pen(HudTheme.HairlineStrong);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Escape) {
            Close();
            e.Handled = true;
            return;
        }
        if (e.Control && e.KeyCode == Keys.C && (_body == null || _body.SelectionLength == 0)) {
            if (_text.Length > 0) {
                CopyText();
            } else {
                CopyImage();
            }
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e) {
        if (ReferenceEquals(_current, this)) {
            _current = null;
        }
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            _statusReset.Dispose();
            _bodyFont.Dispose();
            _content.Image?.Dispose();
        }
        base.Dispose(disposing);
    }

    private HudButton AddButton(string text, HudButton.Kind kind, int width, Action click) {
        var button = new HudButton {
            Text = text,
            StyleKind = kind,
            Font = HudTheme.SmallBold,
            Height = 36,
            Width = Math.Max(width, TextRenderer.MeasureText(text, HudTheme.SmallBold).Width + 32),
            Margin = new Padding(0, 0, 8, 8),
        };
        button.Click += (_, _) => click();
        _buttons.Controls.Add(button);
        return button;
    }

    private string CaptionText => _content.Title ?? Loc.F("Ask {0}", _content.ModelName);

    /// <summary>Wide enough that the longest line fits unwrapped, within the screen.</summary>
    private static int LayoutWidth(string text, Font font, Rectangle screen) {
        int longest = 0;
        foreach (string line in text.Split('\n')) {
            longest = Math.Max(longest, TextRenderer.MeasureText(line.TrimEnd('\r'), font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.ExpandTabs).Width);
        }
        int max = Math.Min(MaxLayoutWidthDip, screen.Width - 80);
        return Math.Clamp(longest + 40 + 2 + 40, Math.Min(WidthDip, max), max);
    }

    private void PlaceNearBottom() {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(
            area.Left + (area.Width - Width) / 2,
            Math.Max(area.Top + 10, area.Bottom - Height - 110));
    }

    private void PlaceClose() {
        _close.Location = Loc.Rtl
            ? new Point(12, (_caption.Height - _close.Height) / 2)
            : new Point(_caption.Width - _close.Width - 12, (_caption.Height - _close.Height) / 2);
    }

    private void OnCaptionPaint(object? sender, PaintEventArgs e) {
        HudTheme.Prepare(e.Graphics);
        var dot = Loc.Mirror(new Rectangle(22, _caption.Height / 2 - 4, 8, 8), _caption.Width);
        using (var brush = new SolidBrush(HudTheme.Accent)) {
            e.Graphics.FillEllipse(brush, dot);
        }
        var title = Loc.Mirror(new Rectangle(40, 0, _caption.Width - 40 - 60, _caption.Height), _caption.Width);
        TextRenderer.DrawText(e.Graphics, CaptionText, HudTheme.Caption, title, HudTheme.Ink,
            Loc.Flags(TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding));
        using var hair = new Pen(HudTheme.HairlineStrong);
        e.Graphics.DrawLine(hair, 16, _caption.Height - 1, _caption.Width - 16, _caption.Height - 1);
    }

    private void CopyText() {
        bool selection = _body is { SelectionLength: > 0 };
        string text = selection ? _body!.SelectedText : _text;
        var data = new DataObject(DataFormats.UnicodeText, text);
        if (_rtf != null && _body != null) {
            // Word, Outlook and other rich editors keep the headings, bold and lists.
            data.SetData(DataFormats.Rtf, selection ? _body.SelectedRtf : _rtf);
        }
        if (TrySetClipboard(data)) {
            Flash(_copyText, Loc.T("Copied the text."));
        }
    }

    private void CopyImage() {
        if (_content.Image == null) {
            return;
        }
        var data = new DataObject();
        data.SetImage(_content.Image);
        // Some apps (browsers, Electron) only take PNG from the clipboard.
        using var png = new MemoryStream();
        _content.Image.Save(png, ImageFormat.Png);
        data.SetData("PNG", false, new MemoryStream(png.ToArray()));
        if (TrySetClipboard(data)) {
            Flash(_copyImage, Loc.T("Copied the image — paste it anywhere with Ctrl+V."));
        }
    }

    // Drag the image out of the popup (Explorer, browsers, chat apps…); a plain click
    // (no drag past DragSize) still copies it.
    private void OnPictureMouseDown(object? sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) {
            _imageDragStart = e.Location;
            _imageDragged = false;
        }
    }

    private void OnPictureMouseMove(object? sender, MouseEventArgs e) {
        if (_imageDragging || e.Button != MouseButtons.Left
            || _content.Image == null
            || !_imageDragStart.HasValue
            || DragSizeContains(e.Location)) {
            return;
        }
        _imageDragging = true;
        _imageDragged = true;
        try {
            DoDragDrop(BuildImageDragData(), DragDropEffects.Copy);
        } catch (Exception ex) {
            Log.Write("ask popup: drag failed: " + ex.Message);
        } finally {
            _imageDragging = false;
            _imageDragStart = null;
        }
    }

    private void OnPictureMouseUp(object? sender, MouseEventArgs e) {
        // Copy only for a plain click: the press started on the picture and no drag happened.
        if (e.Button == MouseButtons.Left && !_imageDragged && _imageDragStart.HasValue) {
            CopyImage();
        }
        _imageDragStart = null;
        _imageDragging = false;
        _imageDragged = false;
    }

    private bool DragSizeContains(Point p) {
        var size = SystemInformation.DragSize;
        return Math.Abs(p.X - _imageDragStart!.Value.X) < size.Width
            && Math.Abs(p.Y - _imageDragStart!.Value.Y) < size.Height;
    }

    /// <summary>
    /// File drop (a PNG in %TEMP%\EchoType, reused within one popup) plus the bitmap and
    /// a "PNG" stream, so both file-based and image-based drop targets accept it.
    /// Falls back to image-only data when the temp file cannot be written.
    /// </summary>
    private DataObject BuildImageDragData() {
        var data = new DataObject();
        data.SetImage(_content.Image!);
        using var png = new MemoryStream();
        _content.Image!.Save(png, ImageFormat.Png);
        data.SetData("PNG", false, new MemoryStream(png.ToArray()));
        try {
            if (_dragImagePath == null) {
                string dir = Path.Combine(Path.GetTempPath(), "EchoType");
                Directory.CreateDirectory(dir);
                _dragImagePath = Path.Combine(dir, "echotype-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                File.WriteAllBytes(_dragImagePath, png.ToArray());
            }
            data.SetFileDropList(new StringCollection { _dragImagePath });
        } catch (Exception ex) {
            Log.Write("ask popup: temp PNG for drag failed: " + ex.Message);
        }
        return data;
    }

    private void SaveImage() {
        if (_content.Image == null) {
            return;
        }
        using var dialog = new SaveFileDialog {
            Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg",
            FileName = "echotype-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) {
            return;
        }
        try {
            var format = dialog.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || dialog.FileName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                ? ImageFormat.Jpeg : ImageFormat.Png;
            _content.Image.Save(dialog.FileName, format);
            Flash(null, Loc.T("Saved the image."));
        } catch (Exception ex) {
            Log.Write("ask popup: save failed: " + ex.Message);
            ShowError(Loc.T("Could not save the image."));
        }
    }

    private bool TrySetClipboard(DataObject data) {
        try {
            Clipboard.SetDataObject(data, copy: true, retryTimes: 6, retryDelay: 80);
            return true;
        } catch (Exception ex) {
            Log.Write("ask popup: clipboard failed: " + ex.Message);
            ShowError(Loc.T("The clipboard is busy — try again."));
            return false;
        }
    }

    private void Flash(HudButton? button, string message) {
        if (button != null) {
            button.Text = Loc.T("Copied ✓");
        }
        _status.ForeColor = HudTheme.Positive;
        _status.Text = message;
        _statusReset.Stop();
        _statusReset.Start();
    }

    private void ShowError(string message) {
        _status.ForeColor = HudTheme.Negative;
        _status.Text = message;
        _statusReset.Stop();
        _statusReset.Start();
    }

    private static bool IsWebUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private static void OpenUrl(string url) {
        if (!IsWebUrl(url)) {
            return;
        }
        try {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = url, UseShellExecute = true });
        } catch (Exception ex) {
            Log.Write("ask popup: open url failed: " + ex.Message);
        }
    }

    /// <summary>Drops inline image markdown (the image is shown separately) and extra blank lines.</summary>
    public static string CleanText(string text) {
        if (string.IsNullOrWhiteSpace(text)) {
            return "";
        }
        string t = ImageMarkdown().Replace(text, "");
        t = BlankLines().Replace(t, "\n\n");
        return t.Trim();
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    [GeneratedRegex(@"!\[[^\]]*\]\([^)\s]+\)")]
    private static partial Regex ImageMarkdown();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();
}
