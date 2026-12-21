namespace ClassicMacIde.Core.Assets;

/// <summary>Grid topology of a strategy map.</summary>
public enum MapGrid
{
    /// <summary>Hexagons with a point up; stored as odd-r offset (odd rows shifted right).</summary>
    HexPointy,

    /// <summary>Hexagons with a flat top; stored as odd-q offset (odd columns shifted down).</summary>
    HexFlat,

    /// <summary>Square cells with four orthogonal neighbours.</summary>
    Square,
}

/// <summary>A cell in offset (column, row) coordinates, the form in which maps are stored.</summary>
public readonly record struct Cell(int Col, int Row);

/// <summary>A hex in axial (q, r) coordinates; the implicit cube coordinate is s = -q - r.</summary>
public readonly record struct Axial(int Q, int R)
{
    public int S => -Q - R;
}

/// <summary>Neighbour, distance, line and range maths for hex (pointy/flat, offset/axial) and square grids.</summary>
public static class HexGeometry
{
    private static readonly Axial[] AxialDirections = [new(1, 0), new(1, -1), new(0, -1), new(-1, 0), new(-1, 1), new(0, 1)];

    private static readonly Cell[] SquareDirections = [new(1, 0), new(0, -1), new(-1, 0), new(0, 1)];

    public static bool IsHex(MapGrid grid) => grid != MapGrid.Square;

    public static Axial ToAxial(MapGrid grid, Cell cell) => grid switch
    {
        MapGrid.HexPointy => new Axial(cell.Col - ((cell.Row - (cell.Row & 1)) / 2), cell.Row),
        MapGrid.HexFlat => new Axial(cell.Col, cell.Row - ((cell.Col - (cell.Col & 1)) / 2)),
        _ => new Axial(cell.Col, cell.Row),
    };

    public static Cell FromAxial(MapGrid grid, Axial axial) => grid switch
    {
        MapGrid.HexPointy => new Cell(axial.Q + ((axial.R - (axial.R & 1)) / 2), axial.R),
        MapGrid.HexFlat => new Cell(axial.Q, axial.R + ((axial.Q - (axial.Q & 1)) / 2)),
        _ => new Cell(axial.Q, axial.R),
    };

    /// <summary>Neighbours of a cell that lie inside the map (6 for hex, 4 for square).</summary>
    public static IReadOnlyList<Cell> Neighbours(MapGrid grid, Cell cell, int columns, int rows)
    {
        var result = new List<Cell>(6);
        if (grid == MapGrid.Square)
        {
            foreach (var direction in SquareDirections)
            {
                Add(result, new Cell(cell.Col + direction.Col, cell.Row + direction.Row), columns, rows);
            }

            return result;
        }

        var axial = ToAxial(grid, cell);
        foreach (var direction in AxialDirections)
        {
            Add(result, FromAxial(grid, new Axial(axial.Q + direction.Q, axial.R + direction.R)), columns, rows);
        }

        return result;
    }

    /// <summary>Number of steps between two cells (hex distance, or Manhattan distance on a square grid).</summary>
    public static int Distance(MapGrid grid, Cell a, Cell b)
    {
        if (grid == MapGrid.Square)
        {
            return Math.Abs(a.Col - b.Col) + Math.Abs(a.Row - b.Row);
        }

        var first = ToAxial(grid, a);
        var second = ToAxial(grid, b);
        var dq = first.Q - second.Q;
        var dr = first.R - second.R;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>Cells on the straight line from a to b inclusive (not clipped to the map).</summary>
    public static IReadOnlyList<Cell> Line(MapGrid grid, Cell a, Cell b)
    {
        var steps = Distance(grid, a, b);
        var result = new List<Cell>(steps + 1);
        if (steps == 0)
        {
            result.Add(a);
            return result;
        }

        if (grid == MapGrid.Square)
        {
            // A 4-connected walk that stays closest to the straight line.
            var col = a.Col;
            var row = a.Row;
            result.Add(a);
            int nx = Math.Abs(b.Col - a.Col), ny = Math.Abs(b.Row - a.Row);
            int sx = Math.Sign(b.Col - a.Col), sy = Math.Sign(b.Row - a.Row);
            int ix = 0, iy = 0;
            while (ix < nx || iy < ny)
            {
                if ((0.5 + ix) / nx < (0.5 + iy) / ny)
                {
                    col += sx;
                    ix++;
                }
                else
                {
                    row += sy;
                    iy++;
                }

                result.Add(new Cell(col, row));
            }

            return result;
        }

        var from = ToAxial(grid, a);
        var to = ToAxial(grid, b);
        // Nudge the start so exact ties break the same way in both directions.
        double aq = from.Q + 1e-6, ar = from.R + 1e-6, bq = to.Q + 1e-6, br = to.R + 2e-6;
        for (var index = 0; index <= steps; index++)
        {
            var t = (double)index / steps;
            result.Add(FromAxial(grid, RoundAxial(aq + ((bq - aq) * t), ar + ((br - ar) * t))));
        }

        return result;
    }

    /// <summary>Every cell within the given number of steps of the centre that lies inside the map, centre included.</summary>
    public static IReadOnlyList<Cell> Range(MapGrid grid, Cell centre, int radius, int columns, int rows)
    {
        var result = new List<Cell>();
        for (var col = Math.Max(0, centre.Col - radius - 1); col <= Math.Min(columns - 1, centre.Col + radius + 1); col++)
        {
            for (var row = Math.Max(0, centre.Row - (2 * radius) - 2); row <= Math.Min(rows - 1, centre.Row + (2 * radius) + 2); row++)
            {
                var cell = new Cell(col, row);
                if (Distance(grid, centre, cell) <= radius)
                {
                    result.Add(cell);
                }
            }
        }

        return result;
    }

    /// <summary>Cells exactly <paramref name="radius"/> steps from the centre (Red Blob ring walk) that lie inside the map.</summary>
    public static IReadOnlyList<Cell> Ring(MapGrid grid, Cell centre, int radius, int columns, int rows) =>
        radius == 0
            ? [centre]
            : Range(grid, centre, radius, columns, rows).Where(cell => Distance(grid, centre, cell) == radius).ToList();

    private static Axial RoundAxial(double q, double r)
    {
        var s = -q - r;
        var rq = Math.Round(q);
        var rr = Math.Round(r);
        var rs = Math.Round(s);
        var dq = Math.Abs(rq - q);
        var dr = Math.Abs(rr - r);
        var ds = Math.Abs(rs - s);
        if (dq > dr && dq > ds)
        {
            rq = -rr - rs;
        }
        else if (dr > ds)
        {
            rr = -rq - rs;
        }

        return new Axial((int)rq, (int)rr);
    }

    private static void Add(List<Cell> list, Cell cell, int columns, int rows)
    {
        if (cell.Col >= 0 && cell.Col < columns && cell.Row >= 0 && cell.Row < rows)
        {
            list.Add(cell);
        }
    }
}
