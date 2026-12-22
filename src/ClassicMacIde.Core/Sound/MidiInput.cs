using System.Text.Json;

namespace ClassicMacIde.Core.Sound;

public enum MidiKind { NoteOff, NoteOn, KeyPressure, ControlChange, ProgramChange, ChannelPressure, PitchBend, System }

/// <summary>One MIDI short message with the time it arrived (milliseconds on any steady clock).</summary>
public readonly record struct MidiMessage(double TimestampMs, byte Status, byte Data1, byte Data2)
{
    /// <summary>A note-on with velocity 0 is a note-off, as the MIDI specification says.</summary>
    public MidiKind Kind => (Status & 0xF0) switch
    {
        0x80 => MidiKind.NoteOff,
        0x90 => Data2 == 0 ? MidiKind.NoteOff : MidiKind.NoteOn,
        0xA0 => MidiKind.KeyPressure,
        0xB0 => MidiKind.ControlChange,
        0xC0 => MidiKind.ProgramChange,
        0xD0 => MidiKind.ChannelPressure,
        0xE0 => MidiKind.PitchBend,
        _ => MidiKind.System,
    };

    /// <summary>MIDI channel 0..15 (meaningless for system messages).</summary>
    public int Channel => Status & 0x0F;

    /// <summary>Pitch bend as -8192..8191.</summary>
    public int Bend => ((Data2 << 7) | Data1) - 8192;

    public static MidiMessage NoteOn(double ms, int channel, int note, int velocity) => new(ms, (byte)(0x90 | channel), (byte)note, (byte)velocity);
    public static MidiMessage NoteOff(double ms, int channel, int note) => new(ms, (byte)(0x80 | channel), (byte)note, 0);
    public static MidiMessage Control(double ms, int channel, int controller, int value) => new(ms, (byte)(0xB0 | channel), (byte)controller, (byte)value);
    public static MidiMessage Program(double ms, int channel, int program) => new(ms, (byte)(0xC0 | channel), (byte)program, 0);

    /// <summary>Decodes the packed short message the Windows midiIn callback delivers (status, data1, data2 in the low three bytes).</summary>
    public static MidiMessage FromPacked(double ms, int packed) => new(ms, (byte)(packed & 0xFF), (byte)((packed >> 8) & 0x7F), (byte)((packed >> 16) & 0x7F));
}

public sealed record MidiDeviceInfo(int Index, string Name);

/// <summary>A source of MIDI messages (a keyboard). The Windows implementation lives in the app; tests feed synthetic streams.</summary>
public interface IMidiInput : IDisposable
{
    IReadOnlyList<MidiDeviceInfo> GetDevices();
    bool IsOpen { get; }
    string? OpenDeviceName { get; }

    /// <summary>Opens the device; false (with <paramref name="error"/>) when it is gone or busy.</summary>
    bool Open(int deviceIndex, out string? error);
    void Close();
    event Action<MidiMessage>? MessageReceived;
}

/// <summary>What the Music designer remembers about MIDI input for the user (<c>midi-input.json</c> beside the IDE settings).</summary>
public sealed class MidiInputSettings
{
    public string DeviceName { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    /// <summary>0 = omni (all channels), 1..16 = only that channel.</summary>
    public int Channel { get; set; }
    public bool VelocityToVolume { get; set; } = true;
    /// <summary>Step entry: write the keyboard notes at the cursor and advance. Off: the keyboard only plays.</summary>
    public bool StepEntry { get; set; } = true;
    /// <summary>Recording quantise in rows: 1, 2 or 4.</summary>
    public int Quantise { get; set; } = 1;
    /// <summary>Overdub keeps what is in the pattern; false replaces the recorded range.</summary>
    public bool Overdub { get; set; } = true;
    public int CountInBeats { get; set; } = 4;
    public bool Metronome { get; set; } = true;
    public bool ProgramChangeSelectsInstrument { get; set; } = true;
    public bool ModWheelVibrato { get; set; } = true;
    public bool ControllerMixer { get; set; }
    public bool WriteNoteOff { get; set; } = true;
    /// <summary>Milliseconds subtracted from every recorded time (input latency).</summary>
    public int LatencyMs { get; set; }

    public bool Accepts(MidiMessage message) => message.Kind == MidiKind.System || Channel == 0 || message.Channel == Channel - 1;

    public static string DefaultPath() =>
        Path.Combine(Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!, "midi-input.json");

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static MidiInputSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<MidiInputSettings>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }
}
