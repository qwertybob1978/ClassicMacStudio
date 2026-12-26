using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Sound;

/// <summary>
/// The music of an MS-DOS Panels project with the Tracker and Tune Deck windows. The songs are ordinary sound documents in
/// <c>assets/sound/</c>, which the Sound editor changes; every build exports each to a <c>.CTS</c> file beside
/// <c>DWM.EXE</c>, where the two windows find them. The player sources in <c>src/music/</c> are the DOS tracker's own
/// sequencer and card drivers (the desktop's build takes them from there). See docs/dos-multitasking.md.
/// </summary>
public static class DosPanelsMusic
{
    /// <summary>The folder under <c>src</c> that holds the sequencer and the drivers.</summary>
    public const string SourceSubfolder = "music";

    /// <summary>The songs the two windows list (MUSIC_MAX_SONGS in dwm_music.h).</summary>
    public const int MaxSongs = 32;

    private static readonly string[] PlayerSources = ["dosaudio.h", DosTrackerProject.PlayerFile, "dossongs.c", "dossynth.c", "dospcm.c"];

    /// <summary>The template's source files, by their path under <c>src</c>.</summary>
    public static IReadOnlyDictionary<string, string> SourceFiles() =>
        PlayerSources.ToDictionary(name => $"{SourceSubfolder}/{name}", SoundTrackerExporters.Resource);

    public static bool IsMusicProject(string sourceDirectory) =>
        File.Exists(Path.Combine(sourceDirectory, SourceSubfolder, DosTrackerProject.PlayerFile));

    /// <summary>A bundled example as the song of a new project: named by its title, with the credit its licence asks for.</summary>
    public static SoundProject Song(SoundExample example)
    {
        // A module keeps its own notes and instruments; only the short MIDI pieces get the DOS tracker's arrangement
        // (which would take a module beyond the player's 32 instruments).
        var song = example.Kind == SoundExampleKind.Mod ? SoundExamples.Import(example, "opl3").Project : DosTrackerProject.Arrange(example);
        song.Name = example.Licence.Contains("credit", StringComparison.OrdinalIgnoreCase) ? example.Title + " (CXN)" : example.Title;
        return song;
    }

    /// <summary>
    /// Writes every bundled song into <c>assets/sound/</c> when the project has none, then exports each sound document to
    /// <c>build/&lt;NAME&gt;.CTS</c> and removes the <c>.CTS</c> files of songs that are gone. Returns the changed files.
    /// </summary>
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder)
    {
        if (!IsMusicProject(Path.Combine(projectDirectory, sourceFolder))) { return []; }

        var assets = Path.Combine(projectDirectory, "assets", "sound");
        Directory.CreateDirectory(assets);
        var written = new List<string>();
        if (Directory.GetFiles(assets, "*" + SoundProject.Extension).Length == 0)
        {
            foreach (var example in SoundExamples.All)
            {
                Song(example).Save(Path.Combine(assets, example.Id + SoundProject.Extension));
                written.Add(example.Id + SoundProject.Extension);
            }
        }

        var build = Path.Combine(projectDirectory, "build");
        Directory.CreateDirectory(build);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.GetFiles(assets, "*" + SoundProject.Extension).Order(StringComparer.OrdinalIgnoreCase).Take(MaxSongs))
        {
            var name = FileNameOf(Path.GetFileNameWithoutExtension(path), names);
            var data = DosTrackerProject.SongFileOf(SoundProject.Load(path));
            var target = Path.Combine(build, name);
            if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(data)) { continue; }
            File.WriteAllBytes(target, data);
            written.Add(name);
        }

        foreach (var stale in Directory.GetFiles(build, "*.CTS").Where(file => !names.Contains(Path.GetFileName(file))))
        {
            File.Delete(stale);
        }

        return written;
    }

    /// <summary>The program of Panels, beside which the build writes the songs.</summary>
    public const string ProgramName = "DWM.EXE";

    /// <summary>
    /// The <c>.CTS</c> songs beside a built <c>DWM.EXE</c> that fit in <paramref name="room"/> bytes, for a floppy image;
    /// none for any other program.
    /// </summary>
    public static IEnumerable<(string Name, byte[] Data)> SongFilesBeside(string programPath, long room)
    {
        if (!Path.GetFileName(programPath).Equals(ProgramName, StringComparison.OrdinalIgnoreCase)) { yield break; }
        var folder = Path.GetDirectoryName(Path.GetFullPath(programPath))!;
        foreach (var path in Directory.GetFiles(folder, "*.CTS").Order(StringComparer.OrdinalIgnoreCase))
        {
            var size = new FileInfo(path).Length;
            if (size + 1024 > room) { continue; }
            room -= size + 1024;
            yield return (Path.GetFileName(path).ToUpperInvariant(), File.ReadAllBytes(path));
        }
    }

    /// <summary>A DOS 8.3 name for a song document: its letters and digits, numbered when two would meet.</summary>
    public static string FileNameOf(string stem, ISet<string> taken)
    {
        var letters = new string(stem.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        if (letters.Length == 0) { letters = "SONG"; }
        var name = letters[..Math.Min(8, letters.Length)] + ".CTS";
        for (var i = 2; !taken.Add(name); i++)
        {
            var number = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            name = letters[..Math.Min(8 - number.Length, letters.Length)] + number + ".CTS";
        }

        return name;
    }
}
