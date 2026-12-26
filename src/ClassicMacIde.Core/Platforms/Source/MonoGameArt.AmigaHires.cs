using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The colour art of the high-resolution Amiga editions (hires interlaced, square pixels): every cell is 16 x 16 screen
/// pixels, drawn from the same shape lists as the 1-bit pictures, at the native size (not scaled from the 8 x 8 tiles).
/// A colour string per picture says which of the 16 logical colours of <c>retro_gfx.h</c> each shape gets. Each project
/// gets <c>&lt;game&gt;_hires.cmsprites</c> (colours 0..15, 16 transparent), which the Sprites editor edits and the build
/// exports to <c>hires_art.h</c>.
/// </summary>
internal static partial class MonoGameArt
{
    internal const string HiresHeaderName = "hires_art.h";
    private const int HiresCell = 16, HiresTransparent = 16;

    /// <summary>The logical colours of retro_gfx.h, as retro_gfx_amigawb.c shows them (4 bits per channel).</summary>
    private static readonly int[] LogicalRgb =
        [0x000, 0xFFF, 0x633, 0x7AB, 0x738, 0x584, 0x328, 0xBC7, 0x752, 0x430, 0x966, 0x444, 0x666, 0x9D8, 0x66B, 0x999];

    internal static void AddHires(Dictionary<string, string> sources, string baseId)
    {
        if (!Games.TryGetValue(baseId, out var game)) return;
        var set = CreateHires(game.Stem, game.Pictures);
        sources[game.Stem + "_hires" + SpriteDataset.FileExtension] = set.ToJson();
        sources[HiresHeaderName] = HiresHeader(game.Stem, game.Pictures, set);
        // The games include mono_art.h (the hook for native art) and call mono_art_register().
        sources[HeaderName] = LicenseHeader.Apply(HeaderName,
            "/* The native art of this edition is the colour art of the high-resolution Amiga screen. */\r\n#include \"hires_art.h\"\r\n");
    }

    /// <summary>Rewrites <c>hires_art.h</c> from the project's dataset after it was edited.</summary>
    internal static IReadOnlyList<string> RefreshHires(string projectDirectory, string sourceFolder)
    {
        var path = Path.Combine(projectDirectory, sourceFolder, HiresHeaderName);
        if (!File.Exists(path)) return [];
        foreach (var game in Games.Values)
        {
            if (GameWorkspace.FindData(projectDirectory, sourceFolder, game.Stem + "_hires" + SpriteDataset.FileExtension) is not { } file)
                continue;
            var header = HiresHeader(game.Stem, game.Pictures, SpriteDataset.FromJson(File.ReadAllText(file)));
            return MacProjectSourceWriter.WriteIfChanged(path, header) ? [HiresHeaderName] : [];
        }

        return [];
    }

    private static SpriteDataset CreateHires(string stem, Picture[] pictures)
    {
        var set = new SpriteDataset { PaletteOverridesLegacy = true };
        foreach (var rgb in LogicalRgb)
            set.Palette.Add(new ClassicMacRgbColor((byte)((rgb >> 8 & 15) * 17), (byte)((rgb >> 4 & 15) * 17), (byte)((rgb & 15) * 17)));
        set.Palette.Add(new ClassicMacRgbColor(255, 0, 255));
        foreach (var picture in pictures)
        {
            var (background, shapes) = Colours(stem, picture);
            var sprite = new DatasetSprite(picture.Name, HiresCell * picture.Wide, HiresCell * picture.High, "indexed-17", 17);
            var image = sprite.AddFrame();
            if (!picture.Sprite && background != 0)
                for (var y = 0; y < image.Height; y++)
                for (var x = 0; x < image.Width; x++) image.Set(x, y, background);
            var last = 15;
            Draw(image, picture, HiresCell, HiresCell, (index, black) =>
            {
                var explicitColour = index < shapes.Length && shapes[index] != '.' ? Convert.ToInt32(shapes[index].ToString(), 16) : -1;
                if (black) return explicitColour >= 0 ? explicitColour : picture.Sprite ? 0 : background;
                if (explicitColour >= 0) last = explicitColour;
                return last;
            }, HiresTransparent);
            set.Sprites.Add(sprite);
        }

        return set;
    }

    /// <summary>The background and the colour of each shape of a picture ('.' keeps the colour of the shape before).</summary>
    private static (int Background, string Shapes) Colours(string stem, Picture picture)
    {
        var name = picture.Name.EndsWith("_big", StringComparison.Ordinal) ? picture.Name[..^4] : picture.Name;
        var spec = "";
        if (stem == "flip")
        {
            var parts = name.Split('_');
            var ground = parts[1] switch { "plain" => "=50", "shaded" => "=50dddd", _ => "=5777" };
            spec = ground + parts[0] switch { "dark" => "000", "light" => "1", "hint" => "7", _ => "" };
        }
        else if (HiresColours.TryGetValue(stem, out var table))
        {
            foreach (var (key, value) in table)
                if (key == name || key.EndsWith('*') && name.StartsWith(key[..^1], StringComparison.Ordinal))
                {
                    spec = value;
                    break;
                }
        }

        return spec.StartsWith('=') ? (Convert.ToInt32(spec.Substring(1, 1), 16), spec[2..]) : (0, spec);
    }

    /// <summary>
    /// Per game: picture name (or prefix ending in *) and its colour string: an optional "=X" background, then one hex
    /// digit per shape of the picture in <c>MonoGameArt.Pictures.cs</c>.
    /// </summary>
    private static readonly Dictionary<string, (string Name, string Colours)[]> HiresColours = new()
    {
        ["depot"] =
        [
            ("floor", "=bcc"), ("wall", "=b8888"), ("goal", "=b7b7"), ("crate", "=988888"), ("crate_done", "=b5ddd"),
            ("worker", "=ba006aa99887"), ("worker_goal", "=ba006aa998877777"),
        ],
        ["maze"] =
        [
            ("floor", ""), ("wall", "=06.e"), ("dot", "f"), ("pellet", "7"), ("player*", "7"),
            ("ghost_a*", "22110000"), ("ghost_b*", "aa11"), ("fright*", "66..11ffffff"),
        ],
        ["twentyone"] = [("heart", "2"), ("diamond", "2"), ("club", "f"), ("spade", "f"), ("card_back", "=6e")],
        ["reels"] =
        [
            ("cherry", "2255d11"), ("lemon", "7771"), ("grape", "4444449"), ("bell", "7777"), ("bar", "72111"),
            ("seven", "22"), ("star", "7"),
        ],
        ["watershed"] =
        [
            ("land", "=5dd"), ("wood", "=5d9"), ("ridge", "=9cccc"), ("water", "=6eeee"), ("meadow", "=5dddddd"),
            ("fog", "=bc"), ("town", "=5b2f92f9"), ("rival_town", "=040b70b7"),
            ("scout", "a39997"), ("guard", "a6bbf7"), ("rival", "477299"),
        ],
        ["harbor"] =
        [
            ("grain", "=b7779"), ("tools", "=bc99"), ("timber", "=b99aa"), ("coin", "=b77"), ("fuel", "=b27ff"),
            ("hull", "=b9f1"), ("anchor", "=bffffffff"), ("day", "=b1211"), ("scroll", "=bfffff"), ("wave", "=6eee"),
            ("cursor", "7"), ("ship", "9912777"),
        ],
        ["metro"] =
        [
            ("grass", "=5dd"), ("water", "=6eeee"), ("forest", "=5ddd"), ("road", "=bccccccccf"),
            ("road_h", "=bcc77"), ("road_v", "=bcc77"), ("res0", "=5ddddddddff9"), ("res1", "=52f9"),
            ("res2", "=52f2f99"), ("res3", "=5f66669"), ("com0", "=beeeeeeeee"), ("com1", "=be766"),
            ("com2", "=be6666"), ("com3", "=be666666"), ("ind0", "=b99999999777777"), ("ind1", "=bc277"),
            ("ind2", "=bc22777"), ("ind3", "=bc222777"), ("wire", "=5ff"), ("plant", "=bf227"),
            ("park", "=5d9d99"), ("police", "=b67"), ("fire", "=b27"), ("rubble", "=bcccc99c"), ("burn0", "=087"),
            ("burn1", "=088"), ("heat0", "=05"), ("heat1", "=077"), ("heat2", "=08"), ("heat3", "=02"),
            ("cursor", "7"), ("icon_bull", "=0c7700"),
        ],
        ["bellroot"] =
        [
            ("path", "=988"), ("rock", "=9cc"), ("thicket", "=5ddddddd"), ("rumour", "=97"), ("healer", "=122"),
            ("market", "=9f29"), ("danger", "=9211"), ("bell", "=9777"), ("caravan", "=91f9bb"),
        ],
        ["floodplain"] =
        [
            ("ground", "=988"), ("rock", "=9cc"), ("rise", "=5dddd"), ("water", "=6eeeeeeee"), ("flag", "=5929"),
            ("ally*", "=5aeeeeee"), ("rival*", "=02"),
        ],
        ["glass"] =
        [
            ("floor", "=bc"), ("wall", "=0c"), ("key_card", "=b77ff"), ("exit", "=bddd"), ("shelf", "=b9928e457d"),
            ("hatch", "=bccc"), ("sight", "=b7"), ("runner", "=ba36600aa"), ("guard_up", "=b288899"),
            ("guard*", "=b28889900"),
        ],
        ["kiln"] = [("brick_top", "=08"), ("brick_low", "=09")],
        ["ledge"] =
        [
            ("air", ""), ("brick", "=08"), ("ledge", "=0d5"), ("spike", "ff"), ("gem", "=031"), ("door_shut", "=0987"),
            ("door_open", "=098"), ("hero*", "a02aa66"), ("foe*", "811077"),
        ],
        ["arcade"] =
        [
            ("shield*", "=0d"), ("ground", "=0d5"), ("squid*", "300"), ("crab*", "dd00"), ("grunt*", "4400"),
            ("cannon", "ddd"), ("shot", "7"), ("bomb*", "8888"), ("ufo", "22777"), ("burst", "7"),
        ],
        ["canyon"] =
        [
            ("sky", ""), ("star", "f"), ("rock", "=b9cc"), ("ceiling_edge", "9"), ("floor_edge", "9"), ("ship", "f3"),
            ("shot", "7"), ("drone*", "3113"), ("gunner", "bc2"), ("enemy_shot", "27"), ("boss", "4.12ffc"),
        ],
        ["crypt"] =
        [
            ("floor", "=0b"), ("wall", "=0c"), ("torch", "=098"), ("gate", "=0cccccc"), ("key", "=07777"),
            ("heart", "222"), ("treasure", "=09879"), ("down*", "a006aa99"), ("up*", "a69aa99"), ("left*", "a06a99"),
            ("right*", "a06a99"), ("sword*", "f9f"), ("slime*", "dd00"), ("bat*", "44477"),
        ],
        ["comet"] =
        [
            ("sky", ""), ("grass", "=9d588"), ("dirt", "=9888"), ("platform", "=0c00"), ("spike", "ff"), ("gem", "31"),
            ("key_card", "77ff"), ("ammo", "99cc"), ("heart", "222"), ("spring", "cfff2"), ("flag0", "f2"),
            ("flag1", "f2"), ("lock", "c770"), ("exit", "dddd"), ("hero*", "a06a99"), ("crawler*", "27cccc"),
            ("drone", "37ff"), ("turret", "bc2c"), ("shot", "7"), ("bolt", "8"),
        ],
        ["pinball"] =
        [
            ("felt", ""), ("star", "f"), ("solid", "c"), ("wall", "=06e"), ("rail", "c"), ("sling", "8"),
            ("sling_lit", "7"), ("target_up", "12"), ("target_down", "9"), ("lane_off", "c"), ("lane_on", "7"),
            ("orbit_off", "cc"), ("orbit_on", "7"), ("bonus_off", "c"), ("bonus_on", "d"), ("bumper", "287"),
            ("bumper_lit", "721"), ("ball", "f1"), ("plunger", "cc"), ("flipper*", "e"),
        ],
        ["touchline"] =
        [
            ("grass_a", "=5dd"), ("grass_b", "=5d"), ("net", "=5ff"), ("ball", "10"), ("player", "a2aa11"),
            ("rival", "a666666"), ("keeper", "a777bb11"), ("rival_keeper", "a88888811"), ("ring", "7"),
        ],
        ["race"] =
        [
            ("player", "232bb2007"), ("rival_a*", "434bb400"), ("rival_b*", "838bb800"), ("palm*", "95ddddd"),
            ("sign*", "700009"), ("board*", "f026299"), ("spark", "7"),
        ],
    };

    private static string HiresHeader(string stem, Picture[] pictures, SpriteDataset set)
    {
        if (set.Sprites.Count != pictures.Length)
            throw new InvalidDataException($"Keep the {pictures.Length} native pictures of the game, in order.");
        var text = new StringBuilder($"/* Generated from {stem}_hires.cmsprites: the native art of the high-resolution screen, one byte per\r\n" +
            " * pixel (colour 0..15, 255 transparent), 16 x 16 pixels per cell. */\r\n" +
            "#ifndef RETRO_ART_FAR\r\n#if defined(__WATCOMC__) && !defined(__386__)\r\n#define RETRO_ART_FAR __far\r\n" +
            "#else\r\n#define RETRO_ART_FAR\r\n#endif\r\n#endif\r\n");
        var register = new StringBuilder("static void mono_art_register(void)\r\n{\r\n");
        for (var i = 0; i < pictures.Length; i++)
        {
            var (picture, sprite) = (pictures[i], set.Sprites[i]);
            int width = HiresCell * picture.Wide, height = HiresCell * picture.High;
            if (sprite.Width != width || sprite.Height != height || sprite.Frames.Count == 0)
                throw new InvalidDataException($"{sprite.Name}: the picture is {width} x {height} pixels.");
            var frame = sprite.Frames[0];
            text.Append("static const unsigned char RETRO_ART_FAR hires_").Append(picture.Name).Append("[] = {");
            for (var y = 0; y < height; y++)
            {
                text.Append("\r\n    ");
                for (var x = 0; x < width; x++)
                {
                    var colour = frame.Get(x, y);
                    text.Append(colour >= HiresTransparent ? 255 : colour).Append(',');
                }
            }

            text.Append("\r\n};\r\n");
            register.Append(CultureInfo.InvariantCulture,
                $"    retro_gfx_native_picture({picture.Id}, hires_{picture.Name}, {picture.Wide}, {picture.High});\r\n");
        }

        text.Append(register).Append("}\r\n");
        return LicenseHeader.Apply(HiresHeaderName, text.ToString());
    }
}
