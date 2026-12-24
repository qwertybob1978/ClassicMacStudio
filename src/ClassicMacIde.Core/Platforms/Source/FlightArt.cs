using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The starting art of Thistle Raid: a colour set (16 x 8 ground diamonds, 16 x 16 buildings) and a separate 1-bit set
/// for the Hercules and compact Macintosh screens (32 x 16 and 32 x 32, its own shading and outlines, not a conversion of
/// the colour art). Both are sprite datasets the Sprites editor changes afterwards.
/// </summary>
internal static class FlightArt
{
    /// <summary>The sprites of both sets in export order; the game's <c>ART_</c> constants follow it.</summary>
    internal static readonly string[] Names =
    [
        "water", "water2", "road", "runway", "field", "crater", "bridge", "forest", "house", "depot", "hangar", "gun", "truck",
        "plane", "plane_bank", "shadow", "bomb", "round", "flak", "boom",
    ];

    private const int Flats = 7;

    internal static (int Width, int Height) Size(string name, bool mono)
    {
        var index = Array.IndexOf(Names, name);
        var (w, h) = name is "plane" or "plane_bank" ? (24, 16)
            : name is "bomb" or "round" ? (8, 8)
            : name == "shadow" || index < Flats ? (16, 8)
            : (16, 16);
        return mono ? (w * 2, h * 2) : (w, h);
    }

    internal static SpriteDataset Create(bool mono, string platform)
    {
        var art = new SpriteDataset { PlatformId = platform, PaletteOverridesLegacy = true };
        if (mono)
        {
            // 0 is transparent, 1 is light, 2 is dark (drawn, so that a building hides the ground behind it).
            art.Palette.AddRange([new(255, 0, 255), new(255, 255, 255), new(0, 0, 0), new(128, 128, 128)]);
        }
        else
        {
            art.Palette.AddRange(RetroPalette.Commodore64.Colors);
        }

        foreach (var name in Names)
        {
            var (w, h) = Size(name, mono);
            var sprite = new DatasetSprite(name, w, h, mono ? "indexed-4" : "indexed-16", mono ? 4 : 16);
            var pen = new Pen(sprite.AddFrame(), mono);
            if (mono) DrawMono(pen, name); else DrawColour(pen, name);
            art.Sprites.Add(sprite);
        }

        return art;
    }

    private sealed class Pen(IndexedBitmap image, bool mono)
    {
        public int W => image.Width;
        public int H => image.Height;

        public void Dot(int x, int y, int color)
        {
            if (x >= 0 && y >= 0 && x < image.Width && y < image.Height) image.Set(x, y, color);
        }

        public void Box(int x, int y, int w, int h, int color)
        {
            for (var j = y; j < y + h; j++)
            for (var i = x; i < x + w; i++)
                Dot(i, j, color);
        }

        public void Line(int x0, int y0, int x1, int y1, int color, int thick = 1)
        {
            var steps = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
            for (var s = 0; s <= steps; s++)
                Box(x0 + (x1 - x0) * s / steps, y0 + (y1 - y0) * s / steps, thick, thick, color);
        }

        /// <summary>The ground diamond that fills the bottom of the sprite; <paramref name="paint"/> gets each pixel.</summary>
        public void Ground(Func<int, int, int> paint)
        {
            var half = mono ? 8 : 4;
            var top = image.Height - half * 2;
            for (var row = 0; row < half * 2; row++)
            {
                var width = (row < half ? row + 1 : half * 2 - row) * 4;
                for (var x = image.Width / 2 - width / 2; x < image.Width / 2 + width / 2; x++)
                    Dot(x, top + row, paint(x, row));
            }
        }

        /// <summary>A filled convex shape.</summary>
        public void Fill(int color, params (int X, int Y)[] points)
        {
            for (var y = 0; y < image.Height; y++)
            {
                double left = double.MaxValue, right = double.MinValue;
                for (var i = 0; i < points.Length; i++)
                {
                    var (ax, ay) = points[i];
                    var (bx, by) = points[(i + 1) % points.Length];
                    if (y < Math.Min(ay, by) || y > Math.Max(ay, by)) continue;
                    if (ay == by)
                    {
                        left = Math.Min(left, Math.Min(ax, bx));
                        right = Math.Max(right, Math.Max(ax, bx));
                        continue;
                    }

                    var x = ax + (bx - ax) * (y - ay) / (double)(by - ay);
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }

                for (var x = (int)Math.Round(left); left <= right && x <= (int)Math.Round(right); x++) Dot(x, y, color);
            }
        }

        public void Outline(int color, params (int X, int Y)[] points)
        {
            for (var i = 0; i < points.Length; i++)
                Line(points[i].X, points[i].Y, points[(i + 1) % points.Length].X, points[(i + 1) % points.Length].Y, color);
        }
    }

    private static void DrawColour(Pen p, string name)
    {
        const int White = 1, Red = 2, Cyan = 3, Green = 5, Blue = 6, Yellow = 7, Orange = 8, Brown = 9, Dark = 11, Grey = 12, Light = 13, Silver = 15;
        switch (name)
        {
            case "water": p.Ground((x, y) => (x + y * 3) % 11 < 2 ? Cyan : Blue); break;
            case "water2": p.Ground((x, y) => (x + y * 3 + 5) % 11 < 2 ? Cyan : Blue); break;
            case "road": p.Ground((x, y) => Math.Abs(x - 2 * (7 - y) - 1) < 3 ? Silver : Grey); break;
            case "runway": p.Ground((x, y) => y is 3 or 4 && x % 6 < 3 ? White : Dark); break;
            case "field": p.Ground((x, y) => (x + 2 * y) % 6 < 3 ? Yellow : Orange); break;
            case "crater": p.Ground((x, y) => Math.Abs(x - 8) + 2 * Math.Abs(y - 4) < 5 ? Dark : Brown); break;
            case "bridge": p.Ground((x, y) => y is 1 or 6 ? Silver : (x + 2 * y) % 4 == 0 ? Dark : Orange); break;
            case "forest":
                p.Fill(Dark, (4, 4), (8, 13), (1, 13));
                p.Fill(Light, (4, 3), (6, 11), (2, 11));
                p.Fill(Dark, (11, 6), (15, 15), (7, 15));
                p.Fill(Light, (11, 5), (13, 13), (9, 13));
                break;
            case "house":
                p.Fill(Silver, (2, 9), (8, 12), (8, 15), (2, 12));
                p.Fill(White, (8, 12), (14, 9), (14, 12), (8, 15));
                p.Fill(Red, (2, 9), (8, 3), (14, 9), (8, 12));
                p.Line(8, 3, 8, 11, Orange);
                break;
            case "depot":
                for (var tank = 0; tank < 2; tank++)
                {
                    var (x, y) = tank == 0 ? (2, 5) : (8, 8);
                    p.Box(x, y + 1, 6, 6, Silver);
                    p.Box(x + 1, y, 4, 1, White);
                    p.Box(x + 1, y + 7, 4, 1, Grey);
                    p.Box(x, y + 3, 6, 1, Red);
                    p.Box(x + 4, y + 1, 2, 6, Grey);
                }
                break;
            case "hangar":
                p.Fill(Grey, (1, 10), (8, 13), (8, 15), (1, 13));
                p.Fill(Dark, (8, 13), (15, 9), (15, 12), (8, 15));
                p.Fill(Silver, (1, 10), (8, 4), (15, 9), (8, 13));
                p.Line(3, 9, 10, 12, White);
                p.Line(6, 7, 12, 11, White);
                break;
            case "gun":
                p.Fill(Brown, (3, 12), (8, 9), (13, 12), (8, 15));
                p.Box(6, 9, 5, 4, Dark);
                p.Line(8, 9, 12, 3, Silver);
                p.Line(10, 10, 14, 4, Silver);
                break;
            case "truck":
                p.Fill(Brown, (3, 11), (9, 8), (12, 10), (6, 13));
                p.Fill(Orange, (3, 11), (6, 13), (6, 15), (3, 13));
                p.Box(9, 9, 4, 3, Red);
                p.Dot(6, 15, Dark);
                p.Dot(11, 13, Dark);
                break;
            case "plane":
            case "plane_bank":
                var lean = name == "plane_bank" ? 2 : 0;
                p.Line(4, 12, 19, 4, Silver, 2);                    // fuselage, nose up and to the right
                p.Fill(Yellow, (6, 4 + lean), (10, 3 + lean), (19, 12 - lean), (15, 13 - lean));    // wing across it
                p.Line(7, 4 + lean, 17, 12 - lean, Orange);
                p.Fill(Red, (2, 9), (5, 9), (8, 14), (5, 14));      // tailplane
                p.Line(4, 12, 3, 8, Red, 2);
                p.Box(19, 3, 2, 3, White);
                p.Line(20, 1, 22, 7, Grey);                          // propeller
                p.Box(13, 7, 2, 2, Cyan);
                break;
            case "shadow":
                p.Line(3, 6, 12, 1, Dark);
                p.Line(4, 2, 11, 6, Dark);
                break;
            case "bomb":
                p.Box(2, 3, 4, 3, Dark);
                p.Dot(6, 2, Red);
                p.Dot(1, 5, Silver);
                break;
            case "round":
                p.Line(2, 5, 5, 3, Yellow);
                p.Dot(6, 2, White);
                break;
            case "flak":
                p.Box(5, 4, 6, 8, Grey);
                p.Box(3, 6, 10, 4, Dark);
                p.Dot(2, 3, Dark); p.Dot(13, 4, Dark); p.Dot(4, 13, Grey); p.Dot(12, 12, Grey);
                p.Box(7, 7, 2, 2, Yellow);
                break;
            case "boom":
                p.Fill(Red, (8, 1), (15, 8), (8, 15), (1, 8));
                p.Fill(Orange, (8, 4), (12, 8), (8, 12), (4, 8));
                p.Box(7, 7, 3, 3, Yellow);
                p.Dot(2, 3, Orange); p.Dot(13, 2, Yellow); p.Dot(3, 13, Yellow); p.Dot(13, 13, Orange);
                break;
            default:
                p.Ground((_, _) => Green);
                break;
        }
    }

    private static void DrawMono(Pen p, string name)
    {
        const int Light = 1, Dark = 2;
        switch (name)
        {
            case "water":
            case "water2":
                var shift = name == "water2" ? 6 : 0;
                p.Ground((x, y) => y % 4 == 1 && (x + y * 3 + shift) % 12 < 5 ? Light : y % 4 == 2 && (x + y * 3 + shift) % 12 is 5 or 6 ? Light : Dark);
                break;
            case "road":
                p.Ground((x, y) =>
                {
                    var across = x - 2 * (15 - y) - 1;
                    return Math.Abs(across) is 4 or 5 ? Light : across == 0 && y % 4 < 2 ? Light : Dark;
                });
                break;
            case "runway": p.Ground((x, y) => y is 7 or 8 ? (x % 8 < 4 ? Dark : Light) : (x + y) % 2 == 0 ? Light : Dark); break;
            case "field": p.Ground((x, y) => y % 3 == 1 && (x + y) % 4 == 0 ? Light : Dark); break;
            case "crater": p.Ground((x, y) => Math.Abs(x - 16) / 2 + Math.Abs(y - 8) is 5 or 6 || (x * 7 + y * 11) % 29 == 0 ? Light : Dark); break;
            case "bridge": p.Ground((x, y) => y is 2 or 13 || (x + 2 * y) % 6 == 0 ? Light : Dark); break;
            case "forest":
                foreach (var (cx, top, bottom) in new[] { (9, 4, 24), (22, 9, 31) })
                {
                    p.Fill(Dark, (cx, top), (cx + 8, bottom), (cx - 8, bottom));
                    p.Outline(Light, (cx, top), (cx + 8, bottom), (cx - 8, bottom));
                    for (var y = top + 6; y < bottom; y += 4)
                        p.Line(cx - (y - top) * 4 / (bottom - top), y, cx, y - 3, Light);
                    p.Box(cx - 1, bottom, 3, 2, Light);
                }
                break;
            case "house":
                p.Fill(Dark, (4, 18), (16, 24), (16, 31), (4, 25));
                p.Outline(Light, (4, 18), (16, 24), (16, 31), (4, 25));
                p.Fill(Light, (16, 24), (28, 18), (28, 25), (16, 31));
                p.Box(20, 24, 3, 4, Dark);
                p.Fill(Dark, (4, 18), (16, 6), (28, 18), (16, 24));
                p.Outline(Light, (4, 18), (16, 6), (28, 18), (16, 24));
                for (var k = 1; k < 4; k++) p.Line(4 + k * 3, 18 - k * 3, 16 + k * 3, 24 - k * 3, Light);
                break;
            case "depot":
                foreach (var (x, y) in new[] { (3, 9), (16, 15) })
                {
                    p.Box(x, y + 2, 12, 12, Dark);
                    p.Outline(Light, (x, y + 2), (x + 2, y), (x + 9, y), (x + 11, y + 2), (x + 11, y + 13), (x + 9, y + 15), (x + 2, y + 15), (x, y + 13));
                    p.Line(x, y + 6, x + 11, y + 6, Light);
                    p.Line(x, y + 9, x + 11, y + 9, Light);
                    p.Box(x + 8, y + 2, 2, 12, Light);
                }
                break;
            case "hangar":
                p.Fill(Dark, (2, 20), (16, 27), (16, 31), (2, 25));
                p.Outline(Light, (2, 20), (16, 27), (16, 31), (2, 25));
                p.Fill(Dark, (16, 27), (30, 19), (30, 24), (16, 31));
                p.Outline(Light, (16, 27), (30, 19), (30, 24), (16, 31));
                p.Fill(Light, (2, 20), (16, 7), (30, 19), (16, 27));
                for (var k = 0; k < 4; k++) p.Line(5 + k * 4, 18 - k * 3, 18 + k * 4, 25 - k * 3, Dark);
                p.Box(5, 24, 5, 5, Light);
                break;
            case "gun":
                p.Fill(Dark, (5, 24), (16, 18), (27, 24), (16, 31));
                p.Outline(Light, (5, 24), (16, 18), (27, 24), (16, 31));
                p.Box(12, 19, 9, 7, Light);
                p.Box(15, 21, 3, 3, Dark);
                p.Line(15, 19, 23, 5, Light, 2);
                p.Line(20, 21, 28, 8, Light, 2);
                break;
            case "truck":
                p.Fill(Light, (6, 21), (18, 15), (24, 19), (12, 25));
                p.Line(9, 21, 18, 17, Dark);
                p.Line(11, 23, 21, 18, Dark);
                p.Fill(Dark, (6, 21), (12, 25), (12, 30), (6, 26));
                p.Outline(Light, (6, 21), (12, 25), (12, 30), (6, 26));
                p.Box(19, 17, 7, 6, Dark);
                p.Outline(Light, (19, 17), (25, 17), (25, 22), (19, 22));
                p.Box(12, 29, 3, 3, Light);
                p.Box(22, 25, 3, 3, Light);
                break;
            case "plane":
            case "plane_bank":
                var lean = name == "plane_bank" ? 4 : 0;
                p.Line(8, 24, 37, 9, Light, 4);
                p.Fill(Light, (12, 7 + lean), (20, 5 + lean), (38, 24 - lean), (30, 27 - lean));
                p.Line(15, 8 + lean, 33, 24 - lean, Dark);
                p.Line(18, 7 + lean, 35, 23 - lean, Dark);
                p.Fill(Light, (3, 18), (10, 18), (17, 29), (10, 29));
                p.Line(8, 23, 5, 14, Light, 3);
                p.Line(40, 2, 44, 16, Light);
                p.Box(37, 7, 4, 6, Light);
                p.Box(27, 13, 4, 3, Dark);
                break;
            case "shadow":
                for (var i = 0; i < 20; i += 2)
                {
                    p.Dot(6 + i, 13 - i / 2, Light);
                    p.Dot(8 + i, 4 + i / 2, Light);
                }
                break;
            case "bomb":
                p.Box(4, 6, 8, 5, Light);
                p.Box(5, 5, 6, 7, Light);
                p.Line(11, 5, 14, 2, Light, 2);
                p.Line(2, 11, 4, 9, Light);
                break;
            case "round":
                p.Line(3, 11, 11, 6, Light, 2);
                p.Box(12, 4, 2, 2, Light);
                break;
            case "flak":
                foreach (var (x, y, r) in new[] { (16, 16, 8), (8, 11, 4), (24, 12, 4), (11, 23, 4), (23, 22, 5) })
                    for (var j = -r; j <= r; j++)
                    for (var i = -r; i <= r; i++)
                        if (i * i + j * j <= r * r) p.Dot(x + i, y + j, (i + j & 1) == 0 ? Light : Dark);
                break;
            case "boom":
                for (var k = 0; k < 8; k++)
                {
                    var (dx, dy) = new[] { (15, 0), (11, 11), (0, 15), (-11, 11), (-15, 0), (-11, -11), (0, -15), (11, -11) }[k];
                    p.Line(16, 16, 16 + dx, 16 + dy, Light, 2);
                }
                p.Fill(Light, (16, 8), (24, 16), (16, 24), (8, 16));
                p.Fill(Dark, (16, 13), (19, 16), (16, 19), (13, 16));
                break;
        }
    }
}
