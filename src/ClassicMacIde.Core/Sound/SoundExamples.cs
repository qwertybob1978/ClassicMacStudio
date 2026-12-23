using System.Reflection;

namespace ClassicMacIde.Core.Sound;

public enum SoundExampleKind { Mod, Midi }

/// <summary>A bundled, freely licensed example song. Licences and sources are recorded in <c>MUSIC-EXAMPLES-LICENSES.md</c>.</summary>
public sealed record SoundExample(string Id, string Title, string Author, SoundExampleKind Kind, string Licence, string SourceUrl)
{
    public string FileName => Id + (Kind == SoundExampleKind.Mod ? ".mod" : ".mid");

    public string Description => $"{Title} - {Author} ({(Kind == SoundExampleKind.Mod ? "ProTracker MOD" : "MIDI")}, {Licence})";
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
        new("neon-horizon", "Neon Horizon", "ClassicStudio (original composition, scripts/music/make-neon-horizon.py)", SoundExampleKind.Midi, "CC0 1.0", "https://github.com/qwertybob1978/ClassicMacStudio/blob/main/scripts/music/make-neon-horizon.py"),
        new("rhythmove", "Rhythmove", "northivanastan", SoundExampleKind.Midi, "CC0 1.0", "https://opengameart.org/content/rhythmove"),
        new("melody-town-theme", "Melody Town Theme", "CleytonKauffman", SoundExampleKind.Midi, "CC0 1.0", "https://opengameart.org/content/midi-town-theme-melody"),
    ];

    public static byte[] Load(SoundExample example)
    {
        using var stream = typeof(SoundExamples).Assembly.GetManifestResourceStream("ClassicMacIde.MusicExamples." + example.FileName)
            ?? throw new FileNotFoundException("Example resource missing: " + example.FileName);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Imports an example onto the voices of <paramref name="chipId"/> with the existing MOD or MIDI importer.</summary>
    public static SoundImportResult Import(SoundExample example, string chipId) => example.Kind == SoundExampleKind.Mod
        ? SoundImporter.FromMod(Load(example), chipId, example.Id)
        : SoundImporter.FromMidi(Load(example), chipId, example.Id);
}
