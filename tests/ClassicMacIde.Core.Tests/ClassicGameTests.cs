using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The games of the Atari 8-bit, ZX Spectrum and VIC-20 platforms and the editors of their assets.</summary>
public sealed class ClassicGameTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-classic-game-");

    public void Dispose() => _root.Delete(recursive: true);

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private static SourceRetroPlatform Platform(string profileId) =>
        (SourceRetroPlatform)DesignerPlatforms.For(Profile(profileId).PlatformId);

    private static IReadOnlyList<string> Games(string profileId)
    {
        var platform = Platform(profileId);
        var version = platform.Versions[0];
        return [.. platform.GetTemplates(version, version.Hardware.Single(h => h.Id == profileId), RetroSoftwareType.Game).Select(t => t.Id)];
    }

    private string Create(string profileId, string templateId)
    {
        var directory = _root.CreateSubdirectory(profileId + "-" + templateId).FullName;
        GameWorkspace.CreateProject(Platform(profileId), templateId, Profile(profileId), Path.Combine(directory, "g.cmideproj"));
        return directory;
    }

    [Fact]
    public void EachMachineOffersTheGamesThatFitIt()
    {
        Assert.Contains("orbit-pinball+gfx", Games("zx-48k"));
        Assert.Contains("sunset-circuit+gfx", Games("atari-800"));
        Assert.DoesNotContain("orbit-pinball+gfx", Games("atari-800xl"));
        Assert.DoesNotContain("metro-planner+gfx", Games("atari-800xl"));
        foreach (var profile in new[] { "zx-48k", "zx-128k", "atari-800xl", "atari-800" })
        {
            Assert.DoesNotContain(Games(profile), id => id.StartsWith("hcm", StringComparison.Ordinal) || id.StartsWith("mars", StringComparison.Ordinal));
        }

        Assert.Equal(["portable-puzzle"], Games("vic20-unexpanded"));
        Assert.Equal(["portable-puzzle"], Games("vic20-3k"));
        Assert.Equal(["depot-shift", "portable-puzzle"], Games("vic20-8k").Order());
    }

    /// <summary>Every offered game can be created, and its art keeps to the machine's limits.</summary>
    [Theory]
    [InlineData("zx-48k")]
    [InlineData("atari-800xl")]
    [InlineData("vic20-8k")]
    public void EveryOfferedGameIsAWorkspaceWithValidAssets(string profileId)
    {
        foreach (var template in Games(profileId))
        {
            var directory = Create(profileId, template);
            Assert.Equal(ProjectKind.Game, EditorLayouts.KindOf(directory, "src", Profile(profileId).PlatformId));
            ClassicGameAssets.Refresh(directory, "src", Profile(profileId).PlatformId);
        }
    }

    [Theory]
    [InlineData("zx-48k")]
    [InlineData("atari-800xl")]
    public void SpriteEditsReachTheHeaderAndIllegalArtIsRefused(string profileId)
    {
        var platform = Profile(profileId).PlatformId;
        var directory = Create(profileId, "depot-shift+gfx");
        var path = GameWorkspace.FindData(directory, "src", "depot.cmsprites")!;
        var art = SpriteDataset.FromJson(File.ReadAllText(path));
        Assert.Equal(ClassicGameAssets.Palette(platform), art.Palette.Take(16));
        var header = Path.Combine(directory, "src", "retro_art.h");
        var before = File.ReadAllText(header);

        art.Sprites[0].Frames[0].Fill(1);
        File.WriteAllText(path, art.ToJson());
        ClassicGameAssets.Refresh(directory, "src", platform);
        var after = File.ReadAllText(header);
        Assert.NotEqual(before, after);
        Assert.Contains("/* FLOOR */ {\"11111111\"", after);

        if (platform != "zx-spectrum") return; // depot art is drawn doubled: every Atari art pixel is a whole pixel

        // Three colours in one 4 x 4 quadrant: one 8 x 8 cell of the doubled picture.
        art.Sprites[0].Frames[0].Set(0, 0, 2);
        art.Sprites[0].Frames[0].Set(1, 0, 5);
        File.WriteAllText(path, art.ToJson());
        var error = Assert.Throws<InvalidDataException>(() => ClassicGameAssets.Refresh(directory, "src", platform));
        Assert.Contains("floor", error.Message);
        Assert.Equal(after, File.ReadAllText(header));
    }

    [Fact]
    public void AtariPixelsOfSingleSizeArtAreTwoWide()
    {
        var bitmap = new IndexedBitmap(8, 8, 17);
        bitmap.Set(0, 0, 1);
        Assert.Single(ClassicGameAssets.Problems("atari8", "a", bitmap));
        bitmap.Set(1, 0, 1);
        Assert.Empty(ClassicGameAssets.Problems("atari8", "a", bitmap));
        ClassicGameAssets.Reduce("atari8", bitmap);
        Assert.Empty(ClassicGameAssets.Problems("atari8", "a", bitmap));
    }

    [Fact]
    public void ReducedArtIsWithinTheLimitsAndStaysTheSameWhenReducedAgain()
    {
        foreach (var platform in new[] { "zx-spectrum", "atari8" })
        {
            var bitmap = new IndexedBitmap(8, 8, 17);
            for (var i = 0; i < 64; i++) bitmap.Set(i % 8, i / 8, i % 17);
            ClassicGameAssets.Reduce(platform, bitmap);
            Assert.Empty(ClassicGameAssets.Problems(platform, "a", bitmap));
            var once = bitmap.ToJson();
            ClassicGameAssets.Reduce(platform, bitmap);
            Assert.Equal(once, bitmap.ToJson());
        }
    }

    [Fact]
    public void DataEditsReachTheHeader()
    {
        var directory = Create("vic20-8k", "depot-shift");
        var path = GameWorkspace.FindData(directory, "src", "depot.cmdata")!;
        var data = DataSet.FromJson(File.ReadAllText(path));
        var table = data.Tables[0];
        var name = table.Columns.ToList().FindIndex(c => c.Name == "name");
        table.Rows[0][name] = "Edited room";
        File.WriteAllText(path, data.ToJson());

        ClassicGameAssets.Refresh(directory, "src", "vic20");

        Assert.Contains("Edited room", File.ReadAllText(Path.Combine(directory, "src", "depot_data.h")));
    }

    /// <summary>One graphical build per machine with the installed compiler; skips what is not installed.</summary>
    [Theory]
    [InlineData("zx-128k", "cellar-chase+gfx", ".tap")]
    [InlineData("atari-800", "kiln-circuit+gfx", ".xex")]
    [InlineData("vic20-8k", "depot-shift", ".prg")]
    public void AGameBuildsWithTheRealToolchain(string profileId, string templateId, string extension)
    {
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "ClassicMacIde.slnx")))
        {
            repository = repository.Parent;
        }

        var directory = Create(profileId, templateId);
        var plan = SourceBuildPlan.Create(Profile(profileId).PlatformId, profileId, "g", directory, repository!.FullName);
        if (!plan.CanBuild)
        {
            return;
        }

        Directory.CreateDirectory(Path.Combine(directory, "build"));
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
            foreach (var (key, value) in step.Environment!) start.Environment[key] = value;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output + errors.Result);
        }

        Assert.EndsWith(extension, plan.ProgramPath);
        Assert.True(new FileInfo(plan.ProgramPath).Length > 1000);
    }
}
