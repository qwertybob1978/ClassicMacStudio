using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The colours of a NES game, kept in <c>nes.cmdata</c> (Data editor): which of the console's colours each of the 16
/// logical colours of the game art is, and the four palettes of three colours (plus black) that tiles and sprites use.
/// Every 8 x 8 tile takes its colours from one palette. The build turns the data set into <c>nes_palette.h</c>.
/// </summary>
public static class NesArt
{
    public const string PaletteFile = "nes.cmdata";
    public const string HeaderFile = "nes_palette.h";
    private const int Black = 0x0F;

    /// <summary>The console's colours as they look on a television (2C02, approximate): index = colour number.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> MasterPalette { get; } = Array.ConvertAll(new[]
    {
        0x666666, 0x002A88, 0x1412A7, 0x3B00A4, 0x5C007E, 0x6E0040, 0x6C0600, 0x561D00, 0x333500, 0x0B4800, 0x005200, 0x004F08, 0x00404D, 0x000000, 0x000000, 0x000000,
        0xADADAD, 0x155FD9, 0x4240FF, 0x7527FE, 0xA01ACC, 0xB71E7B, 0xB53120, 0x994E00, 0x6B6D00, 0x388700, 0x0C9300, 0x008F32, 0x007C8D, 0x000000, 0x000000, 0x000000,
        0xFFFEFF, 0x64B0FF, 0x9290FF, 0xC676FF, 0xF36AFF, 0xFE6ECC, 0xFE8170, 0xEA9E22, 0xBCBE00, 0x88D800, 0x5CE430, 0x45E082, 0x48CDDE, 0x4F4F4F, 0x000000, 0x000000,
        0xFFFEFF, 0xC0DFFF, 0xD3D2FF, 0xE8C8FF, 0xFBC2FF, 0xFEC4EA, 0xFECCC5, 0xF7D8A5, 0xE4E594, 0xCFEF96, 0xBDF4AB, 0xB3F3CC, 0xB5EBF2, 0xB8B8B8, 0x000000, 0x000000,
    }, value => new ClassicMacRgbColor((byte)(value >> 16), (byte)(value >> 8), (byte)value));

    private static readonly string[] ColourNames =
        ["black", "white", "red", "cyan", "purple", "green", "blue", "yellow", "orange", "brown", "pink", "dark grey", "grey", "light green", "light blue", "light grey"];

    private static readonly int[] DefaultColours =
        [Black, 0x30, 0x16, 0x2C, 0x14, 0x1A, 0x12, 0x28, 0x27, 0x07, 0x25, 0x00, 0x10, 0x2A, 0x21, 0x3D];

    /// <summary>The four palettes of each game, as logical colours; the third one of a palette also colours text.</summary>
    private static int[][] DefaultPalettes(string game) => game switch
    {
        "cellar-chase" => [[6, 14, 7], [10, 2, 1], [3, 2, 1], [6, 14, 1]],
        PortableGameTemplate.ArcadeBaseId => [[5, 13, 1], [10, 3, 1], [14, 8, 7], [2, 7, 1]],
        PortableGameTemplate.LedgeBaseId => [[9, 5, 13], [11, 12, 15], [3, 8, 7], [10, 6, 1]],
        PortableGameTemplate.CanyonBaseId => [[9, 8, 12], [12, 14, 1], [2, 8, 7], [10, 2, 1]],
        PortableGameTemplate.CryptBaseId => [[11, 9, 12], [10, 5, 1], [13, 14, 1], [2, 7, 1]],
        PortableGameTemplate.CometBaseId => [[9, 5, 13], [11, 12, 1], [2, 3, 7], [8, 4, 1]],
        PortableGameTemplate.DepotId => [[9, 12, 15], [9, 8, 1], [5, 1, 7], [6, 2, 15]],
        PortableGameTemplate.FlipId => [[5, 1, 7], [13, 1, 7], [7, 1, 5], [2, 3, 1]],
        PortableGameTemplate.TwentyOneId => [[2, 6, 1], [6, 12, 1], [5, 2, 7], [3, 12, 13]],
        PortableGameTemplate.ReelsId => [[2, 4, 1], [8, 9, 7], [5, 13, 3], [6, 12, 15]],
        // Workshop games: floor, walls and items share the first palette so that the map does not change colour by block.
        PortableGameTemplate.BellrootId => [[5, 8, 7], [3, 14, 1], [8, 7, 1], [3, 5, 1]],
        PortableGameTemplate.FloodplainId => [[3, 14, 5], [8, 5, 7], [3, 8, 1], [14, 7, 1]],
        PortableGameTemplate.KilnId => [[8, 7, 1], [14, 7, 1], [2, 8, 1], [12, 15, 1]],
        PortableGameTemplate.GlassId => [[14, 8, 7], [3, 14, 1], [8, 7, 1], [3, 5, 1]],
        _ => [[6, 14, 1], [2, 8, 7], [5, 3, 13], [12, 4, 15]],
    };

    public static DataSet DefaultData(string game)
    {
        static DataColumn Column(string name, int maximum) => new() { Name = name, Type = DataColumnType.UInt8, Min = 0, Max = maximum };
        var colours = new DataTable
        {
            Name = "colours",
            Columns = [new DataColumn { Name = "name", Type = DataColumnType.String, StringLength = 16 }, Column("nes", 63)],
            Rows = [.. ColourNames.Select((name, i) => new List<string> { name, DefaultColours[i].ToString(System.Globalization.CultureInfo.InvariantCulture) })],
        };
        var palettes = new DataTable
        {
            Name = "palettes",
            Columns = [Column("colour1", 15), Column("colour2", 15), Column("colour3", 15)],
            Rows = [.. DefaultPalettes(game).Select(row => row.Select(c => c.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList())],
        };
        return new DataSet { Tables = [colours, palettes] };
    }

    /// <summary>The colour numbers and palettes of a data set; throws <see cref="InvalidDataException"/> when it is not usable.</summary>
    public static (int[] Colours, int[][] Palettes) Parse(DataSet data)
    {
        var colours = data.FindTable("colours");
        var palettes = data.FindTable("palettes");
        if (colours is null || palettes is null || colours.Rows.Count != 16 || palettes.Rows.Count != 4)
        {
            throw new InvalidDataException($"{PaletteFile}: keep the 16 rows of 'colours' and the 4 rows of 'palettes'.");
        }

        static int Cell(DataTable table, int row, string column, int maximum)
        {
            var index = table.ColumnIndex(column);
            return index >= 0 && DataSet.TryParseInteger(table.Rows[row][index], out var value) && value >= 0 && value <= maximum
                ? (int)value
                : throw new InvalidDataException($"{PaletteFile}: {table.Name} row {row + 1} needs {column} from 0 to {maximum}.");
        }

        return ([.. Enumerable.Range(0, 16).Select(i => Cell(colours, i, "nes", 63))],
            [.. Enumerable.Range(0, 4).Select(p => new[] { "colour1", "colour2", "colour3" }.Select(c => Cell(palettes, p, c, 15)).ToArray())]);
    }

    /// <summary>How the console shows each of the 16 logical colours.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> Shown(int[] colours) => [.. colours.Select(number => MasterPalette[number])];

    private static int Distance(int a, int b)
    {
        var (x, y) = (MasterPalette[a], MasterPalette[b]);
        int red = x.Red - y.Red, green = x.Green - y.Green, blue = x.Blue - y.Blue;
        return 2 * red * red + 4 * green * green + 3 * blue * blue;
    }

    private static int Nearest(int[] colours, int[] palette, int logical) => logical == 0
        ? 0
        : 1 + Enumerable.Range(0, 3).MinBy(i => Distance(colours[logical], colours[palette[i]]));

    private static int Cost(int[] colours, int[] palette, int logical) => logical == 0
        ? 0
        : (int)Math.Min(255, Math.Sqrt(Distance(colours[logical], colours[palette[Nearest(colours, palette, logical) - 1]])) / 2);

    public static string Header(DataSet data)
    {
        var (colours, palettes) = Parse(data);
        static string List(IEnumerable<int> values) => string.Join(", ", values);
        var entries = palettes.SelectMany(palette => new[] { Black }.Concat(palette.Select(c => colours[c])));
        var ink = Enumerable.Range(0, 16).Select(c => Enumerable.Range(0, 4).MinBy(p => Distance(colours[c == 0 ? 1 : c], colours[palettes[p][2]])));
        var solid = Enumerable.Range(0, 16).Select(c =>
        {
            var best = Enumerable.Range(0, 4).MinBy(p => Cost(colours, palettes[p], c));
            return (best << 2) | Nearest(colours, palettes[best], c);
        });
        var map = string.Join(",\n", palettes.Select(p => "    {" + List(Enumerable.Range(0, 16).Select(c => Nearest(colours, p, c))) + "}"));
        var cost = string.Join(",\n", palettes.Select(p => "    {" + List(Enumerable.Range(0, 16).Select(c => Cost(colours, p, c))) + "}"));
        return LicenseHeader.Apply(HeaderFile, $$"""
            /* Made from {{PaletteFile}} by the build: edit the colours in the Data editor, not here. */
            #ifndef CMS_NES_PALETTE_H
            #define CMS_NES_PALETTE_H

            static const unsigned char nes_game_palette[16] = { {{List(entries)}} };
            /* The colour (0 black, 1..3) that shows a logical colour in each palette, and how far off it is. */
            static const unsigned char nes_map[4][16] = {
            {{map}}
            };
            static const unsigned char nes_cost[4][16] = {
            {{cost}}
            };
            /* The palette that writes text in a colour, and palette * 4 + colour of a filled cell. */
            static const unsigned char nes_ink[16] = { {{List(ink)}} };
            static const unsigned char nes_solid[16] = { {{List(solid)}} };

            #endif

            """.ReplaceLineEndings("\n"));
    }

    /// <summary>Reduces a picture to one palette, the way the backend would show it.</summary>
    public static void Reduce(DataSet data, IndexedBitmap bitmap, int key = 16)
    {
        var (colours, palettes) = Parse(data);
        var used = Pixels(bitmap).Select(p => (int)bitmap.Get(p.X, p.Y)).Where(c => c < key).ToArray();
        if (used.Length == 0) return;
        var best = Enumerable.Range(0, 4).MinBy(p => used.Sum(c => Cost(colours, palettes[p], c)));
        foreach (var (x, y) in Pixels(bitmap))
        {
            int colour = bitmap.Get(x, y);
            if (colour < key && colour != 0) bitmap.Set(x, y, palettes[best][Nearest(colours, palettes[best], colour) - 1]);
        }
    }

    /// <summary>What of the picture the console cannot show; empty when it can.</summary>
    public static IReadOnlyList<string> Problems(DataSet data, string name, IndexedBitmap bitmap, int key = 16)
    {
        var (colours, palettes) = Parse(data);
        if (bitmap.Width % 8 != 0 || bitmap.Height % 8 != 0)
        {
            return [$"{name}: NES art is made of 8 x 8 tiles."];
        }

        var problems = new List<string>();
        for (var top = 0; top < bitmap.Height; top += 8)
        for (var left = 0; left < bitmap.Width; left += 8)
        {
            var shown = Pixels(bitmap).Where(p => p.X >= left && p.X < left + 8 && p.Y >= top && p.Y < top + 8)
                .Select(p => (int)bitmap.Get(p.X, p.Y)).Where(c => c < key && colours[c] != Black).Select(c => colours[c]).Distinct().ToArray();
            if (shown.Length > 0 && !palettes.Any(palette => shown.All(colour => palette.Any(c => colours[c] == colour))))
            {
                problems.Add($"{name}: the tile at {left},{top} needs colours that are in no one palette of {PaletteFile} " +
                    "(a NES tile has black and the three colours of one palette).");
            }
        }

        return problems;
    }

    private static IEnumerable<(int X, int Y)> Pixels(IndexedBitmap bitmap) =>
        from y in Enumerable.Range(0, bitmap.Height) from x in Enumerable.Range(0, bitmap.Width) select (x, y);
}
