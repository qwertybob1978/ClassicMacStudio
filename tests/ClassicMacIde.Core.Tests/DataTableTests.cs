using System.Diagnostics;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Tests;

public sealed class DataTableTests
{
    [Fact]
    public void SampleIsValidAndRoundTripsThroughJson()
    {
        var set = DataSet.CreateSample();
        Assert.Empty(set.Validate());
        var again = DataSet.FromJson(set.ToJson());
        Assert.Equal(set.ToJson(), again.ToJson());
        Assert.Equal(3, again.Tables.Count);
        Assert.Equal(DataColumnType.Flags, again.FindTable("monsters")!.Columns[5].Type);
    }

    [Fact]
    public void LoadRejectsBadFiles()
    {
        Assert.Throws<InvalidDataException>(() => DataSet.FromJson("{ nope"));
        Assert.Throws<InvalidDataException>(() => DataSet.FromJson("{\"Format\":\"other\",\"Version\":1}"));
        Assert.Throws<InvalidDataException>(() => DataSet.FromJson("{\"Format\":\"cmdata\",\"Version\":99}"));
        Assert.Throws<InvalidDataException>(() => DataSet.FromJson("{\"Format\":\"cmdata\",\"Version\":1,\"Tables\":[{\"Name\":\"t\",\"Columns\":[{\"Name\":\"a\"}],\"Rows\":[[]]}]}"));
    }

    [Fact]
    public void SaveAndLoadFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".cmdata");
        try
        {
            DataSet.CreateSample().Save(path);
            Assert.Equal(3, DataSet.Load(path).Tables.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ValidationFindsRangeEnumReferenceAndLengthProblems()
    {
        var set = DataSet.CreateSample();
        var monsters = set.FindTable("monsters")!;
        monsters.Rows[0][2] = "1000";        // hp above Max 999
        monsters.Rows[1][3] = "abc";         // not a number
        monsters.Rows[2][4] = "ELEM_NOPE";   // unknown member
        monsters.Rows[3][1] = "A very long monster name"; // > 12
        monsters.Rows[3][5] = "WINGED";      // unknown flag
        set.FindTable("loot")!.Rows[0][0] = "MON_NONE";
        set.FindTable("loot")!.Rows[1][2] = "70000"; // exceeds uint16
        var issues = set.Validate();
        Assert.Equal(7, issues.Count);
        Assert.Contains(issues, issue => issue.Table == "monsters" && issue.Row == 0 && issue.Column == 2);
        Assert.Contains(issues, issue => issue.Table == "loot" && issue.Row == 0 && issue.Column == 0);
    }

    [Fact]
    public void ValidationFindsSchemaProblems()
    {
        var set = DataSet.CreateSample();
        var quiz = set.FindTable("quiz")!;
        quiz.Columns[1].Name = "question";   // duplicate
        quiz.Columns[2].Name = "2bad";       // not an identifier
        set.FindTable("loot")!.Columns[0].TargetTable = "ghosts";
        set.FindTable("monsters")!.Rows[1][0] = "MON_RAT"; // duplicate key
        var text = string.Join("\n", set.Validate().Select(issue => issue.ToString()));
        Assert.Contains("duplicate column", text);
        Assert.Contains("not a C identifier", text);
        Assert.Contains("unknown table 'ghosts'", text);
        Assert.Contains("unique C identifiers", text);
    }

    [Fact]
    public void EditingKeepsRowsAndColumnsAligned()
    {
        var set = DataSet.CreateSample();
        var table = set.FindTable("monsters")!;
        table.AddColumn(new DataColumn { Name = "speed", Type = DataColumnType.UInt8 }, set);
        Assert.All(table.Rows, row => Assert.Equal(8, row.Count));
        table.MoveColumn(7, 1);
        Assert.Equal("speed", table.Columns[1].Name);
        Assert.Equal("0", table.Rows[0][1]);
        Assert.Equal("Giant Rat", table.Rows[0][2]);
        table.RemoveColumn(1);
        table.AddRow(set);
        Assert.Equal("ELEM_NONE", table.Rows[4][4]);
        table.MoveRow(4, 0);
        Assert.Equal("MON_RAT", table.Rows[1][0]);
        table.RemoveRow(0);
        Assert.Equal(4, table.Rows.Count);
        table.RemoveColumn(0);
        Assert.Null(table.KeyColumn);
    }

    [Fact]
    public void CExportHasTypedefsDefinesAndInitializers()
    {
        var c = DataTableExporters.ToC(DataSet.CreateSample());
        Assert.Contains("#define ELEM_FIRE 1", c);
        Assert.Contains("#define MONSTERS_COUNT 4", c);
        Assert.Contains("#define MONSTERS_MON_LICH 3", c);
        Assert.Contains("#define MONSTERS_TRAITS_BOSS 0x04", c);
        Assert.Contains("    char name[13];", c);
        Assert.Contains("    const char *id;", c);
        Assert.Contains("    long xp;", c);
        Assert.Contains("const monsters_row monsters[4] = {", c);
        Assert.Contains("{ \"MON_LICH\", \"Lich King\", 240, 30, ELEM_ICE, 0x06, 500L }", c);
        Assert.Contains("{ 3, \"Crown of Frost\", 400, 1 }", c);
        Assert.Contains("\"Which CPU powers the C64\\?\"", c);
    }

    [Fact]
    public void CExportHonoursPlatformQualifiersAndRefusesInvalidData()
    {
        var far = DataTableExporters.ToC(DataSet.CreateSample(), DataCExportOptions.For("dos-x86"), ["quiz"]);
        Assert.Contains("const quiz_row __far quiz[2] = {", far);
        Assert.DoesNotContain("monsters", far);
        var mutable = DataTableExporters.ToC(DataSet.CreateSample(), new DataCExportOptions(UseConst: false));
        Assert.Contains("\nmonsters_row monsters[4]", mutable);

        var broken = DataSet.CreateSample();
        broken.FindTable("quiz")!.Rows[0][6] = "99";
        Assert.Throws<InvalidDataException>(() => DataTableExporters.ToC(broken));
    }

    [Fact]
    public void QuoteEscapesSpecialCharacters()
    {
        Assert.Equal("\"a\\\"b\\\\c\\n\\351\"", DataTableExporters.Quote("a\"b\\c\n\u00e9"));
    }

    [Fact]
    public void BinaryExportIsByteExactInBothByteOrders()
    {
        var set = new DataSet();
        set.Enums.Add(new DataEnum { Name = "E", Members = ["A", "B", "C"] });
        var table = new DataTable
        {
            Name = "t",
            Columns =
            [
                new() { Name = "a", Type = DataColumnType.Int16 },
                new() { Name = "b", Type = DataColumnType.UInt32 },
                new() { Name = "s", Type = DataColumnType.String, StringLength = 3 },
                new() { Name = "e", Type = DataColumnType.Enum, EnumName = "E" },
                new() { Name = "f", Type = DataColumnType.Bool },
                new() { Name = "g", Type = DataColumnType.Int8 },
            ],
        };
        table.Rows.Add(["-2", "0x01020304", "hi", "C", "true", "-1"]);
        set.Tables.Add(table);
        Assert.Equal(4 + 2 + 4 + 1 + 1 + 1 - 4 + 4, DataTableExporters.RowSize(set, table) + 0);
        Assert.Equal<byte>([0xFE, 0xFF, 0x04, 0x03, 0x02, 0x01, (byte)'h', (byte)'i', 0, 0, 2, 1, 0xFF], DataTableExporters.ToBinary(set, "t", bigEndian: false));
        Assert.Equal<byte>([0xFF, 0xFE, 0x01, 0x02, 0x03, 0x04, (byte)'h', (byte)'i', 0, 0, 2, 1, 0xFF], DataTableExporters.ToBinary(set, "t", bigEndian: true));
    }

    [Fact]
    public void BinaryReferencesFlagsAndPointerStrings()
    {
        var bytes = DataTableExporters.ToBinary(DataSet.CreateSample(), "loot", bigEndian: true);
        // per row: monster ref (1) + item char[17] + gold (2) + rare (1) = 21
        Assert.Equal(42, bytes.Length);
        Assert.Equal(0, bytes[0]);
        Assert.Equal((byte)'R', bytes[1]);
        Assert.Equal(3, bytes[21]);
        Assert.Equal(0x01, bytes[21 + 1 + 17]);   // gold 400 = 0x0190, big endian
        Assert.Equal(0x90, bytes[21 + 1 + 17 + 1]);
        Assert.Equal(1, bytes[41]);
    }

    [Fact]
    public void MacResourceExportWritesTemplateAndBigEndianData()
    {
        var set = DataSet.CreateSample();
        var tmpl = DataTableExporters.ToMacTemplate(set, "loot", 128);
        Assert.Contains("resource 'TMPL' (128, \"loot\")", tmpl);
        Assert.Contains("\"monster\", 'UBYT'", tmpl);
        Assert.Contains("\"item\", 'C017'", tmpl);
        Assert.Contains("\"gold\", 'UWRD'", tmpl);
        Assert.Contains("'LSTB'", tmpl);
        Assert.Contains("'LSTE'", tmpl);
        var data = DataTableExporters.ToMacResourceData(set, "loot", "LOOT", 128);
        Assert.Contains("data 'LOOT' (128, \"loot\") {", data);
        Assert.Contains("$\"0052617420546169", data);   // ref 0, "Rat Tai"
        Assert.Contains("0190", data);
    }

    [Fact]
    public void CsvRoundTripsQuotingAndImportsByHeader()
    {
        var set = DataSet.CreateSample();
        var quiz = set.FindTable("quiz")!;
        quiz.Rows[0][0] = "Line, with \"quotes\"\nand newline";
        var csv = DataTableExporters.ToCsv(quiz);
        var copy = DataSet.CreateSample();
        var target = copy.FindTable("quiz")!;
        target.Rows.Clear();
        DataTableExporters.ImportCsv(copy, target, csv);
        Assert.Equal(quiz.Rows, target.Rows);

        // reordered subset header: missing columns take defaults
        DataTableExporters.ImportCsv(copy, target, "points,correct\r\n5,ANS_C\r\n");
        Assert.Equal(["", "", "", "", "", "ANS_C", "5"], target.Rows[0]);
    }

    [Fact]
    public void CsvImportRejectsBadInput()
    {
        var set = DataSet.CreateSample();
        var quiz = set.FindTable("quiz")!;
        Assert.Throws<InvalidDataException>(() => DataTableExporters.ImportCsv(set, quiz, ""));
        Assert.Throws<InvalidDataException>(() => DataTableExporters.ImportCsv(set, quiz, "nope\r\n1\r\n"));
        Assert.Throws<InvalidDataException>(() => DataTableExporters.ImportCsv(set, quiz, "points,correct\r\n1\r\n"));
        Assert.Throws<InvalidDataException>(() => DataTableExporters.ImportCsv(set, quiz, "points\r\n\"1\r\n"));
    }

    [Fact]
    public void EditorIsVisibleOnEveryPlatform()
    {
        foreach (var id in new[] { "mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80" })
        {
            Assert.True(DataEditorVisibility.IsVisible(id));
        }

        Assert.False(DataEditorVisibility.IsVisible(""));
    }

    [Theory]
    [InlineData("c64")]
    [InlineData("apple2")]
    public void GeneratedCCompilesWithCc65(string target)
    {
        var cc65 = FindCc65();
        if (cc65 is null)
        {
            return; // cc65 is a local, git-ignored tool.
        }

        var source = DataTableExporters.ToC(DataSet.CreateSample()) + "\r\nint main(void) { return quiz[1].points + monsters[MONSTERS_MON_LICH].hp + loot[0].monster; }\r\n";
        var directory = Directory.CreateTempSubdirectory("datac");
        try
        {
            var input = Path.Combine(directory.FullName, "data.c");
            File.WriteAllText(input, source);
            var start = new ProcessStartInfo(Path.Combine(cc65.FullName, "bin", "cc65.exe"))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = directory.FullName,
            };
            start.Environment["CC65_HOME"] = cc65.FullName;
            foreach (var argument in new[] { "--standard", "c89", "-t", target, "-o", Path.Combine(directory.FullName, "data.s"), input })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, errors);
            var assembly = File.ReadAllText(Path.Combine(directory.FullName, "data.s"));
            Assert.Contains("_monsters", assembly);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static DirectoryInfo? FindCc65()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ".local-tools", "cc65");
            if (File.Exists(Path.Combine(candidate, "bin", "cc65.exe")))
            {
                return new DirectoryInfo(candidate);
            }
        }

        var fallback = @"D:\Repository\retro\ClassicMacStudio\.local-tools\cc65";
        return File.Exists(Path.Combine(fallback, "bin", "cc65.exe")) ? new DirectoryInfo(fallback) : null;
    }
}
