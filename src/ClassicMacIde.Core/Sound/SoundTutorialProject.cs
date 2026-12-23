using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Builds the "8-SID music tutorial" project: a Commodore 64 Ultimate game workspace whose tune is Grieg's
/// "In the Hall of the Mountain King" arranged over eight SIDs, next to Bach's C major prelude arranged the same way.
/// The songs come from the public-domain bundled examples; the steps are in <c>docs/sound-tutorial.md</c>.
/// </summary>
public static class SoundTutorialProject
{
    public const string PlatformId = "c64u";
    public const string TemplateId = "depot-shift+gfx";

    /// <summary>The songs of the tutorial: example id, short file name and menu title. The first one is the default.</summary>
    public static IReadOnlyList<(string Id, string Short, string Title)> Songs { get; } =
    [
        ("grieg-mountain-king", "grieg", "In the Hall of the Mountain King (Grieg, public domain)"),
        ("bach-wtk1-prelude1", "bach", "Prelude No. 1 in C (Bach, public domain)"),
        ("neon-horizon", "neon-horizon", "Neon Horizon (original, rhythmic, several themes)"),
    ];

    /// <summary>Creates the workspace in <paramref name="directory"/> with <paramref name="tuneId"/> as the game's tune and returns the <c>.cmideproj</c> path.</summary>
    public static string Create(string directory, string tuneId = "grieg-mountain-king")
    {
        if (Songs.All(s => s.Id != tuneId)) { throw new ArgumentException("Unknown tutorial song: " + tuneId, nameof(tuneId)); }
        var projectFile = ExampleGames.Create(PlatformId, TemplateId, directory);
        var soundFolder = Path.Combine(directory, "assets", "sound");
        var otherSongs = Path.Combine(directory, "docs", "songs");
        Directory.CreateDirectory(soundFolder);
        Directory.CreateDirectory(otherSongs);
        var budget = VoiceBudgets.For("sid6581", 8);
        var tracks = Math.Min(budget.TuneTracks, MusicArranger.MaxTracks);

        // The chosen song becomes the game's tune (so Game sound export uses it). The IDE loads every asset of assets/ into its
        // editors and the last one wins, so the other songs live in docs/songs and are opened from the Project explorer.
        foreach (var (id, shortName, _) in Songs)
        {
            Write(SoundExamples.All.Single(e => e.Id == id), id == tuneId ? Path.Combine(soundFolder, "depot.cmsound") : Path.Combine(otherSongs, shortName + "-8sid.cmsound"), tracks);
        }

        var docs = Path.Combine(directory, "docs");
        Directory.CreateDirectory(docs);
        File.WriteAllText(Path.Combine(docs, "SOUND-TUTORIAL.md"),
            "# 8-SID music tutorial project\n\n" +
            "`assets/sound/depot.cmsound` is the game's tune: " + Songs.Single(s => s.Id == tuneId).Title + ",\n" +
            "arranged over 8 SIDs (18 music voices, 6 voices kept free for effects).\n" +
            "The other `docs/songs/*-8sid.cmsound` files are the remaining tutorial songs arranged the same way\n" +
            "(Grieg and Bach are public domain from the Mutopia Project, Neon Horizon is an original CC0 piece).\n\n" +
            "Open a song in the Music designer, press Play, change the SID of a track in the mixer, then use Game sound export and rebuild.\n" +
            "The full walk-through is `docs/sound-tutorial.md` in the ClassicStudio repository and in the Help menu.\n");
        return projectFile;
    }

    private static void Write(SoundExample example, string path, int tracks) => Arrange(example, tracks).Save(path);

    /// <summary>The song of <paramref name="example"/> imported onto the SID and arranged over 8 SIDs with the effect voices kept free.</summary>
    public static SoundProject Arrange(SoundExample example, int? tracks = null)
    {
        var project = SoundExamples.Import(example, "sid6581").Project;
        project.SidCount = 8;
        project.ReserveEffectVoices = true;
        MusicArranger.Arrange(project, tracks ?? Math.Min(VoiceBudgets.For("sid6581", 8).TuneTracks, MusicArranger.MaxTracks));
        return project;
    }
}
