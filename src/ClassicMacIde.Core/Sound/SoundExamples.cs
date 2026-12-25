using System.Reflection;

namespace ClassicMacIde.Core.Sound;

public enum SoundExampleKind
{
    Mod,
    Midi,
    /// <summary>One of the songs of <see cref="Songs.SynthSongs"/>, arranged for each machine rather than imported from a file.</summary>
    Song,
}

/// <summary>A bundled, freely licensed example song. Licences and sources are recorded in <c>MUSIC-EXAMPLES-LICENSES.md</c>.</summary>
public sealed record SoundExample(string Id, string Title, string Author, SoundExampleKind Kind, string Licence, string SourceUrl)
{
    public string FileName => Id + (Kind == SoundExampleKind.Mod ? ".mod" : ".mid");

    public string Description => $"{Title} - {Author} ({Kind switch { SoundExampleKind.Mod => "ProTracker MOD", SoundExampleKind.Midi => "MIDI", _ => "song" }}, {Licence})";
}

/// <summary>The example MOD and MIDI files shipped inside the Core assembly, importable with <see cref="SoundImporter"/>.</summary>
public static class SoundExamples
{
    public static readonly IReadOnlyList<SoundExample> All =
    [
        new("deadline-returns", "Deadline Returns", "CityXen (CXN)", SoundExampleKind.Mod, "free use with credit to CityXen", "https://github.com/cityxen/mods"),
        new("helmet-guy", "Helmet Guy", "CityXen (CXN)", SoundExampleKind.Mod, "free use with credit to CityXen", "https://github.com/cityxen/mods"),
        new("covid-19-sux", "COVID-19 Sux!", "CityXen (CXN)", SoundExampleKind.Mod, "free use with credit to CityXen", "https://github.com/cityxen/mods"),
        new("bach-wtk1-prelude1", "Prelude No. 1 in C (BWV 846)", "J. S. Bach (Mutopia Project)", SoundExampleKind.Midi, "Public Domain", "https://sca.uwaterloo.ca/Mutopia/cgibin/piece-info.cgi?id=5"),
        new("grieg-mountain-king", "In the Hall of the Mountain King (Peer Gynt, Op. 46 No. 4)", "Edvard Grieg (Mutopia Project)", SoundExampleKind.Midi, "Public Domain", "https://sca.uwaterloo.ca/Mutopia/cgibin/piece-info.cgi?id=1888"),
        new("neon-horizon", "Neon Horizon", "ClassicStudio (original composition, scripts/music/make-neon-horizon.py)", SoundExampleKind.Midi, "CC0 1.0", "https://github.com/qwertybob1978/ClassicStudio/blob/main/scripts/music/make-neon-horizon.py"),
        new("rhythmove", "Rhythmove", "northivanastan", SoundExampleKind.Midi, "CC0 1.0", "https://opengameart.org/content/rhythmove"),
        new("melody-town-theme", "Melody Town Theme", "CleytonKauffman", SoundExampleKind.Midi, "CC0 1.0", "https://opengameart.org/content/midi-town-theme-melody"),
        .. Songs.SynthSongs.All.Select(s => new SoundExample(s.Id, s.Title, s.Melody is null ? "ClassicStudio (original composition)" : s.Melody + ", arranged by ClassicStudio", SoundExampleKind.Song, "CC0 1.0",
            "https://github.com/qwertybob1978/ClassicStudio/blob/main/src/ClassicMacIde.Core/Sound/Songs/SynthSongs.cs")),
    ];

    /// <summary>The nine original synthesizer songs among <see cref="All"/>.</summary>
    public static IEnumerable<SoundExample> OriginalSongs => All.Where(e => e.Kind == SoundExampleKind.Song);

    public static byte[] Load(SoundExample example)
    {
        using var stream = typeof(SoundExamples).Assembly.GetManifestResourceStream("ClassicMacIde.MusicExamples." + example.FileName)
            ?? throw new FileNotFoundException("Example resource missing: " + example.FileName);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Imports an example onto the voices of <paramref name="chipId"/> with the existing MOD or MIDI importer.</summary>
    /// <remarks>An original song is not imported: it is arranged for the chip, over <paramref name="sidCount"/> SIDs for the SID.</remarks>
    public static SoundImportResult Import(SoundExample example, string chipId, int sidCount = 8) => example.Kind switch
    {
        SoundExampleKind.Mod => SoundImporter.FromMod(Load(example), chipId, example.Id),
        SoundExampleKind.Midi => SoundImporter.FromMidi(Load(example), chipId, example.Id),
        _ => new SoundImportResult(ArrangeSong(example, chipId, sidCount), []),
    };

    private static SoundProject ArrangeSong(SoundExample example, string chipId, int sidCount)
    {
        var variant = SoundInstrumentConversion.ChipFamily(chipId) switch
        {
            "paula" => Songs.SynthVariant.Paula,
            "sid" => sidCount switch { >= 8 => Songs.SynthVariant.Sid8, >= 4 => Songs.SynthVariant.Sid4, >= 2 => Songs.SynthVariant.Sid2, _ => Songs.SynthVariant.Sid1 },
            _ => Songs.SynthVariant.Dos,
        };
        var song = Songs.SynthSongs.Arrange(example.Id, variant);
        song.ChipId = chipId;
        return song;
    }

    /// <summary>The title to show for a song document: the bundled song's when the document is named after it, else its name.</summary>
    public static string DisplayTitle(string name) =>
        OriginalSongs.FirstOrDefault(e => e.Id == name)?.Title
        ?? (SoundTutorialProject.Songs.FirstOrDefault(s => s.Id == name) is { Title: { } title } ? title.Split(" (")[0] : name);
}
