using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Sound;

/// <summary>
/// The "MOD tracker player" project of the Amiga 500 and 1200: a sound project whose program plays the song of
/// <c>assets/sound/</c> as a ProTracker module through Paula and shows it on a hires screen. <c>src/main.c</c> and
/// <c>src/modplayer.c</c> are written once and are the user's to change; <c>src/song_data.h</c> (the module) is
/// regenerated from the song at every build.
/// </summary>
public static class ModTrackerProject
{
    public const string TemplateId = "mod-tracker";

    /// <summary>The file whose presence marks a project as a MOD sound project.</summary>
    public const string PlayerFile = "modplayer.c";

    public const string DefaultExample = "neon-horizon";

    private const double BaseRate = SoundTables.PaulaClockPal / 428.0;   // samples per second of a sample at its base note
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static bool Supports(string platformId) => platformId == "amiga";

    public static bool IsSoundProject(string sourceDirectory) => File.Exists(Path.Combine(sourceDirectory, PlayerFile));

    public static Dictionary<string, string> SourceFiles() => new()
    {
        ["main.c"] = SoundTrackerExporters.Resource("modtracker.c"),
        [PlayerFile] = SoundTrackerExporters.Resource(PlayerFile),
        ["modplayer.h"] = SoundTrackerExporters.Resource("modplayer.h"),
    };

    /// <summary>
    /// A bundled example as a four-channel Paula song with samples made for it (an envelope followed by a loop, one-shot
    /// drums) and a little vibrato on long lead notes.
    /// </summary>
    public static SoundProject Arrange(SoundExample example)
    {
        var project = SoundExamples.Import(example, "paula").Project;
        project.SidCount = 1;
        project.ReserveEffectVoices = false;
        MusicArranger.Arrange(project, 4);
        MakeSamples(project);
        AddVibrato(project);
        return project;
    }

    /// <summary>Gives every instrument that has no recorded sample a synthesised one in a range that fits its notes.</summary>
    public static void MakeSamples(SoundProject project)
    {
        for (var i = 0; i < project.Instruments.Count; i++)
        {
            var instrument = project.Instruments[i];
            var pitches = project.Patterns.SelectMany(p => p.Channels.SelectMany(c => c)).Where(n => n.Pitch >= 0 && n.Instrument == i).Select(n => n.Pitch).ToList();
            var common = pitches.Count == 0 ? 60 : pitches.GroupBy(p => p).OrderByDescending(g => g.Count()).First().Key;
            instrument.Paula = instrument.Waveform == SoundWaveform.Noise ? Drum(instrument, common) : Tone(instrument, pitches.Count == 0 ? 60 : pitches.Max());
        }
    }

    private static PaulaInstrument Tone(SoundInstrument instrument, int highest)
    {
        // One cycle of 64, 32 or 16 bytes: the three octaves of periods 856..113 then start at MIDI 36, 48 or 60.
        var cycle = highest <= 71 ? 64 : highest <= 83 ? 32 : 16;
        var baseNote = cycle == 64 ? 48 : cycle == 32 ? 60 : 72;
        var attack = (int)(instrument.AttackMs / 1000.0 * BaseRate);
        var decay = (int)(Math.Max(1, instrument.DecayMs) / 1000.0 * BaseRate);
        var sustain = Math.Clamp(instrument.Sustain, 0, 15) / 15.0;
        var head = (attack + decay + cycle - 1) / cycle * cycle;
        var data = new byte[head + cycle];
        var shape = new SoundSynth.WaveShape();
        var amplitude = instrument.Waveform is SoundWaveform.Pulse or SoundWaveform.Saw ? 84 : 112;
        for (var i = 0; i < data.Length; i++)
        {
            var level = i < attack ? (double)i / Math.Max(1, attack)
                : i < attack + decay ? 1 - (1 - sustain) * (i - attack) / decay
                : sustain;
            var value = shape.At(instrument.Waveform, (double)(i % cycle) / cycle, instrument.PulseWidth) * amplitude * level;
            data[i] = (byte)(sbyte)Math.Clamp((int)Math.Round(value), -127, 127);
        }

        // Without sustain the note dies away: no loop. The finetune corrects the 17 cents between 8287 / 64 Hz and C3.
        var looped = sustain > 0;
        return new PaulaInstrument { Sample = data, LoopStart = looped ? head : 0, LoopLength = looped ? cycle : 0, Volume = 48, Finetune = 1, BaseNote = baseNote };
    }

    private static PaulaInstrument Drum(SoundInstrument instrument, int pitch)
    {
        var hat = instrument.Name.Contains("Hat", StringComparison.OrdinalIgnoreCase);
        var length = (int)(BaseRate * (hat ? 0.045 : 0.16)) & ~1;
        var data = new byte[length];
        var random = new Random(hat ? 2 : 1);       // the same drum every time
        var phase = 0.0;
        for (var i = 2; i < length; i++)
        {
            var t = (double)i / length;
            double value;
            if (hat) { value = (random.NextDouble() * 2 - 1) * Math.Pow(1 - t, 3) * 80; }
            else
            {
                phase += (45 + 130 * Math.Pow(1 - t, 4)) / BaseRate;     // a falling sine with a short click of noise
                value = Math.Sin(phase * 2 * Math.PI) * Math.Pow(1 - t, 1.5) * 120 + (t < 0.03 ? (random.NextDouble() * 2 - 1) * 40 : 0);
            }

            data[i] = (byte)(sbyte)Math.Clamp((int)Math.Round(value), -127, 127);
        }

        // Played at its usual note the drum runs at its recorded rate.
        return new PaulaInstrument { Sample = data, LoopStart = 0, LoopLength = 0, Volume = hat ? 32 : 60, BaseNote = pitch };
    }

    /// <summary>Vibrato on the held rows of the lead instrument's long notes, on whichever channel they play.</summary>
    private static void AddVibrato(SoundProject project)
    {
        var lead = project.Instruments.FindIndex(i => i.Name.Contains("Lead", StringComparison.OrdinalIgnoreCase));
        if (lead < 0) { return; }
        foreach (var channel in project.Patterns.SelectMany(p => p.Channels))
        {
            for (var row = 0; row < channel.Count; row++)
            {
                if (channel[row].Pitch < 0 || channel[row].Instrument != lead) { continue; }
                var end = row + 1;
                while (end < channel.Count && channel[end].Pitch == SoundNote.Empty && channel[end].Effect < 0) { end++; }
                if (end - row < 4) { continue; }
                for (var held = row + 2; held < end; held++) { channel[held].Effect = SoundFx.Vibrato; channel[held].Param = 0x43; }
            }
        }
    }

    /// <summary>
    /// Regenerates <c>src/song_data.h</c> of a MOD sound project from its song (writing the default song first when there
    /// is none). Returns the names of the files that changed; does nothing for other projects.
    /// </summary>
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder, string platformId)
    {
        var source = Path.Combine(projectDirectory, sourceFolder);
        if (!Supports(platformId) || !IsSoundProject(source)) { return []; }

        var folder = Path.Combine(projectDirectory, "assets", "sound");
        var song = Path.Combine(folder, SidTrackerProject.SongFile);
        if (!File.Exists(song) && Directory.Exists(folder))
        {
            song = Directory.GetFiles(folder, "*" + SoundProject.Extension).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() ?? song;
        }

        if (!File.Exists(song))
        {
            Directory.CreateDirectory(folder);
            Arrange(SoundExamples.All.Single(e => e.Id == DefaultExample)).Save(song);
        }

        var path = Path.Combine(source, "song_data.h");
        var text = LicenseHeader.Apply(path, Header(SoundProject.Load(song)));
        if (File.Exists(path) && File.ReadAllText(path) == text) { return []; }
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return ["song_data.h"];
    }

    /// <summary>The song as a C header: its title and the bytes of the ProTracker module.</summary>
    public static string Header(SoundProject project)
    {
        var module = SoundTrackerExporters.BuildTrackerMod(project);
        var title = SoundTutorialProject.Songs.FirstOrDefault(s => s.Id == project.Name) is { Title: { } known } ? known.Split(" (")[0] : project.Name;
        var clean = new string(title.Where(c => c is >= ' ' and < (char)127 && c is not ('"' or '\\')).Take(60).ToArray());
        var header = new StringBuilder();
        header.AppendLine("/* song_data.h - generated by ClassicStudio from assets/sound at every build: the song as a ProTracker module. */");
        header.AppendLine($"#define SONG_TITLE \"{clean}\"");
        header.AppendLine("static const unsigned char song_mod[] = {");
        foreach (var chunk in module.Chunk(20)) { header.AppendLine("    " + string.Join(",", chunk.Select(b => b.ToString(Inv))) + ","); }
        header.AppendLine("};");
        return header.ToString();
    }
}
