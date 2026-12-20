using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class ClassicMacIdeSettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "cms-settings-" + Guid.NewGuid().ToString("N"));

    private ClassicMacIdeSettingsStore Store() =>
        new(Path.Combine(_directory, "nested", "settings.json"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void MissingFileYieldsDefaults()
    {
        var settings = Store().Load();

        Assert.Equal(nameof(MacEmulator.MiniVmac), settings.Emulator);
        Assert.Empty(settings.RecentProjects);
        Assert.Equal(8, settings.GridSpacing);
        Assert.True(settings.ToolboxPaneVisible);
    }

    [Fact]
    public void SettingsRoundTripAndCreateTheDirectory()
    {
        var store = Store();
        var original = new ClassicMacIdeSettings
        {
            Emulator = nameof(MacEmulator.BasiliskII),
            BasiliskSerialA = "COM31",
            GridSpacing = 16,
            Zoom = "200%",
            RulersVisible = false,
            BuildOutputVisible = true,
            Window = new WindowPlacement(10, 20, 1000, 700, true),
            ToolPaths = new Dictionary<string, string> { ["rom"] = @"C:\roms\cc.rom" },
        }.WithRecentProject(@"C:\p\a.cmideproj");

        store.Save(original);
        var loaded = store.Load();

        Assert.Equal(nameof(MacEmulator.BasiliskII), loaded.Emulator);
        Assert.Equal("COM31", loaded.BasiliskSerialA);
        Assert.Equal(16, loaded.GridSpacing);
        Assert.Equal("200%", loaded.Zoom);
        Assert.False(loaded.RulersVisible);
        Assert.True(loaded.BuildOutputVisible);
        Assert.Equal(new WindowPlacement(10, 20, 1000, 700, true), loaded.Window);
        Assert.Equal(@"C:\roms\cc.rom", loaded.ToolPaths["rom"]);
        Assert.Single(loaded.RecentProjects);
        Assert.False(File.Exists(store.Path + ".tmp"));
    }

    [Fact]
    public void CorruptFileYieldsDefaultsAndIsKept()
    {
        var store = Store();
        Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
        File.WriteAllText(store.Path, "{ not json");

        var settings = store.Load();

        Assert.Equal(8, settings.GridSpacing);
        Assert.True(File.Exists(store.Path + ".bad"));
    }

    [Fact]
    public void OutOfRangeValuesAreNormalized()
    {
        var store = Store();
        Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
        File.WriteAllText(
            store.Path,
            """{"emulator":"Nope","zoom":"777%","gridSpacing":9999,"window":{"left":0,"top":0,"width":5,"height":5,"maximized":false}}""");

        var settings = store.Load();

        Assert.Equal(nameof(MacEmulator.MiniVmac), settings.Emulator);
        Assert.Equal(64, settings.GridSpacing);
        Assert.Equal("Fit", settings.Zoom);
        Assert.Null(settings.Window);
    }

    [Fact]
    public void RecentProjectsAreDeduplicatedNewestFirstAndBounded()
    {
        var settings = new ClassicMacIdeSettings();
        for (var i = 0; i < 15; i++)
        {
            settings = settings.WithRecentProject($@"C:\p\{i}.cmideproj");
        }

        settings = settings.WithRecentProject(@"C:\P\5.CMIDEPROJ");

        Assert.Equal(ClassicMacIdeSettings.MaxRecentProjects, settings.RecentProjects.Count);
        Assert.Equal(@"C:\P\5.CMIDEPROJ", settings.RecentProjects[0]);
        Assert.Single(settings.RecentProjects, path =>
            path.Equals(@"C:\p\5.cmideproj", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(@"C:\p\0.cmideproj", settings.RecentProjects);
    }

    [Fact]
    public void RemovingARecentProjectIsCaseInsensitive()
    {
        var settings = new ClassicMacIdeSettings()
            .WithRecentProject(@"C:\p\a.cmideproj")
            .WithoutRecentProject(@"c:\P\A.cmideproj");

        Assert.Empty(settings.RecentProjects);
    }
}
