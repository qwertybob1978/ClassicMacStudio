using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>One laid out manual page: its screen lines, each at most the screen's width.</summary>
public sealed record ManualPage(IReadOnlyList<string> Lines);

/// <summary>
/// The manual a dual screen program shows on its second screen (<c>.cmmanual</c>, plain text), edited in the Manual editor.
/// Pages are separated by a line with <c>---</c>; the first line of a page is its heading. A first line
/// <c>footer: ...</c> before the first page sets the key line at the bottom of every page. Text is wrapped to the screen's
/// width (40 or 80 columns); a page that does not fit continues on the next one. A line <c>@picture name</c> shows the
/// picture of that name on a bitmap page (<see cref="ManualBitmap"/>); character screens leave it out.
/// </summary>
public sealed class ManualDocument
{
    public const string FileExtension = ".cmmanual";
    public const int Rows = 25;

    /// <summary>Text lines of a page: rows 2 to 21; the heading, the slot line and the footer have their own rows.</summary>
    public const int BodyLines = 20;

    public const int MaxPages = 120;

    private const string FooterPrefix = "footer:";

    public const string PicturePrefix = "@picture ";

    /// <summary>Marks the rows a picture takes on a bitmap page; the first one is followed by the picture's name.</summary>
    public const char PictureMark = '\u0001';

    public string Footer { get; set; } = "F5 back   F7 next";

    /// <summary>The pages as typed: heading on the first line, then the text.</summary>
    public List<string> Pages { get; } = [];

    public static ManualDocument Parse(string text)
    {
        var document = new ManualDocument();
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        if (lines.Count > 0 && lines[0].StartsWith(FooterPrefix, StringComparison.OrdinalIgnoreCase))
        {
            document.Footer = lines[0][FooterPrefix.Length..].Trim();
            lines.RemoveAt(0);
        }

        var page = new List<string>();
        void Close()
        {
            while (page.Count > 0 && page[^1].Trim().Length == 0) page.RemoveAt(page.Count - 1);
            while (page.Count > 0 && page[0].Trim().Length == 0) page.RemoveAt(0);
            if (page.Count > 0) document.Pages.Add(string.Join("\n", page));
            page.Clear();
        }

        foreach (var line in lines)
        {
            if (line.Trim() == "---") Close();
            else page.Add(line.TrimEnd());
        }

        Close();
        return document;
    }

    public string ToText() =>
        FooterPrefix + " " + Footer + "\n" + string.Join("", Pages.Select(page => "---\n" + page.TrimEnd() + "\n"));

    /// <summary>What a user should fix before the manual can be built; empty when all is well.</summary>
    public IReadOnlyList<string> Validate(int columns)
    {
        var problems = new List<string>();
        if (Pages.Count == 0) problems.Add("The manual has no page.");
        foreach (var (page, index) in Pages.Select((page, index) => (page, index)))
        {
            if (page.Any(c => c != '\n' && c is < ' ' or > '~'))
                problems.Add($"Page {index + 1}: use plain ASCII characters only.");
        }

        if (Footer.Length > columns - 2) problems.Add($"The footer is longer than {columns - 2} characters.");
        if (Pages.Count != 0 && Layout(columns).Count > MaxPages) problems.Add($"The manual has more than {MaxPages} screen pages.");
        return problems;
    }

    /// <summary>The names of the pictures the pages use.</summary>
    public IEnumerable<string> PictureNames => Pages.SelectMany(page => page.Split('\n').Skip(1))
        .Where(IsPicture).Select(PictureName).Distinct(StringComparer.OrdinalIgnoreCase);

    private static bool IsPicture(string line) => line.StartsWith(PicturePrefix, StringComparison.OrdinalIgnoreCase);

    private static string PictureName(string line) => line[PicturePrefix.Length..].Trim();

    /// <summary>
    /// The screen pages at a width of 40 or 80 columns, exactly as the program shows them. A bitmap page passes the
    /// number of text rows each picture takes; without it the picture lines are left out.
    /// </summary>
    public IReadOnlyList<ManualPage> Layout(int columns, Func<string, int>? pictureRows = null)
    {
        var width = columns - 2;
        var bodies = new List<(string Heading, List<string> Body)>();
        foreach (var page in Pages)
        {
            var lines = page.Split('\n');
            // Each block stays on one screen page: a text line, or the rows of one picture.
            var blocks = new List<List<string>>();
            foreach (var line in lines.Skip(1))
            {
                if (!IsPicture(line))
                {
                    blocks.AddRange(Wrap(line, width).Select(text => new List<string> { text }));
                }
                else if (pictureRows is not null)
                {
                    var rows = Math.Clamp(pictureRows(PictureName(line)), 1, BodyLines);
                    blocks.Add([PictureMark + PictureName(line), .. Enumerable.Repeat(PictureMark.ToString(), rows - 1)]);
                }
            }

            while (blocks.Count > 0 && blocks[0][0].Length == 0) blocks.RemoveAt(0);
            var first = true;
            var at = 0;
            do
            {
                var part = new List<string>();
                while (at < blocks.Count && part.Count + blocks[at].Count <= BodyLines) part.AddRange(blocks[at++]);
                bodies.Add((first ? lines[0].Trim() : lines[0].Trim() + " (continued)", part));
                first = false;
            }
            while (at < blocks.Count);
        }

        return bodies.Select((item, index) =>
        {
            var number = $"page {index + 1}/{bodies.Count}";
            var heading = item.Heading.Length > width - number.Length - 1 ? item.Heading[..(width - number.Length - 1)] : item.Heading;
            var rows = new string[Rows];
            Array.Fill(rows, "");
            rows[0] = " " + heading.PadRight(width - number.Length) + number;
            for (var i = 0; i < item.Body.Count; i++) rows[2 + i] = " " + item.Body[i];
            rows[Rows - 1] = " " + (Footer.Length > width ? Footer[..width] : Footer);
            return new ManualPage(rows);
        }).ToList();
    }

    private static IEnumerable<string> Wrap(string line, int width)
    {
        if (line.Length <= width) return [line];
        var indent = new string(' ', Math.Min(line.Length - line.TrimStart().Length, width / 2));
        var result = new List<string>();
        var current = new StringBuilder(indent);
        foreach (var word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = word;
            if (current.Length > indent.Length && current.Length + 1 + rest.Length > width)
            {
                result.Add(current.ToString());
                current = new StringBuilder(indent);
            }

            while (indent.Length + rest.Length > width)
            {
                result.Add(indent + rest[..(width - indent.Length)]);
                rest = rest[(width - indent.Length)..];
            }

            if (current.Length > indent.Length) current.Append(' ');
            current.Append(rest);
        }

        if (current.Length > indent.Length) result.Add(current.ToString());
        return result;
    }

    /// <summary>The data the cartridge loader puts into the REU: the header at offset 0 and the pages from offset 256.</summary>
    public byte[] Export(int columns)
    {
        if (columns is not (40 or 80)) throw new ArgumentOutOfRangeException(nameof(columns));
        var problems = Validate(columns);
        if (problems.Count != 0) throw new InvalidDataException(string.Join(" ", problems));
        var pages = Layout(columns);
        var data = new byte[256 + pages.Count * columns * Rows];
        "MAN1"u8.CopyTo(data);
        data[4] = (byte)columns;
        data[5] = Rows;
        data[6] = (byte)pages.Count;
        for (var p = 0; p < pages.Count; p++)
        for (var row = 0; row < Rows; row++)
        for (var column = 0; column < columns; column++)
        {
            var line = pages[p].Lines[row];
            data[256 + p * columns * Rows + row * columns + column] =
                SplitScreenDocument.ScreenCode(column < line.Length ? line[column] : ' ');
        }

        return data;
    }
}
