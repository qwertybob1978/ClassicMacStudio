
namespace ClassicMacIde.Core.Assets;

public readonly record struct GeneratorObject(string Type, int X, int Y);
public sealed record GeneratedLevel(int Width, int Height, byte[] Tiles, IReadOnlyList<GeneratorObject> Objects, int Start, int Seed, bool Failed)
{
    public TileMap ToTileMap()
    {
        var map = new TileMap(Width, Height);
        for (var i = 0; i < Tiles.Length; i++) map.Set(i % Width, i / Width, Tiles[i]);
        return map;
    }

    public int? DistanceToStairs(GeneratorTiles roles)
    {
        if (Start < 0) return null;
        var distances = Enumerable.Repeat(-1, Tiles.Length).ToArray();
        var queue = new Queue<int>();
        distances[Start] = 0;
        queue.Enqueue(Start);
        while (queue.TryDequeue(out var i))
        {
            if (Tiles[i] == roles.Stairs) return distances[i];
            foreach (var next in new[] { i % Width > 0 ? i - 1 : -1, i % Width + 1 < Width ? i + 1 : -1,
                         i >= Width ? i - Width : -1, i + Width < Tiles.Length ? i + Width : -1 })
            {
                if (next < 0 || distances[next] >= 0 || (Tiles[next] != roles.Floor && Tiles[next] != roles.Door && Tiles[next] != roles.Stairs)) continue;
                distances[next] = distances[i] + 1;
                queue.Enqueue(next);
            }
        }
        return null;
    }
}

public static class LevelGenerator
{
    private const int TileMask = 31;
    private const int Mark = 128;

    public static int Next(int seed) => (seed * 25173 + 13849) & 65535;

    public static GeneratedLevel Generate(GeneratorDocument document, int seed, Action<int, byte[]>? stepCompleted = null)
    {
        EditorAssetExport.RequireValid(document.Validate());
        if (seed is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(seed));
        var attempts = document.Checks.FirstOrDefault(c => c.Op == "maxAttempts")?.Attempts ?? 1;
        var state = new State(document);
        GeneratedLevel? last = null;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            last = state.Run((seed + attempt) & 65535, stepCompleted);
            if (!last.Failed) break;
        }
        return last!;
    }

    private sealed class State(GeneratorDocument document)
    {
        private readonly byte[] _cells = new byte[document.Width * document.Height];
        private readonly List<GeneratorObject> _objects = [];
        private int _seed;
        private int W => document.Width;
        private int H => document.Height;
        private byte Floor => (byte)document.Tiles.Floor;
        private byte Wall => (byte)document.Tiles.Wall;

        private int Random(int limit)
        {
            _seed = Next(_seed);
            return _seed % limit;
        }

        public GeneratedLevel Run(int seed, Action<int, byte[]>? stepCompleted)
        {
            _seed = seed;
            Array.Fill(_cells, Wall);
            _objects.Clear();
            for (var i = 0; i < document.Steps.Count; i++)
            {
                var step = document.Steps[i];
                switch (step.Op)
                {
                    case "rooms": Rooms(step); break;
                    case "corridors": Connect(step.Style == "straight", step.Doors); break;
                    case "bsp": Split(1, 1, W - 2, H - 2, step.Depth, step.MinLeaf); break;
                    case "cellular":
                        Automaton(step.Fill, step.Iterations, 511 & ~((1 << step.Birth) - 1), 511 & ~((1 << step.Survive) - 1), Wall, Floor, true);
                        break;
                    case "maze": Maze(step.Algorithm == "prim", step.Braid); break;
                    case "heightmap": Terrain(step); break;
                    case "scatter": Place(step, false); break;
                    case "objects": Place(step, true); break;
                    case "life":
                        GeneratorDocument.TryLifeMasks(step.Rule, out var birth, out var survive);
                        Automaton(step.Fill, step.Generations, birth, survive, Floor, Wall, false);
                        break;
                }
                stepCompleted?.Invoke(i, (byte[])_cells.Clone());
            }

            var passed = true;
            foreach (var check in document.Checks)
            {
                switch (check.Op)
                {
                    case "connected": passed &= Connect(false, false); break;
                }
            }
            // Repairs can change paths or floor density. Check the final output.
            foreach (var check in document.Checks)
            {
                if (check.Op == "reachable") passed &= Reachable(check.From, check.To);
                if (check.Op == "minFloor") passed &= _cells.Count(v => v == Floor) * 100 >= _cells.Length * check.Percent;
            }
            return new(W, H, (byte[])_cells.Clone(), _objects.ToArray(), Find("start"), seed, !passed);
        }

        private int Neighbor(int i, int direction, int distance = 1) => direction switch
        {
            0 => i >= W * distance ? i - W * distance : -1,
            1 => i % W + distance < W ? i + distance : -1,
            2 => i + W * distance < _cells.Length ? i + W * distance : -1,
            _ => i % W >= distance ? i - distance : -1,
        };

        private bool Open(int i) => i >= 0 && (_cells[i] & TileMask) is var tile &&
            (tile == Floor || tile == document.Tiles.Door || tile == document.Tiles.Stairs);

        private int Role(string role) => document.Tiles.Ids()[Array.IndexOf(GeneratorTiles.Names, role)];

        private int Find(string role)
        {
            var id = role == "start" ? -1 : Role(role);
            for (var i = 0; i < _cells.Length; i++)
                if (id < 0 ? Open(i) : (_cells[i] & TileMask) == id) return i;
            return -1;
        }

        private void Rooms(GeneratorStep s)
        {
            var placed = 0;
            for (var i = 0; i < s.Attempts && placed < s.Count; i++)
            {
                var w = s.MinSize + Random(s.MaxSize - s.MinSize + 1);
                var h = s.MinSize + Random(s.MaxSize - s.MinSize + 1);
                if (w > W - 2 || h > H - 2) continue;
                var x = 1 + Random(W - w - 1);
                var y = 1 + Random(H - h - 1);
                var clear = true;
                for (var row = y - 1; row <= y + h && clear; row++)
                for (var col = x - 1; col <= x + w; col++)
                    if (Open(row * W + col)) { clear = false; break; }
                if (!clear) continue;
                Rectangle(x, y, w, h);
                placed++;
            }
        }

        private void Rectangle(int x, int y, int w, int h)
        {
            for (var row = y; row < y + h; row++) Array.Fill(_cells, Floor, row * W + x, w);
        }

        private void Split(int x, int y, int w, int h, int depth, int leaf)
        {
            var horizontal = w >= h;
            var size = horizontal ? w : h;
            if (depth == 0 || size < leaf * 2)
            {
                Rectangle(x + 1, y + 1, w - 2, h - 2);
                return;
            }
            var cut = leaf + Random(size - 2 * leaf + 1);
            if (horizontal)
            {
                Split(x, y, cut, h, depth - 1, leaf);
                Split(x + cut, y, w - cut, h, depth - 1, leaf);
            }
            else
            {
                Split(x, y, w, cut, depth - 1, leaf);
                Split(x, y + cut, w, h - cut, depth - 1, leaf);
            }
        }

        private void MarkRegion(int start)
        {
            if (start < 0) return;
            _cells[start] |= Mark;
            bool changed;
            do
            {
                changed = false;
                for (var i = 0; i < _cells.Length; i++) MarkNeighbor(i);
                for (var i = _cells.Length - 1; i >= 0; i--) MarkNeighbor(i);
            } while (changed);

            void MarkNeighbor(int i)
            {
                if (!Open(i) || (_cells[i] & Mark) != 0) return;
                for (var d = 0; d < 4; d++)
                {
                    var n = Neighbor(i, d);
                    if (n < 0 || (_cells[n] & Mark) == 0) continue;
                    _cells[i] |= Mark;
                    changed = true;
                    break;
                }
            }
        }

        private void ClearMarks()
        {
            for (var i = 0; i < _cells.Length; i++) _cells[i] &= TileMask;
        }

        private bool Connect(bool straight, bool doors)
        {
            var start = Find("start");
            if (start < 0) return false;
            while (true)
            {
                MarkRegion(start);
                var disconnected = -1;
                for (var i = 0; i < _cells.Length; i++)
                    if (Open(i) && (_cells[i] & Mark) == 0) { disconnected = i; break; }
                ClearMarks();
                if (disconnected < 0) return true;
                Carve(start, disconnected, straight, doors);
            }
        }

        private void Carve(int from, int to, bool straight, bool doors)
        {
            var x = from % W;
            var y = from / W;
            var tx = to % W;
            var ty = to / W;
            var dx = Math.Abs(tx - x);
            var dy = Math.Abs(ty - y);
            var error = dx - dy;
            while (x != tx || y != ty)
            {
                var next = error * 2;
                if (x != tx && (!straight || y == ty || next > -dy))
                {
                    x += Math.Sign(tx - x);
                    error -= dy;
                }
                else
                {
                    y += Math.Sign(ty - y);
                    error += dx;
                }
                var i = y * W + x;
                if (Open(i)) continue;
                _cells[i] = doors ? (byte)document.Tiles.Door : Floor;
                doors = false;
            }
        }

        private bool Reachable(string from, string to)
        {
            var start = Find(from);
            var target = to == "start" ? -1 : Role(to);
            MarkRegion(start);
            var found = to == "start" ? Find("start") is var i && i >= 0 && (_cells[i] & Mark) != 0 :
                _cells.Any(cell => (cell & Mark) != 0 && (cell & TileMask) == target);
            ClearMarks();
            return found;
        }

        private void Automaton(int fill, int iterations, int birth, int survive, byte alive, byte dead, bool edgesAlive)
        {
            for (var i = 0; i < _cells.Length; i++)
                _cells[i] = Random(100) < fill || (edgesAlive && Border(i)) ? alive : dead;
            for (var generation = 0; generation < iterations; generation++)
            {
                for (var i = 0; i < _cells.Length; i++)
                {
                    var neighbors = 0;
                    var x = i % W;
                    var y = i / W;
                    for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var outside = x + dx < 0 || x + dx >= W || y + dy < 0 || y + dy >= H;
                        if (outside ? edgesAlive : (_cells[(y + dy) * W + x + dx] & TileMask) == alive) neighbors++;
                    }
                    var mask = (_cells[i] & TileMask) == alive ? survive : birth;
                    if ((mask & (1 << neighbors)) != 0 || (edgesAlive && Border(i))) _cells[i] |= Mark;
                }
                for (var i = 0; i < _cells.Length; i++) _cells[i] = (_cells[i] & Mark) != 0 ? alive : dead;
            }
        }

        private bool Border(int i) => i < W || i >= _cells.Length - W || i % W == 0 || i % W == W - 1;
        private int MazeNeighbor(int i, int direction)
        {
            var candidate = Neighbor(i, direction, 2);
            return candidate >= 0 && !Border(candidate) && _cells[candidate] == Wall ? candidate : -1;
        }

        private void Maze(bool prim, int braid)
        {
            Array.Fill(_cells, Wall);
            var current = W + 1;
            _cells[current] = (byte)(Floor | Mark);
            while (true)
            {
                Span<int> directions = [0, 0, 0, 0];
                var count = Choices(current, directions);
                if (count == 0)
                {
                    if (prim)
                    {
                        var begin = Random(_cells.Length);
                        for (var j = 0; j < _cells.Length; j++)
                        {
                            current = (begin + j) % _cells.Length;
                            if ((_cells[current] & Mark) == 0) continue;
                            count = Choices(current, directions);
                            if (count > 0) break;
                        }
                        if (count == 0) break;
                    }
                    else
                    {
                        if (current == W + 1) break;
                        current = Neighbor(current, (_cells[current] >> 5) & 3, 2);
                        continue;
                    }
                }
                var d = directions[Random(count)];
                var next = MazeNeighbor(current, d);
                _cells[Neighbor(current, d)] = Floor;
                _cells[next] = (byte)(Floor | Mark | (((d + 2) & 3) << 5));
                current = next;
            }
            ClearMarks();
            for (var y = 1; y < H - 1; y += 2)
            for (var x = 1; x < W - 1; x += 2)
            {
                var i = y * W + x;
                var openings = 0;
                for (var d = 0; d < 4; d++) if (Open(Neighbor(i, d))) openings++;
                if (openings != 1 || Random(100) >= braid) continue;
                for (var d = 0; d < 4; d++)
                {
                    var far = Neighbor(i, d, 2);
                    var near = Neighbor(i, d);
                    if (Open(far) && !Open(near)) { _cells[near] = Floor; break; }
                }
            }

            int Choices(int index, Span<int> result)
            {
                var n = 0;
                for (var d = 0; d < 4; d++) if (MazeNeighbor(index, d) >= 0) result[n++] = d;
                return n;
            }
        }

        private void Terrain(GeneratorStep s)
        {
            Span<int> salts = [0, 0, 0, 0];
            for (var k = 0; k < s.Octaves; k++) salts[k] = Random(65536);
            for (var i = 0; i < _cells.Length; i++)
            {
                var value = 0;
                var weights = 0;
                for (var k = 0; k < s.Octaves; k++)
                {
                    var scale = Math.Max(1, s.Scale >> k);
                    var x = i % W;
                    var y = i / W;
                    var gx = x / scale;
                    var gy = y / scale;
                    var top = Blend(Noise(gx, gy, salts[k]), Noise(gx + 1, gy, salts[k]), x % scale, scale);
                    var bottom = Blend(Noise(gx, gy + 1, salts[k]), Noise(gx + 1, gy + 1, salts[k]), x % scale, scale);
                    var weight = 8 >> k;
                    value += Blend(top, bottom, y % scale, scale) * weight;
                    weights += weight;
                }
                value /= weights;
                _cells[i] = value < s.Thresholds[0] ? (byte)document.Tiles.Water : value < s.Thresholds[1] ? Floor : (byte)document.Tiles.Hill;
            }
            static int Noise(int x, int y, int salt) => Next(Next((salt + x * 257 + y * 911) & 65535)) >> 8;
            static int Blend(int a, int b, int n, int d) => (a * (d - n) + b * n) / d;
        }

        private int Distance(int a, int b) => Math.Abs(a % W - b % W) + Math.Abs(a / W - b / W);

        private void Place(GeneratorStep s, bool objects)
        {
            var tile = Role(s.Where);
            var start = Find("start");
            for (var count = 0; count < s.Count; count++)
            {
                var offset = !objects && s.FarFromStart ? 0 : Random(_cells.Length);
                var best = -1;
                var bestDistance = -1;
                for (var j = 0; j < _cells.Length; j++)
                {
                    var i = (j + offset) % _cells.Length;
                    if (_cells[i] != tile || i == start) continue;
                    var distance = start < 0 ? 0 : Distance(i, start);
                    if (objects && (distance < s.MinDistance || _objects.Any(o =>
                        o.Y * W + o.X == i || Distance(i, o.Y * W + o.X) < s.MinDistance))) continue;
                    if (distance <= bestDistance) continue;
                    best = i;
                    bestDistance = distance;
                    if (objects || !s.FarFromStart) break;
                }
                if (best < 0) break;
                if (objects) _objects.Add(new(s.Type, best % W, best / W));
                else _cells[best] = (byte)(s.Tile | Mark);
            }
            ClearMarks();
        }
    }
}
