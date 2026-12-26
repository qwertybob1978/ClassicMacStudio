using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>Checks that the levels shipped with the games can be completed, without a C compiler.</summary>
public sealed class LevelContentTests
{
    private static DataSet Data(string game, string file) =>
        DataSet.FromJson(PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", game + PortableGameTemplate.GraphicsSuffix)[file]);

    [Theory]
    [InlineData(PortableGameTemplate.GlassId, 5)]
    [InlineData(PortableGameTemplate.FloodplainId, 5)]
    [InlineData(PortableGameTemplate.BellrootId, 4)]
    public void EveryExpeditionMapIsDistinctAndEveryPlaceOnItCanBeReached(string game, int count)
    {
        var maps = WorkshopGameContent.Maps(game, compact: false);
        Assert.Equal(count, maps.Count);
        Assert.Equal(count, maps.Values.Select(rows => string.Concat(rows)).Distinct().Count());
        foreach (var (name, rows) in maps)
        {
            Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
            var open = new HashSet<(int X, int Y)>();
            for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
                if (rows[y][x] != '#') open.Add((x, y));
            var queue = new Queue<(int X, int Y)>([open.First()]);
            var seen = new HashSet<(int, int)> { queue.Peek() };
            while (queue.TryDequeue(out var at))
                foreach (var next in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) })
                    if (open.Contains(next) && seen.Add(next)) queue.Enqueue(next);
            Assert.True(seen.Count == open.Count, $"{name}: {open.Count - seen.Count} places are walled in");
        }
    }

    [Fact]
    public void EveryThistleValleyIsDistinctAndHoldsItsQuota()
    {
        var rules = FlightContent.ThistleData().FindTable("rules")!.Rows.ToDictionary(row => row[0], row => int.Parse(row[1]));
        var quotas = new[] { "quota_one", "quota_two", "quota_three", "quota_four" };
        var maps = Enumerable.Range(0, FlightContent.ThistleMissions).Select(FlightContent.ThistleMap).ToArray();
        Assert.Equal(quotas.Length, maps.Select(map => Convert.ToBase64String(map.Cells)).Distinct().Count());
        for (var mission = 0; mission < maps.Length; mission++)
        {
            var targets = maps[mission].Cells.Count(cell => "BDAGV".Contains((char)maps[mission].Tiles[cell].Value));
            Assert.True(targets >= rules[quotas[mission]] + 2, $"Sortie {mission + 1} has only {targets} targets");
        }
    }

    [Fact]
    public void EveryEmberLedgesScreenHasAllItsGemsAndItsDoorWithinReach()
    {
        var data = Data(PortableGameTemplate.LedgeBaseId, "ledge.cmdata");
        var tuning = data.FindTable("tuning")!;
        int Tune(string name) => int.Parse(tuning.Rows[0][tuning.ColumnIndex(name)]);
        var rows = data.FindTable("screens")!.Rows.Select(row => row[0]).ToArray();
        Assert.True(rows.Length >= 6 * 21 && rows.Length % 21 == 0);
        var screens = rows.Chunk(21).ToArray();
        Assert.Equal(screens.Length, screens.Select(screen => string.Concat(screen)).Distinct().Count());

        for (var level = 0; level < screens.Length; level++)
        {
            Assert.All(screens[level], row => Assert.Equal(32, row.Length));
            var missing = Unreachable(screens[level], Tune("walk_speed"), Tune("jump_speed"), Tune("gravity"));
            Assert.True(missing.Count == 0, $"Screen {level + 1}: out of reach {string.Join(' ', missing)}");
        }
    }

    [Fact]
    public void EveryStarfallWaveHasInvadersInFourRowsOfEight()
    {
        var waves = Data(PortableGameTemplate.ArcadeBaseId, "arcade.cmdata").FindTable("waves")!.Rows;
        Assert.Equal(10, waves.Count);
        Assert.All(waves, wave =>
        {
            Assert.All(wave.Take(4), row => Assert.Matches("^[#2.]{8}$", row));
            Assert.Contains(string.Concat(wave.Take(4)), c => c != '.');
        });
        Assert.Equal(waves.Count, waves.Select(wave => string.Join(',', wave.Take(4))).Distinct().Count());
    }

    [Fact]
    public void EveryCanyonLeavesRoomForTheShip()
    {
        var data = Data(PortableGameTemplate.CanyonBaseId, "canyon.cmdata");
        var terrain = data.FindTable("terrain")!.Rows.Select(row => (Ceiling: int.Parse(row[0]), Ground: int.Parse(row[1]))).ToArray();
        Assert.True(terrain.Length >= 3 * 24 && terrain.Length % 24 == 0);
        Assert.All(terrain.Chunk(24), stage =>
        {
            for (var i = 0; i < stage.Length; i++)
            {
                // The ship is one row high: six open rows leave room to dodge, and neighbouring points overlap.
                Assert.True(stage[i].Ground - stage[i].Ceiling >= 6);
                if (i > 0) Assert.True(Math.Min(stage[i].Ground, stage[i - 1].Ground) - Math.Max(stage[i].Ceiling, stage[i - 1].Ceiling) >= 4);
            }
        });
        var stages = terrain.Length / 24;
        var spawns = data.FindTable("spawns")!;
        Assert.All(spawns.Rows, row => Assert.InRange(int.Parse(row[spawns.ColumnIndex("stage")]), 0, stages - 1));
    }

    [Fact]
    public void EveryCryptFloorLeadsFromTheStartToTheKeyAndThroughTheGateToTheTreasure()
    {
        var rows = Data(PortableGameTemplate.CryptBaseId, "crypt.cmdata").FindTable("rooms")!.Rows.Select(row => row[0]).ToArray();
        Assert.True(rows.Length >= 2 * 4 * 20 && rows.Length % (4 * 20) == 0);
        Assert.All(rows, row => Assert.Equal(32, row.Length));
        foreach (var floor in rows.Chunk(4 * 20))
        {
            // The four rooms side by side, 2 x 2, as the gaps in their outer walls connect them.
            var map = Enumerable.Range(0, 40).Select(y => floor[(y / 20 * 2 * 20) + (y % 20)] + floor[((y / 20 * 2) + 1) * 20 + (y % 20)]).ToArray();
            var start = Flood(map, Find(map, 'P'), "#oG");
            Assert.Contains(Find(map, 'k'), start);
            Assert.DoesNotContain(Find(map, 'T'), start);
            Assert.Contains(Find(map, 'T'), Flood(map, Find(map, 'P'), "#o"));
        }

        static (int X, int Y) Find(string[] map, char symbol)
        {
            var found = map.SelectMany((row, y) => row.Select((c, x) => (c, x, y))).Where(cell => cell.c == symbol).ToArray();
            Assert.Single(found);
            return (found[0].x, found[0].y);
        }
    }

    [Fact]
    public void EveryCellarChaseMazeLetsTheKeeperEatEveryDot()
    {
        var sources = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", PortableGameTemplate.MazeId);
        var layouts = new HashSet<string>();
        foreach (var name in new[] { "maze", "maze2", "maze3" })
        {
            var level = ClassicMacIde.Core.Assets.LevelDocument.FromJson(sources[name + ".cmlevel"]);
            var symbols = level.Cells.Select(cell => (char)level.Tiles[cell].Value).ToArray();
            foreach (var item in level.Objects) symbols[item.Y * level.Width + item.X] = (char)item.Symbol!.Value;
            var map = symbols.Chunk(level.Width).Select(row => new string(row)).ToArray();
            Assert.True(layouts.Add(string.Concat(map)), name);
            var keeper = level.Objects.Single(item => item.Symbol == (byte)'P');
            var reached = Flood(map, (keeper.X, keeper.Y), "#");
            for (var y = 0; y < map.Length; y++)
            for (var x = 0; x < map[y].Length; x++)
            {
                Assert.True(map[y][x] == '#' || reached.Contains((x, y)), $"{name}: ({x}, {y}) is cut off");
                if (map[y][x] == '#') continue;
                var ways = new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) }.Count(at => map[at.Item2][at.Item1] != '#');
                Assert.True(ways >= 2, $"{name}: ({x}, {y}) is a dead end");
            }
        }
    }

    private static HashSet<(int X, int Y)> Flood(string[] map, (int X, int Y) start, string walls)
    {
        var seen = new HashSet<(int X, int Y)> { start };
        var queue = new Queue<(int X, int Y)>([start]);
        while (queue.TryDequeue(out var at))
        {
            foreach (var next in new[] { (X: at.X + 1, at.Y), (X: at.X - 1, at.Y), (at.X, Y: at.Y + 1), (at.X, Y: at.Y - 1) })
            {
                if (next.Y >= 0 && next.Y < map.Length && next.X >= 0 && next.X < map[next.Y].Length &&
                    !walls.Contains(map[next.Y][next.X]) && seen.Add(next))
                    queue.Enqueue(next);
            }
        }

        return seen;
    }

    /// <summary>
    /// The hero's movement of ledge_engine.h without the cinders: from the start, search until some gem (at last the door)
    /// is touched, continue from there, and return what can never be touched.
    /// </summary>
    private static IReadOnlyList<(int X, int Y)> Unreachable(string[] screen, int walk, int jump, int gravity)
    {
        char Cell(int x, int y) => x < 0 || y < 0 || x >= 256 || y >= 168 ? '#' : screen[y >> 3][x >> 3];
        bool Solid(int x, int y) => Cell(x, y) is '#' or '=';
        var left = new HashSet<(int X, int Y)>();
        (int X, int Y) door = default, start = default;
        for (var y = 0; y < 21; y++)
        for (var x = 0; x < 32; x++)
        {
            if (screen[y][x] == '$') left.Add((x, y));
            if (screen[y][x] == 'D') door = (x, y);
            if (screen[y][x] == 'P') start = (x, y);
        }

        (int X, int Y, int Vy, int Sub, bool Ground) Step((int X, int Y, int Vy, int Sub, bool Ground) state, int move, bool jumps)
        {
            var (x, y, vy, sub, ground) = state;
            for (var i = 0; move != 0 && i < walk; i++)
            {
                var edge = x + move + (move > 0 ? 6 : 1);
                if (Solid(edge, y) || Solid(edge, y + 7)) break;
                x += move;
            }

            if (jumps && ground) vy = -jump;
            vy = Math.Min(vy + gravity, 40);
            var total = vy + sub;
            var dy = total / 8;
            sub = total % 8;
            ground = false;
            for (var i = 0; i < Math.Abs(dy); i++)
            {
                if (dy > 0)
                {
                    if (Solid(x + 1, y + 8) || Solid(x + 6, y + 8)) { vy = 0; sub = 0; ground = true; break; }
                    y++;
                }
                else
                {
                    if (Solid(x + 1, y - 1) || Solid(x + 6, y - 1)) { vy = 0; sub = 0; break; }
                    y--;
                }
            }

            if (!ground && dy == 0 && vy >= 0 && (Solid(x + 1, y + 8) || Solid(x + 6, y + 8))) { vy = 0; ground = true; }
            return (x, y, vy, sub, ground);
        }

        var from = (X: start.X * 8, Y: start.Y * 8, Vy: 0, Sub: 0, Ground: true);
        while (true)
        {
            var seen = new HashSet<(int, int, int, int, bool)> { from };
            var queue = new Queue<(int X, int Y, int Vy, int Sub, bool Ground)>([from]);
            var found = false;
            while (!found && queue.TryDequeue(out var state))
            {
                for (var move = -1; move <= 1 && !found; move++)
                foreach (var jumps in new[] { false, true })
                {
                    if (jumps && !state.Ground) continue;
                    var next = Step(state, move, jumps);
                    if (Cell(next.X + 4, next.Y + 7) == '^') continue;
                    var cell = ((next.X + 4) >> 3, (next.Y + 4) >> 3);
                    if (left.Remove(cell) || (left.Count == 0 && cell == door))
                    {
                        if (cell == door) return [];
                        from = next;
                        found = true;
                        break;
                    }

                    if (seen.Add(next)) queue.Enqueue(next);
                }
            }

            if (!found) return left.Count > 0 ? [.. left] : [door];
        }
    }
}
