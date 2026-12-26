using System.Text.RegularExpressions;
using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Petwin;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>
/// The graphics statements of RetroBASIC and the C libraries under them: <c>c64gfx</c> and <c>retro_graphics</c>.
/// </summary>
public sealed partial class GraphicsTests
{
    private const string Program = """
        OPTION EXPLICIT
        DIM c, t$
        SCREEN 2, 6
        SPLIT 12
        PSET (1, 2)
        PSET (3, 4), 5
        PRESET (1, 2)
        LINE (0, 0)-(10, 10)
        LINE (0, 0)-(10, 10), 4, B
        LINE (0, 0)-(10, 10), , BF
        CIRCLE (50, 50), 20, 7
        SCREEN 1
        t$ = "hi"
        DRAWTEXT 1, 2, t$ + "!", 15
        c = POINT(3, 4)
        CLS
        CLS 1
        SPLIT 0
        SCREEN 0
        """;

    [GeneratedRegex(@"```basic c64\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex Example();

    [Theory]
    [InlineData("c64", "c64-pal")]
    [InlineData("c64u", PlatformFamily.UltimateU64)]
    [InlineData("c64", C128Native.Vic40)]
    public void GraphicsStatementsAreAcceptedWhereTheLibraryRuns(string platform, string profile)
    {
        var analysis = BasicTestTools.Analyze(Program, platform, profile);
        Assert.True(analysis.Program is not null && analysis.Diagnostics.Count == 0, string.Join("\n", analysis.Diagnostics));

        var files = BasicBuild.Translate(analysis.Program!, "cbm");
        var main = files["main.c"];
        foreach (var call in new[]
                 {
                     "rgfx_screen(2, (unsigned char)6)", "rgfx_split(12)", "rgfx_pset(1, 2, RCON_KEEP)", "rgfx_preset(",
                     "rgfx_line(", "rgfx_box(", "rgfx_bar(", "rgfx_circle(50, 50, 20, (unsigned char)7)", "rgfx_text(",
                     "rgfx_point(", "rgfx_cls(", "rb_screen_hook = rgfx_close;",
                 })
        {
            Assert.Contains(call, main);
        }

        foreach (var file in new[] { "retro_graphics.c", "c64gfx.c", "c64gfx.h", "splitscreen.c", SplitScreenProject.InterruptFile })
        {
            Assert.Contains(file, files.Keys);
        }
    }

    [Theory]
    [InlineData("dos-x86", "")]
    [InlineData("vic20", ClassicComputers.Vic20Ram32K)]
    public void OtherMachinesSayThatTheyHaveNoGraphics(string platform, string profile)
    {
        var analysis = BasicTestTools.Analyze("SCREEN 1", platform, profile);
        Assert.Contains(analysis.Diagnostics, item => item.ToString().Contains("has no graphics", StringComparison.Ordinal));
    }

    [Fact]
    public void GraphicsAndWindowsDoNotMix()
    {
        var analysis = BasicTestTools.Analyze("WINDOW w \"t\", 1, 1, 20, 8\nEND WINDOW\nSCREEN 1", "c64", "c64-pal");
        Assert.True(analysis.Program is null);
    }

    [Fact]
    public void TheWordsStayNamesWhereTheyAreAssigned()
    {
        var analysis = BasicTestTools.Analyze("DIM line(2)\nscreen = 1\nsplit = 2\nline(1) = 3\nPRINT screen + split");
        Assert.Empty(analysis.Diagnostics);
    }

    [Fact]
    public void WindowsAndOtherProfilesDoNotOfferTheTemplate()
    {
        Assert.Contains(BasicTemplates.For("c64", "c64-pal", RetroSoftwareType.Desktop), item => item.Id == BasicTemplates.GraphicsId);
        Assert.DoesNotContain(BasicTemplates.For("vic20", ClassicComputers.Vic20Ram32K, RetroSoftwareType.Desktop),
            item => item.Id == BasicTemplates.GraphicsId);
    }

    public static IEnumerable<object[]> Examples() => Example().Matches(ReferenceTopics.Markdown.Replace("\r", ""))
        .Select((match, index) => new object[] { index, match.Groups[1].Value });

    [Theory]
    [MemberData(nameof(Examples))]
    public void ReferenceExamplesAreValidOnTheC64(int number, string program)
    {
        var analysis = BasicTestTools.Analyze(program, "c64", "c64-pal");
        Assert.True(analysis.Program is not null && analysis.Diagnostics.Count == 0, $"Example {number}:\n{string.Join("\n", analysis.Diagnostics)}");
    }

    /// <summary>The template and every statement, and a C program on c64gfx, build with cc65 for the C64 and C128.</summary>
    [BasicTheory(BasicHost.Sim65)]
    [InlineData("c64-pal")]
    [InlineData(C128Native.Vic40)]
    public void BuildsWithCc65(string profile)
    {
        var template = BasicTemplates.Create("c64", BasicTemplates.GraphicsId, "Demo",
            DesignerPlatforms.For("c64").TargetProfiles.First(item => item.Id == profile)).SourceFiles["main.bas"];
        foreach (var source in new[] { template, Program })
        {
            var directory = BasicTestTools.NewProject(source.Replace("\r", ""));
            using var cleanup = BasicTestTools.Cleanup(directory);
            var result = BasicBuild.Create("c64", profile, "graphics", directory, BasicTestTools.RepositoryRoot);
            Assert.True(result.Plan is not null, result.Problem + string.Join("\n", result.Diagnostics));
            var log = new List<string>();
            Assert.True(BasicBuildRunner.Execute(result.Plan!, log.Add), string.Join("\n", log));
        }

        var c = BasicTestTools.NewProject("");
        using var cCleanup = BasicTestTools.Cleanup(c);
        var folder = Path.Combine(c, "src");
        File.Delete(Path.Combine(folder, "main.bas"));
        Directory.CreateDirectory(Path.Combine(c, "build"));
        foreach (var (name, content) in C64BitmapLibrary.Files()) File.WriteAllText(Path.Combine(folder, name), content);
        File.WriteAllText(Path.Combine(folder, "main.c"), """
            #include "c64gfx.h"
            int main(void)
            {
                c64gfx_open(C64GFX_HIRES, 0);
                c64gfx_circle(160, 80, 40, 1);
                c64gfx_split(20);
                c64gfx_panel_print(0, 0, "Panel");
                c64gfx_close();
                return 0;
            }
            """);
        var plan = SourceBuildPlan.Create("c64", profile, "cdemo", c, BasicTestTools.RepositoryRoot);
        var output = new List<string>();
        Assert.True(plan.CanBuild && BasicBuildRunner.Execute(plan, output.Add), string.Join("\n", output));
    }
}
