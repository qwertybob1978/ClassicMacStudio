namespace ClassicMacIde.Core.Sound;

// Chip-specific instrument blocks. A SoundInstrument keeps the shared fields (waveform, ADSR in ms, pulse width) so
// every chip can play something, and optionally one block per chip with the real register-level parameters.
// Design reference: Furnace/DefleMask keep one instrument type per chip; GoatTracker/SID-Wizard keep wave/pulse/filter
// tables per instrument. See the sound-chip reference notes (kept out of the repository).

/// <summary>One step of a SID wave table: control-register waveform bits and a semitone offset (GoatTracker-style).</summary>
public sealed class SidWaveStep
{
    /// <summary>Waveform bits as in $D404 bits 4..7: 1 triangle, 2 saw, 4 pulse, 8 noise (combinations allowed).</summary>
    public int Waveform { get; set; } = 4;
    /// <summary>Semitones added to the played note (relative) or the absolute note when <see cref="Absolute"/>.</summary>
    public int Semitones { get; set; }
    public bool Absolute { get; set; }
}

/// <summary>Pulse-width table step: hold for <see cref="Ticks"/> frames adding <see cref="Delta"/> per frame (12-bit width).</summary>
public sealed class SidPulseStep
{
    public int Ticks { get; set; } = 1;
    public int Delta { get; set; }
}

/// <summary>Filter table step: hold for <see cref="Ticks"/> frames adding <see cref="Delta"/> to the 11-bit cutoff each frame.</summary>
public sealed class SidFilterStep
{
    public int Ticks { get; set; } = 1;
    public int Delta { get; set; }
}

/// <summary>MOS 6581/8580 voice: every field maps to a SID register bit (see docs).</summary>
public sealed class SidInstrument
{
    public int Waveform { get; set; } = 4;
    public int Attack { get; set; } = 0;
    public int Decay { get; set; } = 8;
    public int Sustain { get; set; } = 10;
    public int Release { get; set; } = 8;
    /// <summary>Initial 12-bit pulse width (0..4095, 2048 = 50 percent).</summary>
    public int PulseWidth { get; set; } = 2048;
    public bool Ring { get; set; }
    public bool Sync { get; set; }
    public bool FilterVoice { get; set; }
    /// <summary>Filter mode bits as in $D418 bits 4..6: 1 low-pass, 2 band-pass, 4 high-pass.</summary>
    public int FilterMode { get; set; } = 1;
    /// <summary>11-bit cutoff (0..2047).</summary>
    public int Cutoff { get; set; } = 1024;
    public int Resonance { get; set; }
    public List<SidWaveStep> WaveTable { get; set; } = [];
    /// <summary>Index the wave table loops back to once it reaches the end, or -1 to hold the last step.</summary>
    public int WaveLoop { get; set; } = -1;
    public List<SidPulseStep> PulseTable { get; set; } = [];
    public List<SidFilterStep> FilterTable { get; set; } = [];

    public SidInstrument Clone() => SoundInstrumentCloner.Clone(this);
}

/// <summary>One OPL operator: the bits of registers $20/$40/$60/$80/$E0 for one slot.</summary>
public sealed class OplOperator
{
    public bool Am { get; set; }
    public bool Vib { get; set; }
    /// <summary>Envelope type: true = sustained (EG bit), false = percussive (decays after sustain level).</summary>
    public bool Eg { get; set; } = true;
    public bool Ksr { get; set; }
    public int Mult { get; set; } = 1;
    public int Ksl { get; set; }
    public int Tl { get; set; }
    public int Ar { get; set; } = 15;
    public int Dr { get; set; } = 4;
    public int Sl { get; set; } = 4;
    public int Rr { get; set; } = 6;
    /// <summary>Waveform 0..3 on OPL2, 0..7 on OPL3.</summary>
    public int Wave { get; set; }
}

/// <summary>Yamaha OPL2/OPL3 voice: two operators, or four in OPL3 4-op mode.</summary>
public sealed class OplInstrument
{
    public bool FourOp { get; set; }
    public List<OplOperator> Operators { get; set; } = [new OplOperator { Tl = 24 }, new OplOperator()];
    public int Feedback { get; set; }
    /// <summary>2-op: 0 = FM (op1 modulates op2), 1 = additive. 4-op: 0..3 = FM-FM, AM-FM, FM-AM, AM-AM.</summary>
    public int Connection { get; set; }
    /// <summary>OPL3 only: output panning bits (1 left, 2 right, 3 both).</summary>
    public int Panning { get; set; } = 3;

    public OplInstrument Clone() => SoundInstrumentCloner.Clone(this);

    /// <summary>Fixed presets in the spirit of the common GM-ish AdLib banks (original parameter sets, not copied from a bank).</summary>
    public static readonly IReadOnlyList<(string Name, OplInstrument Instrument)> Presets =
    [
        ("Electric piano", Make(1, 4, 1, 0, 0, 14, 4, 7, 5, 4, 0, 0, 14, 2, 5, 5, 0, 0)),
        ("Organ", Make(1, 1, 0, 3, 15, 0, 0, 0, 0, 1, 4, 0, 15, 0, 0, 0, 0, 1)),
        ("Bass", Make(1, 0, 0, 14, 15, 5, 0, 5, 1, 0, 0, 0, 15, 8, 3, 7, 0, 0)),
        ("Lead square", Make(1, 0, 1, 0, 15, 0, 0, 0, 0, 0, 1, 0, 15, 1, 0, 6, 1, 0)),
        ("Brass", Make(1, 1, 0, 14, 12, 6, 0, 3, 3, 2, 0, 0, 13, 4, 0, 4, 0, 0)),
        ("Bell", Make(5, 0, 2, 12, 15, 4, 2, 4, 0, 1, 0, 0, 15, 3, 2, 6, 0, 0)),
    ];

    private static OplInstrument Make(int m1, int ksl1, int fb, int tl1, int ar1, int dr1, int sl1, int rr1, int w1, int m2, int ksl2, int tl2, int ar2, int dr2, int sl2, int rr2, int w2, int conn)
    {
        // Parameter order mirrors the arguments above; the sets are small hand-made starting points.
        var ins = new OplInstrument
        {
            Feedback = fb,
            Connection = conn & 1,
            Operators =
            [
                new OplOperator { Mult = m1, Ksl = ksl1 & 3, Tl = tl1, Ar = ar1, Dr = dr1, Sl = sl1, Rr = rr1, Wave = w1, Eg = false },
                new OplOperator { Mult = m2, Ksl = ksl2 & 3, Tl = tl2, Ar = ar2, Dr = dr2, Sl = sl2, Rr = rr2, Wave = w2, Eg = true },
            ],
        };
        return ins;
    }
}

/// <summary>Paula (Amiga) sample voice. Samples are 8-bit signed; loop values are in sample bytes.</summary>
public sealed class PaulaInstrument
{
    public byte[] Sample { get; set; } = [];
    /// <summary>Loop start in bytes; loop is active when <see cref="LoopLength"/> is above 2.</summary>
    public int LoopStart { get; set; }
    public int LoopLength { get; set; }
    public int Volume { get; set; } = 64;
    /// <summary>ProTracker finetune -8..7 (each step is 1/8 semitone).</summary>
    public int Finetune { get; set; }
    /// <summary>MIDI note at which the sample plays at period 428 (about 8287 Hz).</summary>
    public int BaseNote { get; set; } = 48;

    public PaulaInstrument Clone() => SoundInstrumentCloner.Clone(this);

    public bool Looped => LoopLength > 2;

    /// <summary>Imports PCM WAV (8 or 16 bit, mono or stereo) as 8-bit signed mono; returns the file's sample rate.</summary>
    public static (PaulaInstrument Instrument, int Rate) FromWav(byte[] wav)
    {
        if (wav.Length < 44 || wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F' || wav[8] != 'W') { throw new InvalidDataException("Not a RIFF/WAVE file."); }
        int channels = 1, bits = 16, rate = 8363, dataOffset = -1, dataLength = 0;
        var pos = 12;
        while (pos + 8 <= wav.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(wav, pos, 4);
            var length = BitConverter.ToInt32(wav, pos + 4);
            if (id == "fmt ")
            {
                if (BitConverter.ToInt16(wav, pos + 8) != 1) { throw new InvalidDataException("Only PCM WAV files are supported."); }
                channels = BitConverter.ToInt16(wav, pos + 10);
                rate = BitConverter.ToInt32(wav, pos + 12);
                bits = BitConverter.ToInt16(wav, pos + 22);
            }
            else if (id == "data")
            {
                dataOffset = pos + 8;
                dataLength = Math.Min(length, wav.Length - dataOffset);
                break;
            }

            pos += 8 + length + (length & 1);
        }

        if (dataOffset < 0 || channels < 1 || bits is not (8 or 16)) { throw new InvalidDataException("Unsupported WAV layout (need 8 or 16 bit PCM)."); }
        var frame = channels * bits / 8;
        var count = dataLength / frame;
        var sample = new byte[count];
        for (var i = 0; i < count; i++)
        {
            var sum = 0;
            for (var c = 0; c < channels; c++)
            {
                var at = dataOffset + i * frame + c * bits / 8;
                sum += bits == 8 ? wav[at] - 128 : BitConverter.ToInt16(wav, at) >> 8;
            }

            sample[i] = (byte)(sbyte)Math.Clamp(sum / channels, -128, 127);
        }

        return (new PaulaInstrument { Sample = sample }, rate);
    }

    /// <summary>Raw 8-bit data: signed bytes as-is, or unsigned (DOS .RAW style) re-centred.</summary>
    public static PaulaInstrument FromRaw8(byte[] data, bool unsigned) =>
        new() { Sample = unsigned ? data.Select(b => (byte)(sbyte)(b - 128)).ToArray() : (byte[])data.Clone() };

    /// <summary>One cycle of a shared waveform, used when converting a synth instrument to a sample.</summary>
    public static PaulaInstrument FromWaveform(SoundInstrument shared, int length = 64)
    {
        var data = new byte[length];
        var voice = new SoundSynth.WaveShape();
        for (var i = 0; i < length; i++)
        {
            data[i] = (byte)(sbyte)Math.Clamp((int)Math.Round(voice.At(shared.Waveform, (double)i / length, shared.PulseWidth) * 127), -127, 127);
        }

        return new PaulaInstrument { Sample = data, LoopStart = 0, LoopLength = length, Volume = 64, BaseNote = (int)Math.Round(69 + 12 * Math.Log2(SoundTables.PaulaClockPal / 428.0 / length / 440.0)) };
    }
}

/// <summary>General Instrument AY-3-8910 / Yamaha YM2149 voice.</summary>
public sealed class AyInstrument
{
    public bool Tone { get; set; } = true;
    public bool Noise { get; set; }
    /// <summary>Noise period register (0..31).</summary>
    public int NoisePeriod { get; set; } = 8;
    public int Volume { get; set; } = 15;
    public bool UseEnvelope { get; set; }
    /// <summary>R13 shape 0..15 (bit 3 continue, 2 attack, 1 alternate, 0 hold).</summary>
    public int EnvShape { get; set; } = 8;
    /// <summary>Envelope period register (R11/R12, 16 bit).</summary>
    public int EnvPeriod { get; set; } = 2000;
    /// <summary>Per-tick semitone offsets (arpeggio table); empty for none.</summary>
    public List<int> Arpeggio { get; set; } = [];

    public AyInstrument Clone() => SoundInstrumentCloner.Clone(this);
}

/// <summary>1-bit speaker voices (PC speaker, Apple II): pitch only, optionally a per-tick arpeggio table.</summary>
public sealed class SpeakerInstrument
{
    public List<int> Arpeggio { get; set; } = [];
    /// <summary>Duty cycle 0.05..0.95; the PC speaker timer in mode 3 is 0.5 (any other duty needs PIT mode 2 pulses).</summary>
    public double Duty { get; set; } = 0.5;

    public SpeakerInstrument Clone() => SoundInstrumentCloner.Clone(this);
}

/// <summary>Macintosh Sound Manager voice: square-wave synth, or a sampled snd resource.</summary>
public sealed class MacSndInstrument
{
    public bool Sampled { get; set; }
    public byte[] Sample { get; set; } = [];
    public int SampleRate { get; set; } = 11127;
    public int BaseNote { get; set; } = 60;

    public MacSndInstrument Clone() => SoundInstrumentCloner.Clone(this);
}

internal static class SoundInstrumentCloner
{
    private static readonly System.Text.Json.JsonSerializerOptions Options = new();

    public static T Clone<T>(T value) => System.Text.Json.JsonSerializer.Deserialize<T>(System.Text.Json.JsonSerializer.Serialize(value, Options), Options)!;
}

/// <summary>
/// Chip conversion. Every block can be reduced to the shared neutral description (waveform, ADSR in ms, sustain 0..15,
/// pulse width) and rebuilt from it, so conversion is "source -> neutral -> target". Documented loss: tables, sync/ring,
/// filter and operator detail do not survive a trip through the neutral form; see the sound-chip reference notes (kept out of the repository).
/// </summary>
public static class SoundInstrumentConversion
{
    public static string ChipFamily(string chipId) => chipId switch
    {
        "sid6581" or "sid8580" => "sid",
        "opl2" or "opl3" => "opl",
        "paula" => "paula",
        "ay8910" or "msxpsg" => "ay",
        "pcspeaker" or "applespk" => "speaker",
        "macsnd" => "macsnd",
        _ => "shared",
    };

    /// <summary>Makes sure the instrument has the block for <paramref name="chipId"/>, deriving it from the shared fields.</summary>
    public static void EnsureBlock(SoundInstrument ins, string chipId)
    {
        switch (ChipFamily(chipId))
        {
            case "sid": ins.Sid ??= SidFromShared(ins); break;
            case "opl": ins.Opl ??= OplFromShared(ins); break;
            case "paula": ins.Paula ??= PaulaInstrument.FromWaveform(ins); break;
            case "ay": ins.Ay ??= AyFromShared(ins); break;
            case "speaker": ins.Speaker ??= new SpeakerInstrument(); break;
            case "macsnd": ins.Mac ??= new MacSndInstrument(); break;
        }
    }

    /// <summary>Converts <paramref name="ins"/> from one chip to another: refreshes the shared fields from the source block, then rebuilds the target block (overwriting it).</summary>
    public static void Convert(SoundInstrument ins, string fromChip, string toChip)
    {
        SyncShared(ins, fromChip);
        switch (ChipFamily(toChip))
        {
            case "sid": ins.Sid = SidFromShared(ins); break;
            case "opl": ins.Opl = OplFromShared(ins); break;
            case "paula": ins.Paula = PaulaInstrument.FromWaveform(ins); break;
            case "ay": ins.Ay = AyFromShared(ins); break;
            case "speaker": ins.Speaker = new SpeakerInstrument(); break;
            case "macsnd": ins.Mac = new MacSndInstrument(); break;
        }
    }

    /// <summary>Writes the neutral description of the block for <paramref name="chipId"/> back into the shared fields.</summary>
    public static void SyncShared(SoundInstrument ins, string chipId)
    {
        switch (ChipFamily(chipId))
        {
            case "sid" when ins.Sid is { } s:
                ins.Waveform = (s.Waveform & 8) != 0 ? SoundWaveform.Noise : (s.Waveform & 4) != 0 ? SoundWaveform.Pulse : (s.Waveform & 2) != 0 ? SoundWaveform.Saw : SoundWaveform.Triangle;
                ins.AttackMs = SoundTables.SidAttackMs[Math.Clamp(s.Attack, 0, 15)];
                ins.DecayMs = SoundTables.SidDecayMs[Math.Clamp(s.Decay, 0, 15)];
                ins.Sustain = s.Sustain;
                ins.ReleaseMs = SoundTables.SidDecayMs[Math.Clamp(s.Release, 0, 15)];
                ins.PulseWidth = s.PulseWidth / 4095.0;
                break;
            case "opl" when ins.Opl is { Operators.Count: >= 2 } o:
                var car = o.Operators[o.FourOp ? 3 : 1];
                ins.Waveform = car.Wave switch { 0 or 3 => SoundWaveform.Sine, 1 or 2 => SoundWaveform.Sine, 6 => SoundWaveform.Pulse, 7 => SoundWaveform.Saw, _ => SoundWaveform.Sine };
                ins.AttackMs = (int)Math.Round(OplAttackMs(car.Ar));
                ins.DecayMs = (int)Math.Round(OplDecayMs(car.Dr) * (1 - car.Sl / 15.0));
                ins.Sustain = car.Eg ? 15 - car.Sl : 0;
                ins.ReleaseMs = (int)Math.Round(OplDecayMs(car.Rr));
                ins.PulseWidth = 0.5;
                break;
            case "ay" when ins.Ay is { } a:
                ins.Waveform = a.Noise && !a.Tone ? SoundWaveform.Noise : SoundWaveform.Pulse;
                ins.Sustain = a.Volume;
                ins.AttackMs = 2;
                ins.DecayMs = 20;
                ins.ReleaseMs = 40;
                ins.PulseWidth = 0.5;
                break;
        }
    }

    public static SidInstrument SidFromShared(SoundInstrument ins) => new()
    {
        Waveform = ins.Waveform switch { SoundWaveform.Pulse => 4, SoundWaveform.Triangle => 1, SoundWaveform.Saw => 2, SoundWaveform.Noise => 8, _ => 1 },
        Attack = SoundTables.SidAttackNibble(ins.AttackMs),
        Decay = SoundTables.SidDecayNibble(ins.DecayMs),
        Sustain = Math.Clamp(ins.Sustain, 0, 15),
        Release = SoundTables.SidDecayNibble(ins.ReleaseMs),
        PulseWidth = (int)Math.Round(ins.PulseWidth * 4095),
    };

    public static OplInstrument OplFromShared(SoundInstrument ins)
    {
        var result = new OplInstrument { Connection = 0, Feedback = ins.Waveform is SoundWaveform.Saw or SoundWaveform.Noise ? 5 : 0 };
        result.Operators[0].Tl = ins.Waveform == SoundWaveform.Sine ? 63 : 20;
        result.Operators[0].Ar = 15;
        var car = result.Operators[1];
        car.Ar = SoundTables.OplRate(ins.AttackMs);
        car.Dr = SoundTables.OplRate(ins.DecayMs);
        car.Sl = 15 - Math.Clamp(ins.Sustain, 0, 15);
        car.Rr = SoundTables.OplRate(ins.ReleaseMs);
        car.Wave = SoundTables.OplWave(ins.Waveform);
        car.Eg = ins.Sustain > 0;
        return result;
    }

    public static AyInstrument AyFromShared(SoundInstrument ins) => new()
    {
        Tone = ins.Waveform != SoundWaveform.Noise,
        Noise = ins.Waveform == SoundWaveform.Noise,
        Volume = Math.Clamp(ins.Sustain, 1, 15),
    };

    /// <summary>OPL attack time 0..100 percent in ms for rate 1..15 (halves per step; rate 15 is instant). Approximation after the dbopl rate tables.</summary>
    public static double OplAttackMs(int ar) => ar <= 0 ? 1e9 : ar >= 15 ? 0.2 : 2826.0 * Math.Pow(2, -(ar - 1));

    /// <summary>OPL decay/release time over the full 96 dB range for rate 1..15.</summary>
    public static double OplDecayMs(int rate) => rate <= 0 ? 1e9 : rate >= 15 ? 2.4 : 39280.0 * Math.Pow(2, -(rate - 1));
}
