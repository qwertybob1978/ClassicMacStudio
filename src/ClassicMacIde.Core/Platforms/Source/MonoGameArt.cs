using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The 1-bit art of the portable games for the full native screens of the Hercules card (cells of 22 x 14 pixels) and the
/// compact Macintosh (16 x 14). Every picture is a list of shapes (see <see cref="Draw"/>) that is rasterised at each
/// machine's own size; it is not scaled from the colour tiles. Each project gets the two datasets
/// (<c>&lt;game&gt;_mac.cmsprites</c> and <c>&lt;game&gt;_herc.cmsprites</c>; 0 black, 1 lit, 2 transparent), which the
/// Sprites editor edits and the build exports to <c>mono_art.h</c>. The pictures of each game are in
/// <c>MonoGameArt.Pictures.cs</c>.
/// </summary>
internal static partial class MonoGameArt
{
    internal const string HeaderName = "mono_art.h";
    private const int CellHeight = 14, MacCell = 16, HerculesCell = 22, Transparent = 2;

    /// <summary>A picture: the tile id it is registered at, its size in cells and its shapes (design units 16 x 14 per cell).</summary>
    private sealed record Picture(string Name, int Id, int Wide, int High, bool Sprite, string Shapes, int Zoom = 1);

    private static bool IsNativeBackend(string backend, string? hardwareId) =>
        backend is "retro_gfx_mac.c" or "retro_gfx_dos.c" or "retro_gfx_host.c" ||
        backend == "retro_gfx_atarist.c" && AtariSt.IsMono(hardwareId);

    internal static bool Handles(string baseId) => Games.ContainsKey(baseId);

    internal static void Add(Dictionary<string, string> sources, string baseId, string backend, string? hardwareId = null)
    {
        if (!IsNativeBackend(backend, hardwareId) || !Games.TryGetValue(baseId, out var game)) return;
        var mac = Create(game.Pictures, MacCell);
        var hercules = Create(game.Pictures, HerculesCell);
        sources[game.Stem + "_mac" + SpriteDataset.FileExtension] = mac.ToJson();
        sources[game.Stem + "_herc" + SpriteDataset.FileExtension] = hercules.ToJson();
        sources[HeaderName] = Header(game.Stem, game.Pictures, mac, hercules);
    }

    /// <summary>Rewrites <c>mono_art.h</c> from the project's two datasets after they were edited.</summary>
    internal static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder)
    {
        var path = Path.Combine(projectDirectory, sourceFolder, HeaderName);
        if (!File.Exists(path)) return [];
        foreach (var game in Games.Values)
        {
            if (GameWorkspace.FindData(projectDirectory, sourceFolder, game.Stem + "_mac" + SpriteDataset.FileExtension) is not { } mac ||
                GameWorkspace.FindData(projectDirectory, sourceFolder, game.Stem + "_herc" + SpriteDataset.FileExtension) is not { } hercules)
                continue;
            var header = Header(game.Stem, game.Pictures, SpriteDataset.FromJson(File.ReadAllText(mac)),
                SpriteDataset.FromJson(File.ReadAllText(hercules)));
            return MacProjectSourceWriter.WriteIfChanged(path, header) ? [HeaderName] : [];
        }

        return [];
    }

    private static string Header(string stem, Picture[] pictures, SpriteDataset mac, SpriteDataset hercules)
    {
        var text = new StringBuilder($"/* Generated from {stem}_mac.cmsprites and {stem}_herc.cmsprites: native 1-bit pictures, one bit\r\n" +
            " * per pixel, bit 7 leftmost, 1 = lit; a mask marks the opaque pixels of a sprite. */\r\n#if RETRO_MONO_CW == 22\r\n");
        Table(text, pictures, hercules, HerculesCell);
        text.Append("#else\r\n");
        Table(text, pictures, mac, MacCell);
        text.Append("#endif\r\n");
        return LicenseHeader.Apply(HeaderName, text.ToString());
    }

    private static void Table(StringBuilder text, Picture[] pictures, SpriteDataset set, int cell)
    {
        if (set.Sprites.Count != pictures.Length)
            throw new InvalidDataException($"Keep the {pictures.Length} native pictures of the game, in order.");
        var register = new StringBuilder("static void mono_art_register(void)\r\n{\r\n");
        for (var i = 0; i < pictures.Length; i++)
        {
            var (picture, sprite) = (pictures[i], set.Sprites[i]);
            int width = cell * picture.Wide, height = CellHeight * picture.High, rowBytes = (width + 7) / 8;
            if (sprite.Width != width || sprite.Height != height || sprite.Frames.Count == 0)
                throw new InvalidDataException($"{sprite.Name}: the picture is {width} x {height} pixels.");
            var frame = sprite.Frames[0];
            var bits = new byte[height * rowBytes];
            var mask = new byte[height * rowBytes];
            var holes = false;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var color = frame.Get(x, y);
                var bit = (byte)(0x80 >> (x % 8));
                if (color == 1) bits[y * rowBytes + x / 8] |= bit;
                if (color == Transparent) holes = true;
                else mask[y * rowBytes + x / 8] |= bit;
            }

            text.Append("static const unsigned char mono_").Append(picture.Name).Append("[] = {").AppendJoin(',', bits).Append("};\r\n");
            if (holes) text.Append("static const unsigned char mono_").Append(picture.Name).Append("_mask[] = {").AppendJoin(',', mask).Append("};\r\n");
            register.Append(CultureInfo.InvariantCulture,
                $"    retro_gfx_mono_picture({picture.Id}, mono_{picture.Name}, {(holes ? $"mono_{picture.Name}_mask" : "0")}, {rowBytes}, {picture.Wide}, {picture.High});\r\n");
        }

        text.Append(register).Append("}\r\n");
    }

    private static SpriteDataset Create(Picture[] pictures, int cell)
    {
        var set = new SpriteDataset { PaletteOverridesLegacy = true };
        set.Palette.Add(new ClassicMacRgbColor(0, 0, 0));
        set.Palette.Add(new ClassicMacRgbColor(255, 255, 255));
        set.Palette.Add(new ClassicMacRgbColor(255, 0, 255));
        foreach (var picture in pictures)
        {
            var sprite = new DatasetSprite(picture.Name, cell * picture.Wide, CellHeight * picture.High, "indexed-3", 3);
            Draw(sprite.AddFrame(), picture, cell);
            set.Sprites.Add(sprite);
        }

        return set;
    }

    /// <summary>
    /// Rasterises the shapes, separated by ';', at the machine's cell width: <c>b x y w h</c> box, <c>r x y w h</c>
    /// rectangle outline, <c>l x0 y0 x1 y1</c> line, <c>e cx cy rx ry</c> ellipse, <c>o</c> ellipse outline, <c>p x y ...</c>
    /// polygon, <c>h x y w h</c> half-tone box. A leading '-' draws in black. Vertical strokes are two pixels on the
    /// Hercules, whose pixels are narrow. A leading '~' mirrors the whole picture. A sprite starts transparent and gets a black edge around what is lit.
    /// </summary>
    /// <param name="cellHeight">Lines of a cell: 14 on the 1-bit screens, 16 on the Amiga (square pixels).</param>
    /// <param name="colour">The palette index of shape number i (black shapes carry a leading '-').</param>
    private static void Draw(IndexedBitmap image, Picture picture, int cell, int cellHeight = CellHeight,
        Func<int, bool, int>? colour = null, int transparent = Transparent)
    {
        int width = image.Width, height = image.Height;
        var thick = cell == HerculesCell ? 2 : 1;
        var scale = cell / 16.0;
        var lines = cellHeight / (double)CellHeight;
        var zoom = picture.Zoom; // the doubled squares use the 8 x 8 shapes, twice as large
        if (picture.Sprite)
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++) image.Set(x, y, transparent);

        var index = 0;
        var mirrored = picture.Shapes.StartsWith('~'); // the same figure facing the other way
        foreach (var shape in picture.Shapes.TrimStart('~').Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var black = shape[0] == '-';
            var op = shape[black ? 1 : 0];
            var v = shape[(black ? 2 : 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => zoom * double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            var color = colour?.Invoke(index, black) ?? (black ? 0 : 1);
            index++;
            int X(double x) => (int)Math.Round(x * scale, MidpointRounding.AwayFromZero);
            int Y(double y) => (int)Math.Round(y * lines, MidpointRounding.AwayFromZero);
            void Dot(int x, int y)
            {
                if (image.Contains(x, y)) image.Set(x, y, color);
            }

            void Box(int x0, int y0, int x1, int y1)
            {
                for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++) Dot(x, y);
            }

            void Fill(Func<double, double, bool> inside)
            {
                for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    if (inside(x + 0.5, y + 0.5)) Dot(x, y);
            }

            switch (op)
            {
                case 'b':
                    Box(X(v[0]), Y(v[1]), X(v[0] + v[2]), Y(v[1] + v[3]));
                    break;
                case 'h':
                    for (var y = Y(v[1]); y < Y(v[1] + v[3]); y++)
                    for (var x = X(v[0]); x < X(v[0] + v[2]); x++)
                        if (((x / thick + y) & 1) == 0) Dot(x, y);
                    break;
                case 'r':
                    int left = X(v[0]), top = Y(v[1]), right = X(v[0] + v[2]), bottom = Y(v[1] + v[3]);
                    Box(left, top, right, top + 1);
                    Box(left, bottom - 1, right, bottom);
                    Box(left, top, left + thick, bottom);
                    Box(right - thick, top, right, bottom);
                    break;
                case 'l':
                    int ax = X(v[0]), ay = Y(v[1]), bx = X(v[2]), by = Y(v[3]);
                    var steps = Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay));
                    for (var i = 0; i <= steps; i++)
                    {
                        var px = steps == 0 ? ax : (int)Math.Round(ax + (bx - ax) * (double)i / steps);
                        var py = steps == 0 ? ay : (int)Math.Round(ay + (by - ay) * (double)i / steps);
                        Box(px, py, px + thick, py + 1);
                    }

                    break;
                case 'e':
                case 'o':
                    double cx = v[0] * scale, cy = v[1] * lines, rx = v[2] * scale, ry = v[3] * lines;
                    bool In(double x, double y, double a, double b) => (x - cx) * (x - cx) / (a * a) + (y - cy) * (y - cy) / (b * b) <= 1;
                    Fill((x, y) => In(x, y, rx, ry) && (op == 'e' || !In(x, y, rx - thick - 0.3, ry - 1.3)));
                    break;
                case 'p':
                    var points = Enumerable.Range(0, v.Length / 2).Select(i => (X: v[2 * i] * scale, Y: v[2 * i + 1] * lines)).ToArray();
                    Fill((x, y) =>
                    {
                        var inside = false;
                        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                            if (points[i].Y > y != points[j].Y > y &&
                                x < (points[j].X - points[i].X) * (y - points[i].Y) / (points[j].Y - points[i].Y) + points[i].X)
                                inside = !inside;
                        return inside;
                    });
                    break;
                default:
                    throw new InvalidOperationException($"{picture.Name}: unknown shape '{shape}'.");
            }
        }

        if (mirrored)
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width / 2; x++)
            {
                var (left, right) = (image.Get(x, y), image.Get(width - 1 - x, y));
                image.Set(x, y, right);
                image.Set(width - 1 - x, y, left);
            }

        if (!picture.Sprite) return;
        var lit = new List<(int X, int Y)>();
        bool Drawn(int x, int y) => image.Get(x, y) != transparent && image.Get(x, y) != 0;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            if (image.Get(x, y) == transparent &&
                (x > 0 && Drawn(x - 1, y) || x + 1 < width && Drawn(x + 1, y) ||
                 y > 0 && Drawn(x, y - 1) || y + 1 < height && Drawn(x, y + 1)))
                lit.Add((x, y));
        foreach (var (x, y) in lit) image.Set(x, y, 0);
    }
}
