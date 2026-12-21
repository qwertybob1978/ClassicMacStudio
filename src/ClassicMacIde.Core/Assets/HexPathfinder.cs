namespace ClassicMacIde.Core.Assets;

/// <summary>The result of a path search: the cells from start to goal inclusive and the total entry cost.</summary>
public sealed record HexPath(IReadOnlyList<Cell> Cells, int Cost);

/// <summary>A* over a <see cref="HexMap"/> using the terrain cost column of a unit class.</summary>
public static class HexPathfinder
{
    /// <summary>Cheapest path for a unit class, or null when the goal cannot be reached.</summary>
    public static HexPath? FindPath(HexMap map, int unitClass, Cell start, Cell goal)
    {
        if (!map.InBounds(start.Col, start.Row) || !map.InBounds(goal.Col, goal.Row))
        {
            return null;
        }

        if (map.EntryCost(unitClass, goal.Col, goal.Row) >= HexMap.Impassable)
        {
            return null;
        }

        var best = new Dictionary<Cell, int> { [start] = 0 };
        var from = new Dictionary<Cell, Cell>();
        var open = new PriorityQueue<Cell, int>();
        open.Enqueue(start, HexGeometry.Distance(map.Grid, start, goal));
        var closed = new HashSet<Cell>();
        while (open.TryDequeue(out var current, out _))
        {
            if (!closed.Add(current))
            {
                continue;
            }

            if (current == goal)
            {
                var cells = new List<Cell> { current };
                while (from.TryGetValue(current, out var previous))
                {
                    cells.Add(previous);
                    current = previous;
                }

                cells.Reverse();
                return new HexPath(cells, best[goal]);
            }

            foreach (var next in map.Neighbours(current))
            {
                var step = map.EntryCost(unitClass, next.Col, next.Row);
                if (step >= HexMap.Impassable || closed.Contains(next))
                {
                    continue;
                }

                var cost = best[current] + step;
                if (!best.TryGetValue(next, out var known) || cost < known)
                {
                    best[next] = cost;
                    from[next] = current;
                    // Every entry costs at least 1 (or 0 for free terrain), so distance is an admissible heuristic only when
                    // costs are >= 1; free (0) terrain is treated as cost 1 for the heuristic by scaling it out.
                    open.Enqueue(next, cost + (MinCost(map, unitClass) > 0 ? HexGeometry.Distance(map.Grid, next, goal) : 0));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Verifies that every counter of a scenario (including reinforcements) can reach at least one objective of its own side.
    /// Returns human readable problems; an empty list means the scenario is playable.
    /// </summary>
    public static IReadOnlyList<string> CheckScenario(HexMap map, Scenario scenario)
    {
        var problems = new List<string>();
        foreach (var counter in scenario.Units)
        {
            if (counter.Type < 0 || counter.Type >= map.UnitTypes.Count || !map.InBounds(counter.Col, counter.Row))
            {
                problems.Add($"{scenario.Name}: counter at {counter.Col},{counter.Row} is invalid.");
                continue;
            }

            var goals = scenario.Objectives.Where(objective => objective.Side == counter.Side).ToList();
            if (goals.Count == 0)
            {
                continue;
            }

            var unit = map.UnitTypes[counter.Type];
            var reachable = goals.Any(goal => FindPath(map, unit.UnitClass, new Cell(counter.Col, counter.Row), new Cell(goal.Col, goal.Row)) is not null);
            if (!reachable)
            {
                problems.Add($"{scenario.Name}: {unit.Name} at {counter.Col},{counter.Row} ({SideName(map, counter.Side)}) cannot reach any objective.");
            }
        }

        foreach (var side in scenario.Units.Select(unit => unit.Side).Distinct())
        {
            if (!scenario.Objectives.Any(objective => objective.Side == side))
            {
                problems.Add($"{scenario.Name}: {SideName(map, side)} has units but no objective.");
            }
        }

        return problems;
    }

    /// <summary>Checks every scenario of the map.</summary>
    public static IReadOnlyList<string> CheckMap(HexMap map) =>
        map.Scenarios.SelectMany(scenario => CheckScenario(map, scenario)).ToList();

    private static int MinCost(HexMap map, int unitClass) =>
        map.Terrain.Select(terrain => unitClass < terrain.MoveCosts.Length ? terrain.MoveCosts[unitClass] : HexMap.Impassable).Min() > 0 ? 1 : 0;

    private static string SideName(HexMap map, int side) => side >= 0 && side < map.Sides.Count ? map.Sides[side] : $"side {side}";
}
