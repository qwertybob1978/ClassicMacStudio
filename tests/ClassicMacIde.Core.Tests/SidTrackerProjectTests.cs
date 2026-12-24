using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class SidTrackerProjectTests
{
    public static TheoryData<string, string> Machines => new()
    {
        { "c64", "c64-pal" },
        { "c64", "c128-native-40" },
        { "c64", "c128-native-80" },
        { "c64u", PlatformFamily.UltimateU64 },
    };

    [Theory]
    [MemberData(nameof(Machines))]
    public void ASoundProjectHasNoGameAndShowsOnlyTheSoundEditor(string platformId, string profileId)
    {
        var directory = Directory.CreateTempSubdirectory("cms-tracker-");
        try
        {
            var platform = DesignerPlatforms.For(platformId);
            GameWorkspace.CreateProject(platform, SidTrackerProject.TemplateId,
                platform.TargetProfiles.Single(p => p.Id == profileId), Path.Combine(directory.FullName, "Tune.cmideproj"));

            var source = Path.Combine(directory.FullName, "src");
            Assert.Equal(["main.c", "sid_player.s", "song.inc", "song_info.h"], Directory.GetFiles(source).Select(Path.GetFileName).Order(StringComparer.Ordinal));
            Assert.Equal(["sound"], Directory.GetDirectories(Path.Combine(directory.FullName, "assets")).Select(Path.GetFileName));
            var song = SoundProject.Load(Path.Combine(directory.FullName, "assets", "sound", SidTrackerProject.SongFile));
            Assert.Equal(SidTrackerProject.SidCountFor(platformId), song.SidCount);
            Assert.False(GameWorkspace.IsGameProject(directory.FullName, "src"));

            var kind = EditorLayouts.KindOf(directory.FullName, "src", platformId);
            Assert.Equal(ProjectKind.Sound, kind);
            var layout = EditorLayouts.Resolve(platformId, kind, null, new EditorPrefs([EditorIds.Designer, EditorIds.Sprites, EditorIds.Level], []));
            Assert.Equal([EditorIds.Sound], layout.Ids);
            Assert.Equal([DockIds.Code, EditorIds.Sound], DockLayouts.DefaultPlan(kind, layout).VisibleEditors);

            // Unchanged song: nothing is rewritten.
            Assert.Empty(SidTrackerProject.Refresh(directory.FullName, "src", platformId));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void EditingTheSongChangesTheGeneratedData()
    {
        var directory = Directory.CreateTempSubdirectory("cms-tracker-");
        try
        {
            var platform = DesignerPlatforms.For("c64");
            GameWorkspace.CreateProject(platform, SidTrackerProject.TemplateId, platform.TargetProfiles[0], Path.Combine(directory.FullName, "Tune.cmideproj"));
            var path = Path.Combine(directory.FullName, "assets", "sound", SidTrackerProject.SongFile);
            var song = SoundProject.Load(path);
            song.Name = "My \"own\" tune";
            song.Patterns[song.Order[0]].Channels[0][0] = new SoundNote { Pitch = 61, Instrument = 0 };
            song.Save(path);

            Assert.Equal(["song.inc", "song_info.h"], SidTrackerProject.Refresh(directory.FullName, "src", "c64"));
            Assert.Contains("#define SONG_TITLE \"My  own  tune\"", File.ReadAllText(Path.Combine(directory.FullName, "src", "song_info.h")));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void AnEightSidSongFitsInMemoryAndAOneSidMachineKeepsThreeVoices()
    {
        var song = SidTrackerProject.Arrange(SoundExamples.All.Single(e => e.Id == "neon-horizon"), "c64u");
        var (include, header) = SidTrackerProject.Export(song, 8);
        Assert.Contains("SIDCOUNT = 8", include);
        Assert.Contains("#define NVOICES 24", header);
        var bytes = include.Split('\n').Where(line => line.Contains(".byte", StringComparison.Ordinal)).Sum(line => line.Count(c => c == '$'));
        Assert.InRange(bytes, 1000, 30000);

        var (narrow, narrowHeader) = SidTrackerProject.Export(song, 1);
        Assert.Contains("SIDCOUNT = 1", narrow);
        Assert.Contains("#define NVOICES 3", narrowHeader);
    }

    [Theory]
    [InlineData("apple2", "apple-iie")]
    [InlineData("c64", "c64-vic6569-hiresbitmap")]
    public void TheTemplateIsNotOfferedElsewhere(string platformId, string profileId)
    {
        var platform = DesignerPlatforms.For(platformId);
        Assert.DoesNotContain(platform.Versions.SelectMany(v => v.Hardware.Where(h => h.Id == profileId)
            .SelectMany(h => platform.GetTemplates(v, h, RetroSoftwareType.Desktop))), t => t.Id == SidTrackerProject.TemplateId);
    }

    [Theory]
    [MemberData(nameof(Machines))]
    public void TheTemplateIsOffered(string platformId, string profileId)
    {
        var platform = DesignerPlatforms.For(platformId);
        Assert.Contains(platform.Versions.SelectMany(v => v.Hardware.Where(h => h.Id == profileId)
            .SelectMany(h => platform.GetTemplates(v, h, RetroSoftwareType.Desktop))), t => t.Id == SidTrackerProject.TemplateId);
    }

    [Theory]
    [MemberData(nameof(Machines))]
    public void TheTrackerBuildsWhenCc65IsInstalled(string platformId, string profileId)
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "ClassicMacStudio.sln")) && !Directory.Exists(Path.Combine(root, ".local-tools"))) { root = Path.GetDirectoryName(root); }
        if (Cc65Toolchain.Locate(root ?? AppContext.BaseDirectory) is not { } cc65) { return; }

        var directory = Directory.CreateTempSubdirectory("cms-tracker-");
        try
        {
            var platform = DesignerPlatforms.For(platformId);
            GameWorkspace.CreateProject(platform, SidTrackerProject.TemplateId,
                platform.TargetProfiles.Single(p => p.Id == profileId), Path.Combine(directory.FullName, "Tune.cmideproj"));
            var plan = SourceBuildPlan.Create(platformId, profileId, "Tune", directory.FullName, directory.FullName, name => name == "CC65_HOME" ? cc65.Home : null);
            Assert.True(plan.CanBuild, string.Join(";", plan.Missing));
            Directory.CreateDirectory(Path.Combine(directory.FullName, "build"));
            var step = plan.Steps[0];
            var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = directory.FullName, RedirectStandardOutput = true, RedirectStandardError = true };
            start.Environment["CC65_HOME"] = cc65.Home;
            foreach (var argument in step.Arguments) { start.ArgumentList.Add(argument); }
            using var process = Process.Start(start)!;
            var log = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, log);
            Assert.DoesNotContain("Warning", log);
            Assert.InRange(new FileInfo(plan.ProgramPath).Length, 4000, 40000);
            // The harness for a look in VICE: keep the program when asked to.
            if (Environment.GetEnvironmentVariable("CMS_KEEP_PRG") is { Length: > 0 } keep) { Directory.CreateDirectory(keep); File.Copy(plan.ProgramPath, Path.Combine(keep, profileId + ".prg"), true); }
        }
        finally { directory.Delete(recursive: true); }
    }
}
