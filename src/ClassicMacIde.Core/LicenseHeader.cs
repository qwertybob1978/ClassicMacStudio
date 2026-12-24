using System.Text;

namespace ClassicMacIde.Core;

/// <summary>
/// The licence notice every demo, example and generated project source carries. One shared helper, applied where
/// template sources are created and where generated sources are written, so a new template cannot forget it.
/// The header is a plain comment in the file's own syntax, goes after a BOM or a <c>#!</c> line, and is added only once.
/// </summary>
public static class LicenseHeader
{
    public const string ProductLine = "Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).";

    public const string LicenseLine = "Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.";

    /// <summary>The text that identifies an already-present header (what makes <see cref="Apply"/> idempotent).</summary>
    public const string Marker = "Licensed under the GNU General Public License v3";

    public const string NoticeFileName = "LICENSE-NOTICE.md";

    /// <summary>The short notice file written to the root of every generated workspace and tutorial sample.</summary>
    public const string NoticeText =
        "# License notice\n\n" +
        "This project was built using ClassicStudio, the retro IDE by Maarten Roest\n" +
        "(<https://github.com/qwertybob1978/ClassicStudio>).\n\n" +
        "The sources, templates and example code created by ClassicStudio, and this project's data files\n" +
        "(`.cmdata`, `.cmsprites`, `.cments` and similar, which carry no header of their own), are\n" +
        "licensed under the GNU General Public License v3 (GPLv3). The full text is in the `LICENSE` file of the\n" +
        "main project; see <https://www.gnu.org/licenses/gpl-3.0.html>.\n";

    private enum Style { None, Block, Semicolon, Hash, Basic }

    private static Style StyleOf(string fileName)
    {
        var name = Path.GetFileName(fileName);
        if (name.Equals("CMakeLists.txt", StringComparison.OrdinalIgnoreCase)) return Style.Hash;
        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".c" or ".h" or ".cpp" or ".hpp" or ".cc" or ".r" or ".rez" => Style.Block,
            ".s" or ".asm" or ".inc" => Style.Semicolon,
            ".bas" => Style.Basic,
            ".cmake" or ".mk" => Style.Hash,
            _ => Style.None,
        };
    }

    /// <summary>True when the file kind takes a comment header (data and JSON assets do not).</summary>
    public static bool Supports(string fileName) => StyleOf(fileName) != Style.None;

    /// <summary>The header comment for a file name, or empty when the file kind takes none.</summary>
    public static string For(string fileName, string newLine = "\n") => StyleOf(fileName) switch
    {
        Style.Block => "/*" + newLine + " * " + ProductLine + newLine + " * " + LicenseLine + newLine + " */" + newLine,
        Style.Semicolon => "; " + ProductLine + newLine + "; " + LicenseLine + newLine,
        Style.Basic => "' " + ProductLine + newLine + "' " + LicenseLine + newLine,
        Style.Hash => "# " + ProductLine + newLine + "# " + LicenseLine + newLine,
        _ => string.Empty,
    };

    /// <summary>True when the content already carries the header near its top.</summary>
    public static bool HasHeader(string content) =>
        content.AsSpan(0, Math.Min(content.Length, 600)).IndexOf(Marker, StringComparison.Ordinal) >= 0;

    /// <summary>Returns the content with the header on top (after a BOM and a <c>#!</c> line); unchanged when present or unsupported.</summary>
    public static string Apply(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!Supports(fileName) || HasHeader(content))
        {
            return content;
        }

        var bom = content.Length > 0 && content[0] == '\uFEFF' ? "\uFEFF" : string.Empty;
        var body = content[bom.Length..];
        var newLine = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var shebang = string.Empty;
        if (body.StartsWith("#!", StringComparison.Ordinal))
        {
            var end = body.IndexOf('\n');
            end = end < 0 ? body.Length : end + 1;
            shebang = body[..end];
            body = body[end..];
            if (shebang.Length > 0 && shebang[^1] != '\n') shebang += newLine;
        }

        return bom + shebang + For(fileName, newLine) + (body.Length > 0 ? newLine : string.Empty) + body;
    }

    /// <summary>Applies <see cref="Apply"/> to every file of a name/content map.</summary>
    public static IReadOnlyDictionary<string, string> ApplyAll(IReadOnlyDictionary<string, string> files) =>
        files.ToDictionary(pair => pair.Key, pair => Apply(pair.Key, pair.Value), StringComparer.Ordinal);

    /// <summary>Writes <see cref="NoticeText"/> into a folder when it has none yet.</summary>
    public static void WriteNotice(string directory)
    {
        var path = Path.Combine(directory, NoticeFileName);
        if (!File.Exists(path)) File.WriteAllText(path, NoticeText, new UTF8Encoding(false));
    }
}
