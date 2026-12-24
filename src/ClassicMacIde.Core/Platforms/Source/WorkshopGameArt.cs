using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class WorkshopGameArt
{
    internal static TileSet Tiles(string game)
    {
        var set = new TileSet(8, 8, 16, 8);
        var colors = game switch
        {
            PortableGameTemplate.BellrootId => new[] { 5, 9, 13, 7, 8, 14, 4, 2 },
            PortableGameTemplate.FloodplainId => new[] { 14, 6, 5, 9, 7, 0, 0, 0 },
            _ => new[] { 11, 6, 7, 3, 4, 8, 14, 0 },
        };
        for (var i = 0; i < set.Count; ++i)
        {
            var tile = set[i];
            tile.Fill(i == 0 ? 0 : colors[i]);
            for (var y = 0; y < 8; ++y)
            for (var x = 0; x < 8; ++x)
            {
                if (i == 0 && (x + y * 3) % 17 == 0) tile.Set(x, y, colors[i]);
                if (i == 1 && (y % 4 == 0 || (x + y / 4 * 3) % 6 == 0)) tile.Set(x, y, 11);
                if (i >= 2 && (x == 0 || y == 0 || (x + y * i) % 11 == 0)) tile.Set(x, y, 0);
            }
        }
        if (game == PortableGameTemplate.BellrootId)
        {
            Mark(set[3], "  ###   | # # #  |   #    |  ###   ", 1);
            Mark(set[4], " #####  | #   #  | #####  | ## ##  ", 1);
            Mark(set[5], " #####  | #   #  | #   #  |##   ## ", 1);
            Mark(set[6], " # # #  |  ###   | ## ##  |  ###   ", 15);
            Mark(set[7], " #   #  | #####  | # # #  | #####  ", 7);
        }
        else if (game == PortableGameTemplate.FloodplainId)
        {
            Mark(set[4], " ####   | # ##   | #      | #      ", 1);
        }
        else
        {
            Mark(set[2], " ###### | ##   # | ###### ", 0);
            Mark(set[3], " ###### |  #  #  |  #  #  | ###### ", 1);
            Mark(set[4], " ## ##  | ## ##  | ## ##  | ###### ", 0);
            Mark(set[5], " # # #  | #####  | # # #  | #####  ", 0);
        }
        return set;
    }

    private static void Mark(IndexedBitmap target, string pattern, int color)
    {
        var rows = pattern.Split('|');
        for (var y = 0; y < rows.Length; ++y)
        for (var x = 0; x < rows[y].Length; ++x)
            if (rows[y][x] == '#') target.Set(x, y + 2, color);
    }

    internal static SpriteDataset Cast(string game)
    {
        var set = new SpriteDataset();
        set.Palette.AddRange(RetroPalette.Commodore64.Colors);
        void Add(string name, params string[] masks)
        {
            var sprite = new DatasetSprite(name, 8, 8, "indexed-16", 16);
            foreach (var mask in masks)
            {
                var frame = sprite.AddFrame();
                var rows = mask.Split('/');
                for (var y = 0; y < rows.Length; ++y)
                for (var x = 0; x < rows[y].Length; ++x)
                    frame.Set(x, y, Convert.ToInt32(rows[y][x].ToString(), 16));
            }
            set.Sprites.Add(sprite);
        }

        switch (game)
        {
            case PortableGameTemplate.BellrootId:
                Add("caravan", "00077000/00777700/00333300/00131300/00333300/03377330/00700700/01100110");
                Add("mite", "00000000/00400400/00044000/00411400/04444440/00444400/04000040");
                Add("rook", "00000000/00900900/00099000/00911900/09999990/00999900/09000090");
                Add("adder", "00000000/00200200/00022000/00211200/02222220/00222200/02000020");
                Add("warden", "70000007/77000077/27722772/02222220/02122120/02277220/22022022/20000002");
                break;
            case PortableGameTemplate.FloodplainId:
                foreach (var (prefix, color) in new[] { ("ally", "3"), ("rival", "2") })
                {
                    Add(prefix + "_courier", "00011000/00111100/00c11c00/0cccccc0/000cc000/00c00c00/0cc00cc0".Replace("c", color, StringComparison.Ordinal));
                    Add(prefix + "_warden", "00111100/001cc100/01cccc10/01cccc10/01cccc10/001cc100/00011000".Replace("c", color, StringComparison.Ordinal));
                    Add(prefix + "_slinger", "00100100/00011000/00cccc00/0c1cc1c0/00cccc00/000cc000/00c00c00".Replace("c", color, StringComparison.Ordinal));
                    Add(prefix + "_ferrier", "000cc000/00cccc00/01cccc10/01cccc10/001cc100/0c1111c0/0c0000c0".Replace("c", color, StringComparison.Ordinal));
                }
                break;
            case PortableGameTemplate.KilnId:
                Add("bricks", "99989999/88888888/99099909/99099909/99999999/90999099/90999099/99999999",
                    "99999999/99099909/99099909/99999999/90999099/90999099/99999999/99989999");
                Add("smelter", "00888000/00818000/00888000/00888800/08888000/00880000/08080000/08088000",
                    "00888000/00818000/00888888/00888000/08888000/00880000/08080000/08088000",
                    "00888000/00818000/00888000/00888800/08888000/00888888/08080000/08000000",
                    "00888000/00818100/00888100/00888100/08888000/00880000/08080000/08088000",
                    "00888007/00818070/00888887/00888777/08888777/00880070/08080007/08088000");
                break;
            default:
                Add("runner", "00033000/00333300/00311300/00033000/00333300/00033000/00300300/03300330");
                Add("guard_up", "00077000/00777700/00666600/00616600/06666660/00666600/00600600/06600660");
                Add("guard_down", "00066000/00666600/00666600/00661600/06666660/00666600/00677600/06677660");
                Add("guard_left", "00066000/00766600/07661600/07666600/06666660/00666600/00600600/06600660");
                Add("guard_right", "00066000/00666700/00616670/00666670/06666660/00666600/00600600/06600660");
                break;
        }
        return set;
    }

    internal static IndexedBitmap[] Frames(SpriteDataset sprites, string game)
    {
        var expected = Cast(game);
        var frames = new List<IndexedBitmap>();
        foreach (var model in expected.Sprites)
        {
            var sprite = sprites.Sprites.SingleOrDefault(sprite => sprite.Name == model.Name);
            if (sprite is null || sprite.Width != 8 || sprite.Height != 8 || sprite.ColorCount != 16 ||
                sprite.Frames.Count != model.Frames.Count)
                throw new InvalidDataException($"Keep the game sprite {model.Name} at 8x8, with 16 colors and {model.Frames.Count} frame(s).");
            frames.AddRange(sprite.Frames);
        }
        return frames.ToArray();
    }

    internal static byte[] Remap(IReadOnlyList<ClassicMacRgbColor> palette) =>
        // The Atari and Spectrum datasets show each logical colour as the machine does: their indices are the colours.
        ClassicGameAssets.IsMachinePalette(palette) ? Enumerable.Range(0, palette.Count).Select(i => (byte)i).ToArray() :
        palette.Select((color, i) => i == 0 ? (byte)0 : (byte)Enumerable.Range(1, 15).MinBy(j =>
        {
            var reference = RetroPalette.Commodore64.Colors[j];
            var r = reference.Red - color.Red;
            var g = reference.Green - color.Green;
            var b = reference.Blue - color.Blue;
            return r * r + g * g + b * b;
        })).ToArray();

    internal static string ExportPixels(string name, IEnumerable<IndexedBitmap> tiles, byte[] remap)
    {
        var text = new StringBuilder($"static const unsigned char {name}[][64] = {{\n");
        foreach (var tile in tiles)
        {
            var pixels = Enumerable.Range(0, 64).Select(p => remap[tile.Get(p % 8, p / 8)]);
            text.AppendLine($"    {{ {WorkshopGameContent.Digits(pixels)} }},");
        }
        return text.AppendLine("};").ToString();
    }
}
