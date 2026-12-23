using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Sound;

public enum SoundWaveform { Pulse, Triangle, Saw, Noise, Sine }

/// <summary>An ADSR instrument. Times are milliseconds, sustain is 0..15 like the SID/OPL hardware.</summary>
public sealed class SoundInstrument
{
    public string Name { get; set; } = "Lead";
    public SoundWaveform Waveform { get; set; } = SoundWaveform.Pulse;
    public int AttackMs { get; set; } = 5;
    public int DecayMs { get; set; } = 120;
    public int Sustain { get; set; } = 10;
    public int ReleaseMs { get; set; } = 150;
    public double PulseWidth { get; set; } = 0.5;

    // Chip-specific blocks (null until the instrument is edited for that chip; see SoundInstrumentConversion).
    public SidInstrument? Sid { get; set; }
    public OplInstrument? Opl { get; set; }
    public PaulaInstrument? Paula { get; set; }
    public AyInstrument? Ay { get; set; }
    public SpeakerInstrument? Speaker { get; set; }
    public MacSndInstrument? Mac { get; set; }
}

/// <summary>A one-shot sound effect: a waveform with a pitch sweep and an envelope.</summary>
public sealed class SoundEffect
{
    public string Name { get; set; } = "Effect";
    public SoundWaveform Waveform { get; set; } = SoundWaveform.Pulse;
    public double StartHz { get; set; } = 880;
    public double EndHz { get; set; } = 220;
    public int DurationMs { get; set; } = 300;
    public int AttackMs { get; set; } = 2;
    public int DecayMs { get; set; } = 80;
    public int Sustain { get; set; } = 8;
    public int ReleaseMs { get; set; } = 60;
    public double PulseWidth { get; set; } = 0.5;
    public int Volume { get; set; } = 15;

    public SoundInstrument ToInstrument() => new()
    {
        Name = Name, Waveform = Waveform, AttackMs = AttackMs, DecayMs = DecayMs,
        Sustain = Sustain, ReleaseMs = ReleaseMs, PulseWidth = PulseWidth,
    };
}

/// <summary>One cell of a pattern. Pitch is a MIDI note, <see cref="Empty"/> for nothing, <see cref="Off"/> to release.</summary>
public sealed class SoundNote
{
    public const int Empty = -1;
    public const int Off = -2;
    public int Pitch { get; set; } = Empty;
    public int Instrument { get; set; }
    public int Volume { get; set; } = 15;
    /// <summary>Effect command (<see cref="SoundFx"/>), or <see cref="SoundFx.None"/>.</summary>
    public int Effect { get; set; } = SoundFx.None;
    /// <summary>Effect parameter 0..255 (usually two hex nibbles).</summary>
    public int Param { get; set; }
}

public sealed class SoundPattern
{
    public string Name { get; set; } = "Pattern";
    public int Rows { get; set; } = 16;
    public List<List<SoundNote>> Channels { get; set; } = [];

    public static SoundPattern Create(string name, int rows, int channels)
    {
        var pattern = new SoundPattern { Name = name, Rows = rows };
        for (var c = 0; c < channels; c++)
        {
            pattern.Channels.Add(Enumerable.Range(0, rows).Select(_ => new SoundNote()).ToList());
        }

        return pattern;
    }
}

/// <summary>Platform-neutral sound effects and music (.cmsound, versioned JSON).</summary>
public sealed class SoundProject
{
    public const int CurrentVersion = 3;
    /// <summary>Most tracks a song may have (eight SIDs have 24 voices; OPL3 18).</summary>
    public const int MaxChannels = 32;
    public const string Extension = ".cmsound";

    public int Version { get; set; } = 2;
    public string Name { get; set; } = "sound1";
    public int Tempo { get; set; } = 120;
    public int RowsPerBeat { get; set; } = 4;
    public int ChannelCount { get; set; } = 3;
    public int LoopIndex { get; set; } = -1;
    /// <summary>Ticks per row at song start; 0 derives it from tempo and rows per beat.</summary>
    public int Speed { get; set; }
    /// <summary>Player tick rate: 50 (PAL frame) or 60 (NTSC frame).</summary>
    public int FrameHz { get; set; } = 50;
    /// <summary>Chip the song is written for (see <see cref="SoundChips"/>); empty means the platform default / generic synth.</summary>
    public string ChipId { get; set; } = string.Empty;
    /// <summary>Sound card chosen for the emulator run (catalogue id, see <see cref="SoundCardCatalog"/>); empty uses the emulator default.</summary>
    public string SoundCardId { get; set; } = string.Empty;
    /// <summary>
    /// Number of SIDs the song is written for on the Commodore 64 Ultimate: 1, 2, 4 or 8 (version 3; files without it load as 1).
    /// Only meaningful for the SID chips; see <see cref="SidLayout"/>.
    /// </summary>
    public int SidCount { get; set; } = 1;
    /// <summary>Explicit SID (0-based) per track, -1 or missing = automatic (version 3; see <see cref="VoiceAssignment"/>).</summary>
    public List<int> TrackSids { get; set; } = [];
    /// <summary>
    /// When true the song follows the voice budget of its chip (version 3): the effect-reserved voices are not part of the tune and the
    /// track levels follow <see cref="MixBalance"/>. False keeps every track a plain music track (all older songs).
    /// </summary>
    public bool ReserveEffectVoices { get; set; }
    public List<int> MutedChannels { get; set; } = [];
    public List<int> SoloChannels { get; set; } = [];
    /// <summary>Mixer fader per channel, 0..15 (15 = full); channels past the end of the list play at full volume.</summary>
    public List<int> ChannelVolumes { get; set; } = [];
    public List<SoundInstrument> Instruments { get; set; } = [];
    public List<SoundEffect> Effects { get; set; } = [];
    public List<SoundPattern> Patterns { get; set; } = [];
    public List<int> Order { get; set; } = [];

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static SoundProject CreateDefault()
    {
        var project = new SoundProject();
        project.Instruments.Add(new SoundInstrument());
        project.Effects.Add(new SoundEffect { Name = "Blip" });
        project.Patterns.Add(SoundPattern.Create("Pattern 0", 16, project.ChannelCount));
        project.Order.Add(0);
        return project;
    }

    /// <summary>True when the song uses what version 3 added (several SIDs, explicit track SIDs, more than 8 tracks).</summary>
    public bool NeedsVersion3 => ReserveEffectVoices || SidCount > 1 || TrackSids.Any(t => t >= 0) || ChannelCount > 8;

    /// <summary>Writes version 2 whenever the song fits it, so older versions of the program still open it; version 3 only when needed.</summary>
    public string ToJson()
    {
        if (Version <= CurrentVersion) { Version = NeedsVersion3 ? CurrentVersion : 2; }
        return JsonSerializer.Serialize(this, Options);
    }

    public static SoundProject FromJson(string json)
    {
        var project = JsonSerializer.Deserialize<SoundProject>(json, Options) ?? throw new InvalidDataException("Empty sound file.");
        if (project.Version is < 1 or > CurrentVersion)
        {
            throw new InvalidDataException($"Unsupported .cmsound version {project.Version}.");
        }

        var problems = project.Validate();
        if (problems.Count > 0)
        {
            throw new InvalidDataException(problems[0]);
        }

        return project;
    }

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static SoundProject Load(string path) => FromJson(File.ReadAllText(path));

    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (Tempo is < 20 or > 400) { problems.Add($"Tempo {Tempo} is outside 20..400."); }
        if (RowsPerBeat is < 1 or > 16) { problems.Add($"Rows per beat {RowsPerBeat} is outside 1..16."); }
        if (ChannelCount is < 1 or > MaxChannels) { problems.Add($"Channel count {ChannelCount} is outside 1..{MaxChannels}."); }
        if (SidCount is not (1 or 2 or 4 or 8)) { problems.Add($"SID count {SidCount} must be 1, 2, 4 or 8."); }
        if (TrackSids.Any(t => t < -1 || t >= 8)) { problems.Add("A track is assigned to a SID outside 1..8."); }
        for (var i = 0; i < Instruments.Count; i++)
        {
            var ins = Instruments[i];
            if (ins.Sustain is < 0 or > 15) { problems.Add($"Instrument {i}: sustain must be 0..15."); }
            if (ins.AttackMs < 0 || ins.DecayMs < 0 || ins.ReleaseMs < 0) { problems.Add($"Instrument {i}: negative envelope time."); }
            if (ins.PulseWidth is < 0 or > 1) { problems.Add($"Instrument {i}: pulse width must be 0..1."); }
            if (ins.Sid is { } sid && (sid.Attack is < 0 or > 15 || sid.Decay is < 0 or > 15 || sid.Sustain is < 0 or > 15 || sid.Release is < 0 or > 15 || sid.PulseWidth is < 0 or > 4095 || sid.Cutoff is < 0 or > 2047 || sid.Resonance is < 0 or > 15)) { problems.Add($"Instrument {i}: SID register value out of range."); }
            if (ins.Opl is { } opl && (opl.Operators.Count != (opl.FourOp ? 4 : 2) || opl.Feedback is < 0 or > 7 || opl.Operators.Any(o => o.Mult is < 0 or > 15 || o.Ksl is < 0 or > 3 || o.Tl is < 0 or > 63 || o.Ar is < 0 or > 15 || o.Dr is < 0 or > 15 || o.Sl is < 0 or > 15 || o.Rr is < 0 or > 15 || o.Wave is < 0 or > 7))) { problems.Add($"Instrument {i}: OPL operator value out of range."); }
            if (ins.Paula is { } paula && (paula.Volume is < 0 or > 64 || paula.Finetune is < -8 or > 7 || paula.LoopStart < 0 || paula.LoopStart + Math.Max(0, paula.LoopLength) > Math.Max(paula.Sample.Length, paula.LoopStart))) { problems.Add($"Instrument {i}: Paula loop or volume out of range."); }
            if (ins.Ay is { } ay && (ay.Volume is < 0 or > 15 || ay.NoisePeriod is < 0 or > 31 || ay.EnvShape is < 0 or > 15 || ay.EnvPeriod is < 0 or > 65535)) { problems.Add($"Instrument {i}: AY register value out of range."); }
        }

        for (var i = 0; i < Effects.Count; i++)
        {
            var fx = Effects[i];
            if (fx.StartHz <= 0 || fx.EndHz <= 0) { problems.Add($"Effect {i}: frequencies must be positive."); }
            if (fx.DurationMs is <= 0 or > 20000) { problems.Add($"Effect {i}: duration must be 1..20000 ms."); }
            if (fx.Sustain is < 0 or > 15 || fx.Volume is < 0 or > 15) { problems.Add($"Effect {i}: sustain/volume must be 0..15."); }
        }

        for (var p = 0; p < Patterns.Count; p++)
        {
            var pattern = Patterns[p];
            if (pattern.Rows is < 1 or > 256) { problems.Add($"Pattern {p}: rows must be 1..256."); }
            if (pattern.Channels.Count != ChannelCount) { problems.Add($"Pattern {p}: expected {ChannelCount} channels."); }
            foreach (var channel in pattern.Channels)
            {
                if (channel.Count != pattern.Rows) { problems.Add($"Pattern {p}: channel length differs from rows."); break; }
                if (channel.Any(n => n.Pitch is < SoundNote.Off or > 127 || n.Instrument < 0 || n.Instrument >= Math.Max(1, Instruments.Count) || n.Volume is < 0 or > 15 || n.Param is < 0 or > 255 || n.Effect < SoundFx.None || n.Effect > 255))
                {
                    problems.Add($"Pattern {p}: a note has an invalid pitch, instrument or volume.");
                    break;
                }
            }
        }

        if (Speed is < 0 or > 31) { problems.Add($"Speed {Speed} is outside 0..31."); }
        if (FrameHz is not (50 or 60)) { problems.Add("Frame rate must be 50 or 60 Hz."); }
        if (Order.Any(o => o < 0 || o >= Patterns.Count)) { problems.Add("Order list refers to a missing pattern."); }
        if (LoopIndex >= Order.Count) { problems.Add("Loop index is past the order list."); }
        return problems;
    }
}
