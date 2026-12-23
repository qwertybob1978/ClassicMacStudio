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

    /// <summary>Creates the workspace in <paramref name="directory"/> and returns the <c>.cmideproj</c> path.</summary>
    public static string Create(string directory)
    {
        var projectFile = ExampleGames.Create(PlatformId, TemplateId, directory);
        var soundFolder = Path.Combine(directory, "assets", "sound");
        Directory.CreateDirectory(soundFolder);
        var budget = VoiceBudgets.For("sid6581", 8);
        var tracks = Math.Min(budget.TuneTracks, MusicArranger.MaxTracks);

        // The game's own tune is replaced by the Grieg arrangement so that Game sound export uses it.
        Write(SoundExamples.All.Single(e => e.Id == "grieg-mountain-king"), Path.Combine(soundFolder, "depot.cmsound"), tracks);
        Write(SoundExamples.All.Single(e => e.Id == "bach-wtk1-prelude1"), Path.Combine(soundFolder, "bach-8sid.cmsound"), tracks);

        var docs = Path.Combine(directory, "docs");
        Directory.CreateDirectory(docs);
        File.WriteAllText(Path.Combine(docs, "SOUND-TUTORIAL.md"),
            "# 8-SID music tutorial project\n\n" +
            "`assets/sound/depot.cmsound` is the game's tune: Grieg, In the Hall of the Mountain King (public domain, Mutopia Project),\n" +
            "arranged over 8 SIDs (18 music voices, 6 voices kept free for effects).\n" +
            "`assets/sound/bach-8sid.cmsound` is Bach's C major prelude (BWV 846, public domain) arranged the same way.\n\n" +
            "Open a song in the Music designer, press Play, change the SID of a track in the mixer, then use Game sound export and rebuild.\n" +
            "The full walk-through is `docs/sound-tutorial.md` in the ClassicStudio repository and in the Help menu.\n");
        return projectFile;
    }

    private static void Write(SoundExample example, string path, int tracks)
    {
        var project = SoundExamples.Import(example, "sid6581").Project;
        project.SidCount = 8;
        project.ReserveEffectVoices = true;
        MusicArranger.Arrange(project, tracks);
        project.Save(path);
    }
}
