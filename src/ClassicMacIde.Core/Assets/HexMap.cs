using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

/// <summary>Per-cell overlay bits (roads, rivers, borders).</summary>
[Flags]
public enum HexOverlay : byte
{
    None = 0,
    Road = 1,
    River = 2,
    Border = 4,
}

/// <summary>Optional wargame rule flags stored with the map (the game code reads them from the export).</summary>
public sealed class RuleFlags
{
    /// <summary>Units exert zones of control on adjacent cells (units entering must stop).</summary>
    public bool ZonesOfControl { get; set; }

    /// <summary>The per-scenario stacking limit is enforced.</summary>
    public bool StackingLimits { get; set; } = true;

    /// <summary>Movement costs differ per unit class; when false every class uses the first cost column.</summary>
    public bool TerrainPerClass { get; set; } = true;
}

/// <summary>A terrain kind: glyph for text output, defence bonus and the movement cost for each unit class (255 = impassable).</summary>
public sealed class TerrainType
{
    public string Name { get; set; } = "Clear";

    public string Glyph { get; set; } = ".";

    /// <summary>Defence bonus in percent.</summary>
    public int Defence { get; set; }

    public int[] MoveCosts { get; set; } = [1];
}

/// <summary>An entry in the unit-type table; the counters on the map refer to it by index.</summary>
public sealed class UnitType
{
    public string Name { get; set; } = "Infantry";

    public string Glyph { get; set; } = "I";

    /// <summary>Index into <see cref="HexMap.UnitClasses"/> (selects the terrain cost column).</summary>
    public int UnitClass { get; set; }

    public int Move { get; set; } = 3;

    public int Attack { get; set; } = 4;

    public int Defence { get; set; } = 4;
}

/// <summary>A unit counter on the map. Counters sharing a cell form a stack (list order is stack order).</summary>
public sealed class Counter
{
    public int Type { get; set; }

    /// <summary>Side index into <see cref="HexMap.Sides"/>.</summary>
    public int Side { get; set; }

    public int Strength { get; set; } = 10;

    public int Col { get; set; }

    public int Row { get; set; }

    /// <summary>0 for a starting unit, otherwise the turn the reinforcement arrives.</summary>
    public int ArrivalTurn { get; set; }

    /// <summary>Hidden from the enemy until spotted (fog of war).</summary>
    public bool Hidden { get; set; }
}

public sealed class Objective
{
    /// <summary>The side that scores for holding the cell.</summary>
    public int Side { get; set; }

    public int Col { get; set; }

    public int Row { get; set; }

    public int Points { get; set; } = 1;
}

public enum VictoryKind
{
    HoldObjectives,
    DestroyEnemy,
    SurviveTurns,
}

public sealed class VictoryCondition
{
    public VictoryKind Kind { get; set; }

    public int Side { get; set; }

    /// <summary>Points to reach (HoldObjectives) or turns to survive (SurviveTurns).</summary>
    public int Value { get; set; }
}

/// <summary>One playable set-up of a map: start positions, reinforcements, objectives, victory and fog flags.</summary>
public sealed class Scenario
{
    public string Name { get; set; } = "Scenario";

    public int TurnLimit { get; set; } = 20;

    public int MaxStack { get; set; } = 3;

    public bool FogOfWar { get; set; }

    public List<Counter> Units { get; set; } = [];

    public List<Objective> Objectives { get; set; } = [];

    public List<VictoryCondition> Victory { get; set; } = [];
}

/// <summary>A node of an abstract conquest map; neighbours are indices of other provinces.</summary>
public sealed class Province
{
    public string Name { get; set; } = "Province";

    /// <summary>Owning side + 1; 0 means unowned.</summary>
    public int Owner { get; set; }

    public int Col { get; set; }

    public int Row { get; set; }

    public List<int> Neighbours { get; set; } = [];
}

/// <summary>
/// A hex or square-grid strategy map with terrain, overlays, unit types, scenarios and an optional province graph.
/// Stored as versioned JSON (.cmhex).
/// </summary>
public sealed class HexMap
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmhex";
    public const int MaxSize = 255;
    public const byte Impassable = 255;

    public int Version { get; set; } = CurrentVersion;

    public string Name { get; set; } = "map1";

    public MapGrid Grid { get; set; } = MapGrid.HexPointy;

    public int Columns { get; set; }

    public int Rows { get; set; }

    public RuleFlags Rules { get; set; } = new();

    public List<string> Sides { get; set; } = ["Side A", "Side B"];

    public List<string> UnitClasses { get; set; } = ["Foot"];

    public List<TerrainType> Terrain { get; set; } = [];

    public List<UnitType> UnitTypes { get; set; } = [];

    /// <summary>Row-major terrain indices (Columns * Rows).</summary>
    public byte[] Cells { get; set; } = [];

    /// <summary>Row-major <see cref="HexOverlay"/> bits.</summary>
    public byte[] Overlay { get; set; } = [];

    /// <summary>Row-major owning side + 1 (0 = nobody).</summary>
    public byte[] Owner { get; set; } = [];

    public List<Scenario> Scenarios { get; set; } = [];

    public List<Province> Provinces { get; set; } = [];

    public HexMap()
    {
    }

    public HexMap(string name, MapGrid grid, int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, MaxSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, MaxSize);
        Name = name;
        Grid = grid;
        Columns = columns;
        Rows = rows;
        Cells = new byte[columns * rows];
        Overlay = new byte[columns * rows];
        Owner = new byte[columns * rows];
        Terrain.Add(new TerrainType { Name = "Clear", Glyph = ".", Defence = 0, MoveCosts = [1] });
    }

    public bool InBounds(int col, int row) => col >= 0 && col < Columns && row >= 0 && row < Rows;

    public int Index(int col, int row) => (row * Columns) + col;

    public byte TerrainAt(int col, int row) => Cells[Index(col, row)];

    public void SetTerrain(int col, int row, int terrain)
    {
        if (InBounds(col, row))
        {
            Cells[Index(col, row)] = (byte)terrain;
        }
    }

    public HexOverlay OverlayAt(int col, int row) => (HexOverlay)Overlay[Index(col, row)];

    public void SetOverlay(int col, int row, HexOverlay flag, bool on)
    {
        if (InBounds(col, row))
        {
            var index = Index(col, row);
            Overlay[index] = (byte)(on ? Overlay[index] | (byte)flag : Overlay[index] & ~(byte)flag);
        }
    }

    public IReadOnlyList<Cell> Neighbours(Cell cell) => HexGeometry.Neighbours(Grid, cell, Columns, Rows);

    /// <summary>Flood fills the connected region of identical terrain with a new terrain; returns the cells changed.</summary>
    public int FloodFill(Cell start, int terrain)
    {
        if (!InBounds(start.Col, start.Row))
        {
            return 0;
        }

        var original = TerrainAt(start.Col, start.Row);
        if (original == terrain)
        {
            return 0;
        }

        var queue = new Queue<Cell>();
        queue.Enqueue(start);
        SetTerrain(start.Col, start.Row, terrain);
        var count = 1;
        while (queue.Count > 0)
        {
            foreach (var next in Neighbours(queue.Dequeue()))
            {
                if (TerrainAt(next.Col, next.Row) == original)
                {
                    SetTerrain(next.Col, next.Row, terrain);
                    queue.Enqueue(next);
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>Cost for a unit class to enter a cell; roads cost 1 (or less than that is not possible), 255 = impassable.</summary>
    public int EntryCost(int unitClass, int col, int row)
    {
        var terrain = Terrain[TerrainAt(col, row)];
        if (!Rules.TerrainPerClass)
        {
            unitClass = 0;
        }

        var cost = unitClass < terrain.MoveCosts.Length ? terrain.MoveCosts[unitClass] : Impassable;
        if (cost >= Impassable)
        {
            return Impassable;
        }

        return OverlayAt(col, row).HasFlag(HexOverlay.Road) ? Math.Min(cost, 1) : cost;
    }

    /// <summary>Checks everything that would make an export wrong; returns an empty list when the map is sound.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (!ClassicMacCIdentifier.IsValid(Name) || Name.Length > 16)
        {
            problems.Add($"Map name '{Name}' must be a C identifier of at most 16 characters.");
        }

        if (Columns is < 1 or > MaxSize || Rows is < 1 or > MaxSize)
        {
            problems.Add($"Map size {Columns}x{Rows} must be between 1 and {MaxSize} in each direction.");
            return problems;
        }

        var cellCount = Columns * Rows;
        if (Cells.Length != cellCount || Overlay.Length != cellCount || Owner.Length != cellCount)
        {
            problems.Add("Cell arrays do not match the map size.");
            return problems;
        }

        if (Sides.Count is < 1 or > 31)
        {
            problems.Add("A map needs 1 to 31 sides.");
        }

        if (UnitClasses.Count is < 1 or > 16)
        {
            problems.Add("A map needs 1 to 16 unit classes.");
        }

        if (Terrain.Count is < 1 or > 64)
        {
            problems.Add("A map needs 1 to 64 terrain types.");
        }

        var glyphs = new HashSet<string>();
        for (var index = 0; index < Terrain.Count; index++)
        {
            var terrain = Terrain[index];
            if (terrain.MoveCosts.Length != UnitClasses.Count)
            {
                problems.Add($"Terrain '{terrain.Name}' has {terrain.MoveCosts.Length} movement costs for {UnitClasses.Count} unit classes.");
            }

            if (terrain.MoveCosts.Any(cost => cost is < 0 or > 255))
            {
                problems.Add($"Terrain '{terrain.Name}' has a movement cost outside 0-255.");
            }

            if (terrain.Defence is < 0 or > 255)
            {
                problems.Add($"Terrain '{terrain.Name}' defence must be 0-255.");
            }

            if (!IsSafeGlyph(terrain.Glyph))
            {
                problems.Add($"Terrain '{terrain.Name}' glyph must be one printable ASCII character other than \\ \" ' ?.");
            }
            else if (!glyphs.Add(terrain.Glyph))
            {
                problems.Add($"Terrain glyph '{terrain.Glyph}' is used twice.");
            }
        }

        for (var index = 0; index < cellCount; index++)
        {
            if (Cells[index] >= Terrain.Count)
            {
                problems.Add($"Cell {index % Columns},{index / Columns} uses unknown terrain {Cells[index]}.");
                break;
            }
        }

        if (Owner.Any(owner => owner > Sides.Count))
        {
            problems.Add("A cell is owned by an unknown side.");
        }

        for (var index = 0; index < UnitTypes.Count; index++)
        {
            var type = UnitTypes[index];
            if (type.UnitClass < 0 || type.UnitClass >= UnitClasses.Count)
            {
                problems.Add($"Unit type '{type.Name}' has unknown unit class {type.UnitClass}.");
            }

            if (type.Move is < 0 or > 255 || type.Attack is < 0 or > 255 || type.Defence is < 0 or > 255)
            {
                problems.Add($"Unit type '{type.Name}' has a value outside 0-255.");
            }

            if (!IsSafeGlyph(type.Glyph))
            {
                problems.Add($"Unit type '{type.Name}' glyph is not a safe printable character.");
            }
        }

        for (var index = 0; index < Scenarios.Count; index++)
        {
            ValidateScenario(Scenarios[index], problems);
        }

        for (var index = 0; index < Provinces.Count; index++)
        {
            var province = Provinces[index];
            if (province.Owner < 0 || province.Owner > Sides.Count)
            {
                problems.Add($"Province '{province.Name}' has an unknown owner.");
            }

            foreach (var neighbour in province.Neighbours)
            {
                if (neighbour < 0 || neighbour >= Provinces.Count || neighbour == index)
                {
                    problems.Add($"Province '{province.Name}' has an invalid neighbour {neighbour}.");
                }
            }
        }

        if (Provinces.Count > 255)
        {
            problems.Add("At most 255 provinces are supported.");
        }

        return problems;
    }

    private void ValidateScenario(Scenario scenario, List<string> problems)
    {
        var stacks = new Dictionary<Cell, int>();
        foreach (var counter in scenario.Units)
        {
            var label = $"{scenario.Name}: unit at {counter.Col},{counter.Row}";
            if (counter.Type < 0 || counter.Type >= UnitTypes.Count)
            {
                problems.Add($"{label} has unknown unit type {counter.Type}.");
                continue;
            }

            if (counter.Side < 0 || counter.Side >= Sides.Count)
            {
                problems.Add($"{label} has unknown side {counter.Side}.");
            }

            if (!InBounds(counter.Col, counter.Row))
            {
                problems.Add($"{label} is outside the map.");
                continue;
            }

            if (counter.Strength is < 0 or > 255 || counter.ArrivalTurn is < 0 or > 255)
            {
                problems.Add($"{label} has strength or arrival turn outside 0-255.");
            }

            if (EntryCost(UnitTypes[counter.Type].UnitClass, counter.Col, counter.Row) >= Impassable)
            {
                problems.Add($"{label} stands on terrain impassable to {UnitTypes[counter.Type].Name}.");
            }

            var key = new Cell(counter.Col, counter.Row);
            stacks[key] = stacks.GetValueOrDefault(key) + 1;
        }

        foreach (var (cell, count) in stacks)
        {
            if (Rules.StackingLimits && count > scenario.MaxStack)
            {
                problems.Add($"{scenario.Name}: {count} counters stacked at {cell.Col},{cell.Row} (limit {scenario.MaxStack}).");
            }
        }

        foreach (var objective in scenario.Objectives)
        {
            if (!InBounds(objective.Col, objective.Row) || objective.Side < 0 || objective.Side >= Sides.Count)
            {
                problems.Add($"{scenario.Name}: objective at {objective.Col},{objective.Row} is outside the map or has an unknown side.");
            }
        }

        if (scenario.TurnLimit is < 0 or > 255)
        {
            problems.Add($"{scenario.Name}: turn limit must be 0-255.");
        }
    }

    private static bool IsSafeGlyph(string glyph) =>
        glyph.Length == 1 && glyph[0] > ' ' && glyph[0] < 0x7F && "\\\"'?".IndexOf(glyph[0]) < 0;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public string ToJson()
    {
        Version = CurrentVersion;
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    public static HexMap FromJson(string json)
    {
        HexMap map;
        try
        {
            map = JsonSerializer.Deserialize<HexMap>(json, JsonOptions) ?? throw new InvalidDataException("Empty map file.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Not a valid map file: " + error.Message, error);
        }

        if (map.Version is < 1 or > CurrentVersion)
        {
            throw new InvalidDataException($"Unsupported map file version {map.Version}.");
        }

        var size = (long)map.Columns * map.Rows;
        if (map.Columns is < 1 or > MaxSize || map.Rows is < 1 or > MaxSize || map.Cells.Length != size || map.Overlay.Length != size || map.Owner.Length != size)
        {
            throw new InvalidDataException("Map size does not match its cell data.");
        }

        return map;
    }

    public static HexMap Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());
}
