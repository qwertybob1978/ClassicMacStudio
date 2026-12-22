using System.Numerics;

namespace ClassicMacIde.Core.Data;

/// <summary>Validates and solves the small warehouse grids used by Depot Shift.</summary>
public static class DepotLevelPack
{
    private const int Width = 9;
    private const int Height = 7;

    private readonly record struct State(int Worker, ulong Crates);
    private sealed record Level(string Name, ulong Walls, ulong Goals, State Start);

    public sealed record CheckResult(string Name, int? ShortestMoves, bool LimitReached);

    public static string Export(DataSet data)
    {
        ReadLevels(data);
        return DataTableExporters.ToC(data);
    }

    public static IEnumerable<CheckResult> Check(DataSet data, int stateLimit = 100_000)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stateLimit);
        foreach (var level in ReadLevels(data))
        {
            yield return Solve(level, stateLimit);
        }
    }

    /// <summary>
    /// The shortest solution of every level as the keys the game reads: w a s d, one per move. A level without a solution
    /// within <paramref name="stateLimit"/> positions yields null.
    /// </summary>
    public static IReadOnlyList<string?> Solutions(DataSet data, int stateLimit = 100_000)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stateLimit);
        return ReadLevels(data).Select(level => SolveKeys(level, stateLimit)).ToArray();
    }

    private static string? SolveKeys(Level level, int limit)
    {
        (int X, int Y, char Key)[] directions = [(0, -1, 'w'), (-1, 0, 'a'), (0, 1, 's'), (1, 0, 'd')];
        var previous = new Dictionary<State, (State From, char Key)>();
        var pending = new Queue<State>();
        pending.Enqueue(level.Start);
        previous[level.Start] = (level.Start, ' ');
        while (pending.TryDequeue(out var current))
        {
            if (current.Crates == level.Goals)
            {
                var keys = new List<char>();
                for (var at = current; at != level.Start; at = previous[at].From) keys.Add(previous[at].Key);
                keys.Reverse();
                return new string([.. keys]);
            }

            foreach (var (dx, dy, key) in directions)
            {
                var next = Neighbour(current.Worker, dx, dy);
                if (next < 0 || (level.Walls & (1UL << next)) != 0) continue;
                var crates = current.Crates;
                if ((crates & (1UL << next)) != 0)
                {
                    var pushed = Neighbour(next, dx, dy);
                    if (pushed < 0 || ((level.Walls | crates) & (1UL << pushed)) != 0) continue;
                    crates = (crates & ~(1UL << next)) | (1UL << pushed);
                }

                var candidate = new State(next, crates);
                if (previous.ContainsKey(candidate)) continue;
                if (previous.Count >= limit) return null;
                previous[candidate] = (current, key);
                pending.Enqueue(candidate);
            }
        }

        return null;
    }

    private static Level[] ReadLevels(DataSet data)
    {
        if (data.FindTable("levels") is not { } table || table.Rows.Count is < 1 or > 255)
        {
            throw new InvalidDataException("A Depot Shift pack needs 1 to 255 rows in its levels table.");
        }

        string[] columns = ["name", "r0", "r1", "r2", "r3", "r4", "r5", "r6"];
        if (!table.Columns.Select(column => column.Name).SequenceEqual(columns) ||
            table.Columns.Any(column => column.Type != DataColumnType.String))
        {
            throw new InvalidDataException("Keep the Depot Shift columns name and r0 through r6 as text.");
        }

        var issues = data.Validate();
        if (issues.Count != 0)
        {
            throw new InvalidDataException(issues[0].ToString());
        }

        return table.Rows.Select(Parse).ToArray();
    }

    private static Level Parse(List<string> row, int index)
    {
        var name = row[0];
        ulong walls = 0, goals = 0, crates = 0;
        var worker = -1;
        InvalidDataException Invalid(string reason) => new($"Level {index + 1} ({name}): {reason}");

        if (string.IsNullOrWhiteSpace(name) || name.Length > 16)
        {
            throw Invalid("Use a name of 1 to 16 characters.");
        }

        for (var y = 0; y < Height; y++)
        {
            var line = row[y + 1];
            if (line.Length != Width)
            {
                throw Invalid($"Row {y + 1} must be {Width} characters wide.");
            }

            for (var x = 0; x < Width; x++)
            {
                var cell = (y * Width) + x;
                var bit = 1UL << cell;
                var symbol = line[x];
                if (symbol is not ('#' or ' ' or '.' or '$' or '*' or '@' or '+'))
                {
                    throw Invalid($"Unexpected character '{symbol}' at column {x + 1}, row {y + 1}.");
                }

                if (symbol == '#') walls |= bit;
                if (symbol is '.' or '*' or '+') goals |= bit;
                if (symbol is '$' or '*') crates |= bit;
                if (symbol is '@' or '+')
                {
                    if (worker >= 0) throw Invalid("Use exactly one worker.");
                    worker = cell;
                }
            }
        }

        if (worker < 0 || crates == 0 || BitOperations.PopCount(crates) != BitOperations.PopCount(goals))
        {
            throw Invalid("Use one worker and equal, nonzero numbers of crates and goals.");
        }

        return new Level(name, walls, goals, new State(worker, crates));
    }

    private static CheckResult Solve(Level level, int limit)
    {
        (int X, int Y)[] directions = [(0, -1), (-1, 0), (0, 1), (1, 0)];
        var pending = new Queue<(State State, int Moves)>();
        var seen = new HashSet<State> { level.Start };
        pending.Enqueue((level.Start, 0));
        while (pending.TryDequeue(out var current))
        {
            if (current.State.Crates == level.Goals)
            {
                return new CheckResult(level.Name, current.Moves, false);
            }

            foreach (var (dx, dy) in directions)
            {
                var next = Neighbour(current.State.Worker, dx, dy);
                if (next < 0 || (level.Walls & (1UL << next)) != 0) continue;

                var crates = current.State.Crates;
                if ((crates & (1UL << next)) != 0)
                {
                    var pushed = Neighbour(next, dx, dy);
                    if (pushed < 0 || ((level.Walls | crates) & (1UL << pushed)) != 0) continue;
                    crates = (crates & ~(1UL << next)) | (1UL << pushed);
                }

                var candidate = new State(next, crates);
                if (seen.Contains(candidate)) continue;
                if (seen.Count == limit) return new CheckResult(level.Name, null, true);
                seen.Add(candidate);
                pending.Enqueue((candidate, current.Moves + 1));
            }
        }

        return new CheckResult(level.Name, null, false);
    }

    private static int Neighbour(int cell, int dx, int dy)
    {
        var x = (cell % Width) + dx;
        var y = (cell / Width) + dy;
        return x >= 0 && x < Width && y >= 0 && y < Height ? (y * Width) + x : -1;
    }
}
