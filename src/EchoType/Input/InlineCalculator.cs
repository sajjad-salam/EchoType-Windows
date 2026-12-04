using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EchoType.Input;

internal sealed partial class InlineCalculator {
    private const int Capacity = 128;
    private const string Digits = "0-9\u0660-\u0669\u06F0-\u06F9";
    private const string Number = $"[+−-]?(?:[{Digits}]+(?:[.٫][{Digits}]*)?|[.٫][{Digits}]+)";
    private const NumberStyles DecimalStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
    private readonly StringBuilder _typed = new(Capacity);
    private bool _truncated;

    [GeneratedRegex($@"(?<![\p{{L}}\p{{N}}_.,٫٬+−*/×÷-])(?<left>{Number})\s*(?<op>[+−*/×÷-])\s*(?<right>{Number})\s*\z")]
    private static partial Regex ExpressionAtEnd();

    public void Clear() {
        _typed.Clear();
        _truncated = false;
    }

    public void Backspace() {
        if (_typed.Length > 0) {
            _typed.Length--;
        }
    }

    public void Append(char character) {
        if (_typed.Length == Capacity) {
            _typed.Remove(0, Capacity / 2);
            _truncated = true;
        }
        _typed.Append(character);
    }

    public string? Evaluate() {
        string text = _typed.ToString();
        var match = ExpressionAtEnd().Match(text);
        if (!match.Success || (_truncated && match.Index == 0)) {
            return null;
        }
        // Whitespace may precede an expression, but it cannot split off the tail of a chain.
        var prefix = text.AsSpan(0, match.Index).TrimEnd();
        if ((!prefix.IsEmpty && "+−-*/×÷".Contains(prefix[^1]))
            || !TryParse(match.Groups["left"].ValueSpan, out decimal left)
            || !TryParse(match.Groups["right"].ValueSpan, out decimal right)) {
            return null;
        }

        try {
            decimal? result = match.Groups["op"].ValueSpan[0] switch {
                '+' => left + right,
                '-' or '−' => left - right,
                '*' or '×' => left * right,
                '/' or '÷' when right != 0 => left / right,
                _ => null,
            };
            return result?.ToString("0.############################", CultureInfo.InvariantCulture);
        } catch (OverflowException) {
            return null;
        }
    }

    private static bool TryParse(ReadOnlySpan<char> value, out decimal number) {
        Span<char> normalized = stackalloc char[value.Length];
        for (int i = 0; i < value.Length; i++) {
            char character = value[i];
            normalized[i] = character switch {
                >= '\u0660' and <= '\u0669' => (char)('0' + character - '\u0660'),
                >= '\u06F0' and <= '\u06F9' => (char)('0' + character - '\u06F0'),
                '٫' => '.',
                '−' => '-',
                _ => character,
            };
        }
        return decimal.TryParse(normalized, DecimalStyles, CultureInfo.InvariantCulture, out number);
    }
}
