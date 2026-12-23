using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The 1-bit art of Mars Conquest for the native Hercules and compact Macintosh editions. It is drawn for those screens
/// (16 x 16 terrain and unit cells, 32 x 32 buildings, pixel 1 = ink) and is not derived from the colour art: the colour
/// editions keep their own 8 x 8 set. The generated dataset is the starting point; the Sprites and Unit editors edit it.
/// </summary>
internal static class MarsMonoArt
{
    internal const int Cell = 16;

    internal static SpriteDataset Create(MarsEdition edition, TechDocument tech, out UnitDocument units)
    {
        var art = new SpriteDataset { PlatformId = edition.Platform, PaletteOverridesLegacy = true };
        art.Palette.Add(new ClassicMacRgbColor(0, 0, 0));
        art.Palette.Add(new ClassicMacRgbColor(255, 255, 255));
        for (var i = 0; i < MarsContent.TileNames.Length; i++)
        {
            var tile = new DatasetSprite(MarsContent.TileNames[i], Cell, Cell, "indexed-2", 2)
            {
                Tile = new TileProperties(MarsContent.TileNames[i], Solid: i is 5 or 6, Animated: i == 7),
            };
            for (var frame = 0; frame < (i == 7 ? 4 : 1); frame++)
            {
                var image = tile.AddFrame();
                for (var y = 0; y < Cell; y++)
                for (var x = 0; x < Cell; x++)
                    if (Terrain(i, x, y, frame)) image.Set(x, y, 1);
            }
            art.Sprites.Add(tile);
        }

        units = new UnitDocument { CellSize = Cell };
        foreach (var node in tech.Nodes)
        {
            var size = node.Kind == "structure" && node.Id != "murus" ? 2 : 1;
            var blueprint = new UnitBlueprint
            {
                Id = node.Id, DataRef = node.DataRef, Width = size, Height = size,
                Members = node.Id is "legionary" or "sagittarius" ? 3 : 1,
            };
            var name = node.Id + "_body";
            var sprite = new DatasetSprite(name, size * Cell, size * Cell, "indexed-2", 2);
            for (var team = 0; team < 2; team++) Draw(sprite.AddFrame(), node.Id, node.Kind == "structure", team == 1);
            art.Sprites.Add(sprite);
            blueprint.Layers.Add(new() { Sprite = name });
            units.Units.Add(blueprint);
        }

        foreach (var (name, pattern) in new (string, string[])[]
        {
            ("heading_eagle", [
                "................", "......#..#......", ".....##..##.....", "..#.###..###.#..", ".##.########.##.", ".#####.##.#####.",
                "######.##.######", ".#####.##.#####.", "..####.##.####..", "...###.##.###...", "....########....", ".....######.....",
                "......####......", ".....##..##.....", "....##....##....", "................"]),
            ("effect_smoke", [
                "................", "................", ".......##.......", "......####......", ".....##..##.....", "....##....#.....",
                "....#..##.......", ".....##..#......", "......####......", ".....##..##.....", "....##.....#....", "....#...##..#...",
                ".....###..##....", "......##.##.....", "................", "................"]),
            ("effect_blast", [
                "#.......#.....#.", ".#..#..###..#...", "..#.#.#####.#...", "...###..###.##..", "##.#####.####...", ".####..###.###..",
                "..#.#######.#...", "#.####.#.####.#.", ".########.####..", "..#.####.#####..", ".#.##.####.##...", "#...#.####..#.#.",
                "....#.#.##...#..", "...#..#..#....#.", "..#...#..#......", "................"]),
            ("selection", [
                "####......####..", "#..............#", "#..............#", "#..............#", "................", "................",
                "................", "................", "................", "................", "................", "................",
                "#..............#", "#..............#", "#..............#", "####......####.."]),
        })
        {
            var sprite = new DatasetSprite(name, Cell, Cell, "indexed-2", 2);
            var image = sprite.AddFrame();
            for (var y = 0; y < Cell; y++)
            for (var x = 0; x < Cell; x++)
                if (pattern[y][x] == '#') image.Set(x, y, 1);
            art.Sprites.Add(sprite);
        }

        return art;
    }

    /// <summary>Pixel 1 of a terrain cell. Heavier ink means heavier ground, so rock and cliffs read as solid on both screens.</summary>
    private static bool Terrain(int type, int x, int y, int frame)
    {
        var dx = x - 7.5;
        var dy = y - 7.5;
        var radius = Math.Sqrt(dx * dx + dy * dy);
        bool Rock() => y % 8 == 0 || (x + (y / 8 % 2 == 0 ? 0 : 4)) % 8 == 0 || (x * 5 + y * 3) % 23 == 0;
        var edge = type switch
        {
            8 => y < 2, 9 => y < 2 || x > 13, 10 => x > 13, 11 => y > 13 || x > 13,
            12 => y > 13, 13 => x < 2 || y > 13, 14 => x < 2, 15 => y < 2 || x < 2,
            _ => false,
        };
        switch (type)
        {
            case 0: return x % 8 == 3 && y % 8 == 3;   // unexplored: a faint survey grid
            case 1: return (x * 5 + y * 3) % 13 == 0 || (x * 3 + y * 7 + 4) % 17 == 0;
            case 2: return (x + y * 2) % 9 == 0 || ((x + 1) + y * 2) % 9 == 0 && y % 3 == 0 || (x * 7 + y) % 19 == 0;
            case 4:
            {
                int[] wave = [0, 0, 1, 1, 2, 2, 1, 1, 0, 0, -1, -1, -2, -2, -1, -1];
                return y == 3 + wave[x] || y == 11 + wave[(x + 5) % 16] || (y == 4 + wave[x] && x % 3 == 0) || (y == 12 + wave[(x + 5) % 16] && x % 3 == 1);
            }
            case 5: return radius is >= 5.2 and <= 6.9 || radius < 5.2 && dx + dy < -1 && (x + y) % 2 == 0 || radius is > 6.9 and < 7.6 && dx + dy > 3 && (x + y) % 2 == 0;
            case 6: return y < 2 || y > 13 || (x + y) % 4 < 2 || x == 7 && y % 5 != 0;
            case 7:
            {
                bool Crystal(int cx, int cy, int r) => Math.Abs(x - cx) + Math.Abs(y - cy) == r ||
                    (r > 2 && Math.Abs(x - cx) + Math.Abs(y - cy) < r - 1 && (x + y) % 2 == 0);
                (int X, int Y)[] sparkle = [(3, 2), (12, 3), (13, 12), (2, 10)];
                var s = sparkle[frame % 4];
                return Crystal(4, 5, 3) || Crystal(11, 8, 4) || Crystal(6, 12, 2) ||
                    x == s.X && Math.Abs(y - s.Y) <= 1 || y == s.Y && Math.Abs(x - s.X) <= 1;
            }
            default: return edge || Rock();
        }
    }

    private static void Draw(IndexedBitmap image, string id, bool structure, bool hostile)
    {
        void Pixel(int x, int y, bool on = true)
        {
            if (x >= 0 && y >= 0 && x < image.Width && y < image.Height) image.Set(x, y, on ? 1 : 0);
        }
        void Box(int x, int y, int w, int h, bool on = true)
        {
            for (var row = y; row < y + h; row++)
            for (var col = x; col < x + w; col++) Pixel(col, row, on);
        }
        void Outline(int x, int y, int w, int h)
        {
            Box(x, y, w, 1); Box(x, y + h - 1, w, 1); Box(x, y, 1, h); Box(x + w - 1, y, 1, h);
        }
        void Line(int x0, int y0, int x1, int y1)
        {
            var steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            for (var i = 0; i <= steps; i++)
                Pixel(x0 + (steps == 0 ? 0 : (x1 - x0) * i / steps), y0 + (steps == 0 ? 0 : (y1 - y0) * i / steps));
        }
        void Hatch(int x, int y, int w, int h, int period = 2)
        {
            for (var row = y; row < y + h; row++)
            for (var col = x; col < x + w; col++)
                if ((col + row) % period == 0) Pixel(col, row);
        }
        // Allegiance: a flag on buildings, a pip on units. Friendly marks are outlines, enemy marks are solid.
        void Flag(int x, int y, int pole = 9)
        {
            Box(x, y, 1, pole);
            if (hostile) Box(x + 1, y, 6, 4); else { Outline(x + 1, y, 6, 4); }
        }
        void Pip(int x, int y)
        {
            if (hostile) Box(x, y, 3, 3); else { Outline(x, y, 3, 3); }
        }

        if (structure && image.Width == 32)
        {
            Box(0, 30, 32, 2);
            switch (id)
            {
                case "castrum":
                    Outline(2, 16, 28, 14); Hatch(3, 17, 26, 12, 4);
                    for (var x = 4; x <= 28; x++) { var h = (int)Math.Round(Math.Sqrt(144 - (x - 16) * (x - 16))); Pixel(x, 16 - h); Pixel(x, 17 - h); }
                    for (var x = 10; x <= 22; x += 6) Line(x, 16, x, 16 - (int)Math.Round(Math.Sqrt(144 - (x - 16) * (x - 16))));
                    Box(13, 22, 6, 8, false); Outline(13, 22, 6, 8); Box(16, 22, 1, 8);
                    Box(5, 19, 4, 3, false); Outline(5, 19, 4, 3); Box(23, 19, 4, 3, false); Outline(23, 19, 4, 3);
                    Flag(16, 0, 5);
                    break;
                case "solar":
                    for (var px = 0; px < 3; px++)
                    for (var py = 0; py < 2; py++)
                    {
                        var x = 2 + px * 10; var y = 5 + py * 12;
                        Outline(x, y, 9, 9); Line(x + 4, y, x + 4, y + 8); Line(x, y + 4, x + 8, y + 4);
                    }
                    Box(15, 25, 2, 5); Flag(28, 0);
                    break;
                case "fornax":
                    Outline(2, 14, 28, 16); Hatch(3, 15, 26, 14, 3);
                    Box(5, 2, 6, 12); Box(6, 3, 4, 10, false); Box(7, 3, 2, 10);
                    Box(20, 5, 6, 9); Box(21, 6, 4, 7, false); Box(22, 6, 2, 7);
                    Box(11, 21, 10, 9, false); Outline(11, 21, 10, 9); Box(13, 24, 6, 6);
                    Pixel(6, 0); Pixel(8, 0); Pixel(7, 1); Flag(29, 6);
                    break;
                case "castra":
                    Outline(2, 12, 28, 18); Hatch(3, 13, 26, 16, 4);
                    for (var x = 2; x < 28; x += 5) Box(x, 8, 3, 4);
                    Box(12, 18, 8, 12, false); Outline(12, 18, 8, 12); Line(16, 18, 16, 29);
                    for (var x = 5; x <= 22; x += 17) { Box(x, 16, 4, 6, false); Outline(x, 16, 4, 6); }
                    Flag(16, 0);
                    break;
                case "fabrica":
                    Outline(2, 16, 28, 14); Hatch(3, 17, 26, 12, 4);
                    for (var t = 0; t < 3; t++) { Line(3 + t * 9, 16, 3 + t * 9, 8); Line(3 + t * 9, 8, 11 + t * 9, 16); }
                    Box(12, 20, 8, 10, false); Outline(12, 20, 8, 10);
                    Box(22, 4, 4, 8); Flag(1, 0);
                    break;
                case "specula":
                    Box(8, 24, 16, 6); Outline(6, 22, 20, 8);
                    Box(15, 12, 2, 12);
                    for (var r = 0; r < 9; r++) { var half = (int)Math.Round(Math.Sqrt(81 - r * r)); Pixel(16 - half, 12 - r); Pixel(15 + half, 12 - r); }
                    Line(7, 12, 24, 12); Box(15, 1, 2, 4); Pixel(16, 0); Flag(27, 14);
                    break;
                case "collegium":
                    Box(2, 28, 28, 2); Box(3, 26, 26, 2);
                    for (var c = 0; c < 5; c++) Box(5 + c * 5, 12, 3, 14);
                    Line(2, 11, 16, 3); Line(16, 3, 30, 11); Line(2, 11, 30, 11);
                    Hatch(8, 8, 16, 3, 2); Flag(16, 0);
                    break;
                default: // turris
                    Outline(8, 12, 16, 18); Hatch(9, 13, 14, 16, 3);
                    for (var x = 8; x < 24; x += 4) Box(x, 8, 2, 4);
                    Box(12, 18, 8, 12, false); Outline(12, 18, 8, 12);
                    Box(14, 2, 4, 8); Box(15, 0, 2, 3); Flag(25, 4);
                    break;
            }
            return;
        }

        if (structure) // murus: a stretch of wall
        {
            Outline(0, 3, 16, 10); Line(0, 8, 15, 8);
            for (var y = 0; y < 2; y++) for (var x = y * 4 + 4; x < 16; x += 8) Line(x, 3 + y * 5, x, 7 + y * 5);
            Box(0, 0, 2, 3); Box(7, 0, 2, 3); Box(14, 0, 2, 3);
            if (hostile) Box(0, 14, 16, 2); else Hatch(0, 14, 16, 2, 2);
            return;
        }

        switch (id)
        {
            case "legionary":
            case "sagittarius":
                Box(5, 1, 6, 3); Pixel(7, 0); Pixel(8, 0); Pixel(7, 3, false); Pixel(8, 3, false);   // crested helmet, face gap
                if (id == "legionary")
                {
                    Outline(3, 5, 8, 8); Hatch(4, 6, 6, 6, 3);                                       // scutum
                    Line(13, 15, 13, 2); Pixel(12, 3); Pixel(14, 3);                                 // pilum
                }
                else
                {
                    Box(5, 5, 4, 7); Pixel(6, 7, false);                                              // tunic
                    Line(11, 3, 13, 6); Line(13, 6, 13, 9); Line(13, 9, 11, 12); Line(11, 3, 11, 12); Pixel(10, 7); Pixel(9, 7);   // bow and arrow
                }
                Box(5, 13, 2, 3); Box(8, 13, 2, 3);
                break;
            case "fossor":
                Outline(3, 5, 10, 9); Hatch(4, 6, 8, 7, 3);
                Box(5, 1, 6, 4); Box(6, 2, 4, 2, false);
                Box(1, 6, 2, 7); Box(13, 6, 2, 7);
                Line(7, 14, 8, 15);
                break;
            case "cursor":
                Box(7, 1, 2, 14); Box(5, 1, 6, 2); Box(5, 12, 6, 3);
                Outline(5, 5, 6, 5); Pixel(8, 7, false);
                break;
            case "testudo":
                Box(1, 2, 3, 12); Box(12, 2, 3, 12);
                for (var y = 3; y < 14; y += 3) { Pixel(1, y, false); Pixel(14, y, false); }
                Outline(4, 3, 8, 11); Hatch(5, 4, 6, 9, 3);
                Box(6, 6, 4, 4); Box(6, 6, 4, 4, false); Outline(6, 6, 4, 4); Box(7, 0, 2, 6);
                break;
            case "ballista":
                Outline(3, 6, 10, 8); Hatch(4, 7, 8, 6, 3);
                Box(1, 11, 3, 4); Box(12, 11, 3, 4);
                Line(8, 9, 14, 1); Line(9, 9, 15, 2); Line(5, 3, 11, 3); Pixel(5, 4); Pixel(11, 4);
                break;
            case "aquila":
                Box(7, 1, 2, 13); Box(6, 3, 4, 3);
                Line(7, 6, 0, 10); Line(8, 6, 15, 10); Line(0, 10, 7, 9); Line(15, 10, 8, 9);
                Line(7, 12, 4, 14); Line(8, 12, 11, 14);
                break;
            case "drill_rig":
                Box(1, 8, 14, 7, false); Outline(1, 8, 14, 7); Hatch(2, 9, 12, 5, 3);
                Box(7, 0, 2, 8); Line(5, 2, 10, 2); Line(5, 5, 10, 5); Line(5, 2, 5, 8); Line(10, 2, 10, 8);
                Box(0, 13, 4, 3); Box(12, 13, 4, 3);
                break;
            default: // raider: a fast buggy
                Box(6, 2, 4, 12); Outline(5, 5, 6, 6); Pixel(7, 7, false);
                Box(2, 3, 3, 3); Box(11, 3, 3, 3); Box(2, 10, 3, 3); Box(11, 10, 3, 3);
                Line(8, 2, 8, 0);
                break;
        }
        Pip(13, 0);
        if (hostile) Box(0, 15, 16, 1);
    }
}
