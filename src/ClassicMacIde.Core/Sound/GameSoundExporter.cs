using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Sound;

/// <summary>
/// The "Game sound" export of the Music designer: the data of the portable sound layer (<c>retro_sound.h</c> in the game
/// templates). The tune is channel 1 of the song (the order list), the effects are the effect list plus every pattern
/// that is not in the order list and whose name starts with "Jingle" (played once, like an effect). Each list becomes
/// byte pairs { note, frames }: note 0 rest, 1..127 MIDI note, +128 noise (instrument or effect with a noise waveform),
/// 255 end; frames is the duration in presented frames (the project's frame rate sets the tempo).
/// </summary>
public static class GameSoundExporter
{
    public const string FileName = "game_sound.h";
    public const int End = 255;

    /// <summary>Frames between the steps of an effect's pitch sweep.</summary>
    public const int SweepStepFrames = 2;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The tune as byte pairs ending with 255; empty when channel 1 has no notes.</summary>
    public static byte[] Song(SoundProject project, int track = 0)
    {
        var cells = new List<(int Row, SoundNote Note)>();
        var row = 0;
        foreach (var index in project.Order)
        {
            var pattern = project.Patterns[index];
            for (var r = 0; r < pattern.Rows; r++) cells.Add((row + r, pattern.Channels[track][r]));
            row += pattern.Rows;
        }

        return Encode(project, cells, row);
    }

    /// <summary>
    /// The tune tracks of the full music edition: track 1 first, then the further tracks that have notes, as many as
    /// <paramref name="voices"/> (the tune voices of the platform's voice budget). Track 1 alone is the classic one-voice tune.
    /// </summary>
    public static IReadOnlyList<byte[]> SongTracks(SoundProject project, int voices)
    {
        var tracks = new List<byte[]> { Song(project) };
        for (var track = 1; track < project.ChannelCount && tracks.Count < voices; track++)
        {
            if (project.Order.Count > 0 && Song(project, track) is { Length: > 0 } data) tracks.Add(data);
        }

        return tracks;
    }

    /// <summary>Priority 1..3 of an effect when the sound layer has to decide who keeps a voice: short effects 1, longer ones 2, jingles 3.</summary>
    public static int Priority(string name, byte[] data)
    {
        if (name.StartsWith("Jingle", StringComparison.OrdinalIgnoreCase)) return 3;
        var frames = 0;
        for (var i = 0; data[i] != End; i += 2) frames += data[i + 1];
        return frames >= 30 ? 2 : 1;
    }

    /// <summary>One pattern played once (a jingle).</summary>
    public static byte[] Jingle(SoundProject project, SoundPattern pattern) =>
        Encode(project, pattern.Channels[0].Select((note, r) => (r, note)).ToList(), pattern.Rows);

    private static byte[] Encode(SoundProject project, List<(int Row, SoundNote Note)> cells, int totalRows)
    {
        var rowFrames = 60.0 / (project.Tempo * project.RowsPerBeat) * project.FrameHz;
        var changes = cells.Where(cell => cell.Note.Pitch != SoundNote.Empty).ToList();
        var bytes = new List<byte>();
        if (!changes.Any(cell => cell.Note.Pitch >= 0)) return [];
        if (changes[0].Row > 0) changes.Insert(0, (0, new SoundNote { Pitch = SoundNote.Off }));
        for (var i = 0; i < changes.Count; i++)
        {
            var end = i + 1 < changes.Count ? changes[i + 1].Row : totalRows;
            var frames = Math.Max(1, (int)Math.Round(end * rowFrames) - (int)Math.Round(changes[i].Row * rowFrames));
            var note = changes[i].Note;
            var value = 0;
            if (note.Pitch >= 0)
            {
                var noise = project.Instruments.Count > note.Instrument && project.Instruments[note.Instrument].Waveform == SoundWaveform.Noise;
                value = Math.Clamp(note.Pitch, 1, 127) | (noise ? 128 : 0);
            }

            Add(bytes, value, frames);
        }

        bytes.Add(End);
        bytes.Add(0);
        return [.. bytes];
    }

    private static void Add(List<byte> bytes, int value, int frames)
    {
        while (frames > 0)
        {
            var chunk = Math.Min(frames, 255);
            bytes.Add((byte)value);
            bytes.Add((byte)chunk);
            frames -= chunk;
        }
    }

    /// <summary>An effect as a stepped pitch sweep.</summary>
    public static byte[] Effect(SoundProject project, SoundEffect effect)
    {
        var frames = Math.Max(1, (int)Math.Round(effect.DurationMs * project.FrameHz / 1000.0));
        var steps = Math.Max(1, (frames + SweepStepFrames - 1) / SweepStepFrames);
        var noise = effect.Waveform == SoundWaveform.Noise ? 128 : 0;
        var bytes = new List<byte>();
        var last = -1;
        var lastFrames = 0;
        for (var step = 0; step < steps; step++)
        {
            var t = steps == 1 ? 0 : (double)step / (steps - 1);
            var hz = effect.StartHz * Math.Pow(effect.EndHz / effect.StartHz, t);
            var note = Math.Clamp((int)Math.Round(69 + 12 * Math.Log2(hz / 440.0)), 1, 127) | noise;
            var length = Math.Min(SweepStepFrames, frames - step * SweepStepFrames);
            if (note == last && lastFrames + length <= 255) { lastFrames += length; bytes[^1] = (byte)lastFrames; continue; }
            bytes.Add((byte)note);
            bytes.Add((byte)length);
            last = note;
            lastFrames = length;
        }

        bytes.Add(End);
        bytes.Add(0);
        return [.. bytes];
    }

    /// <summary>Lines at the top of a platform backend (retro_gfx_c64.c, retro_gfx_amiga.c) that switch it to the full music edition; the game's header repeats them for the game's own compile unit.</summary>
    public static string BackendPrefix(int sids) => $"#define RETRO_SOUND_MULTI 1\n#define RETRO_C64_SIDS {SidLayout.Normalize(sids)}\n";

    /// <summary>
    /// Brings the platform backend source in line with an exported game_sound.h: removes the multi-voice switch lines at its top
    /// and puts them back when the header is a full music edition (so the Music designer's export keeps both compile units agreeing).
    /// </summary>
    public static string ApplyBackendPrefix(string backendSource, string header)
    {
        var lines = backendSource.Replace("\r\n", "\n").Split('\n').ToList();
        for (var i = 0; i < Math.Min(lines.Count, 12); i++)
        {
            if (lines[i] == "#define RETRO_SOUND_MULTI 1" || lines[i].StartsWith("#define RETRO_C64_SIDS ", StringComparison.Ordinal)) { lines.RemoveAt(i--); }
        }

        var text = string.Join("\n", lines);
        if (MultiSids(header) is { } sids) { text = BackendPrefix(sids) + text; }
        return backendSource.Contains("\r\n", StringComparison.Ordinal) ? text.Replace("\n", "\r\n") : text;
    }

    /// <summary>The SID count of a game_sound.h that was exported for the full music edition, or null for the classic one-voice header.</summary>
    public static int? MultiSids(string header)
    {
        const string key = "#define RETRO_C64_SIDS ";
        var at = header.IndexOf(key, StringComparison.Ordinal);
        if (at < 0 || !header.Contains("#define RETRO_SOUND_MULTI 1", StringComparison.Ordinal)) return null;
        var end = header.IndexOfAny(['\r', '\n'], at);
        return int.TryParse(header.AsSpan(at + key.Length, end - at - key.Length), out var sids) ? SidLayout.Normalize(sids) : 1;
    }

    /// <summary>The effects in id order: the effect list, then the jingle patterns.</summary>
    public static IReadOnlyList<(string Name, byte[] Data)> Effects(SoundProject project)
    {
        var list = new List<(string, byte[])>();
        foreach (var effect in project.Effects) list.Add((effect.Name, Effect(project, effect)));
        for (var index = 0; index < project.Patterns.Count; index++)
        {
            var pattern = project.Patterns[index];
            if (!project.Order.Contains(index) && pattern.Name.StartsWith("Jingle", StringComparison.OrdinalIgnoreCase) && Jingle(project, pattern) is { Length: > 0 } data)
            {
                list.Add((pattern.Name, data));
            }
        }

        return list;
    }

    /// <summary>The C constant of an effect: SFX_ followed by the upper case name with other characters as underscores.</summary>
    public static string ConstantName(string name)
    {
        var text = new StringBuilder("SFX_");
        foreach (var ch in name) text.Append(char.IsAsciiLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '_');
        return text.ToString();
    }

    /// <summary>Everything that would make the data useless in the game: unusable notes, empty lists, too many effects.</summary>
    public static IReadOnlyList<string> Problems(SoundProject project)
    {
        var problems = new List<string>(project.Validate());
        var song = Song(project);
        var effects = Effects(project);
        if (song.Length == 0 && effects.Count == 0) problems.Add("The sound document has neither a tune (channel 1 of the order list) nor effects.");
        if (effects.Count > 32) problems.Add("More than 32 effects.");
        var names = effects.Select(effect => ConstantName(effect.Name)).ToList();
        if (names.Distinct().Count() != names.Count) problems.Add("Two effects have the same constant name; rename one.");
        return problems;
    }

    /// <summary>
    /// The game_sound.h text (see retro_sound.h): constants always, the data only in builds that play sound.
    /// <paramref name="silentBecause"/> writes a header whose builds never play sound (for example no room left in the program).
    /// </summary>
    public static string Header(SoundProject project, string? silentBecause = null, int? tuneVoices = null)
    {
        var problems = Problems(project);
        if (problems.Count > 0) throw new ArgumentException(problems[0]);
        // A song that reserves effect voices (version 3) exports one tune track per voice of its chip's budget.
        var voices = tuneVoices ?? (project.ReserveEffectVoices ? VoiceAssignment.BudgetOf(project).TuneTracks : 1);
        var tracks = SongTracks(project, Math.Max(1, voices));
        var song = tracks[0];
        var multi = tracks.Count > 1 && silentBecause is null;
        var effects = Effects(project);
        var text = new StringBuilder();
        text.AppendLine($"/* Game sound of {project.Name}.cmsound, exported by the Music designer (Game sound). Do not edit: change the sound");
        text.AppendLine(" * document, export again and keep this file in src/. Pairs of { note, frames }; see retro_sound.h. */");
        text.AppendLine("#ifndef CMS_GAME_SOUND_H");
        text.AppendLine("#define CMS_GAME_SOUND_H");
        text.AppendLine();
        text.AppendLine("enum {");
        for (var i = 0; i < effects.Count; i++) text.AppendLine($"    {ConstantName(effects[i].Name)} = {i},");
        text.AppendLine($"    SFX_TOTAL = {effects.Count}");
        text.AppendLine("};");
        text.AppendLine();
        if (silentBecause is not null) text.AppendLine($"/* Silent edition: {silentBecause} */");
        text.AppendLine(silentBecause is not null
            ? "#if 1"
            : "#if defined(RETRO_NO_SOUND) || defined(RETRO_TEST_HOOKS) || !RETRO_GRAPHICS");
        text.AppendLine("/* Text builds, silent builds and the game test host: no sound code, no data. */");
        text.AppendLine("#define retro_sfx(id) ((void)0)");
        text.AppendLine("#define retro_music(on) ((void)0)");
        text.AppendLine("#define retro_sound_key(key) (key)");
        text.AppendLine("#else");
        if (multi)
        {
            text.AppendLine("/* Full music edition: one tune track per voice, effects on reserved voices (see retro_sound.h). */");
            text.AppendLine("#ifndef RETRO_SOUND_MULTI");
            text.AppendLine("#define RETRO_SOUND_MULTI 1");
            text.AppendLine("#endif");
            text.AppendLine("#ifndef RETRO_C64_SIDS");
            text.AppendLine($"#define RETRO_C64_SIDS {SidLayout.Normalize(project.SidCount)}");
            text.AppendLine("#endif");
        }

        text.AppendLine("#include \"retro_gfx.h\"");
        text.AppendLine("#define RETRO_SOUND 1");
        text.AppendLine($"#define RETRO_SOUND_SFX_COUNT {effects.Count}");
        if (song.Length > 0)
        {
            text.AppendLine("#if RETRO_GFX_VOICES");
            text.AppendLine("#define RETRO_SOUND_SONG 1");
            text.AppendLine($"static const unsigned char snd_song[] = {{ {Bytes(song)} }};");
            if (multi)
            {
                text.AppendLine($"#define RETRO_SOUND_TUNES {tracks.Count}");
                for (var t = 1; t < tracks.Count; t++) text.AppendLine($"static const unsigned char snd_song{t}[] = {{ {Bytes(tracks[t])} }};");
                text.AppendLine($"static const unsigned char *const snd_songs[] = {{ {string.Join(", ", tracks.Select((_, t) => t == 0 ? "snd_song" : "snd_song" + t))} }};");
            }

            text.AppendLine("#endif");
        }

        for (var i = 0; i < effects.Count; i++)
        {
            text.AppendLine($"static const unsigned char snd_sfx{i}[] = {{ {Bytes(effects[i].Data)} }}; /* {effects[i].Name} */");
        }

        if (multi) text.AppendLine($"static const unsigned char snd_sfx_pri[] = {{ {(effects.Count == 0 ? "1" : string.Join(", ", effects.Select(e => Priority(e.Name, e.Data))))} }};");
        text.AppendLine($"static const unsigned char *const snd_sfx[] = {{ {(effects.Count == 0 ? "0" : string.Join(", ", effects.Select((_, i) => "snd_sfx" + i)))} }};");
        text.AppendLine("#include \"retro_sound.h\"");
        text.AppendLine("#endif");
        text.AppendLine("#endif");
        return text.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    private static string Bytes(byte[] data) => string.Join(", ", data.Select(b => b.ToString(Inv)));
}
