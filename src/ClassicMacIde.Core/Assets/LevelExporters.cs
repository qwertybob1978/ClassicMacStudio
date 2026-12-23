using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Assets;

public sealed record LevelArray(string Name, LevelEncoding Encoding, int? Width, byte[] Values);

public static class LevelExporters
{
    private static readonly Regex Arrays = new(
        """\bconst\s+(?:(?:unsigned\s+)?char|uint8_t)\s*(?:\*\s*(?:const\s+)?)?\s*(?<name>[A-Za-z_]\w*)\s*(?:\[[^\]\r\n]*\]\s*)+\s*=\s*\{""",
        RegexOptions.CultureInvariant);

    private static readonly Regex Tokens = new(
        """(?<comment>/\*[\s\S]*?\*/|//[^\r\n]*)|(?<text>"(?:\\.|[^"\\\r\n])*")|(?<number>0[xX][0-9a-fA-F]+|[0-9]+)(?:[uUlL]+)?|(?<punct>[{},])|(?<other>\S+)""",
        RegexOptions.CultureInvariant);

    public static IReadOnlyList<LevelArray> FindArrays(string source)
    {
        var masked = Regex.Replace(source, """("(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*')|/\*[\s\S]*?\*/|//[^\r\n]*""",
            match => new string(' ', match.Length));
        var arrays = new List<LevelArray>();
        foreach (Match declaration in Arrays.Matches(masked))
        {
            var depth = 1;
            var rows = new List<byte[]>();
            var bytes = new List<byte>();
            var rowCounts = new List<int>();
            var rowStart = 0;
            var invalid = false;
            foreach (Match token in Tokens.Matches(source, declaration.Index + declaration.Length))
            {
                if (token.Groups["comment"].Success) continue;
                if (token.Value == "{")
                {
                    if (++depth == 2) rowStart = bytes.Count;
                }
                else if (token.Value == "}")
                {
                    if (depth == 2) rowCounts.Add(bytes.Count - rowStart);
                    if (--depth == 0) break;
                }
                else if (token.Value == ",") { }
                else if (token.Groups["text"].Success && TryDecode(token.Value, out var row)) rows.Add(row);
                else if (token.Groups["number"].Success && TryByte(token.Groups["number"].Value, out var value)) bytes.Add(value);
                else
                {
                    invalid = true;
                    break;
                }
                if (bytes.Count > LevelDocument.MaximumCells || rows.Count > LevelDocument.MaximumDimension)
                {
                    invalid = true;
                    break;
                }
            }

            var name = declaration.Groups["name"].Value;
            if (invalid || depth != 0) continue;
            if (bytes.Count == 0 && rows.Count > 0 && rows[0].Length > 0 && rows.All(row => row.Length == rows[0].Length))
                arrays.Add(new(name, LevelEncoding.StringRows, rows[0].Length, rows.SelectMany(row => row).ToArray()));
            if (rows.Count == 0 && bytes.Count > 0)
                arrays.Add(new(name, LevelEncoding.Bytes,
                    rowCounts.Count > 0 && rowCounts.All(count => count == rowCounts[0]) ? rowCounts[0] : null, bytes.ToArray()));
        }
        return arrays;
    }

    public static LevelDocument Import(string source, string arrayName, int? width = null, string? name = null,
        IEnumerable<LevelTile>? mapping = null)
    {
        var array = FindArrays(source).FirstOrDefault(candidate => candidate.Name == arrayName)
            ?? throw new InvalidDataException($"No supported C array named '{arrayName}'.");
        var marker = Regex.Match(source, @"/\*\s*cms-level:\s*([A-Za-z_]\w*)\s*\*/", RegexOptions.CultureInvariant);
        if (width is null)
        {
            width = array.Width;
            if (width is null && marker.Success)
            {
                var macro = Regex.Match(source, @"(?m)^\s*#define\s+" +
                    Regex.Escape(marker.Groups[1].Value.ToUpperInvariant()) + @"_LEVEL_WIDTH\s+(\d+)\b");
                if (macro.Success && int.TryParse(macro.Groups[1].Value, CultureInfo.InvariantCulture, out var parsed))
                    width = parsed;
            }
        }
        if (width is not int columns || columns < 1 || array.Values.Length % columns != 0 ||
            !LevelDocument.FitsDimensions(columns, array.Values.Length / columns))
            throw new InvalidDataException("Choose a map width that divides the array and fits the level limits.");
        if (array.Encoding == LevelEncoding.StringRows && columns != array.Width)
            throw new InvalidDataException("The selected width does not match the string rows.");

        var tiles = mapping?.ToList() ?? array.Values.Distinct().Order().Select(value =>
            new LevelTile(ValueName(value, array.Encoding), value, array.Encoding == LevelEncoding.Bytes ? value : -1)).ToList();
        if (tiles.Count is < 1 or > 256 || tiles.DistinctBy(tile => tile.Value).Count() != tiles.Count)
            throw new InvalidDataException("Map each source value to one tile.");
        var ids = tiles.Select((tile, index) => (tile.Value, Index: (byte)index)).ToDictionary(pair => pair.Value, pair => pair.Index);
        var cells = array.Values.Select(value => ids.TryGetValue(value, out var index) ? index :
            throw new InvalidDataException($"No tile mapping for C value {value}.")).ToArray();
        return new LevelDocument
        {
            Name = name ?? (marker.Success ? marker.Groups[1].Value : arrayName), ArrayName = arrayName, Encoding = array.Encoding,
            Width = columns, Height = cells.Length / columns, Tiles = tiles, Cells = cells,
        };
    }

    public static (string Header, string Source) ToC(LevelDocument level, string platformId) => ToC(level, platformId, true);

    internal static (string Header, string Source) ToC(LevelDocument level, string platformId, bool includeLayers)
    {
        EditorAssetExport.RequireValid(level.Validate(platformId));
        var stem = level.Name + "_level";
        var guard = "CMS_" + stem.ToUpperInvariant() + "_H";
        var prefix = stem.ToUpperInvariant();
        var values = level.Cells.Select(cell => level.Tiles[cell].Value).ToArray();
        foreach (var obj in level.Objects)
            if (obj.Symbol is byte symbol) values[obj.Y * level.Width + obj.X] = symbol;

        var header = new StringBuilder();
        header.AppendLine($"#ifndef {guard}").AppendLine($"#define {guard}");
        header.AppendLine($"/* cms-level: {level.Name} */");
        header.AppendLine(FormattableString.Invariant($"#define {prefix}_WIDTH {level.Width}"));
        header.AppendLine(FormattableString.Invariant($"#define {prefix}_HEIGHT {level.Height}"));
        if (level.Encoding == LevelEncoding.StringRows)
        {
            header.AppendLine($"static const char *const {level.ArrayName}[{prefix}_HEIGHT] = {{");
            for (var y = 0; y < level.Height; y++)
            {
                header.Append("    \"");
                foreach (var value in values.AsSpan(y * level.Width, level.Width))
                    header.Append(Escape(value));
                header.AppendLine(y + 1 == level.Height ? "\"" : "\",");
            }
            header.AppendLine("};");
        }
        else
        {
            header.Append(GameAssetJson.Bytes(level.ArrayName, values, Math.Min(level.Width, 32)));
        }
        if (includeLayers && level.Foreground.Length > 0)
            header.Append(GameAssetJson.Bytes(stem + "_foreground", level.Foreground, 16));
        if (includeLayers && level.Collision.Length > 0)
            header.Append(GameAssetJson.Bytes(stem + "_collision", level.Collision, 16));
        if (includeLayers && level.Objects.Count > 0)
            header.Append(GameAssetJson.Bytes(stem + "_objects", level.Objects.SelectMany(obj =>
                new byte[] { (byte)obj.X, (byte)obj.Y, obj.Symbol ?? 0, (byte)(obj.PlayerStart ? 1 : 0), (byte)(obj.Start ? 1 : 0) }).ToArray(), 15));
        header.AppendLine("#endif");
        return EditorAssetExport.Pair(stem, header.ToString(), $"#include \"{stem}.h\"\n");
    }

    private static string ValueName(byte value, LevelEncoding encoding) =>
        encoding == LevelEncoding.StringRows && value is >= 33 and <= 126 ? ((char)value).ToString() :
        encoding == LevelEncoding.StringRows && value == 32 ? "Space" : value.ToString(CultureInfo.InvariantCulture);

    private static string Escape(byte value) => value switch
    {
        (byte)'"' => "\\\"",
        (byte)'\\' => "\\\\",
        >= 32 and <= 126 when value != '?' => ((char)value).ToString(),
        _ => "\\" + Convert.ToString(value, 8).PadLeft(3, '0'),
    };

    private static bool TryByte(string token, out byte value)
    {
        if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return byte.TryParse(token.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        if (token.Length > 1 && token[0] == '0')
        {
            value = 0;
            foreach (var digit in token)
            {
                if (digit is < '0' or > '7' || value > 31) return false;
                value = (byte)(value * 8 + digit - '0');
            }
            return true;
        }
        return byte.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryDecode(string token, out byte[] row)
    {
        var values = new List<byte>();
        for (var i = 1; i < token.Length - 1; i++)
        {
            var ch = token[i];
            if (ch == '\\')
            {
                ch = token[++i];
                if (ch is >= '0' and <= '7')
                {
                    var value = ch - '0';
                    for (var digit = 1; digit < 3 && i + 1 < token.Length - 1 && token[i + 1] is >= '0' and <= '7'; digit++)
                        value = value * 8 + token[++i] - '0';
                    if (value > byte.MaxValue) { row = []; return false; }
                    values.Add((byte)value);
                    continue;
                }
                if (ch == 'x')
                {
                    var start = i + 1;
                    while (i + 1 < token.Length - 1 && Uri.IsHexDigit(token[i + 1])) i++;
                    if (!byte.TryParse(token.AsSpan(start, i - start + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
                    { row = []; return false; }
                    values.Add(hex);
                    continue;
                }
                ch = ch switch { 'n' => '\n', 'r' => '\r', 't' => '\t', 'a' => '\a', 'b' => '\b', 'f' => '\f', 'v' => '\v', _ => ch };
            }
            if (ch > byte.MaxValue) { row = []; return false; }
            values.Add((byte)ch);
        }
        row = values.ToArray();
        return true;
    }
}
