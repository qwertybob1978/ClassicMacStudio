using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Sound;

public enum SoundExportFormat { Sid, Paula, PcSpeaker, AdLib, AppleSpeaker, MacSndNotes, MacSndSampled, Psg, SidPlayer, OplStream, GameSound }

public sealed record SoundExportFile(string FileName, byte[] Data);

/// <summary>A note flattened out of the pattern/order structure (rows counted from the song start).</summary>
public sealed record SongNote(int Row, int Channel, int Pitch, int Instrument, int Volume, int Length);

/// <summary>Note, period and register maths shared by all exporters (formulas from the chip data sheets).</summary>
public static class SoundTables
{
    public const double SidClockPal = 985248.0;
    public const double SidClockNtsc = 1022727.0;
    public const double OplClock = 49716.0;
    public const double PaulaClockPal = 3546895.0;
    public const double PcTimerClock = 1193182.0;
    public const double AppleCpuClock = 1020484.0;
    public const double PsgClock = 1000000.0;

    /// <summary>ProTracker finetune-0 periods for C-1..B-3.</summary>
    public static readonly int[] ProTrackerPeriods =
    [
        856, 808, 762, 720, 678, 640, 604, 570, 538, 508, 480, 453,
        428, 404, 381, 360, 339, 320, 302, 285, 269, 254, 240, 226,
        214, 202, 190, 180, 170, 160, 151, 143, 135, 127, 120, 113,
    ];

    public static double MidiToHz(int midi) => SoundSynth.MidiToHz(midi);

    public static int SidFrequency(double hz, double clock = SidClockPal) => (int)Math.Clamp(Math.Round(hz * 16777216.0 / clock), 0, 65535);

    /// <summary>OPL2 F-number and block (octave) for a frequency; picks the lowest block whose F-number fits 10 bits.</summary>
    public static (int FNumber, int Block) OplFrequency(double hz)
    {
        for (var block = 0; block < 8; block++)
        {
            var fnum = (int)Math.Round(hz * Math.Pow(2, 20 - block) / OplClock);
            if (fnum <= 1023) { return (fnum, block); }
        }

        return (1023, 7);
    }

    public static int PaulaPeriod(double hz, int cycleBytes) => (int)Math.Round(PaulaClockPal / (hz * cycleBytes));

    public static int PaulaPeriodForRate(double rate) => (int)Math.Round(PaulaClockPal / rate);

    public static int PcSpeakerDivisor(double hz) => (int)Math.Clamp(Math.Round(PcTimerClock / hz), 1, 65535);

    /// <summary>Cycles of the 6502 busy loop between two speaker toggles (half a period).</summary>
    public static int AppleHalfPeriodCycles(double hz) => (int)Math.Round(AppleCpuClock / (2 * hz));

    /// <summary>AY-3-8910 tone period: clock / (16 * f), 12 bits.</summary>
    /// <summary>The PSG clock of every MSX (half the 3.58 MHz CPU clock).</summary>
    public const double MsxPsgClock = 1_789_772.5;

    public static int PsgPeriod(double hz, double clock = PsgClock) => (int)Math.Clamp(Math.Round(clock / (16 * hz)), 1, 4095);

    public static readonly int[] SidAttackMs = [2, 8, 16, 24, 38, 56, 68, 80, 100, 250, 500, 800, 1000, 3000, 5000, 8000];
    public static readonly int[] SidDecayMs = [6, 24, 48, 72, 114, 168, 204, 240, 300, 750, 1500, 2400, 3000, 9000, 15000, 24000];

    public static int SidAttackNibble(int ms) => Nearest(SidAttackMs, ms);
    public static int SidDecayNibble(int ms) => Nearest(SidDecayMs, ms);

    private static int Nearest(int[] table, int ms)
    {
        var best = 0;
        for (var i = 1; i < table.Length; i++)
        {
            if (Math.Abs(table[i] - ms) < Math.Abs(table[best] - ms)) { best = i; }
        }

        return best;
    }

    public static int SidControl(SoundWaveform wave) => wave switch
    {
        SoundWaveform.Pulse => 0x40,
        SoundWaveform.Saw => 0x20,
        SoundWaveform.Noise => 0x80,
        _ => 0x10,
    };

    /// <summary>Heuristic ms to OPL2 rate (15 is fastest).</summary>
    public static int OplRate(int ms) => Math.Clamp(15 - (int)Math.Round(Math.Log2(Math.Max(ms, 1) / 3.0)), 1, 15);

    public static int OplWave(SoundWaveform wave) => wave switch
    {
        SoundWaveform.Saw => 1,
        SoundWaveform.Pulse => 2,
        SoundWaveform.Noise => 3,
        _ => 0,
    };

    public static string NoteName(int midi)
    {
        string[] names = ["C-", "C#", "D-", "D#", "E-", "F-", "F#", "G-", "G#", "A-", "A#", "B-"];
        return midi < 0 ? "---" : names[midi % 12] + (midi / 12 - 1).ToString(CultureInfo.InvariantCulture);
    }
}

public static class SoundExporters
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static IReadOnlyList<SongNote> Flatten(SoundProject project)
    {
        var notes = new List<SongNote>();
        var baseRow = 0;
        foreach (var index in project.Order)
        {
            var pattern = project.Patterns[index];
            for (var c = 0; c < pattern.Channels.Count; c++)
            {
                var channel = pattern.Channels[c];
                for (var r = 0; r < pattern.Rows; r++)
                {
                    var n = channel[r];
                    if (n.Pitch < 0) { continue; }
                    var length = 1;
                    while (r + length < pattern.Rows && channel[r + length].Pitch == SoundNote.Empty) { length++; }
                    notes.Add(new SongNote(baseRow + r, c, n.Pitch, n.Instrument, n.Volume, length));
                }
            }

            baseRow += pattern.Rows;
        }

        return notes;
    }

    public static int TotalRows(SoundProject project) => project.Order.Sum(o => project.Patterns[o].Rows);

    public static IReadOnlyList<SoundExportFile> Export(SoundProject project, SoundExportFormat format)
    {
        var problems = project.Validate();
        if (problems.Count > 0) { throw new ArgumentException(problems[0]); }
        return format switch
        {
            SoundExportFormat.Sid => ExportSid(project),
            SoundExportFormat.Paula => ExportPaula(project),
            SoundExportFormat.PcSpeaker => ExportPcSpeaker(project),
            SoundExportFormat.AdLib => ExportAdLib(project),
            SoundExportFormat.AppleSpeaker => ExportApple(project),
            SoundExportFormat.MacSndNotes => ExportMacNotes(project),
            SoundExportFormat.MacSndSampled => ExportMacSampled(project),
            SoundExportFormat.Psg => ExportPsg(project),
            SoundExportFormat.SidPlayer => SoundTrackerExporters.ExportSidPlayer(project, string.IsNullOrEmpty(project.ChipId) ? "sid6581" : project.ChipId),
            SoundExportFormat.OplStream => SoundTrackerExporters.ExportOplStream(project, project.ChipId == "opl3" ? "opl3" : "opl2"),
            SoundExportFormat.GameSound => [new SoundExportFile(GameSoundExporter.FileName, new UTF8Encoding(false).GetBytes(GameSoundExporter.Header(project)))],
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    private static string Ident(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in name) { sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '_'); }
        var text = sb.ToString();
        return text.Length == 0 || char.IsDigit(text[0]) ? "s_" + text : text;
    }

    private static SoundExportFile Text(string name, StringBuilder sb) => new(name, new UTF8Encoding(false).GetBytes(sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n")));

    private static string Bytes(IEnumerable<int> values) => string.Join(", ", values.Select(v => "0x" + v.ToString("X2", Inv)));

    // ---------------------------------------------------------------- C64 SID

    public static byte[] SidInstrumentBytes(SoundInstrument ins)
    {
        var pw = (int)Math.Round(ins.PulseWidth * 4095);
        return
        [
            (byte)((SoundTables.SidAttackNibble(ins.AttackMs) << 4) | SoundTables.SidDecayNibble(ins.DecayMs)),
            (byte)((ins.Sustain << 4) | SoundTables.SidDecayNibble(ins.ReleaseMs)),
            (byte)SoundTables.SidControl(ins.Waveform),
            (byte)(pw & 0xFF),
            (byte)(pw >> 8),
        ];
    }

    /// <summary>One SID effect as 50 Hz frames of (freqLo, freqHi, control with gate bit).</summary>
    public static byte[] SidEffectFrames(SoundEffect fx)
    {
        var holdFrames = Math.Max(1, (int)Math.Round(fx.DurationMs / 20.0));
        var releaseFrames = (int)Math.Round(fx.ReleaseMs / 20.0);
        var ctrl = SoundTables.SidControl(fx.Waveform);
        var data = new List<byte>();
        for (var f = 0; f < holdFrames + releaseFrames; f++)
        {
            var t = Math.Min(1.0, (double)f / holdFrames);
            var reg = SoundTables.SidFrequency(fx.StartHz * Math.Pow(fx.EndHz / fx.StartHz, t));
            data.Add((byte)(reg & 0xFF));
            data.Add((byte)(reg >> 8));
            data.Add((byte)(f < holdFrames ? ctrl | 1 : ctrl));
        }

        return [.. data];
    }

    private static IReadOnlyList<SoundExportFile> ExportSid(SoundProject project)
    {
        var id = Ident(project.Name);
        var sb = new StringBuilder();
        sb.AppendLine($"/* {project.Name}: C64 SID data (PAL clock {SoundTables.SidClockPal:0} Hz, 50 Hz frames). */");
        sb.AppendLine($"static const unsigned char {id}_sid_freq_lo[96] = {{ {Bytes(Enumerable.Range(12, 96).Select(m => SoundTables.SidFrequency(SoundTables.MidiToHz(m)) & 0xFF))} }};");
        sb.AppendLine($"static const unsigned char {id}_sid_freq_hi[96] = {{ {Bytes(Enumerable.Range(12, 96).Select(m => SoundTables.SidFrequency(SoundTables.MidiToHz(m)) >> 8))} }};");
        sb.AppendLine("/* per instrument: AD, SR, control, pulse lo, pulse hi */");
        sb.AppendLine($"static const unsigned char {id}_sid_instruments[{Math.Max(1, project.Instruments.Count)}][5] = {{");
        foreach (var ins in project.Instruments) { sb.AppendLine($"    {{ {Bytes(SidInstrumentBytes(ins).Select(b => (int)b))} }}, /* {ins.Name} */"); }
        sb.AppendLine("};");
        for (var i = 0; i < project.Effects.Count; i++)
        {
            var fx = project.Effects[i];
            var frames = SidEffectFrames(fx);
            var ins = SidInstrumentBytes(fx.ToInstrument());
            sb.AppendLine($"/* effect {fx.Name}: header AD, SR, pulse lo, pulse hi, volume; then {frames.Length / 3} frames of freq lo, freq hi, control */");
            sb.AppendLine($"static const unsigned char {id}_fx{i}[] = {{ {Bytes(new int[] { ins[0], ins[1], ins[3], ins[4], fx.Volume }.Concat(frames.Select(b => (int)b)))} }};");
        }

        if (Flatten(project).Count > 0)
        {
            var framesPerRow = Math.Max(1, (int)Math.Round(50 * SoundSynth.RowSeconds(project)));
            sb.AppendLine($"#define {id.ToUpperInvariant()}_FRAMES_PER_ROW {framesPerRow}");
            sb.AppendLine("/* pattern cells: note (0 none, 1..96 = MIDI 12..107, 0xFF off), instrument */");
            for (var p = 0; p < project.Patterns.Count; p++)
            {
                for (var c = 0; c < project.ChannelCount; c++)
                {
                    var cells = project.Patterns[p].Channels[c].SelectMany(n => new[] { n.Pitch == SoundNote.Off ? 0xFF : n.Pitch < 0 ? 0 : Math.Clamp(n.Pitch - 11, 1, 96), n.Instrument });
                    sb.AppendLine($"static const unsigned char {id}_p{p}_c{c}[] = {{ {Bytes(cells)} }};");
                }
            }

            sb.AppendLine($"static const unsigned char {id}_order[] = {{ {Bytes(project.Order)} }};");
            sb.AppendLine($"#define {id.ToUpperInvariant()}_LOOP {project.LoopIndex}");
        }

        return [Text(id + "_sid.h", sb)];
    }

    // ---------------------------------------------------------------- Amiga Paula

    public static sbyte[] PaulaCycle(SoundInstrument ins)
    {
        var cycle = new sbyte[32];
        var rnd = new Random(1);
        for (var i = 0; i < 32; i++)
        {
            var p = i / 32.0;
            var v = ins.Waveform switch
            {
                SoundWaveform.Pulse => p < ins.PulseWidth ? 1.0 : -1.0,
                SoundWaveform.Triangle => p < 0.5 ? 4 * p - 1 : 3 - 4 * p,
                SoundWaveform.Saw => 2 * p - 1,
                SoundWaveform.Sine => Math.Sin(2 * Math.PI * p),
                _ => rnd.NextDouble() * 2 - 1,
            };
            cycle[i] = (sbyte)Math.Round(v * 127);
        }

        return cycle;
    }

    public static int ModPeriod(int midi) => Math.Clamp(SoundTables.PaulaPeriod(SoundTables.MidiToHz(midi), 32), 113, 4095);

    /// <summary>ProTracker "M.K." module: 4 channels, 64-row patterns, one 32-byte looped cycle per instrument.</summary>
    public static byte[] BuildMod(SoundProject project)
    {
        const int channels = 4;
        var sampleCount = Math.Min(31, project.Instruments.Count);
        var totalRows = Math.Max(1, TotalRows(project));
        var patternCount = (totalRows + 63) / 64;
        if (patternCount > 128) { throw new ArgumentException("Song is longer than 128 MOD patterns."); }
        var cells = new byte[patternCount * 64 * channels * 4];
        foreach (var note in Flatten(project))
        {
            if (note.Channel >= channels) { continue; }
            var pattern = note.Row / 64;
            var offset = ((pattern * 64 + note.Row % 64) * channels + note.Channel) * 4;
            var period = ModPeriod(note.Pitch);
            var sample = Math.Min(note.Instrument, 30) + 1;
            cells[offset] = (byte)((sample & 0xF0) | (period >> 8));
            cells[offset + 1] = (byte)(period & 0xFF);
            cells[offset + 2] = (byte)(((sample & 0x0F) << 4) | 0x0C);
            cells[offset + 3] = (byte)(note.Volume * 64 / 15);
        }

        using var stream = new MemoryStream();
        var title = Encoding.ASCII.GetBytes(project.Name.Length > 20 ? project.Name[..20] : project.Name);
        stream.Write(title); stream.Write(new byte[20 - title.Length]);
        for (var s = 0; s < 31; s++)
        {
            var header = new byte[30];
            if (s < sampleCount)
            {
                var nm = project.Instruments[s].Name;
                var name = Encoding.ASCII.GetBytes(nm.Length > 22 ? nm[..22] : nm);
                Array.Copy(name, header, name.Length);
                header[23] = 16;   // length in words
                header[25] = 64;   // volume
                header[29] = 16;   // loop length in words (loop start 0)
            }

            stream.Write(header);
        }

        stream.WriteByte((byte)patternCount);
        stream.WriteByte(127);
        for (var i = 0; i < 128; i++) { stream.WriteByte((byte)(i < patternCount ? i : 0)); }
        stream.Write("M.K."u8);
        stream.Write(cells);
        for (var s = 0; s < sampleCount; s++)
        {
            foreach (var b in PaulaCycle(project.Instruments[s])) { stream.WriteByte((byte)b); }
        }

        return stream.ToArray();
    }

    private static IReadOnlyList<SoundExportFile> ExportPaula(SoundProject project)
    {
        var id = Ident(project.Name);
        var files = new List<SoundExportFile>();
        var sb = new StringBuilder();
        sb.AppendLine($"/* {project.Name}: Amiga Paula (PAL clock {SoundTables.PaulaClockPal:0} Hz). */");
        sb.AppendLine($"static const unsigned short {id}_periods[36] = {{ {string.Join(", ", SoundTables.ProTrackerPeriods)} }};");
        sb.AppendLine("/* period for MIDI 48..83 when playing the 32-byte instrument cycles */");
        sb.AppendLine($"static const unsigned short {id}_cycle_periods[36] = {{ {string.Join(", ", Enumerable.Range(48, 36).Select(ModPeriod))} }};");
        for (var i = 0; i < project.Effects.Count; i++)
        {
            const int rate = 8000;
            var pcm = SoundSynth.RenderEffect(project.Effects[i], rate);
            files.Add(new SoundExportFile($"{id}_fx{i}.raw", pcm.Select(s => (byte)(sbyte)(s >> 8)).ToArray()));
            sb.AppendLine($"#define {id.ToUpperInvariant()}_FX{i}_PERIOD {SoundTables.PaulaPeriodForRate(rate)} /* 8-bit signed, {pcm.Length} bytes at {rate} Hz */");
        }

        files.Add(Text(id + "_paula.h", sb));
        if (Flatten(project).Count > 0) { files.Add(new SoundExportFile(id + ".mod", SoundTrackerExporters.NeedsTrackerMod(project) ? SoundTrackerExporters.BuildTrackerMod(project) : BuildMod(project))); }
        return files;
    }

    // ---------------------------------------------------------------- DOS PC speaker

    /// <summary>(divisor, milliseconds) pairs sampling the sweep every 10 ms.</summary>
    public static List<(int Divisor, int Ms)> PcSpeakerEffect(SoundEffect fx)
    {
        var list = new List<(int, int)>();
        for (var t = 0; t < fx.DurationMs; t += 10)
        {
            var p = (double)t / fx.DurationMs;
            list.Add((SoundTables.PcSpeakerDivisor(fx.StartHz * Math.Pow(fx.EndHz / fx.StartHz, p)), Math.Min(10, fx.DurationMs - t)));
        }

        return list;
    }

    /// <summary>The song's top voice (highest note wins) as runs of (pitch or -1 for rest, ms).</summary>
    public static List<(int Pitch, int Ms)> Monophonic(SoundProject project)
    {
        var rowMs = SoundSynth.RowSeconds(project) * 1000;
        var rows = TotalRows(project);
        var result = new List<(int, int)>();
        var active = new int[rows];
        Array.Fill(active, -1);
        foreach (var n in Flatten(project))
        {
            for (var r = n.Row; r < Math.Min(rows, n.Row + n.Length); r++) { active[r] = Math.Max(active[r], n.Pitch); }
        }

        if (rows == 0) { return result; }
        var current = active[0];
        var runStart = 0;
        for (var r = 1; r <= rows; r++)
        {
            var value = r < rows ? active[r] : -2;
            if (value != current)
            {
                result.Add((current, (int)Math.Round((r - runStart) * rowMs)));
                runStart = r;
                current = value;
            }
        }

        return result;
    }

    private static IReadOnlyList<SoundExportFile> ExportPcSpeaker(SoundProject project)
    {
        var id = Ident(project.Name);
        var sb = new StringBuilder();
        sb.AppendLine($"/* {project.Name}: PC speaker, PIT clock {SoundTables.PcTimerClock:0} Hz; {{ divisor, ms }} pairs, divisor 0 = silence. */");
        sb.AppendLine("struct speaker_step { unsigned int divisor; unsigned int ms; };");
        for (var i = 0; i < project.Effects.Count; i++)
        {
            sb.AppendLine($"static const struct speaker_step {id}_fx{i}[] = {{ {string.Join(", ", PcSpeakerEffect(project.Effects[i]).Select(s => $"{{ {s.Divisor}, {s.Ms} }}"))} }};");
        }

        var mono = Monophonic(project);
        if (mono.Count > 0)
        {
            sb.AppendLine($"static const struct speaker_step {id}_music[] = {{ {string.Join(", ", mono.Select(s => $"{{ {(s.Pitch < 0 ? 0 : SoundTables.PcSpeakerDivisor(SoundTables.MidiToHz(s.Pitch)))}, {s.Ms} }}"))} }};");
        }

        return [Text(id + "_pcspk.h", sb)];
    }

    // ---------------------------------------------------------------- AdLib OPL2

    private static readonly int[] OplOperatorOffset = [0, 1, 2, 8, 9, 10, 16, 17, 18];

    /// <summary>Register writes (register, value) that load an instrument into an OPL2 channel (0..8).</summary>
    public static List<(int Reg, int Val)> OplInstrument(SoundInstrument ins, int channel, int volume = 15)
    {
        var mod = OplOperatorOffset[channel];
        var car = mod + 3;
        var wave = SoundTables.OplWave(ins.Waveform);
        var carrierLevel = 63 - volume * 63 / 15;
        var ad = (SoundTables.OplRate(ins.AttackMs) << 4) | SoundTables.OplRate(ins.DecayMs);
        var sr = ((15 - ins.Sustain) << 4) | SoundTables.OplRate(ins.ReleaseMs);
        return
        [
            (0x20 + mod, 0x21), (0x20 + car, 0x21),
            (0x40 + mod, 0x20), (0x40 + car, carrierLevel),
            (0x60 + mod, ad), (0x60 + car, ad),
            (0x80 + mod, sr), (0x80 + car, sr),
            (0xE0 + mod, wave), (0xE0 + car, wave),
            (0xC0 + channel, ins.Waveform == SoundWaveform.Noise ? 0x0F : 0x00),
        ];
    }

    public static (int LowReg, int Low, int HighReg, int High) OplNote(double hz, int channel, bool keyOn)
    {
        var (fnum, block) = SoundTables.OplFrequency(hz);
        return (0xA0 + channel, fnum & 0xFF, 0xB0 + channel, (keyOn ? 0x20 : 0) | (block << 2) | (fnum >> 8));
    }

    private static string OplEvents(IEnumerable<(int Time, int Reg, int Val)> events)
    {
        var last = 0;
        var parts = new List<string>();
        foreach (var e in events.OrderBy(e => e.Time))
        {
            parts.Add($"{{ {e.Time - last}, 0x{e.Reg:X2}, 0x{e.Val:X2} }}");
            last = e.Time;
        }

        return string.Join(", ", parts);
    }

    private static IReadOnlyList<SoundExportFile> ExportAdLib(SoundProject project)
    {
        var id = Ident(project.Name);
        var sb = new StringBuilder();
        sb.AppendLine($"/* {project.Name}: AdLib/OPL2 events {{ delay ms, register, value }}; ports 0x388/0x389. */");
        sb.AppendLine("struct opl_event { unsigned int delay_ms; unsigned char reg; unsigned char val; };");
        for (var i = 0; i < project.Effects.Count; i++)
        {
            var fx = project.Effects[i];
            var events = new List<(int, int, int)>();
            events.AddRange(OplInstrument(fx.ToInstrument(), 0, fx.Volume).Select(w => (0, w.Reg, w.Val)));
            for (var t = 0; t < fx.DurationMs; t += 10)
            {
                var hz = fx.StartHz * Math.Pow(fx.EndHz / fx.StartHz, (double)t / fx.DurationMs);
                var n = OplNote(hz, 0, true);
                events.Add((t, n.LowReg, n.Low));
                events.Add((t, n.HighReg, n.High));
            }

            var off = OplNote(fx.EndHz, 0, false);
            events.Add((fx.DurationMs, off.HighReg, off.High));
            sb.AppendLine($"static const struct opl_event {id}_fx{i}[] = {{ {OplEvents(events)} }};");
        }

        var song = Flatten(project);
        if (song.Count > 0)
        {
            var rowMs = SoundSynth.RowSeconds(project) * 1000;
            var events = new List<(int, int, int)>();
            foreach (var n in song.Where(n => n.Channel < 9))
            {
                var start = (int)Math.Round(n.Row * rowMs);
                events.AddRange(OplInstrument(project.Instruments[n.Instrument], n.Channel, n.Volume).Select(w => (start, w.Reg, w.Val)));
                var on = OplNote(SoundTables.MidiToHz(n.Pitch), n.Channel, true);
                events.Add((start, on.LowReg, on.Low));
                events.Add((start, on.HighReg, on.High));
                var off = OplNote(SoundTables.MidiToHz(n.Pitch), n.Channel, false);
                events.Add(((int)Math.Round((n.Row + n.Length) * rowMs), off.HighReg, off.High));
            }

            sb.AppendLine($"static const struct opl_event {id}_music[] = {{ {OplEvents(events)} }};");
        }

        return [Text(id + "_adlib.h", sb)];
    }

    // ---------------------------------------------------------------- AY-3-8910 PSG

    private static double PsgClockOf(SoundProject project) => project.ChipId == "msxpsg" ? SoundTables.MsxPsgClock : SoundTables.PsgClock;

    private static IReadOnlyList<SoundExportFile> ExportPsg(SoundProject project)
    {
        var id = Ident(project.Name);
        var sb = new StringBuilder();
        sb.AppendLine($"/* {project.Name}: AY-3-8910 tone periods (clock {PsgClockOf(project):0} Hz). Registers 0..5 tone, 7 mixer, 8..10 volume. */");
        sb.AppendLine($"static const unsigned short {id}_psg_periods[96] = {{ {string.Join(", ", Enumerable.Range(12, 96).Select(m => SoundTables.PsgPeriod(SoundTables.MidiToHz(m), PsgClockOf(project))))} }};");
        foreach (var (fx, i) in project.Effects.Select((fx, i) => (fx, i)))
        {
            var steps = new List<string>();
            for (var t = 0; t < fx.DurationMs; t += 20)
            {
                var hz = fx.StartHz * Math.Pow(fx.EndHz / fx.StartHz, (double)t / fx.DurationMs);
                steps.Add($"{SoundTables.PsgPeriod(hz, PsgClockOf(project))}");
            }

            sb.AppendLine($"/* effect {fx.Name}: one tone period per 20 ms frame, volume {fx.Volume}, {(fx.Waveform == SoundWaveform.Noise ? "noise" : "tone")} */");
            sb.AppendLine($"static const unsigned short {id}_fx{i}[] = {{ {string.Join(", ", steps)} }};");
        }

        return [Text(id + "_psg.h", sb)];
    }

    // ---------------------------------------------------------------- Apple II speaker

    private static IReadOnlyList<SoundExportFile> ExportApple(SoundProject project)
    {
        var id = Ident(project.Name);
        var sb = new StringBuilder();
        sb.AppendLine($"/* {project.Name}: Apple II speaker. {{ cycles between $C030 toggles, toggle count }}; 1.020484 MHz. */");
        sb.AppendLine("struct speaker_step { unsigned int half_period_cycles; unsigned int toggles; };");
        for (var i = 0; i < project.Effects.Count; i++)
        {
            var fx = project.Effects[i];
            var steps = new List<string>();
            for (var t = 0; t < fx.DurationMs; t += 10)
            {
                var hz = fx.StartHz * Math.Pow(fx.EndHz / fx.StartHz, (double)t / fx.DurationMs);
                steps.Add($"{{ {SoundTables.AppleHalfPeriodCycles(hz)}, {(int)Math.Round(2 * hz * Math.Min(10, fx.DurationMs - t) / 1000.0)} }}");
            }

            sb.AppendLine($"static const struct speaker_step {id}_fx{i}[] = {{ {string.Join(", ", steps)} }};");
        }

        var mono = Monophonic(project);
        if (mono.Count > 0)
        {
            sb.AppendLine("/* music: half_period_cycles 0 means a rest of toggles milliseconds */");
            sb.AppendLine($"static const struct speaker_step {id}_music[] = {{ {string.Join(", ", mono.Select(s => s.Pitch < 0 ? $"{{ 0, {s.Ms} }}" : $"{{ {SoundTables.AppleHalfPeriodCycles(SoundTables.MidiToHz(s.Pitch))}, {(int)Math.Round(2 * SoundTables.MidiToHz(s.Pitch) * s.Ms / 1000.0)} }}"))} }};");
        }

        return [Text(id + "_apple.h", sb)];
    }

    // ---------------------------------------------------------------- Mac snd resources

    private static void Be16(Stream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
    private static void Be32(Stream s, long v) { Be16(s, (int)((v >> 16) & 0xFFFF)); Be16(s, (int)(v & 0xFFFF)); }

    /// <summary>Format 1 'snd ' resource: square wave synth plus restCmd/freqDurationCmd (duration in half milliseconds, note = MIDI number).</summary>
    public static byte[] BuildSndFormat1(IEnumerable<(int Pitch, int Ms)> notes)
    {
        var list = notes.ToList();
        using var s = new MemoryStream();
        Be16(s, 1);          // format
        Be16(s, 1);          // number of synthesizers
        Be16(s, 1);          // squareWaveSynth
        Be32(s, 0);          // init option
        Be16(s, list.Count);
        foreach (var (pitch, ms) in list)
        {
            Be16(s, pitch < 0 ? 41 : 40);
            Be16(s, Math.Min(32767, ms * 2));
            Be32(s, pitch < 0 ? 0 : pitch);
        }

        return s.ToArray();
    }

    /// <summary>Format 2 'snd ' resource: one bufferCmd pointing at a standard sound header with unsigned 8-bit samples.</summary>
    public static byte[] BuildSndFormat2(byte[] samples, int rate, int baseNote = 60)
    {
        using var s = new MemoryStream();
        Be16(s, 2);          // format
        Be16(s, 0);          // reference count
        Be16(s, 1);          // one command
        Be16(s, 0x8051);     // bufferCmd with data-offset flag
        Be16(s, 0);
        Be32(s, 14);         // offset of the sound header
        Be32(s, 0);          // sample pointer (data follows)
        Be32(s, samples.Length);
        Be32(s, (long)rate << 16);   // Fixed sample rate
        Be32(s, 0); Be32(s, 0);      // loop start and end
        s.WriteByte(0);              // standard header
        s.WriteByte((byte)baseNote);
        s.Write(samples);
        return s.ToArray();
    }

    private static IReadOnlyList<SoundExportFile> ExportMacNotes(SoundProject project)
    {
        var id = Ident(project.Name);
        var files = new List<SoundExportFile>();
        for (var i = 0; i < project.Effects.Count; i++)
        {
            var fx = project.Effects[i];
            var hz = Math.Sqrt(fx.StartHz * fx.EndHz);
            var midi = (int)Math.Clamp(Math.Round(69 + 12 * Math.Log2(hz / 440.0)), 0, 127);
            files.Add(new SoundExportFile($"{id}_fx{i}.snd", BuildSndFormat1([(midi, fx.DurationMs)])));
        }

        var mono = Monophonic(project);
        if (mono.Count > 0) { files.Add(new SoundExportFile(id + "_music.snd", BuildSndFormat1(mono))); }
        return files;
    }

    private static IReadOnlyList<SoundExportFile> ExportMacSampled(SoundProject project)
    {
        var id = Ident(project.Name);
        var files = new List<SoundExportFile>();
        for (var i = 0; i < project.Effects.Count; i++)
        {
            var pcm = SoundSynth.RenderEffect(project.Effects[i], 22050);
            files.Add(new SoundExportFile($"{id}_fx{i}.snd", BuildSndFormat2(pcm.Select(v => (byte)((v >> 8) + 128)).ToArray(), 22050)));
        }

        if (Flatten(project).Count > 0)
        {
            var pcm = SoundSynth.RenderSong(project, 11025);
            files.Add(new SoundExportFile(id + "_music.snd", BuildSndFormat2(pcm.Select(v => (byte)((v >> 8) + 128)).ToArray(), 11025)));
        }

        return files;
    }
}
