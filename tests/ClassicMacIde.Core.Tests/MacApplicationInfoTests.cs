using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MacApplicationInfoTests
{
    private readonly DesignerWidgetRegistry _registry = ClassicMacWidgetCatalog.CreateRegistry();

    private ClassicMacProject Project(MacApplicationInfo? info) =>
        new(
            "App",
            "mac-se-68k",
            "Window",
            [_registry.CreateControl("button-1", "button", 10, 10)],
            applicationInfo: info);

    private static MacTargetProfile Se => MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k");

    private string Rez(MacApplicationInfo? info) =>
        MacFormCodeGenerator.Generate(
            Se,
            "DesignerForm",
            "Window",
            "MainForm",
            [_registry.CreateControl("button-1", "button", 10, 10)],
            _registry,
            applicationInfo: info).ResourceSource;

    [Fact]
    public void NoApplicationInfoKeepsTheOriginalSizeResourceAndAddsNothing()
    {
        var rez = Rez(null);

        Assert.Contains("256 * 1024,", rez, StringComparison.Ordinal);
        Assert.Contains("canBackground,", rez, StringComparison.Ordinal);
        Assert.Contains("is32BitCompatible,", rez, StringComparison.Ordinal);
        Assert.DoesNotContain("'vers'", rez, StringComparison.Ordinal);
        Assert.DoesNotContain("BNDL", rez, StringComparison.Ordinal);
        Assert.DoesNotContain("CREATOR", MacFormCodeGenerator.Generate(
            Se, "DesignerForm", "W", "MainForm",
            [_registry.CreateControl("button-1", "button", 10, 10)], _registry).CMakeLists);
    }

    [Fact]
    public void DefaultInfoGeneratesTheSameSizeResourceAsNoInfo()
    {
        var withDefault = Rez(MacApplicationInfo.Default);
        var size = withDefault[..withDefault.IndexOf("#include \"Types.r\"", StringComparison.Ordinal)];

        Assert.Equal(Rez(null).TrimEnd(), size.TrimEnd());
    }

    [Fact]
    public void VersionAndMemorySettingsReachTheResources()
    {
        var rez = Rez(new MacApplicationInfo
        {
            Version = "1.2.3",
            VersionNote = "Test build",
            PreferredMemoryKb = 512,
            MinimumMemoryKb = 384,
            CanRunInBackground = false,
            Is32BitClean = false,
        });

        Assert.Contains("512 * 1024,", rez, StringComparison.Ordinal);
        Assert.Contains("384 * 1024", rez, StringComparison.Ordinal);
        Assert.Contains("cannotBackground,", rez, StringComparison.Ordinal);
        Assert.Contains("not32BitCompatible,", rez, StringComparison.Ordinal);
        Assert.Contains("resource 'vers' (1)", rez, StringComparison.Ordinal);
        Assert.Contains("resource 'vers' (2)", rez, StringComparison.Ordinal);
        Assert.Contains("0x01, 0x23, release, 0x00, verUS, \"1.2.3\", \"1.2.3, Test build\"", rez, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1", 0x01, 0x00)]
    [InlineData("1.5", 0x01, 0x50)]
    [InlineData("12.3.4", 0x12, 0x34)]
    [InlineData("99.9.9", 0x99, 0x99)]
    public void VersionIsEncodedAsBcd(string version, int major, int rest)
    {
        var bcd = new MacApplicationInfo { Version = version }.VersionBcd();

        Assert.Equal((major, rest), bcd);
    }

    [Fact]
    public void FinderIconEmitsBundleSignatureAndIcon()
    {
        var info = new MacApplicationInfo { CreatorCode = "MSdk", IncludeFinderIcon = true };
        var rez = Rez(info);

        Assert.Contains("resource 'BNDL' (128)", rez, StringComparison.Ordinal);
        Assert.Contains("'MSdk', 0,", rez, StringComparison.Ordinal);
        Assert.Contains("resource 'FREF' (128) { 'APPL', 0, \"\" };", rez, StringComparison.Ordinal);
        Assert.Equal(64, rez.Split('\n').Count(l => l.TrimStart().StartsWith("$\"", StringComparison.Ordinal)));
        Assert.Contains(
            "CREATOR \"MSdk\"",
            MacFormCodeGenerator.Generate(
                Se, "DesignerForm", "W", "MainForm",
                [_registry.CreateControl("button-1", "button", 10, 10)], _registry,
                applicationInfo: info).CMakeLists);
    }

    [Fact]
    public void DefaultIconHasAMaskCoveringEveryIconPixel()
    {
        var bytes = MacApplicationInfo.DefaultIcon.Create();

        Assert.Equal(256, bytes.Length);
        for (var i = 0; i < 128; i++)
        {
            Assert.Equal(0, bytes[i] & ~bytes[128 + i]);
        }

        Assert.Contains(bytes.Take(128), b => b != 0);
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("ABCDE")]
    [InlineData("AB\"D")]
    [InlineData("AB'D")]
    [InlineData("abcd")]
    public void BadCreatorCodesAreRejected(string creator) =>
        Assert.Throws<ArgumentException>(() =>
            new MacApplicationInfo { CreatorCode = creator }.Validate());

    [Theory]
    [InlineData("")]
    [InlineData("1.2.3.4")]
    [InlineData("100")]
    [InlineData("1.10")]
    [InlineData("a")]
    public void BadVersionsAreRejected(string version) =>
        Assert.Throws<ArgumentException>(() =>
            new MacApplicationInfo { Version = version }.Validate());

    [Fact]
    public void MemoryAndIconRulesAreEnforced()
    {
        Assert.Throws<ArgumentException>(() =>
            new MacApplicationInfo { PreferredMemoryKb = 100, MinimumMemoryKb = 200 }.Validate());
        Assert.Throws<ArgumentException>(() =>
            new MacApplicationInfo { PreferredMemoryKb = 8 }.Validate());
        Assert.Throws<ArgumentException>(() =>
            new MacApplicationInfo { IncludeFinderIcon = true }.Validate());
        new MacApplicationInfo { CreatorCode = "????" }.Validate();
        new MacApplicationInfo { CreatorCode = "MS12" }.Validate();
    }

    [Fact]
    public void ApplicationInfoRoundTripsThroughTheProjectFile()
    {
        var info = new MacApplicationInfo
        {
            CreatorCode = "MSdk",
            Version = "2.1",
            PreferredMemoryKb = 640,
            MinimumMemoryKb = 512,
            IncludeFinderIcon = true,
        };

        var json = ClassicMacProjectSerializer.Serialize(Project(info));
        var loaded = ClassicMacProjectSerializer.Deserialize(json, _registry);

        Assert.Equal(info, loaded.ApplicationInfo);
        Assert.Null(ClassicMacProjectSerializer.Deserialize(
            ClassicMacProjectSerializer.Serialize(Project(null)), _registry).ApplicationInfo);
    }

    [Fact]
    public void InvalidApplicationInfoInAFileIsRejectedOnLoad()
    {
        var json = ClassicMacProjectSerializer.Serialize(Project(new MacApplicationInfo()))
            .Replace("\"creatorCode\": \"????\"", "\"creatorCode\": \"ab\"", StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() =>
            ClassicMacProjectSerializer.Deserialize(json, _registry));
    }

    [RetroFact]
    public void ProjectWithCreatorVersionAndIconCompilesWithRetro68()
    {
        var project = Project(new MacApplicationInfo
        {
            CreatorCode = "MSdk",
            Version = "1.2.3",
            VersionNote = "compile test",
            PreferredMemoryKb = 384,
            MinimumMemoryKb = 256,
            IncludeFinderIcon = true,
        });

        var (success, output) = RetroCompileTests.Compile(project, "missing", "app-info");

        Assert.True(success, output);
    }
}
