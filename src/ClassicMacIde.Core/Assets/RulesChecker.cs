using System.Numerics;

namespace ClassicMacIde.Core.Assets;

public enum LevelStatus
{
    /// <summary>The solver found a solution.</summary>
    Solved,

    /// <summary>Proved to have no solution.</summary>
    Unsolvable,

    /// <summary>The search stopped at the state limit.</summary>
    LimitReached,

    /// <summary>No solver exists for this kind of rules (board and card games); only validation applies.</summary>
    NotChecked,
}

public sealed record LevelCheck(string Name, LevelStatus Status, int? ShortestMoves);

/// <summary>Breadth-first solvers that prove the levels of a puzzle pack can be won and give the shortest solution in moves.</summary>
public static class RulesChecker
{
    public static IReadOnlyList<LevelCheck> Check(RulesPack pack, int stateLimit = 200_000)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stateLimit);
        var problems = pack.Validate();
        if (problems.Count > 0)
        {
            throw new InvalidDataException(problems[0]);
        }

        var results = new List<LevelCheck>();
        foreach (var level in pack.Levels)
        {
            switch (pack.Kind)
            {
                case RulesKind.Sokoban:
                    ParseSokoban(pack, level, out var sokoban);
                    results.Add(SolveSokoban(level.Name, pack, sokoban!, stateLimit));
                    break;
                case RulesKind.SlidingTiles:
                    ParseSliding(pack, level, out var tiles);
                    results.Add(SolveSliding(level.Name, pack, tiles!, stateLimit));
                    break;
                default:
                    results.Add(new LevelCheck(level.Name, LevelStatus.NotChecked, null));
                    break;
            }
        }

        return results;
    }

    /// <summary>Writes each solved level's shortest move count into <see cref="RulesLevel.ParMoves"/>.</summary>
    public static void ApplyPar(RulesPack pack, IEnumerable<LevelCheck> checks)
    {
        foreach (var check in checks.Where(check => check.ShortestMoves is not null))
        {
            if (pack.Levels.FirstOrDefault(level => level.Name == check.Name) is { } level)
            {
                level.ParMoves = check.ShortestMoves!.Value;
            }
        }
    }

    internal sealed record SokobanLevel(ulong Walls, ulong Goals, int Worker, ulong Crates);

    internal static string? ParseSokoban(RulesPack pack, RulesLevel level, out SokobanLevel? parsed)
    {
        parsed = null;
        ulong walls = 0, goals = 0, crates = 0;
        var worker = -1;
        for (var y = 0; y < pack.Height; y++)
        {
            for (var x = 0; x < pack.Width; x++)
            {
                var cell = (y * pack.Width) + x;
                var bit = 1UL << cell;
                var symbol = level.Rows[y][x];
                if (symbol is not ('#' or ' ' or '.' or '$' or '*' or '@' or '+'))
                {
                    return $"unexpected character '{symbol}' at column {x + 1}, row {y + 1}.";
                }

                if (symbol == '#') walls |= bit;
                if (symbol is '.' or '*' or '+') goals |= bit;
                if (symbol is '$' or '*') crates |= bit;
                if (symbol is '@' or '+')
                {
                    if (worker >= 0) return "use exactly one worker.";
                    worker = cell;
                }
            }
        }

        if (worker < 0 || crates == 0 || BitOperations.PopCount(crates) != BitOperations.PopCount(goals))
        {
            return "use one worker and equal, nonzero numbers of crates and goals.";
        }

        parsed = new SokobanLevel(walls, goals, worker, crates);
        return null;
    }

    private readonly record struct SokobanState(int Worker, ulong Crates);

    private static LevelCheck SolveSokoban(string name, RulesPack pack, SokobanLevel level, int limit)
    {
        (int X, int Y)[] directions = [(0, -1), (-1, 0), (0, 1), (1, 0)];
        var start = new SokobanState(level.Worker, level.Crates);
        var pending = new Queue<(SokobanState State, int Moves)>();
        var seen = new HashSet<SokobanState> { start };
        pending.Enqueue((start, 0));
        while (pending.TryDequeue(out var current))
        {
            if (current.State.Crates == level.Goals)
            {
                return new LevelCheck(name, LevelStatus.Solved, current.Moves);
            }

            foreach (var (dx, dy) in directions)
            {
                var next = Neighbour(pack, current.State.Worker, dx, dy);
                if (next < 0 || (level.Walls & (1UL << next)) != 0) continue;
                var crates = current.State.Crates;
                if ((crates & (1UL << next)) != 0)
                {
                    var pushed = Neighbour(pack, next, dx, dy);
                    if (pushed < 0 || ((level.Walls | crates) & (1UL << pushed)) != 0) continue;
                    crates = (crates & ~(1UL << next)) | (1UL << pushed);
                }

                var candidate = new SokobanState(next, crates);
                if (!seen.Add(candidate)) continue;
                if (seen.Count > limit) return new LevelCheck(name, LevelStatus.LimitReached, null);
                pending.Enqueue((candidate, current.Moves + 1));
            }
        }

        return new LevelCheck(name, LevelStatus.Unsolvable, null);
    }

    private static int Neighbour(RulesPack pack, int cell, int dx, int dy)
    {
        var x = (cell % pack.Width) + dx;
        var y = (cell / pack.Width) + dy;
        return x >= 0 && x < pack.Width && y >= 0 && y < pack.Height ? (y * pack.Width) + x : -1;
    }

    internal static string? ParseSliding(RulesPack pack, RulesLevel level, out byte[]? tiles)
    {
        tiles = null;
        var cells = pack.Width * pack.Height;
        if (cells > 16)
        {
            return "sliding puzzles are limited to 16 cells.";
        }

        var values = new byte[cells];
        var seen = new HashSet<int>();
        for (var i = 0; i < cells; i++)
        {
            var symbol = level.Rows[i / pack.Width][i % pack.Width];
            var value = symbol == ' ' ? 0 : "123456789abcdef".IndexOf(char.ToLowerInvariant(symbol)) + 1;
            if (symbol != ' ' && value == 0)
            {
                return $"unexpected character '{symbol}'.";
            }

            if (value > cells - 1 || !seen.Add(value))
            {
                return value > cells - 1 ? $"tile '{symbol}' is out of range for {cells} cells." : $"tile '{symbol}' appears twice.";
            }

            values[i] = (byte)value;
        }

        if (seen.Count != cells || !seen.Contains(0))
        {
            return "use every tile once and one blank.";
        }

        tiles = values;
        return null;
    }

    private static bool SlidingSolvable(RulesPack pack, byte[] tiles)
    {
        var inversions = 0;
        for (var i = 0; i < tiles.Length; i++)
        {
            for (var j = i + 1; j < tiles.Length; j++)
            {
                if (tiles[i] != 0 && tiles[j] != 0 && tiles[i] > tiles[j]) inversions++;
            }
        }

        if (pack.Width % 2 == 1)
        {
            return inversions % 2 == 0;
        }

        var blankRowFromBottom = pack.Height - (Array.IndexOf(tiles, (byte)0) / pack.Width);
        return (inversions + blankRowFromBottom) % 2 == 1;
    }

    private static LevelCheck SolveSliding(string name, RulesPack pack, byte[] tiles, int limit)
    {
        if (!SlidingSolvable(pack, tiles))
        {
            return new LevelCheck(name, LevelStatus.Unsolvable, null);
        }

        var goal = new byte[tiles.Length];
        for (var i = 0; i < goal.Length - 1; i++) goal[i] = (byte)(i + 1);
        var goalKey = Convert.ToHexString(goal);
        var pending = new Queue<(byte[] State, int Moves)>();
        var seen = new HashSet<string> { Convert.ToHexString(tiles) };
        pending.Enqueue((tiles, 0));
        (int X, int Y)[] directions = [(0, -1), (-1, 0), (0, 1), (1, 0)];
        while (pending.TryDequeue(out var current))
        {
            if (Convert.ToHexString(current.State) == goalKey)
            {
                return new LevelCheck(name, LevelStatus.Solved, current.Moves);
            }

            var blank = Array.IndexOf(current.State, (byte)0);
            foreach (var (dx, dy) in directions)
            {
                var next = Neighbour(pack, blank, dx, dy);
                if (next < 0) continue;
                var copy = (byte[])current.State.Clone();
                (copy[blank], copy[next]) = (copy[next], copy[blank]);
                if (!seen.Add(Convert.ToHexString(copy))) continue;
                if (seen.Count > limit) return new LevelCheck(name, LevelStatus.LimitReached, null);
                pending.Enqueue((copy, current.Moves + 1));
            }
        }

        return new LevelCheck(name, LevelStatus.Unsolvable, null);
    }
}
