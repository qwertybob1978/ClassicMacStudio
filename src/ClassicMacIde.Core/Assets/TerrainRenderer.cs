namespace ClassicMacIde.Core.Assets;

/// <summary>A camera on a terrain: position in cells (8.8 fixed point), angle in 1024ths, eye height and horizon row.</summary>
public readonly record struct TerrainCamera(ushort X, ushort Y, int Angle, int Eye, int Horizon);

/// <summary>The game's column renderer (retro_terrain.c) in C#, for the Terrain editor's 3D view. The same arithmetic
/// gives the same frame; a test compares them.</summary>
public static class TerrainRenderer
{
    public const int Sky = 208;

    public static byte[] Render(TerrainDocument map, byte[] surface, TerrainCamera camera, int width, int height, int distance = 112, int? scale = null)
    {
        var rows = height;
        var vertical = scale ?? height * 3 / 20;
        var pixels = new byte[width * height];
        for (var x = 0; x < width; x++)
        {
            int k = 2 * x + 1 - width, size = Math.Abs(k), a = 0;
            while (a < 128 && (long)TerrainMath.Sin(a) * 256 * width < (long)TerrainMath.Cos(a) * 148 * size) { a++; }
            var offset = k < 0 ? -a : a;
            var stretch = 65536 / TerrainMath.Cos(a);
            var ray = camera.Angle + offset;
            int dx = TerrainMath.Cos(ray) * stretch >> 8, dy = TerrainMath.Sin(ray) * stretch >> 8;
            var px = (ushort)(camera.X + dx);
            var py = (ushort)(camera.Y + dy);
            int stepX = dx, stepY = dy, z = 1, dz = 1, top = rows;
            while (z <= distance)
            {
                var at = ((py >> 8) & (map.Size - 1)) * map.Size + ((px >> 8) & (map.Size - 1));
                var h = Math.Max((int)map.Heights[at], map.WaterLevel);
                var sy = camera.Horizon + (int)((long)(camera.Eye - h) * Math.Min(32000, vertical * 256 / z) >> 8);
                if (sy < top)
                {
                    var s = surface[at];
                    var colour = (byte)(16 + ((s >> 5) - 1) * 32 + Math.Max(0, (s & 31) - (z >> 4)));
                    sy = Math.Max(sy, 0);
                    for (var y = sy; y < top; y++) { pixels[y * width + x] = colour; }
                    top = sy;
                    if (top == 0) { break; }
                }

                while (dz < 1 + (z >> 5)) { dz++; stepX += dx; stepY += dy; }
                z += dz;
                px = (ushort)(px + stepX);
                py = (ushort)(py + stepY);
            }

            for (var y = 0; y < top; y++) { pixels[y * width + x] = (byte)(Sky + Math.Clamp(31 - ((camera.Horizon - y) >> 2), 0, 31)); }
        }

        return pixels;
    }

    /// <summary>The palette of the game (256 x RGB) from eight base colours: six materials and two sky colours.</summary>
    public static byte[] Palette(IReadOnlyList<ClassicMacRgbColor> bases, int light = 100, int phase = 0)
    {
        var rgb = new byte[768];
        byte Channel(int i, int c) => i < bases.Count ? c == 0 ? bases[i].Red : c == 1 ? bases[i].Green : bases[i].Blue : (byte)128;
        for (var m = 0; m < 6; m++)
            for (var s = 0; s < 32; s++)
            {
                var shade = m == 0 && s >= 8 ? 12 + (((s + phase) & 15) < 8 ? (s + phase) & 7 : 7 - ((s + phase) & 7)) : s;
                for (var c = 0; c < 3; c++) { rgb[(16 + m * 32 + s) * 3 + c] = (byte)Math.Min(255, (long)Channel(m, c) * (72 + shade * 9) * light / 25600); }
            }

        for (var s = 0; s < 32; s++)
            for (var c = 0; c < 3; c++) { rgb[(Sky + s) * 3 + c] = (byte)((Channel(6, c) * (31 - s) + Channel(7, c) * s) / 31 * light / 100); }
        return rgb;
    }
}
