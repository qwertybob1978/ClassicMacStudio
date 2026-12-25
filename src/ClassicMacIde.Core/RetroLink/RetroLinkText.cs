using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.RetroLink;

/// <summary>Address input and memory display of the RetroLink window.</summary>
public static class RetroLinkText
{
    /// <summary>Accepts $C000, 0xC000, C000 and a real-mode segment:offset such as B800:0000.</summary>
    public static bool TryParseAddress(string? text, out uint address)
    {
        address = 0;
        var value = (text ?? string.Empty).Trim();
        var colon = value.IndexOf(':');
        if (colon >= 0)
        {
            if (!TryHex(value[..colon], out var segment) || !TryHex(value[(colon + 1)..], out var offset) ||
                segment > 0xFFFF || offset > 0xFFFF)
            {
                return false;
            }

            address = (segment << 4) + offset;
            return true;
        }

        return TryHex(value, out address);
    }

    public static string HexDump(uint address, ReadOnlySpan<byte> data)
    {
        var text = new StringBuilder();
        for (var row = 0; row < data.Length; row += 16)
        {
            var count = Math.Min(16, data.Length - row);
            text.Append(CultureInfo.InvariantCulture, $"{address + row:X5}  ");
            for (var column = 0; column < 16; column++)
                text.Append(column < count ? data[row + column].ToString("X2", CultureInfo.InvariantCulture) + " " : "   ");
            text.Append(' ');
            for (var column = 0; column < count; column++)
            {
                var value = data[row + column];
                text.Append(value is >= 0x20 and <= 0x7E ? (char)value : '.');
            }

            text.AppendLine();
        }

        return text.ToString();
    }

    /// <summary>Parses "A9 01 60" or "A90160".</summary>
    public static bool TryParseBytes(string? text, out byte[] bytes)
    {
        var digits = string.Concat((text ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != ','));
        bytes = [];
        if (digits.Length == 0 || digits.Length % 2 != 0 || !digits.All(char.IsAsciiHexDigit)) return false;
        bytes = Convert.FromHexString(digits);
        return true;
    }

    private static bool TryHex(string text, out uint value)
    {
        var digits = text.Trim();
        if (digits.StartsWith('$')) digits = digits[1..];
        else if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) digits = digits[2..];
        return uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }
}
