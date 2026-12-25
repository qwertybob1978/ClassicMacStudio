using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Assets;

/// <summary>Shared JSON and C helpers for the game asset documents (rules packs, scenes, tracks, charsets).</summary>
internal static class GameAssetJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    // Older asset writers used PascalCase. Keep their output stable and accept either spelling in both formats.
    public static readonly JsonSerializerOptions CamelCaseOptions = new(Options)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static T Read<T>(string json, string what, Func<T, int> version, int current)
        where T : class
    {
        try
        {
            var document = JsonSerializer.Deserialize<T>(json, CamelCaseOptions) ?? throw new InvalidDataException($"Empty {what} document.");
            var v = version(document);
            if (v < 1 || v > current)
            {
                throw new InvalidDataException($"Unsupported {what} document version {v}.");
            }

            return document;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Not a valid {what} document: {error.Message}", error);
        }
    }

    public static bool IsIdentifier(string? name) =>
        !string.IsNullOrEmpty(name) && (char.IsAsciiLetter(name[0]) || name[0] == '_') && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    /// <summary>A C89 string literal body (printable ASCII only, quotes and backslashes escaped).</summary>
    public static string CString(string? text)
    {
        var builder = new StringBuilder("\"");
        foreach (var c in text ?? string.Empty)
        {
            builder.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '?' => "\\?",
                '\n' => "\\n",
                '\r' => string.Empty,
                _ when c < 32 || c > 126 => "?",
                _ => c.ToString(),
            });
        }

        return builder.Append('"').ToString();
    }

    public static string Upper(string name) => name.ToUpperInvariant();

    public static string Bytes(string name, IReadOnlyList<byte> data, int perLine = 16, bool signed = false)
    {
        var bytes = data.Count == 0 ? new byte[] { 0 } : data;
        if (!signed)
        {
            return "static " + AssetExporters.ToCArray(name, bytes, perLine);
        }

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"static const signed char {name}[{bytes.Count}] = {{");
        for (var i = 0; i < bytes.Count; i++)
        {
            if (i % perLine == 0) text.Append("\n    ");
            text.Append(CultureInfo.InvariantCulture, $"{(sbyte)bytes[i]},");
            if (i % perLine != perLine - 1 && i != bytes.Count - 1) text.Append(' ');
        }

        return text.Append("\n};\n").ToString();
    }

    public static string Words(string name, IReadOnlyList<int> data, int perLine = 8)
    {
        var values = data.Count == 0 ? [0] : data;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"static const unsigned short {name}[{values.Count}] = {{");
        for (var i = 0; i < values.Count; i++)
        {
            if (i % perLine == 0) text.Append("\n    ");
            text.Append(CultureInfo.InvariantCulture, $"{values[i]},");
            if (i % perLine != perLine - 1 && i != values.Count - 1) text.Append(' ');
        }

        return text.Append("\n};\n").ToString();
    }

    public static string Strings(string name, IReadOnlyList<string> values)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"static const char *const {name}[{Math.Max(values.Count, 1)}] = {{\n");
        if (values.Count == 0) text.Append("    \"\"\n");
        for (var i = 0; i < values.Count; i++)
        {
            text.Append("    ").Append(CString(values[i])).Append(i < values.Count - 1 ? ",\n" : "\n");
        }

        return text.Append("};\n").ToString();
    }

    public static bool IsEightBit(string platformId) => Platforms.PlatformFamily.Base(platformId) is "c64" or "c128" or "apple2" or "cpm-z80" or "msx" or "nes" or "sms" or "gamegear" or "lynx" or "atari8" or "zx-spectrum";
}
