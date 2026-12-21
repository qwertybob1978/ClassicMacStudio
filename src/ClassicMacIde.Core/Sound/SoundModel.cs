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
    public const int CurrentVersion = 1;
    public const string Extension = ".cmsound";

    public int Version { get; set; } = CurrentVersion;
    public string Name { get; set; } = "sound1";
    public int Tempo { get; set; } = 120;
    public int RowsPerBeat { get; set; } = 4;
    public int ChannelCount { get; set; } = 3;
    public int LoopIndex { get; set; } = -1;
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

    public string ToJson() => JsonSerializer.Serialize(this, Options);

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
        if (ChannelCount is < 1 or > 8) { problems.Add($"Channel count {ChannelCount} is outside 1..8."); }
        for (var i = 0; i < Instruments.Count; i++)
        {
            var ins = Instruments[i];
            if (ins.Sustain is < 0 or > 15) { problems.Add($"Instrument {i}: sustain must be 0..15."); }
            if (ins.AttackMs < 0 || ins.DecayMs < 0 || ins.ReleaseMs < 0) { problems.Add($"Instrument {i}: negative envelope time."); }
            if (ins.PulseWidth is < 0 or > 1) { problems.Add($"Instrument {i}: pulse width must be 0..1."); }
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
                if (channel.Any(n => n.Pitch is < SoundNote.Off or > 127 || n.Instrument < 0 || n.Instrument >= Math.Max(1, Instruments.Count) || n.Volume is < 0 or > 15))
                {
                    problems.Add($"Pattern {p}: a note has an invalid pitch, instrument or volume.");
                    break;
                }
            }
        }

        if (Order.Any(o => o < 0 || o >= Patterns.Count)) { problems.Add("Order list refers to a missing pattern."); }
        if (LoopIndex >= Order.Count) { problems.Add("Loop index is past the order list."); }
        return problems;
    }
}
