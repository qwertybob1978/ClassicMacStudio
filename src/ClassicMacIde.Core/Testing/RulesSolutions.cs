using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Testing;

/// <summary>The solver of a puzzle pack, giving the moves (not only their number): breadth-first, so each solution is shortest.</summary>
internal static class RulesSolutions
{
    /// <summary>One move string per level (w a s d; for sliding tiles the direction the blank moves), null entries for unsolved levels, or null when the pack kind has no solver.</summary>
    public static IReadOnlyList<string?>? Solve(RulesPack pack, int stateLimit = 200_000)
    {
        if (pack.Kind is not (RulesKind.Sokoban or RulesKind.SlidingTiles) || pack.Validate().Count > 0) return null;
        var solutions = new List<string?>();
        foreach (var level in pack.Levels)
        {
            if (pack.Kind == RulesKind.Sokoban)
            {
                RulesChecker.ParseSokoban(pack, level, out var sokoban);
                solutions.Add(sokoban is null ? null : SolveSokoban(pack, sokoban, stateLimit));
            }
            else
            {
                RulesChecker.ParseSliding(pack, level, out var tiles);
                solutions.Add(tiles is null ? null : SolveSliding(pack, tiles, stateLimit));
            }
        }

        return solutions;
    }

    private static readonly (int X, int Y, char Key)[] Directions = [(0, -1, 'w'), (-1, 0, 'a'), (0, 1, 's'), (1, 0, 'd')];

    private static int Neighbour(RulesPack pack, int cell, int dx, int dy)
    {
        var x = (cell % pack.Width) + dx;
        var y = (cell / pack.Width) + dy;
        return x >= 0 && x < pack.Width && y >= 0 && y < pack.Height ? (y * pack.Width) + x : -1;
    }

    private static string? SolveSokoban(RulesPack pack, RulesChecker.SokobanLevel level, int limit)
    {
        var start = (level.Worker, level.Crates);
        var previous = new Dictionary<(int Worker, ulong Crates), ((int Worker, ulong Crates) From, char Key)> { [start] = (start, ' ') };
        var queue = new Queue<(int Worker, ulong Crates)>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var current))
        {
            if (current.Crates == level.Goals) return Path(previous, start, current);
            foreach (var (dx, dy, key) in Directions)
            {
                var next = Neighbour(pack, current.Worker, dx, dy);
                if (next < 0 || (level.Walls & (1UL << next)) != 0) continue;
                var crates = current.Crates;
                if ((crates & (1UL << next)) != 0)
                {
                    var pushed = Neighbour(pack, next, dx, dy);
                    if (pushed < 0 || ((level.Walls | crates) & (1UL << pushed)) != 0) continue;
                    crates = (crates & ~(1UL << next)) | (1UL << pushed);
                }

                var candidate = (next, crates);
                if (previous.ContainsKey(candidate)) continue;
                if (previous.Count >= limit) return null;
                previous[candidate] = (current, key);
                queue.Enqueue(candidate);
            }
        }

        return null;
    }

    private static string Path<T>(Dictionary<T, (T From, char Key)> previous, T start, T end)
        where T : notnull
    {
        var keys = new List<char>();
        for (var at = end; !EqualityComparer<T>.Default.Equals(at, start); at = previous[at].From) keys.Add(previous[at].Key);
        keys.Reverse();
        return new string([.. keys]);
    }

    private static string? SolveSliding(RulesPack pack, byte[] tiles, int limit)
    {
        var goal = new byte[tiles.Length];
        for (var i = 0; i < goal.Length - 1; i++) goal[i] = (byte)(i + 1);
        var goalKey = Convert.ToHexString(goal);
        var startKey = Convert.ToHexString(tiles);
        var previous = new Dictionary<string, (string From, char Key)> { [startKey] = (startKey, ' ') };
        var queue = new Queue<byte[]>();
        queue.Enqueue(tiles);
        while (queue.TryDequeue(out var state))
        {
            var key = Convert.ToHexString(state);
            if (key == goalKey) return Path(previous, startKey, key);
            var blank = Array.IndexOf(state, (byte)0);
            foreach (var (dx, dy, move) in Directions)
            {
                var next = Neighbour(pack, blank, dx, dy);
                if (next < 0) continue;
                var copy = (byte[])state.Clone();
                (copy[blank], copy[next]) = (copy[next], copy[blank]);
                var copyKey = Convert.ToHexString(copy);
                if (previous.ContainsKey(copyKey)) continue;
                if (previous.Count >= limit) return null;
                previous[copyKey] = (key, move);
                queue.Enqueue(copy);
            }
        }

        return null;
    }
}
