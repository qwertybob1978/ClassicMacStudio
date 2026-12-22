using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Tests;

public sealed class StartWizardTests
{
    [Fact]
    public void RecentListKeepsTwentyNewestFirst()
    {
        var settings = new ClassicMacIdeSettings();
        for (var i = 0; i < 30; i++)
        {
            settings = settings.WithRecentProject($@"C:\p\{i}.cmideproj");
        }

        var rows = RecentProjectCatalog.Entries(settings, _ => true, _ => "mac");

        Assert.Equal(20, ClassicMacIdeSettings.MaxRecentProjects);
        Assert.Equal(20, rows.Count);
        Assert.Equal(@"C:\p\29.cmideproj", rows[0].Path);
        Assert.Equal(@"C:\p\10.cmideproj", rows[^1].Path);
    }

    [Fact]
    public void ReopeningMovesAProjectToTheFrontWithoutDuplicates()
    {
        var settings = new ClassicMacIdeSettings()
            .WithRecentProject(@"C:\p\a.cmideproj")
            .WithRecentProject(@"C:\p\b.cmideproj")
            .WithRecentProject(@"C:\P\A.CMIDEPROJ");

        var rows = RecentProjectCatalog.Entries(settings, _ => true, _ => null);

        Assert.Equal(2, rows.Count);
        Assert.Equal(@"C:\P\A.CMIDEPROJ", rows[0].Path);
        Assert.NotNull(rows[0].LastOpened);
    }

    [Fact]
    public void MissingFilesAreFlaggedAndCanBePruned()
    {
        var settings = new ClassicMacIdeSettings()
            .WithRecentProject(@"C:\p\gone.cmideproj")
            .WithRecentProject(@"C:\p\here.cmideproj");
        bool Exists(string path) => path.EndsWith("here.cmideproj", StringComparison.Ordinal);

        var rows = RecentProjectCatalog.Entries(settings, Exists, _ => "dos-x86");

        Assert.True(rows[0].Exists);
        Assert.Equal("dos-x86", rows[0].PlatformId);
        Assert.False(rows[1].Exists);
        Assert.Null(rows[1].PlatformId);
        var pruned = RecentProjectCatalog.PruneMissing(settings, Exists);
        Assert.Equal([@"C:\p\here.cmideproj"], pruned.RecentProjects);
    }

    [Fact]
    public void RecentProjectsAndStartupFlagSurviveASave()
    {
        var path = Path.Combine(Path.GetTempPath(), "cms-start-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var store = new ClassicMacIdeSettingsStore(path);
            store.Save(new ClassicMacIdeSettings { ShowStartWizard = false }.WithRecentProject(@"C:\p\a.cmideproj"));
            var loaded = store.Load();
            Assert.False(loaded.ShowStartWizard);
            Assert.Single(loaded.RecentProjects);
            Assert.True(loaded.RecentProjectOpened.ContainsKey(@"C:\p\a.cmideproj"));
            Assert.True(new ClassicMacIdeSettings().ShowStartWizard);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}

public sealed class PlatformMenuTests
{
    [Theory]
    [InlineData("dos-x86")]
    [InlineData("amiga")]
    [InlineData("c64")]
    [InlineData("apple2")]
    [InlineData("cpm-z80")]
    public void NonMacPlatformsShowNoMacItems(string platformId)
    {
        foreach (var command in PlatformRelevance.MacOnly)
        {
            Assert.False(PlatformRelevance.IsVisible(platformId, command), $"{command} for {platformId}");
        }

        Assert.True(PlatformRelevance.IsVisible(platformId, PlatformCommand.TargetProfile));
        Assert.True(PlatformRelevance.IsVisible(platformId, PlatformCommand.BuildAndRun));
    }

    [Fact]
    public void MacShowsItsItemsAndNotTheNativeDosPreview()
    {
        foreach (var command in PlatformRelevance.MacOnly)
        {
            Assert.True(PlatformRelevance.IsVisible("mac", command), command.ToString());
        }

        Assert.False(PlatformRelevance.IsVisible("mac", PlatformCommand.NativePreview));
        Assert.True(PlatformRelevance.IsVisible("dos-x86", PlatformCommand.NativePreview));
    }

    [Fact]
    public void NoProjectShowsANeutralSet()
    {
        foreach (var command in PlatformRelevance.MacOnly)
        {
            Assert.False(PlatformRelevance.IsVisible(null, command));
        }

        Assert.Equal(PlatformCommandState.Disabled, PlatformRelevance.StateOf(null, PlatformCommand.CleanBuild));
        Assert.NotNull(PlatformRelevance.DisabledReason(null, PlatformCommand.CleanBuild));
    }

    [Fact]
    public void EveryCatalogPlatformIsKnownToTheTable()
    {
        var ids = RetroPlatformCatalog.CreateDefault().All.Select(platform => platform.Id).ToHashSet();
        Assert.Subset(ids, PlatformRelevance.PlatformIds.ToHashSet());
        Assert.Subset(PlatformRelevance.PlatformIds.ToHashSet(), ids);
    }

    [Fact]
    public void TargetProfilesBelongToTheirPlatform()
    {
        foreach (var platform in RetroPlatformCatalog.CreateDefault().All.OfType<IDesignerPlatform>())
        {
            Assert.NotEmpty(platform.TargetProfiles);
            if (platform.Id != "mac")
            {
                Assert.DoesNotContain(platform.TargetProfiles, profile => profile.DisplayName.Contains("Macintosh", StringComparison.OrdinalIgnoreCase));
            }
        }
    }
}
