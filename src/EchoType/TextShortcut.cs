using System.Text.Json.Serialization;

namespace EchoType;

/// <summary>
/// A typed abbreviation that expands in any app: type the trigger, press Space, and the
/// trigger is replaced with the text (e.g. وع → وعليكم السلام ورحمة الله وبركاته).
/// </summary>
internal sealed class TextShortcut {

    public const int MaxTriggerLength = 32;

    [JsonPropertyName("trigger")]
    public string Trigger { get; set; } = "";

    [JsonPropertyName("text")]
    public string Text { get; set; } = "";

    /// <summary>
    /// Ordered rich content. Empty keeps the legacy <see cref="Text"/> representation so
    /// configurations written by older EchoType versions continue to load unchanged.
    /// Images are normalized to PNG and embedded in config.json, so moving the source file
    /// cannot break a shortcut later.
    /// </summary>
    [JsonPropertyName("parts")]
    public List<TextShortcutPart> Parts { get; set; } = [];

    /// <summary>Shipped examples for configs that have never saved any shortcuts.</summary>
    public static List<TextShortcut> Defaults() => [
        new() { Trigger = "وع", Text = "وعليكم السلام ورحمة الله وبركاته" },
        new() { Trigger = "سع", Text = "السلام عليكم ورحمة الله وبركاته" },
    ];

    public IReadOnlyList<TextShortcutPart> ContentParts() {
        var parts = (Parts ?? []).Where(p => p is not null && p.HasContent).ToList();
        if (parts.Count > 0) {
            return parts;
        }
        return string.IsNullOrEmpty(Text) ? [] : [TextShortcutPart.FromText(Text)];
    }

    public bool HasContent => ContentParts().Count > 0;

    public TextShortcut Clone() => new() {
        Trigger = Trigger,
        Text = Text,
        Parts = (Parts ?? []).Where(p => p is not null).Select(p => p.Clone()).ToList(),
    };

    /// <summary>Keep only valid parts and retain plain-text-only shortcuts in the compact legacy form.</summary>
    public void Normalize() {
        Trigger ??= "";
        Text ??= "";
        Parts ??= [];
        Parts.RemoveAll(p => p is null || !p.HasContent);
        foreach (var part in Parts) {
            part.Normalize();
        }
        if (Parts.Count == 1 && Parts[0].IsText) {
            Text = Parts[0].Text;
            Parts.Clear();
        } else if (Parts.Count > 0) {
            // Plain text remains a useful fallback for importers and older builds.
            Text = string.Concat(Parts.Where(p => p.IsText).Select(p => p.Text));
        }
    }

    /// <summary>A trigger is one word: no spaces or line breaks, at most 32 characters.</summary>
    public static bool IsValidTrigger(string trigger) =>
        trigger.Length is > 0 and <= MaxTriggerLength &&!trigger.Any(char.IsWhiteSpace);
}

internal sealed class TextShortcutPart {

    public const string TextKind = "text";
    public const string ImageKind = "image";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = TextKind;

    [JsonPropertyName("text")]
    public string Text { get; set; } = "";

    [JsonPropertyName("image")]
    public byte[]? ImageData { get; set; }

    [JsonPropertyName("name")]
    public string FileName { get; set; } = "";

    [JsonIgnore]
    public bool IsImage => string.Equals(Kind, ImageKind, StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool IsText => !IsImage;

    [JsonIgnore]
    public bool HasContent => IsImage ? ImageData is { Length: > 0 } : !string.IsNullOrEmpty(Text);

    public static TextShortcutPart FromText(string text) => new() {
        Kind = TextKind,
        Text = text.ReplaceLineEndings("\n"),
    };

    public static TextShortcutPart FromImage(byte[] png, string fileName) => new() {
        Kind = ImageKind,
        ImageData = png,
        FileName = fileName,
    };

    public TextShortcutPart Clone() => new() {
        Kind = Kind,
        Text = Text,
        ImageData = ImageData?.ToArray(),
        FileName = FileName,
    };

    public void Normalize() {
        Kind = IsImage ? ImageKind : TextKind;
        Text ??= "";
        FileName ??= "";
        if (IsText) {
            Text = Text.ReplaceLineEndings("\n");
            ImageData = null;
        } else {
            Text = "";
        }
    }
}
