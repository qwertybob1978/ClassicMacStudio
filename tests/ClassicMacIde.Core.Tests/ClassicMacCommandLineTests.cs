using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class ClassicMacCommandLineTests
{
    [Fact]
    public void NoArgumentsStartNormally()
    {
        var line = ClassicMacCommandLine.Parse([]);

        Assert.False(line.SmokeTest);
        Assert.Null(line.ProjectPath);
        Assert.Null(line.Error);
    }

    [Fact]
    public void ProjectPathAndSmokeTestCombine()
    {
        var line = ClassicMacCommandLine.Parse(["--SMOKE-TEST", @"C:\p\a.cmideproj"]);

        Assert.True(line.SmokeTest);
        Assert.Equal(@"C:\p\a.cmideproj", line.ProjectPath);
        Assert.Null(line.Error);
    }

    [Fact]
    public void UnknownOptionAndExtraPathsAreErrors()
    {
        Assert.Contains("--nope", ClassicMacCommandLine.Parse(["--nope"]).Error);
        Assert.NotNull(ClassicMacCommandLine.Parse(["a.cmideproj", "b.cmideproj"]).Error);
    }
}
