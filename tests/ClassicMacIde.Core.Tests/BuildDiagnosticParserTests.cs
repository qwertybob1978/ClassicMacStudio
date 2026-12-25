using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class BuildDiagnosticParserTests
{
    // Recorded from a real Retro68 build (see RetroCompileTests); only the
    // linker lines below are written from the documented GNU ld format.
    private const string RealOutput = """
        gmake: Warning: File 'Makefile' has modification time 3.8 s in the future
        /mnt/d/Repository/retro/ClassicMacStudio/.local-tools/x/user_events.c: In function ‘Broken1’:
        /mnt/d/Repository/retro/ClassicMacStudio/.local-tools/x/user_events.c:175:34: error: implicit declaration of function ‘undefined_thing’ [-Wimplicit-function-declaration]
          175 | void Broken1(void) { int unused; undefined_thing(3); }
              |                                  ^~~~~~~~~~~~~~~
        /mnt/d/Repository/retro/ClassicMacStudio/.local-tools/x/user_events.c:177:30: error: expected ‘=’, ‘,’, ‘;’, ‘asm’ or ‘__attribute__’ before ‘bad’
        /mnt/d/Repository/retro/ClassicMacStudio/.local-tools/x/designer_form.r:47:10: error: syntax error
        gmake[2]: *** [CMakeFiles/DesignerForm.dir/build.make:104: CMakeFiles/DesignerForm.dir/user_events.c.obj] Error 1
        """;

    // Recorded from cl65 2.19, wcl 2.0, zcc +cpm and zsdcc compiling a source with a #line directive.
    [Theory]
    [InlineData("C:/x y/main.bas:7: Error: Undeclared identifier 'nothing'", "Undeclared identifier 'nothing'")]
    [InlineData("C:/x y/main.bas(7): Error! E1011: Symbol 'nothing' has not been declared", "E1011: Symbol 'nothing' has not been declared")]
    [InlineData("C:/x y/main.bas:7:17: fatal error: Unknown symbol: nothing", "Unknown symbol: nothing")]
    [InlineData("C:/x y/main.bas:7: error 20: Undefined identifier 'nothing'", "Undefined identifier 'nothing'")]
    public void EveryToolchainsErrorsAreLocated(string output, string message)
    {
        var found = Assert.Single(BuildDiagnosticParser.Parse(output));

        Assert.Equal("C:/x y/main.bas", found.File);
        Assert.Equal(7, found.Line);
        Assert.Equal(BuildDiagnosticSeverity.Error, found.Severity);
        Assert.Equal(message, found.Message);
    }

    [Fact]
    public void RealCompilerAndRezOutputYieldsLocatedErrors()
    {
        var found = BuildDiagnosticParser.Parse(RealOutput);

        Assert.Equal(3, found.Count);
        Assert.Equal(
            new BuildDiagnostic(
                @"D:\Repository\retro\ClassicMacStudio\.local-tools\x\user_events.c",
                175, 34, BuildDiagnosticSeverity.Error,
                "implicit declaration of function ‘undefined_thing’ [-Wimplicit-function-declaration]"),
            found[0]);
        Assert.Equal(177, found[1].Line);
        Assert.EndsWith("designer_form.r", found[2].File);
        Assert.Equal(47, found[2].Line);
        Assert.Equal("syntax error", found[2].Message);
    }

    [Fact]
    public void WarningsAndNotesKeepTheirSeverity()
    {
        var found = BuildDiagnosticParser.Parse(
            "a.c:3:5: warning: unused variable 'x'\na.c:2:1: note: declared here\n");

        Assert.Equal(
            [BuildDiagnosticSeverity.Warning, BuildDiagnosticSeverity.Note],
            found.Select(d => d.Severity));
    }

    [Fact]
    public void WindowsDrivePathsAreNotSplitAtTheColon()
    {
        var found = BuildDiagnosticParser.Parse(@"C:\proj\src\main.c:12:3: error: boom");

        Assert.Equal(@"C:\proj\src\main.c", found[0].File);
        Assert.Equal(12, found[0].Line);
    }

    [Fact]
    public void LinkerAndCMakeProblemsAreRecognized()
    {
        var found = BuildDiagnosticParser.Parse(
            "/mnt/c/p/designer_form.c:(.text+0x1a): undefined reference to `NoSuchFunction'\n" +
            "collect2: error: ld returned 1 exit status\n" +
            "CMake Error at CMakeLists.txt:8 (add_application):\n  Unknown keyword FOO\n");

        Assert.Equal(3, found.Count);
        Assert.Equal(@"C:\p\designer_form.c", found[0].File);
        Assert.Contains("undefined reference", found[0].Message);
        Assert.Null(found[1].File);
        Assert.Equal("CMakeLists.txt", found[2].File);
        Assert.Equal(8, found[2].Line);
        Assert.Equal("Unknown keyword FOO", found[2].Message);
    }

    [Fact]
    public void SourceEchoLinesAndMakeNoiseAreIgnored()
    {
        var found = BuildDiagnosticParser.Parse(
            "  175 | void f(void) { x; }\n      |                  ^\ngmake: *** [Makefile:91: all] Error 2\n[ 50%] Building C object\n");

        Assert.Empty(found);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyOutputHasNoDiagnostics(string? text) =>
        Assert.Empty(BuildDiagnosticParser.Parse(text));

    [Fact]
    public void ConsecutiveDuplicatesAreCollapsed()
    {
        var found = BuildDiagnosticParser.Parse("a.c:1:1: error: x\na.c:1:1: error: x\n");

        Assert.Single(found);
    }

    [RetroFact]
    public void ParsesTheRealOutputOfAFailedRetro68Build()
    {
        var broken = Path.Combine(Path.GetTempPath(), "cms-diag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(broken);
        try
        {
            File.WriteAllText(
                Path.Combine(broken, "user_events.c"),
                "#include \"designer_form.h\"\n\nvoid Oops(void) { undefined_thing(3); }\n");
            var project = ClassicMacProjectSerializer.Load(
                Path.Combine(AppContext.BaseDirectory, "Samples", "Notepad.cmideproj"),
                ClassicMacWidgetCatalog.CreateRegistry());

            var (success, output) = RetroCompileTests.Compile(project, broken, "diagnostics");
            var found = BuildDiagnosticParser.Parse(output);

            Assert.False(success);
            var error = Assert.Single(found, d =>
                d.Severity == BuildDiagnosticSeverity.Error &&
                d.File!.EndsWith("user_events.c", StringComparison.Ordinal));
            Assert.Equal(3, error.Line);
            Assert.True(File.Exists(error.File), $"Mapped path should exist: {error.File}");
        }
        finally
        {
            Directory.Delete(broken, recursive: true);
        }
    }
}
