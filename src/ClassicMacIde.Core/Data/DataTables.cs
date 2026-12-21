using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Data;

/// <summary>Column value types of a data table.</summary>
public enum DataColumnType
{
    Int8, Int16, Int32, UInt8, UInt16, UInt32,
    Bool,
    /// <summary>Text; a fixed-length array when <see cref="DataColumn.StringLength"/> is above zero, otherwise a pointer.</summary>
    String,
    /// <summary>One member of a named <see cref="DataEnum"/>, stored by member name.</summary>
    Enum,
    /// <summary>A row of another table, stored as a row index or the target's key value.</summary>
    Reference,
    /// <summary>A set of named bits, stored as names joined with '|'.</summary>
    Flags,
}

/// <summary>A named list of enum members; a member's value is its position.</summary>
public sealed class DataEnum
{
    public string Name { get; set; } = "";

    public List<string> Members { get; set; } = [];
}

/// <summary>One column of a table schema.</summary>
public sealed class DataColumn
{
    public string Name { get; set; } = "";

    public DataColumnType Type { get; set; } = DataColumnType.Int16;

    /// <summary>Optional inclusive lower bound for integer columns.</summary>
    public long? Min { get; set; }

    /// <summary>Optional inclusive upper bound for integer columns.</summary>
    public long? Max { get; set; }

    /// <summary>Fixed string capacity in characters (excluding the terminator); 0 means a pointer to a literal.</summary>
    public int StringLength { get; set; }

    /// <summary>Enum column: the <see cref="DataEnum.Name"/>.</summary>
    public string? EnumName { get; set; }

    /// <summary>Reference column: the target table name.</summary>
    public string? TargetTable { get; set; }

    /// <summary>Flags column: the bit names; bit 0 is the first.</summary>
    public List<string> FlagNames { get; set; } = [];

    public bool IsInteger => Type is >= DataColumnType.Int8 and <= DataColumnType.UInt32;

    public (long Low, long High) TypeRange => Type switch
    {
        DataColumnType.Int8 => (sbyte.MinValue, sbyte.MaxValue),
        DataColumnType.Int16 => (short.MinValue, short.MaxValue),
        DataColumnType.Int32 => (int.MinValue, int.MaxValue),
        DataColumnType.UInt8 => (0, byte.MaxValue),
        DataColumnType.UInt16 => (0, ushort.MaxValue),
        DataColumnType.UInt32 => (0, uint.MaxValue),
        _ => (0, long.MaxValue),
    };
}

/// <summary>A problem found by validation; Row and Column are -1 for schema-level problems.</summary>
public sealed record DataIssue(string Table, int Row, int Column, string Message)
{
    public override string ToString() => Row < 0 ? $"{Table}: {Message}" : $"{Table} row {Row + 1}, column {Column + 1}: {Message}";
}

/// <summary>A table: a schema plus rows of text cells (parsed and checked by validation).</summary>
public sealed class DataTable
{
    public string Name { get; set; } = "table1";

    /// <summary>Optional string column whose values become #define row index names in the C export.</summary>
    public string? KeyColumn { get; set; }

    public List<DataColumn> Columns { get; set; } = [];

    public List<List<string>> Rows { get; set; } = [];

    public int ColumnIndex(string name) => Columns.FindIndex(column => column.Name == name);

    public static string DefaultCell(DataColumn column, DataSet? set = null) => column.Type switch
    {
        DataColumnType.Bool => "false",
        DataColumnType.String or DataColumnType.Flags => "",
        DataColumnType.Enum => set?.FindEnum(column.EnumName)?.Members.FirstOrDefault() ?? "",
        _ => "0",
    };

    public DataColumn AddColumn(DataColumn column, DataSet? set = null)
    {
        Columns.Add(column);
        foreach (var row in Rows)
        {
            row.Add(DefaultCell(column, set));
        }

        return column;
    }

    public void RemoveColumn(int index)
    {
        if (Columns[index].Name == KeyColumn)
        {
            KeyColumn = null;
        }

        Columns.RemoveAt(index);
        foreach (var row in Rows)
        {
            row.RemoveAt(index);
        }
    }

    public void MoveColumn(int index, int newIndex)
    {
        if (newIndex < 0 || newIndex >= Columns.Count || newIndex == index)
        {
            return;
        }

        var column = Columns[index];
        Columns.RemoveAt(index);
        Columns.Insert(newIndex, column);
        foreach (var row in Rows)
        {
            var cell = row[index];
            row.RemoveAt(index);
            row.Insert(newIndex, cell);
        }
    }

    public List<string> AddRow(DataSet? set = null, int? at = null)
    {
        var row = Columns.Select(column => DefaultCell(column, set)).ToList();
        Rows.Insert(at ?? Rows.Count, row);
        return row;
    }

    public void RemoveRow(int index) => Rows.RemoveAt(index);

    public void MoveRow(int index, int newIndex)
    {
        if (newIndex < 0 || newIndex >= Rows.Count || newIndex == index)
        {
            return;
        }

        var row = Rows[index];
        Rows.RemoveAt(index);
        Rows.Insert(newIndex, row);
    }
}

/// <summary>A project's data tables and enum definitions; serialized as a versioned .cmdata JSON file.</summary>
public sealed class DataSet
{
    public const int CurrentVersion = 1;

    public List<DataEnum> Enums { get; set; } = [];

    public List<DataTable> Tables { get; set; } = [];

    public DataEnum? FindEnum(string? name) => Enums.FirstOrDefault(item => item.Name == name);

    public DataTable? FindTable(string? name) => Tables.FirstOrDefault(item => item.Name == name);

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed class Document
    {
        public string Format { get; set; } = "cmdata";

        public int Version { get; set; }

        public List<DataEnum> Enums { get; set; } = [];

        public List<DataTable> Tables { get; set; } = [];
    }

    public string ToJson() => JsonSerializer.Serialize(new Document { Version = CurrentVersion, Enums = Enums, Tables = Tables }, Options);

    public static DataSet FromJson(string json)
    {
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Not a valid .cmdata file: " + exception.Message, exception);
        }

        if (document is null || document.Format != "cmdata")
        {
            throw new InvalidDataException("Not a .cmdata data table file.");
        }

        if (document.Version < 1 || document.Version > CurrentVersion)
        {
            throw new InvalidDataException($"Unsupported .cmdata version {document.Version}.");
        }

        var set = new DataSet { Enums = document.Enums ?? [], Tables = document.Tables ?? [] };
        foreach (var table in set.Tables)
        {
            table.Columns ??= [];
            table.Rows ??= [];
            if (table.Rows.Any(row => row is null || row.Count != table.Columns.Count))
            {
                throw new InvalidDataException($"Table '{table.Name}' has a row whose cell count differs from its columns.");
            }
        }

        return set;
    }

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static DataSet Load(string path) => FromJson(File.ReadAllText(path));

    // ---- validation ----

    public static bool IsIdentifier(string? text) =>
        !string.IsNullOrEmpty(text) && (char.IsAsciiLetter(text[0]) || text[0] == '_') && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public static bool TryParseInteger(string text, out long value)
    {
        text = text.Trim();
        var negative = text.StartsWith('-');
        var body = negative || text.StartsWith('+') ? text[1..] : text;
        bool ok;
        if (body.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            ok = long.TryParse(body.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }
        else
        {
            ok = long.TryParse(body, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        if (negative)
        {
            value = -value;
        }

        return ok;
    }

    /// <summary>Resolves a reference cell to a target row index; -1 when it does not resolve.</summary>
    public int ResolveReference(DataColumn column, string cell)
    {
        var target = FindTable(column.TargetTable);
        if (target is null)
        {
            return -1;
        }

        if (TryParseInteger(cell, out var index))
        {
            return index >= 0 && index < target.Rows.Count ? (int)index : -1;
        }

        var key = target.KeyColumn is null ? -1 : target.ColumnIndex(target.KeyColumn);
        return key < 0 ? -1 : target.Rows.FindIndex(row => row[key] == cell.Trim());
    }

    /// <summary>Bit mask of a flags cell, or null when a name is unknown.</summary>
    public static long? ParseFlags(DataColumn column, string cell)
    {
        long mask = 0;
        foreach (var name in cell.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bit = column.FlagNames.IndexOf(name);
            if (bit < 0)
            {
                return null;
            }

            mask |= 1L << bit;
        }

        return mask;
    }

    public List<DataIssue> Validate()
    {
        var issues = new List<DataIssue>();
        foreach (var group in Enums.GroupBy(item => item.Name).Where(group => group.Count() > 1))
        {
            issues.Add(new("(enums)", -1, -1, $"duplicate enum '{group.Key}'."));
        }

        foreach (var item in Enums)
        {
            if (!IsIdentifier(item.Name))
            {
                issues.Add(new("(enums)", -1, -1, $"enum name '{item.Name}' is not a C identifier."));
            }

            if (item.Members.Count == 0 || item.Members.Count > 65536)
            {
                issues.Add(new("(enums)", -1, -1, $"enum '{item.Name}' needs 1 to 65536 members."));
            }

            if (item.Members.Any(member => !IsIdentifier(member)) || item.Members.Distinct().Count() != item.Members.Count)
            {
                issues.Add(new("(enums)", -1, -1, $"enum '{item.Name}' members must be unique C identifiers."));
            }
        }

        foreach (var group in Tables.GroupBy(item => item.Name).Where(group => group.Count() > 1))
        {
            issues.Add(new(group.Key, -1, -1, "duplicate table name."));
        }

        foreach (var table in Tables)
        {
            ValidateTable(table, issues);
        }

        return issues;
    }

    private void ValidateTable(DataTable table, List<DataIssue> issues)
    {
        void Schema(string message) => issues.Add(new(table.Name, -1, -1, message));
        if (!IsIdentifier(table.Name))
        {
            Schema("table name is not a C identifier.");
        }

        if (table.Columns.Count == 0)
        {
            Schema("a table needs at least one column.");
        }

        foreach (var group in table.Columns.GroupBy(column => column.Name).Where(group => group.Count() > 1))
        {
            Schema($"duplicate column '{group.Key}'.");
        }

        if (table.KeyColumn is not null)
        {
            var key = table.ColumnIndex(table.KeyColumn);
            if (key < 0 || table.Columns[key].Type != DataColumnType.String)
            {
                Schema($"key column '{table.KeyColumn}' must be a string column.");
            }
            else
            {
                var values = table.Rows.Select(row => row[key]).ToList();
                if (values.Any(value => !IsIdentifier(value)) || values.Distinct().Count() != values.Count)
                {
                    Schema("key column values must be unique C identifiers.");
                }
            }
        }

        for (var c = 0; c < table.Columns.Count; c++)
        {
            var column = table.Columns[c];
            if (!IsIdentifier(column.Name))
            {
                Schema($"column name '{column.Name}' is not a C identifier.");
            }

            switch (column.Type)
            {
                case DataColumnType.Enum when FindEnum(column.EnumName) is null:
                    Schema($"column '{column.Name}' uses unknown enum '{column.EnumName}'.");
                    break;
                case DataColumnType.Reference when FindTable(column.TargetTable) is null:
                    Schema($"column '{column.Name}' references unknown table '{column.TargetTable}'.");
                    break;
                case DataColumnType.Flags when column.FlagNames.Count is 0 or > 32 || column.FlagNames.Any(name => !IsIdentifier(name)) || column.FlagNames.Distinct().Count() != column.FlagNames.Count:
                    Schema($"column '{column.Name}' needs 1 to 32 unique C identifier flag names.");
                    break;
                case DataColumnType.String when column.StringLength < 0:
                    Schema($"column '{column.Name}' has a negative string length.");
                    break;
            }
        }

        for (var r = 0; r < table.Rows.Count; r++)
        {
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var message = CheckCell(table.Columns[c], table.Rows[r][c]);
                if (message is not null)
                {
                    issues.Add(new(table.Name, r, c, message));
                }
            }
        }
    }

    /// <summary>Null when the cell is valid for its column, else a description of the problem.</summary>
    public string? CheckCell(DataColumn column, string cell)
    {
        switch (column.Type)
        {
            case DataColumnType.Bool:
                return cell is "true" or "false" or "0" or "1" ? null : "expected true or false.";
            case DataColumnType.String:
                return column.StringLength > 0 && cell.Length > column.StringLength ? $"text longer than {column.StringLength} characters." : null;
            case DataColumnType.Enum:
                return FindEnum(column.EnumName)?.Members.Contains(cell) == true ? null : $"'{cell}' is not a member of {column.EnumName}.";
            case DataColumnType.Reference:
                return ResolveReference(column, cell) >= 0 ? null : $"'{cell}' does not name a row of {column.TargetTable}.";
            case DataColumnType.Flags:
                return ParseFlags(column, cell) is null ? "unknown flag name." : null;
            default:
                if (!TryParseInteger(cell, out var value))
                {
                    return $"'{cell}' is not a number.";
                }

                var (low, high) = column.TypeRange;
                if (value < low || value > high)
                {
                    return $"{value} does not fit {column.Type} ({low}..{high}).";
                }

                if (column.Min is { } min && value < min || column.Max is { } max && value > max)
                {
                    return $"{value} is outside {column.Min?.ToString() ?? "-inf"}..{column.Max?.ToString() ?? "+inf"}.";
                }

                return null;
        }
    }

    // ---- sample data ----

    public static DataSet CreateSample()
    {
        var set = new DataSet();
        set.Enums.Add(new DataEnum { Name = "Element", Members = ["ELEM_NONE", "ELEM_FIRE", "ELEM_ICE", "ELEM_POISON"] });
        set.Enums.Add(new DataEnum { Name = "Answer", Members = ["ANS_A", "ANS_B", "ANS_C", "ANS_D"] });

        var monsters = new DataTable
        {
            Name = "monsters",
            KeyColumn = "id",
            Columns =
            [
                new() { Name = "id", Type = DataColumnType.String },
                new() { Name = "name", Type = DataColumnType.String, StringLength = 12 },
                new() { Name = "hp", Type = DataColumnType.UInt16, Min = 1, Max = 999 },
                new() { Name = "attack", Type = DataColumnType.UInt8, Max = 99 },
                new() { Name = "element", Type = DataColumnType.Enum, EnumName = "Element" },
                new() { Name = "traits", Type = DataColumnType.Flags, FlagNames = ["FLIES", "UNDEAD", "BOSS"] },
                new() { Name = "xp", Type = DataColumnType.Int32 },
            ],
        };
        monsters.Rows.Add(["MON_RAT", "Giant Rat", "8", "3", "ELEM_NONE", "", "5"]);
        monsters.Rows.Add(["MON_BAT", "Cave Bat", "6", "4", "ELEM_NONE", "FLIES", "7"]);
        monsters.Rows.Add(["MON_WISP", "Fire Wisp", "14", "7", "ELEM_FIRE", "FLIES", "20"]);
        monsters.Rows.Add(["MON_LICH", "Lich King", "240", "30", "ELEM_ICE", "UNDEAD|BOSS", "500"]);
        set.Tables.Add(monsters);

        var loot = new DataTable
        {
            Name = "loot",
            Columns =
            [
                new() { Name = "monster", Type = DataColumnType.Reference, TargetTable = "monsters" },
                new() { Name = "item", Type = DataColumnType.String, StringLength = 16 },
                new() { Name = "gold", Type = DataColumnType.UInt16 },
                new() { Name = "rare", Type = DataColumnType.Bool },
            ],
        };
        loot.Rows.Add(["MON_RAT", "Rat Tail", "1", "false"]);
        loot.Rows.Add(["MON_LICH", "Crown of Frost", "400", "true"]);
        set.Tables.Add(loot);

        var quiz = new DataTable
        {
            Name = "quiz",
            Columns =
            [
                new() { Name = "question", Type = DataColumnType.String },
                new() { Name = "a", Type = DataColumnType.String },
                new() { Name = "b", Type = DataColumnType.String },
                new() { Name = "c", Type = DataColumnType.String },
                new() { Name = "d", Type = DataColumnType.String },
                new() { Name = "correct", Type = DataColumnType.Enum, EnumName = "Answer" },
                new() { Name = "points", Type = DataColumnType.UInt8, Min = 1, Max = 10 },
            ],
        };
        quiz.Rows.Add(["Which CPU powers the C64?", "6502", "6510", "Z80", "68000", "ANS_B", "2"]);
        quiz.Rows.Add(["Which chip is in the Amiga 500?", "Denise", "VIC-II", "Paula", "SID", "ANS_A", "3"]);
        set.Tables.Add(quiz);
        return set;
    }
}
