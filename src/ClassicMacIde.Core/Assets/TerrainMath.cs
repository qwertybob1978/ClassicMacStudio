namespace ClassicMacIde.Core.Assets;

/// <summary>The terrain's integer algorithms: the bump-mapped bake, the generators and the brushes. No floating point
/// decides a byte of a map, so the same seed gives the same landscape everywhere.</summary>
public static class TerrainMath
{
    private static readonly int[] Quarter = Enumerable.Range(0, 257).Select(i => (int)Math.Round(256 * Math.Sin(i * Math.PI / 512))).ToArray();

    /// <summary>Sine of an angle in 1024ths of a turn, 256 = 1.0 (the table of retro_terrain.c).</summary>
    public static int Sin(int angle)
    {
        int a = angle & 1023, q = a >> 8, i = a & 255;
        if ((q & 1) != 0) { i = 256 - i; }
        return (q & 2) != 0 ? -Quarter[i] : Quarter[i];
    }

    public static int Cos(int angle) => Sin(angle + 256);

    /// <summary>The 16-bit generator of .cmgen recipes.</summary>
    public struct Random(int seed)
    {
        private int _state = seed & 0xFFFF;

        public int Next()
        {
            _state = (_state * 25173 + 13849) & 0xFFFF;
            return _state >> 4;
        }

        public int Range(int low, int high) => low + Next() % (high - low + 1);
    }

    private static readonly int[] Ripple = [8, 9, 11, 13, 15, 17, 19, 21, 23, 21, 19, 17, 15, 13, 11, 9];

    private static int[] NoiseTable()
    {
        var random = new Random(1234);
        return Enumerable.Range(0, 256).Select(_ => (random.Next() & 7) - 4).ToArray();
    }

    private static readonly int[] Noise = NoiseTable();

    public static int Height(TerrainDocument map, int x, int y) => map.Heights[(y & (map.Size - 1)) * map.Size + (x & (map.Size - 1))];

    /// <summary>The material of a cell: the painted one, else by height and slope.</summary>
    public static int Material(TerrainDocument map, int x, int y)
    {
        var painted = map.Materials[(y & (map.Size - 1)) * map.Size + (x & (map.Size - 1))];
        if (painted != 0) { return painted; }
        var h = Height(map, x, y);
        var slope = Math.Max(Math.Abs(Height(map, x + 1, y) - Height(map, x - 1, y)), Math.Abs(Height(map, x, y + 1) - Height(map, x, y - 1)));
        if (h < map.WaterLevel) { return 1; }
        if (h < map.WaterLevel + map.Rules.SandBand) { return 2; }
        if (h >= map.SnowLine) { return 6; }
        return slope >= map.Rules.RockMinSlope ? 5 : slope <= map.Rules.GrassMaxSlope ? 4 : 3;
    }

    /// <summary>surface = material &lt;&lt; 5 | shade for every cell: the lighting comes from the slope (bump mapping).</summary>
    public static byte[] Bake(TerrainDocument map)
    {
        int angle = map.Light.Angle * 1024 / 360, elevation = map.Light.Elevation * 1024 / 360;
        int lx = (Cos(angle) * Cos(elevation) * 64) >> 16, ly = (Sin(angle) * Cos(elevation) * 64) >> 16;
        var surface = new byte[map.Size * map.Size];
        for (var y = 0; y < map.Size; y++)
        {
            for (var x = 0; x < map.Size; x++)
            {
                var material = Material(map, x, y);
                int shade;
                if (material == 1) { shade = Ripple[(x + y) & 15]; }
                else
                {
                    var gx = Height(map, x + 1, y) - Height(map, x - 1, y);
                    var gy = Height(map, x, y + 1) - Height(map, x, y - 1);
                    var dot = (lx * gx + ly * gy) >> 6;
                    shade = Math.Clamp(16 + dot * 2 + map.Light.Ambient + ((Noise[(x * 7 + y * 13) & 255] * map.Light.BumpNoise) >> 2), 0, 31);
                }

                surface[y * map.Size + x] = (byte)(material << 5 | shade);
            }
        }

        return surface;
    }

    // ---- generators ----
    /// <summary>Diamond-square noise, wrapping at the edges; heights stretched to low..high.</summary>
    public static byte[] Fractal(int size, int seed, int roughness, int low, int high)
    {
        var random = new Random(seed);
        var value = new int[size * size];
        int At(int x, int y) => value[(y & (size - 1)) * size + (x & (size - 1))];
        void Set(int x, int y, int v) => value[(y & (size - 1)) * size + (x & (size - 1))] = v;
        var range = 4096;
        for (var step = size / 2; step >= 1; step /= 2)
        {
            for (var y = step; y < size; y += step * 2)
                for (var x = step; x < size; x += step * 2)
                    Set(x, y, (At(x - step, y - step) + At(x + step, y - step) + At(x - step, y + step) + At(x + step, y + step)) / 4 + random.Range(-range, range));
            for (var y = 0; y < size; y += step)
                for (var x = (y / step % 2 == 0) ? step : 0; x < size; x += step * 2)
                    Set(x, y, (At(x - step, y) + At(x + step, y) + At(x, y - step) + At(x, y + step)) / 4 + random.Range(-range, range));
            range = range * Math.Clamp(roughness, 20, 90) / 100;
        }

        int min = value.Min(), max = value.Max();
        return value.Select(v => (byte)(low + (long)(v - min) * (high - low) / Math.Max(1, max - min))).ToArray();
    }

    /// <summary>Carves a winding channel between two cells, banks rising away from it.</summary>
    public static void River(TerrainDocument map, int x0, int y0, int x1, int y1, int width, int bed, int seed)
    {
        var random = new Random(seed);
        int steps = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0))), bend = 0;
        var reach = width * 3;
        for (var i = 0; i <= steps; i++)
        {
            if (i % 6 == 0) { bend = random.Range(-3, 3); }
            var along = x0 == x1 || Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            var x = x0 + (x1 - x0) * i / steps + (along ? bend : 0);
            var y = y0 + (y1 - y0) * i / steps + (along ? 0 : bend);
            for (var dy = -reach; dy <= reach; dy++)
                for (var dx = -reach; dx <= reach; dx++)
                {
                    var d = Math.Max(Math.Abs(dx), Math.Abs(dy)) + Math.Min(Math.Abs(dx), Math.Abs(dy)) / 2;
                    var limit = bed + Math.Max(0, d - width) * 4;
                    var at = ((y + dy) & (map.Size - 1)) * map.Size + ((x + dx) & (map.Size - 1));
                    if (d <= reach && map.Heights[at] > limit) { map.Heights[at] = (byte)Math.Min(255, limit); }
                }
        }
    }

    /// <summary>Thermal erosion: material slides from a cell to its lowest neighbour where the drop exceeds the talus.</summary>
    public static void Erode(TerrainDocument map, int passes, int talus = 4)
    {
        for (var pass = 0; pass < passes; pass++)
        {
            var next = (byte[])map.Heights.Clone();
            for (var y = 0; y < map.Size; y++)
                for (var x = 0; x < map.Size; x++)
                {
                    int h = Height(map, x, y), lowest = h, at = 0;
                    foreach (var (dx, dy) in Neighbours)
                    {
                        var n = Height(map, x + dx, y + dy);
                        if (n < lowest) { (lowest, at) = (n, ((y + dy) & (map.Size - 1)) * map.Size + ((x + dx) & (map.Size - 1))); }
                    }

                    var move = (h - lowest - talus) / 2;
                    if (move <= 0) { continue; }
                    next[y * map.Size + x] = (byte)Math.Max(0, next[y * map.Size + x] - move);
                    next[at] = (byte)Math.Min(255, next[at] + move);
                }

            map.Heights = next;
        }
    }

    private static readonly (int X, int Y)[] Neighbours = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Quantises the heights to steps of equal height (plateaus).</summary>
    public static void Terraces(TerrainDocument map, int step) =>
        map.Heights = map.Heights.Select(h => (byte)Math.Min(255, (h + step / 2) / Math.Max(1, step) * Math.Max(1, step))).ToArray();

    /// <summary>A radial falloff: the land sinks below the water towards the edges of the map.</summary>
    public static void Island(TerrainDocument map)
    {
        var half = map.Size / 2;
        for (var y = 0; y < map.Size; y++)
            for (var x = 0; x < map.Size; x++)
            {
                long d = (long)(x - half) * (x - half) + (long)(y - half) * (y - half), r = (long)half * half;
                var keep = (int)Math.Max(0, 256 - d * 256 / r);
                var floor = Math.Max(0, map.WaterLevel - 10);
                var at = y * map.Size + x;
                map.Heights[at] = (byte)(floor + (map.Heights[at] - floor) * keep / 256);
            }
    }

    /// <summary>The map at another size: heights averaged, materials and objects taken from the matching cells.</summary>
    public static TerrainDocument Resample(TerrainDocument map, int size)
    {
        var result = TerrainDocument.FromJson(map.ToJson());
        result.Size = size;
        result.Heights = new byte[size * size];
        result.Materials = new byte[size * size];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                int x0 = x * map.Size / size, y0 = y * map.Size / size;
                int x1 = Math.Max(x0 + 1, (x + 1) * map.Size / size), y1 = Math.Max(y0 + 1, (y + 1) * map.Size / size);
                var sum = 0;
                for (var sy = y0; sy < y1; sy++)
                    for (var sx = x0; sx < x1; sx++) { sum += Height(map, sx, sy); }
                result.Heights[y * size + x] = (byte)(sum / ((x1 - x0) * (y1 - y0)));
                result.Materials[y * size + x] = map.Materials[y0 * map.Size + x0];
            }

        foreach (var o in result.Objects) { (o.X, o.Y) = (o.X * size / map.Size, o.Y * size / map.Size); }
        return result;
    }

    // ---- brushes ----
    public enum Brush { Raise, Lower, Flatten, Smooth, Roughen, Paint }

    /// <summary>One dab of a brush: a disc with linear falloff. value is the flatten height or the painted material.</summary>
    public static void Apply(TerrainDocument map, Brush brush, int x, int y, int radius, int strength, int value, int seed = 1)
    {
        var random = new Random(seed + x * 31 + y);
        var before = brush == Brush.Smooth ? (byte[])map.Heights.Clone() : null;
        for (var dy = -radius; dy <= radius; dy++)
            for (var dx = -radius; dx <= radius; dx++)
            {
                if (dx * dx + dy * dy > radius * radius) { continue; }
                int cx = (x + dx) & (map.Size - 1), cy = (y + dy) & (map.Size - 1), at = cy * map.Size + cx;
                if (brush == Brush.Paint) { map.Materials[at] = (byte)value; continue; }
                var d = Math.Max(Math.Abs(dx), Math.Abs(dy)) + Math.Min(Math.Abs(dx), Math.Abs(dy)) / 2;
                var amount = Math.Max(1, strength * (radius + 1 - Math.Min(d, radius)) / (radius + 1));
                int h = map.Heights[at];
                h = brush switch
                {
                    Brush.Raise => h + amount,
                    Brush.Lower => h - amount,
                    Brush.Flatten => h < value ? Math.Min(value, h + amount) : Math.Max(value, h - amount),
                    Brush.Roughen => h + random.Range(-amount, amount),
                    _ => Smoothed(before!, map.Size, cx, cy),
                };
                map.Heights[at] = (byte)Math.Clamp(h, 0, 255);
            }
    }

    private static int Smoothed(byte[] heights, int size, int x, int y)
    {
        var sum = 0;
        for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
                sum += heights[((y + dy) & (size - 1)) * size + ((x + dx) & (size - 1))];
        return (sum + 4) / 9;
    }

    /// <summary>The cells that can be walked to from the start, by the game's movement rules.</summary>
    public static bool[] Reachable(TerrainDocument map, int startX, int startY)
    {
        var seen = new bool[map.Size * map.Size];
        var queue = new Queue<(int X, int Y)>();
        seen[startY * map.Size + startX] = true;
        queue.Enqueue((startX, startY));
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = (x + dx) & (map.Size - 1), ny = (y + dy) & (map.Size - 1);
                var height = Height(map, nx, ny);
                if (seen[ny * map.Size + nx] || height < map.WaterLevel - map.WadeDepth || height - Height(map, x, y) > 14) { continue; }
                seen[ny * map.Size + nx] = true;
                queue.Enqueue((nx, ny));
            }
        }

        return seen;
    }

    /// <summary>Problems a player would hit: no start or beacon, or an object that cannot be walked to.</summary>
    public static IReadOnlyList<string> Playability(TerrainDocument map)
    {
        var start = map.Objects.FirstOrDefault(o => o.Type == "start");
        if (start is null) { return ["The map has no start."]; }
        var errors = new List<string>();
        if (map.Objects.All(o => o.Type != "extraction")) { errors.Add("The map has no extraction point."); }
        var reach = Reachable(map, start.X, start.Y);
        errors.AddRange(map.Objects.Where(o => o.Type is not "drone" && !reach[o.Y * map.Size + o.X])
            .Select(o => $"The {o.Type} at {o.X},{o.Y} cannot be reached from the start."));
        return errors;
    }
}
