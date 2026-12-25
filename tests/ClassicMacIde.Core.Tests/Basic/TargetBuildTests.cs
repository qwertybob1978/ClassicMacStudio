using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>
/// Every platform of the catalog has a RetroBASIC target or says why not, and a program that uses every part of the
/// runtime builds with every distinct compiler command of its hardware profiles. Hundreds of profiles differ only in
/// ways the compiler never sees (graphics cards, screen modes), so each command line is compiled once.
/// </summary>
public sealed class TargetBuildTests
{
    /// <summary>Touches every runtime module and every console function.</summary>
    internal const string Everything = """
        DIM names$(3)
        DATA 3, "text", 7
        READ n, t$, m
        RANDOMIZE TIMER
        r = INT(RND * 10) + SQR(n)
        CLS
        LOCATE 2, 1
        COLOR 7, 0
        BEEP
        PRINT "Hello"; r, t$
        INPUT "Name"; names$(1)
        LINE INPUT "Line: "; l$
        k$ = INKEY$
        SLEEP
        PRINT UCASE$(names$(1)) + MID$(l$, 1, 2); VAL("5"); STR$(m); HEX$(255)
        """;

    private static readonly string[] Cc65Platforms = ["c64", "c64u", "apple2", "atari8", "vic20", "pet", "plus4", "oric", "bbc"];
    private static readonly string[] Z88dkPlatforms = ["cpm-z80", "zx-spectrum", "msx", "cpc", "osborne1"];

    private static readonly string[] NativeDesktopPlatforms = ["atari-st", "archimedes", "riscpc"];

    public static IEnumerable<object[]> Cc65() => Cc65Platforms.Select(id => new object[] { id });

    public static IEnumerable<object[]> Z88dk() => Z88dkPlatforms.Select(id => new object[] { id });

    [Fact]
    public void EveryCompilerGroupIsCovered()
    {
        var covered = Cc65Platforms.Concat(Z88dkPlatforms).Concat(["dos-x86", "amiga"]).Concat(NativeDesktopPlatforms).Order(StringComparer.Ordinal);
        var supported = RetroPlatformCatalog.CreateDefault().All.Select(platform => platform.Id)
            .Where(BasicTargets.Supports).Order(StringComparer.Ordinal);

        Assert.Equal(supported, covered);
    }

    [Fact]
    public void EveryPlatformHasATargetOrAReason()
    {
        foreach (var platform in RetroPlatformCatalog.CreateDefault().All)
        {
            var reason = BasicTargets.Unsupported(platform.Id);
            Assert.True(BasicTargets.Supports(platform.Id) ? reason is null : !reason!.Contains("does not know"), platform.Id);
        }
    }

    [Fact]
    public void EveryRuntimeFileCarriesTheLicenceAndNoBasicFileReachesHardware()
    {
        foreach (var name in BasicBuild.RuntimeFileNames)
        {
            var text = BasicBuild.ReadRuntimeFile(name);
            Assert.Contains("Licensed under the GNU General Public License v3", text);
            Assert.Contains("linking exception", text);
            if (!name.StartsWith("rb_", StringComparison.Ordinal)) continue;
            // What BASIC needs and hardware provides belongs in a retro_ library that C programs can use too.
            foreach (var direct in new[] { "<conio.h>", "__asm__", "#asm", "int86", "volatile unsigned", "*(unsigned char *)", "<dos.h>", "<cbm.h>", "<proto/" })
            {
                Assert.False(text.Contains(direct, StringComparison.Ordinal), $"{name} reaches the hardware itself: {direct}");
            }
        }
    }

    [BasicTheory(BasicHost.Sim65)]
    [MemberData(nameof(Cc65))]
    public void TheRuntimeBuildsWithCc65(string platformId) => Build(platformId);

    [BasicTheory(BasicHost.Z88dk)]
    [MemberData(nameof(Z88dk))]
    public void TheRuntimeBuildsWithZ88dk(string platformId) => Build(platformId);

    // Open Watcom and amiga-gcc: a missing compiler is reported in the failure, never counted as a pass.
    [ToolTheory]
    [InlineData("dos-x86")]
    [InlineData("amiga")]
    public void TheRuntimeBuildsForDosAndAmiga(string platformId) => Build(platformId);

    [NativeDesktopTheory]
    [InlineData("atari-st")]
    [InlineData("archimedes")]
    [InlineData("riscpc")]
    public void TheRuntimeBuildsForTheDesktops(string platformId) => Build(platformId);

    private static void Build(string platformId)
    {
        var platform = (IDesignerPlatform)RetroPlatformCatalog.CreateDefault().All.First(item => item.Id == platformId);
        var usable = platform.TargetProfiles.Where(profile => BasicTargets.Unsupported(platformId, profile.Id) is null).ToArray();
        // Design-only profiles (graphics cards, screen modes without a runtime) add nothing for a text program.
        var buildable = usable.Where(profile => profile.BuildSupported).ToArray();
        var profiles = (buildable.Length > 0 ? buildable : usable).Select(profile => profile.Id).ToArray();
        Assert.NotEmpty(profiles);

        var built = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profileId in profiles)
        {
            Compile(platformId, profileId, Everything, built, second: Template("adventure.bas"));
        }

        // Windows and text files, with the first profile.
        // The window library does not fit beside a program in the memory of these machines; the user is told so.
        var window = Template("window.bas").Replace("{name}", "Demo");
        if (platformId is "bbc" or "vic20")
        {
            var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => Compile(platformId, profiles[0], window, built: null));
            Assert.NotNull(BasicBuild.Explain(failure.Message));
        }
        else
        {
            Compile(platformId, profiles[0], window, built: null);
        }
        if (BasicTargets.For(platformId, profiles[0]).Has("files") == true)
        {
            Compile(platformId, profiles[0], File.ReadAllText(Path.Combine(ConformanceTests.Folder, "files.bas")), built: null);
        }
    }

    private static string Template(string name)
    {
        using var stream = typeof(BasicTemplates).Assembly.GetManifestResourceStream("ClassicMacIde.Basic.Templates." + name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Compiles the program, and the second one, unless the same commands were already run.</summary>
    private static void Compile(string platformId, string profileId, string program, HashSet<string>? built, string? second = null)
    {
        var directory = BasicTestTools.NewProject(program.Replace("\r", ""));
        using var cleanup = BasicTestTools.Cleanup(directory);
        var result = BasicBuild.Create(platformId, profileId, "everything", directory, BasicTestTools.RepositoryRoot);
        Assert.True(result.Plan is not null, result.Problem + string.Join("\n", result.Diagnostics));
        var plan = result.Plan!;
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        // Disk tools and system files depend on the machine's installation; here the compiler is what counts.
        var compiles = plan.Steps
            .Where(step => Path.GetFileNameWithoutExtension(step.FileName) is "cl65" or "zcc" or "wcl" or "wsl" or "ca65" or "ld65" or "m68k-atari-mintelf-gcc")
            .ToArray();
        Assert.True(compiles.Length > 0, "No compiler: " + string.Join("; ", plan.Missing));
        var signature = string.Join('\n', compiles.Select(step => step.FileName + " " + string.Join(' ', step.Arguments)))
            .Replace(Path.GetFileName(directory), "project", StringComparison.OrdinalIgnoreCase);
        if (built is not null && !built.Add(signature)) return;
        foreach (var step in compiles)
        {
            var (code, output) = BasicBuildRunner.Run(step, TimeSpan.FromMinutes(2));
            Assert.True(code == 0, $"{platformId} {profileId}:\n{output}");
        }

        if (second is not null) Compile(platformId, profileId, second, built: null);
    }
}

/// <summary>Skipped unless Open Watcom and amiga-gcc are both installed (CMS_REQUIRE_CROSS_TOOLS=1: fails instead).</summary>
public sealed class ToolTheoryAttribute : TheoryAttribute
{
    public ToolTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("CMS_REQUIRE_CROSS_TOOLS") == "1") return;
        if (!Directory.Exists(Environment.GetEnvironmentVariable("WATCOM") ?? @"C:\WATCOM") || AmigaGccToolchain.Locate() is null)
        {
            Skip = "Open Watcom or amiga-gcc (WSL) is not installed.";
        }
    }
}

/// <summary>Skipped unless the Atari ST and RISC OS compilers are installed (CMS_REQUIRE_CROSS_TOOLS=1: fails instead).</summary>
public sealed class NativeDesktopTheoryAttribute : TheoryAttribute
{
    public NativeDesktopTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("CMS_REQUIRE_CROSS_TOOLS") == "1") return;
        if (AtariStToolchain.Locate(BasicTestTools.RepositoryRoot) is null || Environment.GetEnvironmentVariable("RISCOS_GCC") is null)
        {
            Skip = "The Atari ST and RISC OS compilers are not installed.";
        }
    }
}
