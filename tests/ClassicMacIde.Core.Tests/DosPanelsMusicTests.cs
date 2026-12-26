using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Tracker and Tune Deck windows of MS-DOS Panels: the project template and its songs.</summary>
public sealed class DosPanelsMusicTests
{
    [Fact]
    public void TheMusicProjectHoldsThePlayersAndEveryBundledSongAsAnAssetAndAsASongFile()
    {
        var keep = Environment.GetEnvironmentVariable("CMS_DESKTOP_MUSIC_OUT");       // to build the result by hand
        var directory = keep ?? Directory.CreateTempSubdirectory("cms-desktop-music-").FullName;
        try
        {
            var platform = DesignerPlatforms.For(DosDesktopRetroPlatform.PlatformId);
            GameWorkspace.CreateProject(platform, DosDesktopRetroPlatform.MusicTemplateId, platform.TargetProfiles[0],
                Path.Combine(directory, "Music.cmideproj"));

            var apps = File.ReadAllLines(Path.Combine(directory, "src", DosDesktopRetroPlatform.AppsFile))
                .Select(line => line.Split('|')[0]).ToList();
            Assert.Contains("tracker", apps);
            Assert.Contains("deck", apps);
            Assert.Contains("control", apps);
            Assert.True(File.Exists(Path.Combine(directory, "src", "music", "dosplayer.c")));
            Assert.True(File.Exists(Path.Combine(directory, "src", "music", "dospcm.c")));

            var assets = Directory.GetFiles(Path.Combine(directory, "assets", "sound"), "*.cmsound");
            var songs = Directory.GetFiles(Path.Combine(directory, "build"), "*.CTS");
            Assert.Equal(SoundExamples.All.Count, assets.Length);
            Assert.Equal(assets.Length, songs.Length);
            Assert.True(assets.Length <= DosPanelsMusic.MaxSongs);
            Assert.All(songs, song =>
            {
                Assert.True(Path.GetFileNameWithoutExtension(song).Length <= 8, song);
                Assert.Equal("CTS1"u8.ToArray(), File.ReadAllBytes(song)[..4]);
            });

            // The Sound editor comes with the songs.
            var editors = EditorLayouts.Resolve(DosDesktopRetroPlatform.PlatformId, ProjectKind.Application, null,
                new EditorPrefs([], []), projectEditors: EditorLayouts.ProjectEditors(directory));
            Assert.Equal([EditorIds.Sound], editors.Ids);
        }
        finally
        {
            if (keep is null) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ABuildExportsAnEditedSongAndDropsTheFileOfARemovedOne()
    {
        var directory = Directory.CreateTempSubdirectory("cms-desktop-songs-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "src", "music"));
            File.WriteAllText(Path.Combine(directory, "src", "music", "dosplayer.c"), "");
            Directory.CreateDirectory(Path.Combine(directory, "assets", "sound"));
            var song = DosPanelsMusic.Song(SoundExamples.All.Single(e => e.Id == "deadline-returns"));
            song.Save(Path.Combine(directory, "assets", "sound", "my-own song.cmsound"));
            Directory.CreateDirectory(Path.Combine(directory, "build"));
            File.WriteAllText(Path.Combine(directory, "build", "GONE.CTS"), "");

            Assert.Equal(["MYOWNSON.CTS"], DosPanelsMusic.Refresh(directory, "src"));

            Assert.False(File.Exists(Path.Combine(directory, "build", "GONE.CTS")));
            var data = File.ReadAllBytes(Path.Combine(directory, "build", "MYOWNSON.CTS"));
            Assert.Contains("Deadline Returns (CXN)", System.Text.Encoding.ASCII.GetString(data, 13, 40));
            Assert.Empty(DosPanelsMusic.Refresh(directory, "src"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SongFileNamesAreShortAndDifferent()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Assert.Equal("MELODYTO.CTS", DosPanelsMusic.FileNameOf("melody-town-theme", taken));
        Assert.Equal("MELODYT2.CTS", DosPanelsMusic.FileNameOf("melody-town-tune", taken));
        Assert.Equal("SONG.CTS", DosPanelsMusic.FileNameOf("--", taken));
    }

    [Fact]
    public void TheSilentSongOfPanelsDeclaresTheSongTheWayTheExporterDoes()
    {
        var header = DosTrackerProject.Export(DosPanelsMusic.Song(SoundExamples.All.Single(e => e.Id == "neon-horizon"))).Header;
        var desktop = File.ReadAllText(Path.Combine(Root(), "platforms", "dos", "desktop", "music", "song_data.h"));
        string Struct(string text) => text.ReplaceLineEndings("\n")[text.ReplaceLineEndings("\n").IndexOf("typedef struct SongInfo", StringComparison.Ordinal)..
            text.ReplaceLineEndings("\n").IndexOf("} SongInfo;", StringComparison.Ordinal)];

        Assert.Equal(Struct(header), Struct(desktop));
        foreach (var line in header.ReplaceLineEndings("\n").Split('\n').Where(line => line.StartsWith("#define SONG_", StringComparison.Ordinal) ||
                     line.StartsWith("#define song_", StringComparison.Ordinal)))
        {
            if (!line.StartsWith("#define SONG_INSTRUMENTS", StringComparison.Ordinal)) { Assert.Contains(line, desktop); }
        }
    }

    [Fact]
    public void PanelsOffersTheCardsOfTheTrackerDrivers()
    {
        var control = File.ReadAllText(Path.Combine(Root(), "platforms", "dos", "desktop", "apps", "app_control.c"));
        var drivers = DosPanelsMusic.SourceFiles()["music/dospcm.c"] + DosPanelsMusic.SourceFiles()["music/dossynth.c"];
        var table = control[control.IndexOf("music_cards[] = {", StringComparison.Ordinal)..control.IndexOf("#define MUSIC_CARDS", StringComparison.Ordinal)];
        var ids = System.Text.RegularExpressions.Regex.Matches(table, "\\{ \"([^\"]+)\", ").Select(m => m.Groups[1].Value).ToList();

        Assert.Equal("blaster", ids[0]);
        Assert.All(ids.Skip(1), id => Assert.Contains($"{{ \"{id}\", ", drivers));
    }

    private static string Root()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "ClassicMacIde.slnx"))) { folder = Path.GetDirectoryName(folder)!; }
        return folder;
    }
}
