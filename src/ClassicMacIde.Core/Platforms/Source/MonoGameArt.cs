using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The 1-bit art of the portable games for the full native screens of the Hercules card (cells of 22 x 14 pixels) and the
/// compact Macintosh (16 x 14). Every picture is drawn at its own size from shapes, not scaled from the colour tiles or
/// from the other machine's picture. Each project gets the two datasets (<c>&lt;game&gt;_mac.cmsprites</c> and
/// <c>&lt;game&gt;_herc.cmsprites</c>, pixel 1 = lit), which the Sprites editor edits and the build exports to
/// <c>mono_art.h</c>. Depot Shift is the only game with native art so far.
/// </summary>
internal static class MonoGameArt
{
    internal const string HeaderName = "mono_art.h";
    private const int CellHeight = 14, MacCell = 16, HerculesCell = 22;

    private static readonly string[] DepotNames = ["floor", "wall", "goal", "crate", "crate_done", "worker", "worker_goal"];

    internal static bool Handles(string baseId, string backend) =>
        baseId == PortableGameTemplate.DepotId && backend is "retro_gfx_mac.c" or "retro_gfx_dos.c" or "retro_gfx_host.c";

    internal static void Add(Dictionary<string, string> sources, string baseId, string backend)
    {
        if (!Handles(baseId, backend)) return;
        var mac = Depot(MacCell);
        var hercules = Depot(HerculesCell);
        sources["depot_mac" + SpriteDataset.FileExtension] = mac.ToJson();
        sources["depot_herc" + SpriteDataset.FileExtension] = hercules.ToJson();
        sources[HeaderName] = Header(mac, hercules);
    }

    /// <summary>Rewrites <c>mono_art.h</c> from the project's two datasets after they were edited.</summary>
    internal static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder)
    {
        var path = Path.Combine(projectDirectory, sourceFolder, HeaderName);
        if (!File.Exists(path) ||
            GameWorkspace.FindData(projectDirectory, sourceFolder, "depot_mac" + SpriteDataset.FileExtension) is not { } mac ||
            GameWorkspace.FindData(projectDirectory, sourceFolder, "depot_herc" + SpriteDataset.FileExtension) is not { } hercules)
            return [];
        var header = Header(SpriteDataset.FromJson(File.ReadAllText(mac)), SpriteDataset.FromJson(File.ReadAllText(hercules)));
        return MacProjectSourceWriter.WriteIfChanged(path, header) ? [HeaderName] : [];
    }

    private static string Header(SpriteDataset mac, SpriteDataset hercules)
    {
        var text = new StringBuilder("/* Generated from depot_mac.cmsprites and depot_herc.cmsprites: native 1-bit pictures, one bit per pixel,\r\n" +
            " * bit 7 leftmost, 1 = lit. Each picture is two cells wide and two high. */\r\n#if RETRO_MONO_CW == 22\r\n");
        Table(text, hercules, HerculesCell);
        text.Append("#else\r\n");
        Table(text, mac, MacCell);
        text.Append("#endif\r\n");
        return LicenseHeader.Apply(HeaderName, text.ToString());
    }

    private static void Table(StringBuilder text, SpriteDataset set, int cell)
    {
        int width = 2 * cell, height = 2 * CellHeight, rowBytes = (width + 7) / 8;
        if (set.Sprites.Count != DepotNames.Length || set.Sprites.Any(s => s.Width != width || s.Height != height || s.Frames.Count == 0))
            throw new InvalidDataException($"Keep the {DepotNames.Length} pictures of {width} x {height} pixels, in order.");
        text.Append(CultureInfo.InvariantCulture, $"#define MONO_ART_ROW_BYTES {rowBytes}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"static const unsigned char mono_art[{set.Sprites.Count}][{height * rowBytes}] = {{\r\n");
        foreach (var sprite in set.Sprites)
        {
            var bytes = new byte[height * rowBytes];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if (sprite.Frames[0].Get(x, y) != 0) bytes[y * rowBytes + x / 8] |= (byte)(0x80 >> (x % 8));
            text.Append("    /* ").Append(sprite.Name).Append(" */ {").AppendJoin(',', bytes).Append("},\r\n");
        }

        text.Append("};\r\n");
    }

    private static SpriteDataset Depot(int cell)
    {
        int width = 2 * cell, height = 2 * CellHeight;
        var set = new SpriteDataset { PaletteOverridesLegacy = true };
        set.Palette.Add(new ClassicMacRgbColor(0, 0, 0));
        set.Palette.Add(new ClassicMacRgbColor(255, 255, 255));
        // A vertical stroke is two pixels on the Hercules, whose pixels are narrow.
        var thick = cell == HerculesCell ? 2 : 1;
        foreach (var name in DepotNames)
        {
            var sprite = new DatasetSprite(name, width, height, "indexed-2", 2);
            var image = sprite.AddFrame();
            void Box(int left, int top, int w, int h, int color)
            {
                for (var y = top; y < top + h; y++)
                for (var x = left; x < left + w; x++)
                    if (image.Contains(x, y)) image.Set(x, y, color);
            }

            void Frame(int inset)
            {
                Box(inset * thick, inset, width - 2 * inset * thick, 1, 1);
                Box(inset * thick, height - 1 - inset, width - 2 * inset * thick, 1, 1);
                Box(inset * thick, inset, thick, height - 2 * inset, 1);
                Box(width - (inset + 1) * thick, inset, thick, height - 2 * inset, 1);
            }

            // A target: a diamond outline around the middle, |dx|/a + |dy|/b between two bounds.
            void Target(int a, int b)
            {
                for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var d = Math.Abs(x + 0.5 - width / 2.0) / a + Math.Abs(y + 0.5 - height / 2.0) / b;
                    if (d is <= 1.0 and > 0.68 || d <= 0.22) image.Set(x, y, 1);
                }
            }

            void Worker()
            {
                var middle = width / 2;
                Box(middle - 3 * thick, 3, 6 * thick, 6, 1);                       // head
                Box(middle - 2 * thick, 5, thick, 2, 0);
                Box(middle + thick, 5, thick, 2, 0);
                Box(middle - 5 * thick, 10, 10 * thick, 9, 1);                     // body
                Box(middle - 7 * thick, 11, 2 * thick, 7, 1);                      // arms
                Box(middle + 5 * thick, 11, 2 * thick, 7, 1);
                Box(middle - 4 * thick, 19, 3 * thick, 6, 1);                      // legs
                Box(middle + thick, 19, 3 * thick, 6, 1);
                Box(middle - 5 * thick, 25, 4 * thick, 2, 1);                      // boots
                Box(middle + thick, 25, 4 * thick, 2, 1);
                Box(middle - 5 * thick, 15, 10 * thick, 1, 0);                     // belt
            }

            switch (name)
            {
                case "floor":
                    Box(cell / 2, 7, thick, 1, 1);
                    Box(cell + cell / 2, 21, thick, 1, 1);
                    break;
                case "wall":
                    for (var course = 0; course < 4; course++)
                    {
                        var top = course * 7;
                        Box(0, top, width, 6, 1);
                        for (var x = course % 2 == 0 ? width / 4 : 0; x < width; x += width / 2) Box(x, top, thick, 6, 0);
                        Box(0, top + 2, width, 1, 1);
                    }

                    break;
                case "goal":
                    Target(width / 2 - 2, height / 2 - 2);
                    break;
                case "crate":
                case "crate_done":
                    if (name == "crate_done") Box(thick, 1, width - 2 * thick, height - 2, 1);
                    var ink = name == "crate" ? 1 : 0;
                    Frame(1);
                    Frame(4);
                    if (name == "crate_done")
                    {
                        // The same crate in negative: the frames and braces are cut out of the lit face.
                        for (var x = 4 * thick; x < width - 4 * thick; x++) { image.Set(x, 4, 0); image.Set(x, height - 5, 0); }
                        for (var y = 4; y < height - 4; y++) Box(4 * thick, y, thick, 1, 0);
                        for (var y = 4; y < height - 4; y++) Box(width - 5 * thick, y, thick, 1, 0);
                    }

                    for (var y = 5; y < height - 5; y++)
                    {
                        var x = 5 * thick + (y - 5) * (width - 11 * thick) / (height - 11);
                        Box(x, y, thick + 1, 1, ink);
                        Box(width - thick - 1 - x, y, thick + 1, 1, ink);
                    }

                    break;
                case "worker":
                    Worker();
                    break;
                default:
                    Worker();
                    foreach (var (x, y) in new[] { (0, 0), (width - 5 * thick, 0), (0, height - 2), (width - 5 * thick, height - 2) })
                        Box(x, y, 5 * thick, 2, 1);
                    break;
            }

            set.Sprites.Add(sprite);
        }

        return set;
    }
}
