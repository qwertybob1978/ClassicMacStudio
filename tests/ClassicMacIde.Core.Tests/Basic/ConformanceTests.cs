namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>
/// Every program in <c>Basic/Conformance</c> prints the same text on the PC compiler, on the 6502 (sim65) and on the
/// Z80 (z88dk-ticks). <c>name.in</c> holds the keys typed, <c>name.out</c> the expected output.
/// </summary>
public sealed class ConformanceTests
{
    public static string Folder => Path.Combine(BasicTestTools.RepositoryRoot, "tests", "ClassicMacIde.Core.Tests", "Basic", "Conformance");

    public static IEnumerable<object[]> Programs() =>
        Directory.GetFiles(Folder, "*.bas").Select(path => new object[] { Path.GetFileNameWithoutExtension(path) })
            .OrderBy(row => (string)row[0], StringComparer.Ordinal);

    private static void Check(BasicHost host, string name)
    {
        var program = File.ReadAllText(Path.Combine(Folder, name + ".bas"));
        var inputFile = Path.Combine(Folder, name + ".in");
        var input = File.Exists(inputFile) ? File.ReadAllText(inputFile) : "";
        var directory = BasicTestTools.NewProject(program);
        using var cleanup = BasicTestTools.Cleanup(directory);
        var run = BasicTestTools.Run(host, directory, input, trace: true);
        // CMS_UPDATE_BASIC_EXPECTED=1 rewrites the expected files from the PC compiler's run; review the diff.
        if (host == BasicHost.Gcc && Environment.GetEnvironmentVariable("CMS_UPDATE_BASIC_EXPECTED") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, name + ".out"), run.Output);
            return;
        }

        var expected = File.ReadAllText(Path.Combine(Folder, name + ".out")).Replace("\r", "");
        Assert.Equal(expected, run.Output);
    }

    [BasicTheory(BasicHost.Gcc)]
    [MemberData(nameof(Programs))]
    public void RunsOnGcc(string name) => Check(BasicHost.Gcc, name);

    [BasicTheory(BasicHost.Sim65)]
    [MemberData(nameof(Programs))]
    public void RunsOnThe6502(string name) => Check(BasicHost.Sim65, name);

    // z88dk-ticks has no file system that can append or remove, so the file program does not run there.
    public static IEnumerable<object[]> Z80Programs() => Programs().Where(row => (string)row[0] != "files");

    [BasicTheory(BasicHost.Z88dk)]
    [MemberData(nameof(Z80Programs))]
    public void RunsOnTheZ80(string name) => Check(BasicHost.Z88dk, name);
}

/// <summary>A theory that is skipped when the compiler is not installed.</summary>
public sealed class BasicTheoryAttribute : TheoryAttribute
{
    public BasicTheoryAttribute(BasicHost host) => Skip = BasicTestTools.SkipReason(host);
}

/// <summary>A fact that is skipped when the compiler is not installed.</summary>
public sealed class BasicFactAttribute : FactAttribute
{
    public BasicFactAttribute(BasicHost host) => Skip = BasicTestTools.SkipReason(host);
}
