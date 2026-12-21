using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Debug;

public abstract record GdbMiValue
{
    public string? AsString => (this as GdbMiConst)?.Value;

    /// <summary>Looks up a tuple member by name; null when absent or not a tuple.</summary>
    public GdbMiValue? this[string name] =>
        this is GdbMiTuple t ? t.Get(name) : null;

    public string? GetString(string name) => this[name]?.AsString;

    public IReadOnlyList<GdbMiValue> Items =>
        this is GdbMiList l ? l.Values : Array.Empty<GdbMiValue>();
}

public sealed record GdbMiConst(string Value) : GdbMiValue;

public sealed record GdbMiTuple(IReadOnlyList<KeyValuePair<string, GdbMiValue>> Members)
    : GdbMiValue
{
    public GdbMiValue? Get(string name)
    {
        foreach (var m in Members)
        {
            if (m.Key == name) return m.Value;
        }
        return null;
    }
}

/// <summary>A list; "k=v" element lists keep each element as a one-member tuple.</summary>
public sealed record GdbMiList(IReadOnlyList<GdbMiValue> Values) : GdbMiValue;

public enum GdbMiRecordKind
{
    Result,
    ExecAsync,
    StatusAsync,
    NotifyAsync,
    ConsoleStream,
    TargetStream,
    LogStream,
    Prompt,
}

/// <summary>One parsed output line. Class is e.g. "done", "error", "stopped".</summary>
public sealed record GdbMiRecord(
    GdbMiRecordKind Kind,
    long? Token,
    string Class,
    GdbMiTuple Results,
    string? Text = null)
{
    public GdbMiValue? this[string name] => Results.Get(name);
}

public static class GdbMiParser
{
    private static readonly GdbMiTuple Empty =
        new(Array.Empty<KeyValuePair<string, GdbMiValue>>());

    public static GdbMiRecord ParseLine(string line)
    {
        line = line.TrimEnd('\r', '\n');
        if (line.TrimEnd() == "(gdb)")
        {
            return new GdbMiRecord(GdbMiRecordKind.Prompt, null, "", Empty);
        }

        var i = 0;
        long? token = null;
        var start = 0;
        while (i < line.Length && char.IsAsciiDigit(line[i])) i++;
        if (i > 0)
        {
            token = long.Parse(line[..i], CultureInfo.InvariantCulture);
            start = i;
        }
        if (start >= line.Length)
        {
            throw new FormatException("Empty GDB/MI record: " + line);
        }

        var lead = line[start];
        var pos = start + 1;
        switch (lead)
        {
            case '~':
            case '@':
            case '&':
                var kind = lead switch
                {
                    '~' => GdbMiRecordKind.ConsoleStream,
                    '@' => GdbMiRecordKind.TargetStream,
                    _ => GdbMiRecordKind.LogStream,
                };
                var text = ReadCString(line, ref pos);
                return new GdbMiRecord(kind, token, "", Empty, text);
            case '^':
            case '*':
            case '+':
            case '=':
                var rk = lead switch
                {
                    '^' => GdbMiRecordKind.Result,
                    '*' => GdbMiRecordKind.ExecAsync,
                    '+' => GdbMiRecordKind.StatusAsync,
                    _ => GdbMiRecordKind.NotifyAsync,
                };
                var comma = line.IndexOf(',', pos);
                if (comma < 0)
                {
                    return new GdbMiRecord(rk, token, line[pos..].Trim(), Empty);
                }
                var cls = line[pos..comma];
                pos = comma + 1;
                var members = ReadMembers(line, ref pos, terminator: '\0');
                return new GdbMiRecord(rk, token, cls, new GdbMiTuple(members));
            default:
                throw new FormatException("Unknown GDB/MI record: " + line);
        }
    }

    /// <summary>Parses a standalone value such as {a="1"} or ["x","y"].</summary>
    public static GdbMiValue ParseValue(string text)
    {
        var pos = 0;
        return ReadValue(text, ref pos);
    }

    private static List<KeyValuePair<string, GdbMiValue>> ReadMembers(
        string s, ref int pos, char terminator)
    {
        var list = new List<KeyValuePair<string, GdbMiValue>>();
        while (pos < s.Length && s[pos] != terminator)
        {
            var eq = s.IndexOf('=', pos);
            if (eq < 0) throw new FormatException("Missing '=' in: " + s);
            var name = s[pos..eq];
            pos = eq + 1;
            list.Add(new(name, ReadValue(s, ref pos)));
            if (pos < s.Length && s[pos] == ',') pos++;
        }
        return list;
    }

    private static GdbMiValue ReadValue(string s, ref int pos)
    {
        if (pos >= s.Length) throw new FormatException("Unexpected end: " + s);
        switch (s[pos])
        {
            case '"':
                return new GdbMiConst(ReadCString(s, ref pos));
            case '{':
                pos++;
                var members = ReadMembers(s, ref pos, '}');
                Expect(s, ref pos, '}');
                return new GdbMiTuple(members);
            case '[':
                pos++;
                var values = new List<GdbMiValue>();
                while (pos < s.Length && s[pos] != ']')
                {
                    var next = pos;
                    while (next < s.Length && s[next] != '=' && s[next] != ','
                        && s[next] != ']' && s[next] != '"' && s[next] != '{'
                        && s[next] != '[')
                    {
                        next++;
                    }
                    if (next < s.Length && s[next] == '=')
                    {
                        var name = s[pos..next];
                        pos = next + 1;
                        values.Add(new GdbMiTuple(new[]
                        {
                            new KeyValuePair<string, GdbMiValue>(name, ReadValue(s, ref pos)),
                        }));
                    }
                    else
                    {
                        values.Add(ReadValue(s, ref pos));
                    }
                    if (pos < s.Length && s[pos] == ',') pos++;
                }
                Expect(s, ref pos, ']');
                return new GdbMiList(values);
            default:
                throw new FormatException($"Unexpected '{s[pos]}' at {pos} in: {s}");
        }
    }

    private static void Expect(string s, ref int pos, char c)
    {
        if (pos >= s.Length || s[pos] != c)
        {
            throw new FormatException($"Expected '{c}' at {pos} in: {s}");
        }
        pos++;
    }

    private static string ReadCString(string s, ref int pos)
    {
        Expect(s, ref pos, '"');
        var sb = new StringBuilder();
        while (pos < s.Length && s[pos] != '"')
        {
            var c = s[pos++];
            if (c != '\\' || pos >= s.Length)
            {
                sb.Append(c);
                continue;
            }
            var e = s[pos++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'a': sb.Append('\a'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'v': sb.Append('\v'); break;
                case 'e': sb.Append('\u001b'); break;
                case >= '0' and <= '7':
                    var v = e - '0';
                    for (var n = 0; n < 2 && pos < s.Length && s[pos] is >= '0' and <= '7'; n++)
                    {
                        v = v * 8 + (s[pos++] - '0');
                    }
                    sb.Append((char)v);
                    break;
                default: sb.Append(e); break;
            }
        }
        Expect(s, ref pos, '"');
        return sb.ToString();
    }
}
