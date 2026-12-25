using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Builds the music tutorial project: a sound project (<see cref="SidTrackerProject"/>) that plays one of the bundled
/// songs and shows it as a tracker on the machine's screen - eight SIDs on the Commodore 64 Ultimate, three voices on a
/// C64 or a C128 (40 or 80 columns). The steps are in <c>docs/sound-tutorial.md</c>.
/// </summary>
public static class SoundTutorialProject
{
    public const string PlatformId = "c64u";
    public const string TemplateId = SidTrackerProject.TemplateId;

    /// <summary>The songs of the tutorial: example id, short file name and menu title. The first one is the default.</summary>
    public static IReadOnlyList<(string Id, string Short, string Title)> Songs { get; } =
    [
        ("grieg-mountain-king", "grieg", "In the Hall of the Mountain King (Grieg, public domain)"),
        ("bach-wtk1-prelude1", "bach", "Prelude No. 1 in C (Bach, public domain)"),
        ("neon-horizon", "neon-horizon", "Neon Horizon (original, rhythmic, several themes)"),
    ];

    /// <summary>The original synthesizer songs a project can be created with as well.</summary>
    public static IReadOnlyList<(string Id, string Short, string Title)> OriginalSongs { get; } =
        [.. Sound.Songs.SynthSongs.All.Select(s => (s.Id, s.Id, s.Title + (s.Melody is null ? " (original, " : " (traditional, ") + s.Character.Split(':')[0] + ")"))];

    // Mountain King's long score over all 18 music voices is more than the C64's program memory holds.
    private const int GriegTracks = 15;

    /// <summary>The song a new tracker project plays when none is chosen.</summary>
    public const string DefaultSong = "neon-horizon";

    /// <summary>Whether a wizard template is a tracker project, which takes a choice of song.</summary>
    public static bool IsTrackerTemplate(string? templateId) =>
        templateId == SidTrackerProject.TemplateId || templateId == ModTrackerProject.TemplateId || templateId == DosTrackerProject.TemplateId;

    /// <summary>The short file name of a song of either list.</summary>
    public static string ShortNameOf(string tuneId) => Songs.Concat(OriginalSongs).Single(s => s.Id == tuneId).Short;

    /// <summary>
    /// Creates the project in <paramref name="directory"/> with <paramref name="tuneId"/> as the song the program plays, for the
    /// target profile <paramref name="profileId"/> (default: the Commodore 64 Ultimate), and returns the <c>.cmideproj</c> path.
    /// </summary>
    public static string Create(string directory, string tuneId = "grieg-mountain-king", string profileId = PlatformFamily.UltimateU64) =>
        CreateAt(Path.Combine(directory, new DirectoryInfo(directory).Name + ".cmideproj"), tuneId, profileId);

    /// <summary>As <see cref="Create"/>, for a project file path (the New Project wizard's).</summary>
    public static string CreateAt(string projectFilePath, string tuneId, string profileId)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(projectFilePath))!;
        if (Songs.Concat(OriginalSongs).All(s => s.Id != tuneId)) { throw new ArgumentException("Unknown tutorial song: " + tuneId, nameof(tuneId)); }
        var platformId = profileId.StartsWith("c64u-", StringComparison.Ordinal) ? PlatformId
            : profileId.StartsWith("amiga-", StringComparison.Ordinal) ? "amiga"
            : profileId.StartsWith("dos-", StringComparison.Ordinal) ? "dos-x86" : "c64";
        var amiga = platformId == "amiga";
        var dos = platformId == "dos-x86";
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.FirstOrDefault(p => p.Id == profileId)
            ?? throw new ArgumentException("Unknown tutorial machine: " + profileId, nameof(profileId));
        var soundFolder = Path.Combine(directory, "assets", "sound");
        var otherSongs = Path.Combine(directory, "docs", "songs");
        Directory.CreateDirectory(soundFolder);
        Directory.CreateDirectory(otherSongs);

        // The chosen song is the one the program plays. The IDE loads every asset of assets/ into its editors and the last one
        // wins, so the other songs live in docs/songs and are opened from the Project explorer.
        var suffix = dos ? "-dos" : amiga ? "-mod" : SidTrackerProject.SidCountFor(platformId) == 8 ? "-8sid" : "-3voice";
        foreach (var (id, shortName, _) in Songs.Concat(OriginalSongs.Where(s => s.Id == tuneId)))
        {
            var path = id == tuneId ? Path.Combine(soundFolder, SidTrackerProject.SongFile) : Path.Combine(otherSongs, shortName + suffix + ".cmsound");
            var example = SoundExamples.All.Single(e => e.Id == id);
            (dos ? DosTrackerProject.Arrange(example) : amiga ? ModTrackerProject.Arrange(example) : platformId == PlatformId && id == "grieg-mountain-king" ? Arrange(example, GriegTracks) : SidTrackerProject.Arrange(example, platformId)).Save(path);
        }

        var projectFile = GameWorkspace.CreateProject(platform, dos ? DosTrackerProject.TemplateId : amiga ? ModTrackerProject.TemplateId : TemplateId, profile, projectFilePath);

        var arrangement = dos ? "arranged over twelve tracks; a sound card with fewer voices plays the first ones"
            : amiga ? "arranged for the four Paula channels, as a ProTracker module"
            : suffix == "-8sid" ? "arranged over 8 SIDs (18 music voices, 6 voices kept free for effects)" : "arranged for the three voices of one SID";
        File.WriteAllText(Path.Combine(directory, "docs", "SOUND-TUTORIAL.md"),
            "# Music tutorial project\n\n" +
            "`assets/sound/song.cmsound` is the song the program plays: " + Songs.Concat(OriginalSongs).Single(s => s.Id == tuneId).Title + ",\n" +
            arrangement + ".\n" +
            "The other songs in `docs/songs` are arranged the same way (Grieg and Bach are public domain from the\n" +
            "Mutopia Project, Neon Horizon is an original CC0 piece). Nine more original songs open from the Sound tab's\n" +
            "Examples menu: open one, save it as assets/sound/song.cmsound and build.\n\n" +
            "Build and Run shows the tracker. Keys: SPACE pause, R restart, + and - order, " +
            (dos ? "cursor left/right more tracks, 1-9 0 [ ] mute a track, C choose the sound card, S choose the song, Q quit.\n"
                : amiga ? "1-4 mute a channel, S choose the song, Q quit.\n" : "cursor left/right other voices, 1-7 mute a voice, Q quit.\n") +
            "Edit the song in the Sound tab, save, and build again.\n" +
            "The full walk-through is `docs/sound-tutorial.md` in the ClassicStudio repository and in the Help menu.\n");
        return projectFile;
    }

    /// <summary>The song of <paramref name="example"/> imported onto the SID and arranged over 8 SIDs with the effect voices kept free.</summary>
    public static SoundProject Arrange(SoundExample example, int? tracks = null)
    {
        if (example.Kind == SoundExampleKind.Song) { return SoundExamples.Import(example, "sid6581", 8).Project; }
        var project = SoundExamples.Import(example, "sid6581").Project;
        project.SidCount = 8;
        project.ReserveEffectVoices = true;
        MusicArranger.Arrange(project, tracks ?? Math.Min(VoiceBudgets.For("sid6581", 8).TuneTracks, MusicArranger.MaxTracks));
        return project;
    }
}
