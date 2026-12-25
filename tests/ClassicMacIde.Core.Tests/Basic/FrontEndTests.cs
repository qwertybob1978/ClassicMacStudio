using System.Diagnostics;
using System.Text;
using ClassicMacIde.Core.Basic;

namespace ClassicMacIde.Core.Tests.Basic;

public sealed class FrontEndTests
{
    [Theory]
    [InlineData("PRINT \"a", 1, "string")]
    [InlineData("x = 1\ny = \"two\"", 2, "")]
    [InlineData("GOTO Nowhere", 1, "Nowhere")]
    [InlineData("DIM a(3)\nPRINT b(1)", 2, "")]
    [InlineData("FOR i = 1 TO 3\nPRINT i", 1, "NEXT")]
    [InlineData("IF 1 THEN\nPRINT", 1, "END IF")]
    [InlineData("FOR i = 1 TO 2\nL:\nNEXT\nGOTO L", 4, "")]
    [InlineData("OPTION EXPLICIT\nx = 1", 2, "x")]
    [InlineData("SCREEN 13", 1, "not available yet")]
    [InlineData("#INCLUDE \"missing.bas\"", 1, "missing.bas")]
    [InlineData("#INCLUDE \"..\\..\\x.bas\"", 1, "outside")]
    [InlineData("#INCLUDE \"a.h\"", 1, "C and assembler")]
    [InlineData("#IF HAS(\"teleport\")\n#END IF", 1, "not a capability")]
    [InlineData("#IF 1\nPRINT", 1, "")]
    [InlineData("Ten:\nTen:", 2, "")]
    public void MistakesAreReportedAtTheirLine(string program, int line, string part)
    {
        var analysis = BasicTestTools.Analyze(program);

        var error = analysis.Diagnostics.First(item => item.Severity == BasicSeverity.Error);
        Assert.Equal(line, error.Line);
        Assert.Contains(part, error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(analysis.Program);
    }

    [Fact]
    public void ErrorsOfAnIncludedFileNameThatFile()
    {
        var directory = BasicTestTools.NewProject("#INCLUDE \"parts/a.bas\"\n", new Dictionary<string, string> { ["parts/a.bas"] = "\nPRINT (\n" });
        using var cleanup = BasicTestTools.Cleanup(directory);

        var analysis = BasicFrontEnd.Analyze(directory, BasicTargets.For("dos-x86", ""));

        var error = analysis.Diagnostics.First();
        Assert.EndsWith("a.bas", error.File);
        Assert.Equal(2, error.Line);
    }

    [Fact]
    public void UnsavedEditorTextIsChecked()
    {
        var directory = BasicTestTools.NewProject("PRINT 1\n");
        using var cleanup = BasicTestTools.Cleanup(directory);
        var overlay = new Dictionary<string, string> { [BasicFrontEnd.MainPath(directory)] = "PRINT (" };

        var analysis = BasicFrontEnd.Analyze(directory, BasicTargets.For("c64", "c64-pal"), new DiskBasicFiles(overlay));

        Assert.True(analysis.HasErrors);
    }

    [Fact]
    public void ColorOnAOneColourMachineWarnsUnlessAccepted()
    {
        Assert.Contains(BasicTestTools.Analyze("COLOR 1", "apple2", "apple-iie").Diagnostics, item => item.Severity == BasicSeverity.Warning);
        Assert.Empty(BasicTestTools.Analyze("OPTION ACCEPT \"colors\"\nCOLOR 1", "apple2", "apple-iie").Diagnostics);
    }

    [Theory]
    [InlineData("apple2", "apple-iie", "t = TIMER")]
    [InlineData("cpm-z80", "c128-cpm", "SLEEP 2")]
    public void AMachineWithoutAClockRejectsTimedStatements(string platform, string profile, string program)
    {
        Assert.True(BasicTestTools.Analyze(program, platform, profile).HasErrors);
    }

    /// <summary>Garbled programs give diagnostics, never an exception or a hang.</summary>
    [Fact]
    public void RandomInputDoesNotCrashTheFrontEnd()
    {
        string[] pieces =
        [
            "PRINT", "IF", "THEN", "ELSE", "END", "FOR", "NEXT", "TO", "DO", "LOOP", "SUB", "FUNCTION", "DIM", "AS", "DATA", "READ",
            "(", ")", ",", ";", ":", "=", "+", "-", "*", "\\", "<", ">", "\"", "'", "a", "b$", "1", "32768", "&H", "#IF", "#INCLUDE",
            " ", " ", " ", "\n", "\n", "_", "NOT", "ON", "GOTO", "GOSUB", "INPUT", "LINE", "MID$", "CONST", "OPTION", "BASE", "é",
        ];
        var directory = BasicTestTools.NewProject("");
        using var cleanup = BasicTestTools.Cleanup(directory);
        var target = BasicTargets.For("c64", "c64-pal");
        var random = new Random(1234);
        for (var run = 0; run < 3000; run++)
        {
            var text = new StringBuilder();
            for (var i = random.Next(1, 60); i > 0; i--) text.Append(pieces[random.Next(pieces.Length)]).Append(random.Next(3) == 0 ? "" : " ");
            var overlay = new Dictionary<string, string> { [BasicFrontEnd.MainPath(directory)] = text.ToString() };
            var analysis = BasicFrontEnd.Analyze(directory, target, new DiskBasicFiles(overlay));
            if (analysis.Program is not null) BasicBuild.Translate(analysis.Program, "cbm");
        }
    }

    /// <summary>The editor checks while the user types: 5,000 lines in well under half a second on a busy PC.</summary>
    [Fact]
    public void FiveThousandLinesAreCheckedQuickly()
    {
        var program = new StringBuilder();
        for (var i = 0; i < 1000; i++)
        {
            program.Append($"a{i} = {i} + 2 * 3\nIF a{i} > 3 THEN PRINT \"x\"; a{i}\nFOR j = 1 TO 3\n  b$ = LEFT$(\"abc\", 2) + \"d\"\nNEXT j\n");
        }

        var directory = BasicTestTools.NewProject(program.ToString());
        using var cleanup = BasicTestTools.Cleanup(directory);
        var target = BasicTargets.For("c64", "c64-pal");
        BasicFrontEnd.Analyze(directory, target);
        var watch = Stopwatch.StartNew();
        var analysis = BasicFrontEnd.Analyze(directory, target);
        watch.Stop();

        Assert.False(analysis.HasErrors, string.Join("\n", analysis.Diagnostics.Take(3)));
        Assert.True(watch.ElapsedMilliseconds < 500, $"{watch.ElapsedMilliseconds} ms");
    }
}
