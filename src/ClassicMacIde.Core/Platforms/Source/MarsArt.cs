
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class MarsArt
{
    internal static SpriteDataset Create(MarsEdition edition, TechDocument tech, out UnitDocument units)
    {
        if (edition.Native) return MarsMonoArt.Create(edition, tech, out units);
        var art = new SpriteDataset { PlatformId = edition.Platform, PaletteOverridesLegacy = true };
        uint[] colors =
        [
            0x160E1B, 0xFFF2C9, 0xBC4C34, 0x62C2CB, 0x68487C, 0x607449, 0x274876, 0xEABD61,
            0xDF783C, 0x713C35, 0xC77978, 0x322332, 0x787581, 0xA6BC72, 0x86A7D0, 0xC6BCB2,
        ];
        art.Palette.AddRange(colors.Select(c => new ClassicMacRgbColor((byte)(c >> 16), (byte)(c >> 8), (byte)c)));
        for (var i = 0; i < MarsContent.TileNames.Length; i++)
        {
            var tile = new DatasetSprite(MarsContent.TileNames[i], 8, 8, "indexed-16", 16)
            {
                Tile = new TileProperties(MarsContent.TileNames[i], Solid: i is 5 or 6, Animated: i == 7),
            };
            var frames = i == 7 ? 4 : 1;
            for (var frame = 0; frame < frames; frame++)
            {
                var image = tile.AddFrame();
                for (var y = 0; y < 8; y++)
                for (var x = 0; x < 8; x++)
                    image.Set(x, y, Terrain(edition, i, x, y, frame));
            }
            art.Sprites.Add(tile);
        }

        units = new UnitDocument();
        foreach (var node in tech.Nodes)
        {
            var size = node.Kind == "structure" && node.Id != "murus" ? 2 : 1;
            var blueprint = new UnitBlueprint
            {
                Id = node.Id, DataRef = node.DataRef, Width = size, Height = size,
                Members = node.Id is "legionary" or "sagittarius" ? 3 : 1,
            };
            var tracked = node.Id is "testudo" or "aquila" or "ballista" or "fossor" or "drill_rig" or "raider" or "cursor";
            foreach (var layer in tracked ? new[] { "tracks", "hull", "turret" } : ["body"])
            {
                var name = node.Id + "_" + layer;
                var sprite = new DatasetSprite(name, size * 8, size * 8, "indexed-16", 16);
                for (var i = 0; i < (tracked ? 5 : 1); i++)
                    Draw(sprite.AddFrame(), node.Id, layer, i, edition.Mono);
                art.Sprites.Add(sprite);
                blueprint.Layers.Add(new() { Sprite = name });
            }
            units.Units.Add(blueprint);
        }

        foreach (var (name, pattern, ink) in new (string, string[], int)[]
        {
            ("heading_eagle", ["..#..#..","..####..","##.##.##","########",".######.","..####..","...##...","..####.."], 7),
            ("effect_smoke", ["...#....","......#.","..##....","....###.","..###...","...##...","..###...","...#...."], 12),
            ("effect_blast", ["#...#..#","..#.#.#.","...###..",".#######","..#####.","..#####.","..#.#.#.","#...#..#"], 8),
            ("selection", ["###..###","#......#","#......#","........","........","#......#","#......#","###..###"], 7),
        })
        {
            var sprite = new DatasetSprite(name, 8, 8, "indexed-16", 16);
            var image = sprite.AddFrame();
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                if (pattern[y][x] == '#') image.Set(x, y, edition.Mono ? 1 : ink);
            art.Sprites.Add(sprite);
        }

        return art;
    }

    private static int Terrain(MarsEdition edition, int type, int x, int y, int frame)
    {
        var ripple = edition.Id switch
        {
            "mac" => (x + 2 * y) % 7 == 0,
            "amiga" => (x + y * y) % 9 < 2,
            "vic" => (x / 2 + 3 * y) % 5 == 0,
            "c128" => (x / 2 + y * y) % 6 == 0,
            "iie" => (2 * x + y) % 9 == 0,
            "ultimate" => (x / 2 + y * y) % 7 < 2,
            _ => (x * 3 + y * 5 + x * y) % 11 < 2,
        };
        if (type == 0) return 0;
        var edge = type switch
        {
            8 => y < 2, 9 => y < 2 || x > 5, 10 => x > 5, 11 => y > 5 || x > 5,
            12 => y > 5, 13 => x < 2 || y > 5, 14 => x < 2, 15 => y < 2 || x < 2,
            _ => false,
        };
        var dx = x - 3;
        var dy = y - 3;
        var radius = dx * dx + dy * dy;
        if (edition.Id == "iie")
            return type switch
            {
                3 or >= 8 => edge || ripple ? 1 : 0,
                4 => (x + y / 2) % 4 == 0 ? 8 : 0,
                5 => radius is >= 6 and <= 12 ? 2 : 0,
                6 => x % 4 == 0 ? 1 : 3,
                7 => (x + y * 2 + frame) % 5 < 3 ? 3 : 1,
                _ => ripple ? 8 : 9,
            };
        if (edition.Mono)
            return type switch
            {
                3 or >= 8 => edge || (x + y * 4) % 13 == 0 ? 1 : 0,
                4 => (x + y / 2) % 5 == 0 ? 1 : 0,
                5 => radius is >= 6 and <= 12 ? 1 : 0,
                6 => (x + y) % 3 != 0 ? 1 : 0,
                7 => (x + y) % 2 == 0 ? 1 : 0,
                _ => ripple && (x + y) % 3 == 0 ? 1 : 0,
            };
        return type switch
        {
            1 => ripple ? 8 : 9,
            2 => ripple ? 10 : 9,
            3 or >= 8 => edge ? 9 : ripple ? 15 : 12,
            4 => (x + y / 2) % 5 == 0 ? 8 : 2,
            5 => radius < 10 ? 11 : radius < 17 ? 2 : 9,
            6 => x % 4 == 0 ? 10 : x % 4 == 1 ? 2 : 11,
            _ => (x / 2 + 2 * y + frame) % 7 < 2 ? 7 : ripple ? 8 : 2,
        };
    }

    private static void Draw(IndexedBitmap image, string id, string layer, int facing, bool mono)
    {
        void Pixel(int x, int y, int ink)
        {
            if (x >= 0 && y >= 0 && x < image.Width && y < image.Height)
                image.Set(x, y, mono && ink != 0 ? 1 : ink);
        }
        void Box(int x, int y, int w, int h, int ink)
        {
            for (var row = y; row < y + h; row++)
            for (var col = x; col < x + w; col++) Pixel(col, row, ink);
        }

        if (image.Width == 16)
        {
            Box(1, 4, 14, 11, 12);
            Box(2, 3, 12, 1, 15);
            Box(2, 5, 12, 8, 6);
            Box(2, 13, 12, 1, 11);
            switch (id)
            {
                case "solar":
                    for (var y = 4; y < 11; y += 2)
                    for (var x = 2; x < 14; x += 3) Box(x, y, 2, 1, 3);
                    break;
                case "fornax": Box(4, 1, 3, 9, 8); Box(8, 0, 2, 7, 15); Box(10, 9, 3, 4, 2); break;
                case "castra": Box(3, 7, 3, 3, 14); Box(10, 7, 3, 3, 14); Box(7, 9, 2, 5, 15); break;
                case "turris": Box(4, 5, 8, 6, 15); Box(7, 0, 2, 7, 7); break;
                case "fabrica": Box(3, 9, 10, 4, 11); Box(5, 12, 6, 2, 8); break;
                case "specula": Box(7, 1, 2, 11, 15); Box(4, 3, 8, 2, 3); break;
                case "collegium": Box(4, 5, 8, 7, 14); Box(7, 2, 2, 11, 15); break;
                default: Box(3, 6, 10, 4, 14); Box(5, 9, 6, 4, 11); break;
            }
            if (mono)
            {
                for (var y = 6; y < 13; y += 2)
                for (var x = 3; x < 13; x += 2) Pixel(x, y, 0);
            }
            Box(12, 1, 1, 12, 1); Box(12, 1, 4, 3, 7);
            return;
        }

        if (layer == "tracks")
        {
            Box(1, 1, 2, 6, 12); Box(5, 1, 2, 6, 12);
            for (var x = 1; x <= 6; x += 5) { Pixel(x, 2, 15); Pixel(x, 5, 15); }
        }
        else if (layer == "hull")
        {
            Box(2, 2, 4, 4, id is "fossor" or "drill_rig" ? 8 : 6);
            Box(2, 6, 4, 1, 11);
        }
        else if (layer == "turret")
        {
            Box(3, 3, 2, 2, 14);
            int[] dx = [0, 1, 1, 1, 0]; int[] dy = [-1, -1, 0, 1, 1];
            for (var i = 0; i < 4; i++) Pixel(3 + dx[facing] * i, 3 + dy[facing] * i, 7);
        }
        else if (id == "murus")
        {
            Box(0, 2, 8, 4, 12);
            Box(1, 2, 2, 1, 15); Box(5, 2, 2, 1, 15);
        }
        else
        {
            for (var i = 0; i < 3; i++)
            {
                var x = 1 + i * 2;
                var y = i == 1 ? 1 : 3;
                Pixel(x, y, 1);
                Box(x, y + 1, 2, 2, 7);
                Pixel(x, y + 3, 12);
            }
        }
    }
}
