using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class ModTrackerProjectTests
{
    [Fact]
    public void TheCheckedInSampleHasTheCurrentPlayerSources()
    {
        var sample = Path.Combine(GuestEmulator.RepoRoot(), "tutorial", "samples", "amiga-mod-tracker", "src");
        foreach (var (name, text) in ModTrackerProject.SourceFiles())
        {
            // A new project's files begin with the licence header the IDE adds.
            Assert.EndsWith(text.ReplaceLineEndings("\n"), File.ReadAllText(Path.Combine(sample, name)).ReplaceLineEndings("\n"));
        }
    }

    [Theory]
    [InlineData("amiga-500")]
    [InlineData("amiga-1200")]
    public void AModSoundProjectShowsOnlyTheSoundEditorAndBuilds(string profileId)
    {
        var directory = Directory.CreateTempSubdirectory("cms-mod-");
        try
        {
            var platform = DesignerPlatforms.For("amiga");
            var profile = platform.TargetProfiles.Single(p => p.Id == profileId);
            Assert.Contains(platform.Versions.SelectMany(v => v.Hardware.Where(h => h.Id == profileId)
                .SelectMany(h => platform.GetTemplates(v, h, RetroSoftwareType.Desktop))), t => t.Id == ModTrackerProject.TemplateId);
            GameWorkspace.CreateProject(platform, ModTrackerProject.TemplateId, profile, Path.Combine(directory.FullName, "Tune.cmideproj"));

            Assert.Equal(["main.c", "modplayer.c", "modplayer.h", "song_data.h"],
                Directory.GetFiles(Path.Combine(directory.FullName, "src")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
            var song = SoundProject.Load(Path.Combine(directory.FullName, "assets", "sound", "song.cmsound"));
            Assert.Equal("neon-horizon", song.Name);
            Assert.Equal(4, song.ChannelCount);
            var kind = EditorLayouts.KindOf(directory.FullName, "src", "amiga");
            Assert.Equal(ProjectKind.Sound, kind);
            Assert.Equal([EditorIds.Sound], EditorLayouts.Resolve("amiga", kind, null, EditorPrefs.Empty).Ids);
            Assert.Empty(ModTrackerProject.Refresh(directory.FullName, "src", "amiga"));

            // The cross compiler lives in WSL; without it only the project layout is checked.
            var plan = SourceBuildPlan.Create("amiga", profileId, "Tune", directory.FullName, directory.FullName);
            if (!plan.CanBuild) { return; }
            Directory.CreateDirectory(Path.Combine(directory.FullName, "build"));
            var step = plan.Steps[0];
            var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = directory.FullName, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in step.Arguments) { start.ArgumentList.Add(argument); }
            using var process = Process.Start(start)!;
            var log = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, log);
            Assert.DoesNotContain("warning:", log);
            if (Environment.GetEnvironmentVariable("CMS_KEEP_PRG") is { Length: > 0 } keep) { File.Copy(plan.ProgramPath, Path.Combine(keep, profileId + ".exe"), true); }
        }
        // WSL can hold on to the folder it just built in; the temporary folder is not worth a failure.
        finally { try { directory.Delete(recursive: true); } catch (IOException) { } }
    }

    [Theory]
    [InlineData("grieg-mountain-king")]
    [InlineData("bach-wtk1-prelude1")]
    [InlineData("neon-horizon")]
    public void EveryExampleBecomesAFourChannelModuleWithSamples(string id)
    {
        var song = ModTrackerProject.Arrange(SoundExamples.All.Single(e => e.Id == id));
        Assert.Equal(4, song.ChannelCount);
        Assert.Empty(song.Validate());
        Assert.All(song.Instruments, i => Assert.True(i.Paula!.Sample.Length > 2 && i.Paula.Sample.Length % 2 == 0));
        var module = SoundTrackerExporters.BuildTrackerMod(song);
        Assert.Equal("M.K.", System.Text.Encoding.ASCII.GetString(module, 1080, 4));
    }

    [Fact]
    public void ImportingAModuleForPaulaKeepsItsOrderPatternsAndEffects()
    {
        var song = ModTrackerProject.Arrange(SoundExamples.All.Single(e => e.Id == "neon-horizon"));
        var first = song.Patterns[song.Order[0]];
        first.Channels[0][1] = new SoundNote { Effect = SoundFx.TonePorta, Param = 0x08 };
        first.Channels[1][2] = new SoundNote { Effect = 0x0E, Param = 0x93 };
        var module = SoundTrackerExporters.BuildTrackerMod(song);

        var again = SoundImporter.FromMod(module, "paula").Project;

        Assert.Equal(song.Order.Count, again.Order.Count);
        var pattern = again.Patterns[again.Order[0]];
        Assert.Equal((SoundFx.TonePorta, 0x08), (pattern.Channels[0][1].Effect, pattern.Channels[0][1].Param));
        Assert.Equal((0x0E, 0x93), (pattern.Channels[1][2].Effect, pattern.Channels[1][2].Param));
        // Writing it again gives the same pattern data.
        var rewritten = SoundTrackerExporters.BuildTrackerMod(again);
        Assert.Equal(module.Skip(1084).Take(1024), rewritten.Skip(1084).Take(1024));
    }
}
