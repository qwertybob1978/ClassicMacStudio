using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Basic;

public enum TokenKind
{
    /// <summary>A keyword or a name, with an optional type suffix.</summary>
    Identifier,
    Number,
    String,
    /// <summary>Punctuation or an operator.</summary>
    Symbol,
    /// <summary>A compile-time directive such as <c>#INCLUDE</c>; the rest of its line is in <see cref="Token.Text"/>.</summary>
    Directive,
    /// <summary>One item of a DATA statement, quoted or not.</summary>
    DataItem,
    EndOfLine,
}

/// <summary>One token. <see cref="Text"/> of a name keeps the user's spelling; <see cref="Upper"/> is for matching.</summary>
public sealed record Token(TokenKind Kind, string Text, SourcePos Pos)
{
    public string Upper { get; } = Text.ToUpperInvariant();

    /// <summary>The type suffix of a name (% &amp; ! # $), or '\0'.</summary>
    public char Suffix { get; init; }

    /// <summary>The value of a number.</summary>
    public long Number { get; init; }

    public bool Is(string keyword) => Kind == TokenKind.Identifier && Suffix == '\0' && Upper == keyword;

    public bool IsSymbol(string symbol) => Kind == TokenKind.Symbol && Text == symbol;
}

/// <summary>A logical line: physical lines joined by " _", as tokens without the end-of-line.</summary>
public sealed record LogicalLine(IReadOnlyList<Token> Tokens, SourcePos End);

/// <summary>Turns RetroBASIC source text into logical lines of tokens. It never throws.</summary>
public static class Lexer
{
    public static List<LogicalLine> Lex(string file, string text, DiagnosticBag diagnostics)
    {
        var lines = new List<LogicalLine>();
        var tokens = new List<Token>();
        var physical = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (var index = 0; index < physical.Length; index++)
        {
            var line = physical[index];
            if (index == 0 && line.StartsWith('\uFEFF')) line = line[1..];
            var continued = LexLine(file, line, index + 1, tokens, diagnostics);
            if (continued && index + 1 < physical.Length) continue;
            lines.Add(new LogicalLine(tokens.ToArray(), new SourcePos(file, index + 1, line.Length + 1, 1)));
            tokens.Clear();
        }

        return lines;
    }

    private static bool LexLine(string file, string line, int number, List<Token> tokens, DiagnosticBag diagnostics)
    {
        var i = 0;
        SourcePos At(int start, int length) => new(file, number, start + 1, Math.Max(length, 1));
        while (i < line.Length)
        {
            var c = line[i];
            if (c is ' ' or '\t')
            {
                i++;
                continue;
            }

            var start = i;
            // A trailing " _" joins the next line.
            if (c == '_' && (i == 0 || line[i - 1] is ' ' or '\t') && line.AsSpan(i + 1).Trim().IsEmpty)
            {
                return true;
            }

            if (c == '\'')
            {
                var comment = line[(i + 1)..].TrimStart();
                if (comment.StartsWith("$INCLUDE", StringComparison.OrdinalIgnoreCase))
                {
                    var name = comment[8..].TrimStart().TrimStart(':').Trim().Trim('\'', '"');
                    tokens.Add(new Token(TokenKind.Directive, "#INCLUDE \"" + name + "\"", At(i, line.Length - i)));
                }

                return false;
            }

            if (c == '#' && tokens.Count == 0 && i + 1 < line.Length && char.IsAsciiLetter(line[i + 1]))
            {
                tokens.Add(new Token(TokenKind.Directive, StripComment(line[i..]).TrimEnd(), At(i, line.Length - i)));
                return false;
            }

            if (char.IsAsciiLetter(c))
            {
                while (i < line.Length && (char.IsAsciiLetterOrDigit(line[i]) || line[i] == '_')) i++;
                var name = line[start..i];
                var suffix = '\0';
                if (i < line.Length && line[i] is '%' or '&' or '!' or '$' &&
                    !(line[i] == '&' && i + 1 < line.Length && line[i + 1] is 'H' or 'h' or 'B' or 'b'))
                {
                    suffix = line[i++];
                }
                else if (i < line.Length && line[i] == '#')
                {
                    suffix = line[i++];
                }

                if (suffix == '\0' && name.Equals("REM", StringComparison.OrdinalIgnoreCase) && StatementStart(tokens))
                {
                    return false;
                }

                if (name.Length > 40) diagnostics.Error(At(start, i - start), "Names have at most 40 characters.");
                tokens.Add(new Token(TokenKind.Identifier, name, At(start, i - start)) { Suffix = suffix });
                if (suffix == '\0' && name.Equals("DATA", StringComparison.OrdinalIgnoreCase) && StatementStart(tokens, 1))
                {
                    i = LexData(file, line, number, i, tokens, diagnostics);
                }

                continue;
            }

            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < line.Length && char.IsAsciiDigit(line[i + 1])))
            {
                var real = false;
                while (i < line.Length && char.IsAsciiDigit(line[i])) i++;
                if (i < line.Length && line[i] == '.')
                {
                    real = true;
                    i++;
                    while (i < line.Length && char.IsAsciiDigit(line[i])) i++;
                }

                if (i + 1 < line.Length && line[i] is 'E' or 'e' && (char.IsAsciiDigit(line[i + 1]) || line[i + 1] is '+' or '-'))
                {
                    real = true;
                    i += 2;
                    while (i < line.Length && char.IsAsciiDigit(line[i])) i++;
                }

                var digits = line[start..i];
                if (real) diagnostics.Error(At(start, digits.Length), "Floating point numbers are not available yet: use whole numbers.");
                if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var value)) value = 0;
                if (!real && (digits.Length > 9 || value > 65535)) diagnostics.Error(At(start, digits.Length), "The number is too large.");
                tokens.Add(new Token(TokenKind.Number, digits, At(start, digits.Length)) { Number = value });
                continue;
            }

            if (c == '&' && i + 1 < line.Length && line[i + 1] is 'H' or 'h' or 'B' or 'b')
            {
                var hex = line[i + 1] is 'H' or 'h';
                i += 2;
                long value = 0;
                var count = 0;
                var overflow = false;
                while (i < line.Length && (hex ? char.IsAsciiHexDigit(line[i]) : line[i] is '0' or '1'))
                {
                    value = value * (hex ? 16 : 2) + Convert.ToInt32(line[i].ToString(), 16);
                    overflow |= value > 65535;
                    value &= 0xFFFFFF;
                    i++;
                    count++;
                }

                if (count == 0 || overflow) diagnostics.Error(At(start, i - start), "A &H or &B number has at most 16 bits.");
                tokens.Add(new Token(TokenKind.Number, line[start..i], At(start, i - start)) { Number = value & 0xFFFF });
                continue;
            }

            if (c == '"')
            {
                var end = line.IndexOf('"', i + 1);
                if (end < 0)
                {
                    diagnostics.Error(At(i, line.Length - i), "The string has no closing quote.");
                    end = line.Length;
                }

                var value = line[(i + 1)..end];
                CheckCharacters(value, At(i, value.Length + 2), diagnostics);
                i = Math.Min(end + 1, line.Length);
                tokens.Add(new Token(TokenKind.String, value, At(start, i - start)));
                continue;
            }

            var two = i + 1 < line.Length ? line.Substring(i, 2) : "";
            var symbol = two is "<=" or ">=" or "<>" ? two : c.ToString();
            if (!"+-*/\\^=<>(),;:.?#".Contains(c))
            {
                diagnostics.Error(At(i, 1), $"Unexpected character '{c}'.");
                i++;
                continue;
            }

            i += symbol.Length;
            tokens.Add(new Token(TokenKind.Symbol, symbol, At(start, symbol.Length)));
        }

        return false;
    }

    private static bool StatementStart(List<Token> tokens, int skip = 0)
    {
        var count = tokens.Count - skip;
        if (count <= 0) return true;
        var last = tokens[count - 1];
        if (last.IsSymbol(":")) return true;
        // After a line number, or a label "name:".
        return count == 1 && last.Kind == TokenKind.Number || last.Is("THEN") || last.Is("ELSE");
    }

    private static int LexData(string file, string line, int number, int i, List<Token> tokens, DiagnosticBag diagnostics)
    {
        while (true)
        {
            while (i < line.Length && line[i] is ' ' or '\t') i++;
            var start = i;
            string value;
            if (i < line.Length && line[i] == '"')
            {
                var end = line.IndexOf('"', i + 1);
                if (end < 0)
                {
                    diagnostics.Error(new SourcePos(file, number, i + 1, line.Length - i), "The string has no closing quote.");
                    end = line.Length;
                }

                value = line[(i + 1)..end];
                i = Math.Min(end + 1, line.Length);
                while (i < line.Length && line[i] is ' ' or '\t') i++;
            }
            else
            {
                while (i < line.Length && line[i] is not (',' or ':' or '\'')) i++;
                value = line[start..i].TrimEnd();
            }

            var at = new SourcePos(file, number, start + 1, Math.Max(i - start, 1));
            CheckCharacters(value, at, diagnostics);
            tokens.Add(new Token(TokenKind.DataItem, value, at));
            if (i >= line.Length || line[i] != ',') return i;
            i++;
        }
    }

    private static void CheckCharacters(string value, SourcePos at, DiagnosticBag diagnostics)
    {
        foreach (var ch in value)
        {
            if (ch is < ' ' or > '~')
            {
                diagnostics.Error(at, $"The character '{ch}' cannot be shown on the target machines; use plain ASCII (or CHR$).");
                return;
            }
        }
    }

    private static string StripComment(string text)
    {
        var result = new StringBuilder();
        var quoted = false;
        foreach (var c in text)
        {
            if (c == '"') quoted = !quoted;
            if (c == '\'' && !quoted) break;
            result.Append(c);
        }

        return result.ToString();
    }
}
