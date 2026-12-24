using System.Diagnostics;
using System.Text.RegularExpressions;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class DosTrackerProjectTests
{
    [Fact]
    public void ADosSoundProjectShowsOnlyTheSoundEditorAndBuilds()
    {
        var directory = Directory.CreateTempSubdirectory("cms-dos-");
        try
        {
            var platform = DesignerPlatforms.For("dos-x86");
            var profile = platform.TargetProfiles.Single(p => p.Id == "dos-80386-vga");
            GameWorkspace.CreateProject(platform, DosTrackerProject.TemplateId, profile, Path.Combine(directory.FullName, "Tune.cmideproj"));

            Assert.Equal(["dosaudio.h", "dosherc.c", "dospcm.c", "dosplayer.c", "dossongs.c", "dossynth.c", "dosvga.c", "main.c", "screen_font.h", "song_data.c", "song_data.h"],
                Directory.GetFiles(Path.Combine(directory.FullName, "src")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
            var song = SoundProject.Load(Path.Combine(directory.FullName, "assets", "sound", "song.cmsound"));
            Assert.Equal("neon-horizon", song.Name);
            Assert.Equal(DosTrackerProject.ArrangedTracks, song.ChannelCount);
            var kind = EditorLayouts.KindOf(directory.FullName, "src", "dos-x86");
            Assert.Equal(ProjectKind.Sound, kind);
            Assert.Equal([EditorIds.Sound, EditorIds.Charset], EditorLayouts.Resolve("dos-x86", kind, null, EditorPrefs.Empty).Ids);
            var font = CharsetDocument.Load(Path.Combine(directory.FullName, DosTrackerProject.FontAsset));
            Assert.Empty(font.Validate());
            Assert.Contains(font.GetGlyph('A'), row => row != 0);
            Assert.Empty(DosTrackerProject.Refresh(directory.FullName, "src", "dos-x86"));
            Assert.Contains("sbtype = sb16", File.ReadAllText(Path.Combine(directory.FullName, "build", DosTrackerProject.EmulatorSoundFile)));

            // Without Open Watcom only the project layout is checked.
            var watcom = Environment.GetEnvironmentVariable("WATCOM") is { Length: > 0 } set ? set : @"C:\WATCOM";
            if (!OperatingSystem.IsWindows() || !File.Exists(Path.Combine(watcom, "binnt64", "wcl.exe"))) { return; }
            var start = new ProcessStartInfo("cmd.exe") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "/d", "/c", Path.Combine(RepositoryRoot(), "platforms", "dos", "runtime", "build.bat"), directory.FullName })
            {
                start.ArgumentList.Add(argument);
            }

            start.Environment["WATCOM"] = watcom;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var log = process.StandardOutput.ReadToEnd() + errors.Result;
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, log);
            Assert.DoesNotContain("Warning!", log);
            var program = Path.Combine(directory.FullName, "build", DosTrackerProject.ProgramName);
            Assert.True(File.Exists(program), log);
            Assert.Equal(program, ProjectDiskImage.FindBuild(Path.Combine(directory.FullName, "Tune.cmideproj"), "dos-x86"));
        }
        finally { try { directory.Delete(recursive: true); } catch (IOException) { } }
    }

    [Theory]
    [InlineData("grieg-mountain-king")]
    [InlineData("bach-wtk1-prelude1")]
    [InlineData("neon-horizon")]
    public void EveryExampleBecomesPlayerData(string id)
    {
        var song = DosTrackerProject.Arrange(SoundExamples.All.Single(e => e.Id == id));
        Assert.Equal(DosTrackerProject.ArrangedTracks, song.ChannelCount);
        Assert.Empty(song.Validate());
        var (header, data) = DosTrackerProject.Export(song);
        Assert.Contains("#define SONG_TRACKS (song.tracks)", header);
        Assert.Contains($"    {DosTrackerProject.ArrangedTracks}, 50, ", data);
        Assert.Contains($", {song.Order.Count}, ", data);
        Assert.Contains("__far pattern0[]", data);
        Assert.Contains("__far sample0[]", data);
        Assert.All(song.Instruments, i => Assert.Equal(11, DosTrackerProject.OplRegisters(i).Count));
    }

    [Fact]
    public void ThePlayerKnowsEveryCardTheIdeOffersForDos()
    {
        var sources = DosTrackerProject.SourceFiles();
        var drivers = Regex.Matches(sources["dospcm.c"] + sources["dossynth.c"], "\\{ \"([a-z0-9.\\-]+)\", \"[^\"]+\", \\w+, \\d")
            .Select(m => m.Groups[1].Value).ToHashSet();
        var aliases = Regex.Matches(sources["main.c"], "\\{ \"([a-z0-9.]+)\", \"([a-z0-9.\\-]+)\" \\}")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        Assert.All(aliases.Values, target => Assert.Contains(target, drivers));
        Assert.All(SoundCardConfig.CardsFor("dos-x86"), card => Assert.Contains(aliases.GetValueOrDefault(card.Id, card.Id), drivers));
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "platforms", "dos", "runtime", "build.bat"))) { return directory.FullName; }
        }

        throw new DirectoryNotFoundException("Repository root not found.");
    }
}
