namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Chip-behaviour preview synths. They model the documented register behaviour (SID: 24-bit phase accumulator, 23-bit noise LFSR,
/// cycle-stepped ADSR with the rate-counter delay bug, state-variable filter; OPL: operator phase modulation with dB envelopes and
/// the eight waveforms; Paula: period-driven DMA sample playback; AY: period counters, 17-bit noise, envelope shapes). They are
/// "accurate enough to tell the chips apart", not bit-exact emulations. Sources are listed in the sound-chip reference notes (kept out of the repository).
/// </summary>
public static class SoundChipRenderer
{
    public const int DefaultRate = 44100;

    public static bool HasChipSynth(string chipId) => SoundInstrumentConversion.ChipFamily(chipId) != "shared";

    /// <summary>Renders the song with the chip's synth (falls back to the generic synth for chips without one).</summary>
    public static short[] RenderSong(SoundProject project, string chipId, int rate = DefaultRate)
    {
        if (!HasChipSynth(chipId)) { return SoundSynth.RenderSong(project, rate); }
        return Render(project, SoundSequencer.Run(project), chipId, rate);
    }

    public static short[] Render(SoundProject project, IReadOnlyList<TickFrame> frames, string chipId, int rate)
    {
        var synth = Create(project, chipId, rate);
        ApplyBalance(project, chipId, frames);
        var perTick = (double)rate / project.FrameHz;
        var total = (int)Math.Round(frames.Count * perTick) + rate / 4;
        var mix = new double[total];
        for (var t = 0; t < frames.Count; t++)
        {
            var start = (int)Math.Round(t * perTick);
            var end = Math.Min(total, (int)Math.Round((t + 1) * perTick));
            synth.Tick(frames[t]);
            synth.Render(mix, start, end - start);
        }

        // release tail: keep stepping with every gate closed
        var last = frames.Count == 0 ? null : frames[^1];
        if (last is not null)
        {
            var tail = new TickFrame { Channels = last.Channels.Select(c => new ChannelTick { Gate = false, Note = c.Note, Instrument = c.Instrument, Volume = c.Volume, Gain = c.Gain }).ToArray() };
            synth.Tick(tail);
            synth.Render(mix, (int)Math.Round(frames.Count * perTick), total - (int)Math.Round(frames.Count * perTick));
        }

        var pcm = new short[total];
        for (var i = 0; i < total; i++) { pcm[i] = (short)Math.Round(SoftLimit(mix[i] * synth.Gain)); }
        return pcm;
    }

    /// <summary>Writes the track gains of the voice budget into the frames (all 1 unless the song reserves effect voices).</summary>
    public static void ApplyBalance(SoundProject project, string chipId, IReadOnlyList<TickFrame> frames)
    {
        var budget = VoiceBudgets.For(chipId, project.SidCount);
        var gains = Enumerable.Range(0, project.ChannelCount).Select(t => MixBalance.TrackGain(project, budget, t)).ToArray();
        foreach (var frame in frames)
        {
            for (var c = 0; c < frame.Channels.Length && c < gains.Length; c++) { frame.Channels[c].Gain = gains[c]; }
        }
    }

    /// <summary>Linear up to 70 percent of full scale, then a smooth knee that never reaches full scale: no hard clipping when many voices peak together.</summary>
    internal static double SoftLimit(double v)
    {
        const double Knee = 22000, Ceiling = 32600;
        var a = Math.Abs(v);
        if (a <= Knee) { return v; }
        return Math.Sign(v) * (Knee + (Ceiling - Knee) * Math.Tanh((a - Knee) / (Ceiling - Knee)));
    }

    public static ChipSynth Create(SoundProject project, string chipId, int rate) => SoundInstrumentConversion.ChipFamily(chipId) switch
    {
        "sid" => new SidSynth(project, rate, chipId == "sid8580", project.FrameHz == 60, project.SidCount),
        "opl" => new OplSynth(project, rate),
        "paula" => new PaulaSynth(project, rate),
        "ay" => new AySynth(project, rate),
        "speaker" => new SquareSynth(project, rate, false),
        "macsnd" => new SquareSynth(project, rate, true),
        _ => throw new ArgumentOutOfRangeException(nameof(chipId)),
    };

    internal static SoundInstrument Instrument(SoundProject p, int index) => index >= 0 && index < p.Instruments.Count ? p.Instruments[index] : new SoundInstrument();
}

public abstract class ChipSynth
{
    protected ChipSynth(SoundProject project, int rate) { Project = project; Rate = rate; }

    protected SoundProject Project { get; }
    protected int Rate { get; }
    public virtual double Gain => 9000;

    public abstract void Tick(TickFrame frame);
    public abstract void Render(double[] mix, int start, int count);

    protected SoundInstrument Ins(int index) => SoundChipRenderer.Instrument(Project, index);
}

/// <summary>MOS 6581/8580 with three voices (more project channels are folded onto voices modulo 3).</summary>
public sealed class SidSynth : ChipSynth
{
    private static readonly int[] RatePeriod = [9, 32, 63, 95, 149, 220, 267, 313, 392, 977, 1954, 3126, 3907, 11720, 19532, 31251];

    private enum Phase { Attack, Decay, Release }

    private sealed class Voice
    {
        public bool Rose; public long Acc; public int Freq; public int Pw = 2048; public int Control; public bool Ring, Sync;
        public int Noise = 0x7FFFF8; public int NoiseOut;
        public Phase Phase = Phase.Release; public bool Gate; public int Env; public int RateCounter, ExpCounter; public int A, D, S, R; public bool HoldZero = true;
        public double Amp;
    }

    private readonly Voice[] _voices;
    private readonly double _clock;
    private readonly bool _is8580;
    private double _cycleFrac;
    private readonly int _sids;
    private readonly double[] _lp, _bp, _hp;
    private readonly int[] _cutoff, _res, _filterMode;
    private readonly bool[] _route;
    private readonly double[] _master;

    /// <summary>One SID per three tracks (up to <paramref name="sids"/> chips; more tracks add chips): every chip has its own filter and master volume, sync and ring modulation stay inside a chip.</summary>
    public SidSynth(SoundProject project, int rate, bool is8580, bool ntsc, int sids = 1) : base(project, rate)
    {
        _is8580 = is8580;
        _clock = ntsc ? SoundTables.SidClockNtsc : SoundTables.SidClockPal;
        _sids = Math.Max(Math.Max(1, sids), (project.ChannelCount + 2) / 3);
        _voices = Enumerable.Range(0, _sids * 3).Select(_ => new Voice()).ToArray();
        _route = new bool[_voices.Length];
        _lp = new double[_sids]; _bp = new double[_sids]; _hp = new double[_sids];
        _cutoff = Enumerable.Repeat(1024, _sids).ToArray(); _res = new int[_sids]; _filterMode = new int[_sids];
        _master = Enumerable.Repeat(1.0, _sids).ToArray();
    }

    public override double Gain => 11000;

    public override void Tick(TickFrame frame)
    {
        var master = new double[_sids];
        for (var c = 0; c < frame.Channels.Length && c < _voices.Length; c++)
        {
            var ch = frame.Channels[c];
            var v = _voices[c];
            var ins = Ins(ch.Instrument);
            var sid = ins.Sid ?? SoundInstrumentConversion.SidFromShared(ins);
            v.A = sid.Attack; v.D = sid.Decay; v.S = sid.Sustain; v.R = sid.Release;
            v.Ring = sid.Ring; v.Sync = sid.Sync;
            var step = ch.TicksSinceTrigger;
            var wave = sid.Waveform; var semis = 0.0;
            if (sid.WaveTable.Count > 0)
            {
                var i = step < sid.WaveTable.Count ? step : sid.WaveLoop >= 0 ? sid.WaveLoop + (step - sid.WaveLoop) % (sid.WaveTable.Count - sid.WaveLoop) : sid.WaveTable.Count - 1;
                var s = sid.WaveTable[i];
                if (s.Waveform != 0) { wave = s.Waveform; }
                semis = s.Absolute ? s.Semitones - ch.Note : s.Semitones;
            }

            var pw = ch.PulseSet >= 0 ? ch.PulseSet : sid.PulseWidth;
            var remaining = step;
            foreach (var p in sid.PulseTable)
            {
                var use = Math.Min(remaining, Math.Max(1, p.Ticks));
                pw += p.Delta * use; remaining -= use;
                if (remaining <= 0) { break; }
            }

            v.Pw = Math.Clamp(pw + ch.PulseAdd, 0, 4095);
            v.Control = wave & 15;
            v.Freq = SoundTables.SidFrequency(SoundSynth.MidiToHz(ch.Note + semis), _clock);
            if (ch.Trigger) { v.Gate = false; v.Phase = Phase.Release; }
            if (ch.Gate && !v.Gate) { v.Phase = Phase.Attack; v.HoldZero = false; v.ExpCounter = 0; }
            if (!ch.Gate && v.Gate) { v.Phase = Phase.Release; }
            if (ch.Trigger && ch.Gate) { v.Phase = Phase.Attack; v.HoldZero = false; }
            v.Gate = ch.Gate;
            v.Amp = ch.Gain;
            if (ch.Gate) { master[c / 3] = Math.Max(master[c / 3], ch.Volume / 15.0); }
            _route[c] = sid.FilterVoice;
            if (sid.FilterVoice)
            {
                var cutoff = ch.CutoffSet >= 0 ? ch.CutoffSet : sid.Cutoff;
                remaining = step;
                foreach (var f in sid.FilterTable)
                {
                    var use = Math.Min(remaining, Math.Max(1, f.Ticks));
                    cutoff += f.Delta * use; remaining -= use;
                    if (remaining <= 0) { break; }
                }

                _cutoff[c / 3] = Math.Clamp(cutoff + ch.CutoffAdd, 0, 2047);
                _res[c / 3] = sid.Resonance; _filterMode[c / 3] = sid.FilterMode;
            }
        }

        for (var g = 0; g < _sids; g++) { if (master[g] > 0) { _master[g] = master[g]; } }
    }

    private static int ExpPeriod(int env) => env >= 0x5D + 1 ? 1 : env >= 0x36 + 1 ? 2 : env >= 0x1A + 1 ? 4 : env >= 0x0E + 1 ? 8 : env >= 0x06 + 1 ? 16 : env > 0 ? 30 : 1;

    private void ClockEnvelope(Voice v, int cycles)
    {
        for (var i = 0; i < cycles; i++)
        {
            var period = RatePeriod[v.Phase == Phase.Attack ? v.A : v.Phase == Phase.Decay ? v.D : v.R];
            v.RateCounter = (v.RateCounter + 1) & 0x7FFF; // 15-bit counter: lowering the rate while above it wraps (the ADSR delay bug)
            if (v.RateCounter != period) { continue; }
            v.RateCounter = 0;
            if (v.Phase != Phase.Attack && ++v.ExpCounter != ExpPeriod(v.Env)) { continue; }
            v.ExpCounter = 0;
            if (v.HoldZero) { continue; }
            switch (v.Phase)
            {
                case Phase.Attack:
                    if (++v.Env >= 0xFF) { v.Env = 0xFF; v.Phase = Phase.Decay; }
                    break;
                case Phase.Decay:
                    if (v.Env != v.S * 17 && v.Env > 0) { v.Env--; }
                    break;
                default:
                    if (v.Env > 0) { v.Env--; }
                    if (v.Env == 0) { v.HoldZero = true; }
                    break;
            }
        }
    }

    private static int Waveform(Voice v, Voice src)
    {
        var acc = (int)v.Acc;
        var parts = new List<int>(4);
        if ((v.Control & 1) != 0)
        {
            var msb = ((acc & 0x800000) != 0) ^ (v.Ring && (src.Acc & 0x800000) != 0);
            var t = (acc >> 11) & 0xFFF;
            parts.Add(msb ? ~t & 0xFFF : t);
        }

        if ((v.Control & 2) != 0) { parts.Add(acc >> 12); }
        if ((v.Control & 4) != 0) { parts.Add((acc >> 12) >= v.Pw ? 0xFFF : 0); }
        if ((v.Control & 8) != 0)
        {
            var n = v.Noise;
            parts.Add(((n >> 20 & 1) << 11) | ((n >> 18 & 1) << 10) | ((n >> 14 & 1) << 9) | ((n >> 11 & 1) << 8) | ((n >> 9 & 1) << 7) | ((n >> 5 & 1) << 6) | ((n >> 2 & 1) << 5) | ((n & 1) << 4));
        }

        if (parts.Count == 0) { return 0x800; }
        // Combined waveforms on real chips are chip-specific analogue mixes; the AND of the parts is the common first approximation.
        return parts.Aggregate(0xFFF, (a, b) => a & b);
    }

    public override void Render(double[] mix, int start, int count)
    {
        var cyclesPerSample = _clock / Rate;
        var direct = new double[_sids];
        var filtered = new double[_sids];
        for (var i = 0; i < count; i++)
        {
            _cycleFrac += cyclesPerSample;
            var cycles = (int)_cycleFrac;
            _cycleFrac -= cycles;
            Array.Clear(direct); Array.Clear(filtered);
            for (var c = 0; c < _voices.Length; c++)
            {
                var v = _voices[c];
                var src = _voices[c / 3 * 3 + (c % 3 + 2) % 3];
                if (v.Sync && src.Rose) { v.Acc = 0; }
                var old = v.Acc;
                v.Acc = (v.Acc + (long)v.Freq * cycles) & 0xFFFFFF;
                v.Rose = (old & 0x800000) == 0 && (v.Acc & 0x800000) != 0;
                if ((old & 0x80000) == 0 && (v.Acc & 0x80000) != 0)
                {
                    var bit = ((v.Noise >> 22) ^ (v.Noise >> 17)) & 1;
                    v.Noise = ((v.Noise << 1) | bit) & 0x7FFFFF;
                }

                ClockEnvelope(v, cycles);
                var w = Waveform(v, src);
                var s2 = (w - 0x800) / 2048.0 * v.Env / 255.0 * v.Amp;
                if (_route[c]) { filtered[c / 3] += s2; } else { direct[c / 3] += s2; }
            }

            // state-variable filter per chip (Chamberlin); 6581 cutoff curve is non-linear and darker, 8580 is linear.
            // Chips add as uncorrelated signals (1/sqrt(sids) each), so eight SIDs are as loud as one; the output stage limits the rare peaks softly.
            var total = 0.0;
            for (var g = 0; g < _sids; g++)
            {
                var fc = _is8580 ? 30 + _cutoff[g] * 5.5 : 220 + Math.Pow(_cutoff[g] / 2047.0, 1.6) * 9500;
                var f = Math.Min(1.2, 2 * Math.Sin(Math.PI * Math.Min(fc, Rate * 0.45) / Rate));
                var q = 1.0 / (0.7 + _res[g] / 15.0 * (_is8580 ? 9 : 5));
                _hp[g] = filtered[g] - _lp[g] - q * _bp[g];
                _bp[g] += f * _hp[g];
                _lp[g] += f * _bp[g];
                var mode = _filterMode[g];
                var fout = ((mode & 1) != 0 ? _lp[g] : 0) + ((mode & 2) != 0 ? _bp[g] : 0) + ((mode & 4) != 0 ? _hp[g] : 0);
                total += (direct[g] + fout) * _master[g] / 3.0;
            }

            mix[start + i] += total / Math.Sqrt(_sids);
        }
    }
}

/// <summary>Yamaha OPL2/OPL3: per project channel one 2-op (or 4-op) voice.</summary>
public sealed class OplSynth : ChipSynth
{
    private sealed class Op
    {
        public double Phase, Att = 96, Out0, Out1; public int State; // 0 attack 1 decay 2 sustain 3 release
        public double Level;
    }

    private sealed class Voice
    {
        public Op[] Ops = [new(), new(), new(), new()];
        public OplInstrument Ins = new(); public double Hz; public bool Gate; public double Vol = 1; public int Midi;
    }

    private readonly Voice[] _voices;
    private double _t;

    public OplSynth(SoundProject project, int rate) : base(project, rate)
    {
        _voices = Enumerable.Range(0, project.ChannelCount).Select(_ => new Voice()).ToArray();
    }

    public override double Gain => 6500;

    private static readonly double[] MultTable = [0.5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 12, 12, 15, 15];

    public override void Tick(TickFrame frame)
    {
        for (var c = 0; c < frame.Channels.Length; c++)
        {
            var ch = frame.Channels[c];
            var v = _voices[c];
            var ins = Ins(ch.Instrument);
            v.Ins = ins.Opl ?? SoundInstrumentConversion.OplFromShared(ins);
            var (fnum, block) = SoundTables.OplFrequency(SoundSynth.MidiToHz(ch.Note));
            v.Hz = fnum * SoundTables.OplClock / Math.Pow(2, 20 - block);
            v.Midi = (int)Math.Round(ch.Note);
            v.Vol = Math.Pow(10, -(15 - ch.Volume) * 3 / 20.0) * (ch.Volume <= 0 ? 0 : 1) * ch.Gain;
            if (ch.Trigger || ch.Gate && !v.Gate)
            {
                foreach (var op in v.Ops) { op.State = 0; if (ch.Trigger) { op.Att = Math.Max(op.Att, 96); op.Phase = 0; } else { op.Phase = 0; } }
            }

            if (!ch.Gate && v.Gate) { foreach (var op in v.Ops) { op.State = 3; } }
            v.Gate = ch.Gate;
        }
    }

    private double Wave(int w, double p)
    {
        p -= Math.Floor(p);
        return w switch
        {
            0 => Math.Sin(2 * Math.PI * p),
            1 => Math.Max(0, Math.Sin(2 * Math.PI * p)),
            2 => Math.Abs(Math.Sin(2 * Math.PI * p)),
            3 => (p * 2 % 1) < 0.5 ? Math.Sin(Math.PI * (p * 2 % 1)) : 0,
            4 => p < 0.5 ? Math.Sin(4 * Math.PI * p) : 0,
            5 => p < 0.5 ? Math.Abs(Math.Sin(4 * Math.PI * p)) : 0,
            6 => p < 0.5 ? 1 : -1,
            _ => (p < 0.5 ? 1 : -1) * Math.Exp(-6 * ((p * 2) % 1)),
        };
    }

    private void StepEnvelope(Op op, OplOperator cfg, bool gate)
    {
        var sustainAtt = cfg.Sl == 15 ? 93 : cfg.Sl * 3.0;
        switch (op.State)
        {
            case 0:
                if (cfg.Ar >= 15) { op.Att = 0; op.State = 1; break; }
                if (cfg.Ar == 0) { break; }
                var n = Math.Max(1, SoundInstrumentConversion.OplAttackMs(cfg.Ar) * Rate / 1000);
                op.Att = op.Att * (1 - 6.0 / n) - 96.0 / (n * 8);
                if (op.Att <= 0) { op.Att = 0; op.State = 1; }
                break;
            case 1:
                if (cfg.Dr > 0) { op.Att += 96.0 / Math.Max(1, SoundInstrumentConversion.OplDecayMs(cfg.Dr) * Rate / 1000); }
                if (op.Att >= sustainAtt) { op.Att = sustainAtt; op.State = 2; }
                break;
            case 2:
                if (!cfg.Eg && cfg.Rr > 0) { op.Att = Math.Min(96, op.Att + 96.0 / Math.Max(1, SoundInstrumentConversion.OplDecayMs(cfg.Rr) * Rate / 1000)); }
                break;
            default:
                if (cfg.Rr > 0) { op.Att = Math.Min(96, op.Att + 96.0 / Math.Max(1, SoundInstrumentConversion.OplDecayMs(cfg.Rr) * Rate / 1000)); }
                break;
        }
    }

    private double Operate(Voice v, int index, double mod, double tremolo, double vibrato)
    {
        var op = v.Ops[index];
        var cfg = v.Ins.Operators[index];
        StepEnvelope(op, cfg, v.Gate);
        var hz = v.Hz * MultTable[cfg.Mult & 15] * (cfg.Vib ? vibrato : 1);
        op.Phase += hz / Rate;
        var att = op.Att + cfg.Tl * 0.75 + (cfg.Am ? tremolo : 0);
        if (cfg.Ksl > 0) { att += new[] { 0, 3.0, 1.5, 6.0 }[cfg.Ksl] * Math.Max(0, (v.Midi - 24) / 12.0); }
        if (att >= 96) { return 0; }
        return Wave(cfg.Wave, op.Phase + mod) * Math.Pow(10, -att / 20.0);
    }

    public override void Render(double[] mix, int start, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _t += 1.0 / Rate;
            var tremolo = (Math.Abs((_t * 3.7 % 1) * 2 - 1)) * 1.0;
            var vibrato = 1 + 0.004 * Math.Sin(2 * Math.PI * 6.1 * _t);
            var sum = 0.0;
            foreach (var v in _voices)
            {
                if (v.Ins.Operators.Count < 2) { continue; }
                if (!v.Gate && v.Ops.All(o => o.Att >= 96)) { continue; }
                var o = v.Ops;
                var fbMod = v.Ins.Feedback == 0 ? 0 : (o[0].Out0 + o[0].Out1) * Math.Pow(2, v.Ins.Feedback - 8);
                var op0 = Operate(v, 0, fbMod, tremolo, vibrato);
                o[0].Out1 = o[0].Out0; o[0].Out0 = op0;
                double sample;
                if (!v.Ins.FourOp)
                {
                    sample = v.Ins.Connection == 0 ? Operate(v, 1, op0 * 2, tremolo, vibrato) : op0 + Operate(v, 1, 0, tremolo, vibrato);
                }
                else
                {
                    switch (v.Ins.Connection & 3)
                    {
                        case 0: sample = Operate(v, 3, Operate(v, 2, Operate(v, 1, op0 * 2, tremolo, vibrato) * 2, tremolo, vibrato) * 2, tremolo, vibrato); break;
                        case 1: sample = op0 + Operate(v, 3, Operate(v, 2, Operate(v, 1, 0, tremolo, vibrato) * 2, tremolo, vibrato) * 2, tremolo, vibrato); break;
                        case 2: sample = Operate(v, 1, op0 * 2, tremolo, vibrato) + Operate(v, 3, Operate(v, 2, 0, tremolo, vibrato) * 2, tremolo, vibrato); break;
                        default: sample = op0 + Operate(v, 2, Operate(v, 1, 0, tremolo, vibrato) * 2, tremolo, vibrato) + Operate(v, 3, 0, tremolo, vibrato); break;
                    }
                }

                sum += sample * v.Vol;
            }

            mix[start + i] += sum / Math.Max(2, _voices.Length * 0.5);
        }
    }
}

/// <summary>Amiga Paula: DMA sample playback at a period, no interpolation, optional loop.</summary>
public sealed class PaulaSynth : ChipSynth
{
    private sealed class Voice { public double Pos; public bool On; public PaulaInstrument? Ins; public double Advance; public double Vol; }

    private readonly Voice[] _voices;
    private readonly Dictionary<int, PaulaInstrument> _cache = [];

    public PaulaSynth(SoundProject project, int rate) : base(project, rate)
    {
        _voices = Enumerable.Range(0, project.ChannelCount).Select(_ => new Voice()).ToArray();
    }

    public override double Gain => 14000;

    public static int PeriodFor(double note, int baseNote, int finetune) =>
        (int)Math.Clamp(Math.Round(428 * Math.Pow(2, (baseNote - note) / 12.0) * Math.Pow(2, -finetune / 96.0)), 113, 65535);

    public override void Tick(TickFrame frame)
    {
        for (var c = 0; c < frame.Channels.Length; c++)
        {
            var ch = frame.Channels[c];
            var v = _voices[c];
            if (!_cache.TryGetValue(ch.Instrument, out var ins))
            {
                var shared = Ins(ch.Instrument);
                ins = shared.Paula ?? PaulaInstrument.FromWaveform(shared);
                _cache[ch.Instrument] = ins;
            }

            if (ch.Trigger || ch.Gate && !v.On) { v.Pos = 0; v.On = true; }
            if (!ch.Gate) { v.On = false; }
            v.Ins = ins;
            v.Advance = SoundTables.PaulaClockPal / PeriodFor(ch.Note, ins.BaseNote, ins.Finetune) / Rate;
            v.Vol = ins.Volume / 64.0 * ch.Volume / 15.0 * ch.Gain;
        }
    }

    public override void Render(double[] mix, int start, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var sum = 0.0;
            foreach (var v in _voices)
            {
                if (!v.On || v.Ins is null || v.Ins.Sample.Length == 0) { continue; }
                var ins = v.Ins;
                var index = (int)v.Pos;
                if (ins.Looped && index >= ins.LoopStart + ins.LoopLength)
                {
                    v.Pos = ins.LoopStart + (v.Pos - ins.LoopStart) % ins.LoopLength;
                    index = (int)v.Pos;
                }

                if (index >= ins.Sample.Length) { v.On = false; continue; }
                sum += (sbyte)ins.Sample[index] / 128.0 * v.Vol;
                v.Pos += v.Advance;
            }

            mix[start + i] += sum / Math.Max(2.0, _voices.Length);
        }
    }
}

/// <summary>AY-3-8910 / YM2149 with three tone channels, one shared noise generator and one shared envelope generator.</summary>
public sealed class AySynth : ChipSynth
{
    private const double Clock = SoundTables.PsgClock;

    private sealed class Voice { public double Phase; public double Hz; public bool Tone = true, Noise; public int Level; public bool UseEnv; public bool Gate; }

    private readonly Voice[] _voices;
    private int _lfsr = 1; private double _noisePhase; private double _noiseHz = Clock / 16 / 8;
    private double _envPhase; private double _envStepHz = Clock / 256 / 2000; private int _envShape = 8; private int _envLevel; private bool _envUp, _envHold; private int _envStep;
    private static readonly double[] VolTable = Enumerable.Range(0, 16).Select(i => i == 0 ? 0 : Math.Pow(2, -(15 - i) / 2.0)).ToArray();

    public AySynth(SoundProject project, int rate) : base(project, rate)
    {
        _voices = Enumerable.Range(0, project.ChannelCount).Select(_ => new Voice()).ToArray();
    }

    public override double Gain => 4500;

    private void RestartEnvelope(int shape)
    {
        _envShape = shape; _envUp = (shape & 4) != 0; _envLevel = _envUp ? 0 : 15; _envStep = 0; _envHold = false;
    }

    public override void Tick(TickFrame frame)
    {
        for (var c = 0; c < frame.Channels.Length; c++)
        {
            var ch = frame.Channels[c];
            var v = _voices[c];
            var ins = Ins(ch.Instrument);
            var ay = ins.Ay ?? SoundInstrumentConversion.AyFromShared(ins);
            var note = ch.Note + (ay.Arpeggio.Count > 0 ? ay.Arpeggio[ch.TicksSinceTrigger % ay.Arpeggio.Count] : 0);
            var period = SoundTables.PsgPeriod(SoundSynth.MidiToHz(note));
            v.Hz = Clock / (16.0 * period);
            v.Tone = ay.Tone; v.Noise = ay.Noise; v.UseEnv = ay.UseEnvelope; v.Gate = ch.Gate;
            v.Level = (int)Math.Round(ay.Volume * ch.Volume / 15.0 * ch.Gain);
            if (ay.Noise) { _noiseHz = Clock / (16.0 * Math.Max(1, ay.NoisePeriod)); }
            if (ay.UseEnvelope)
            {
                _envStepHz = Clock / (256.0 * Math.Max(1, ay.EnvPeriod));
                if (ch.Trigger || ch.TicksSinceTrigger == 0 && ch.Gate) { RestartEnvelope(ay.EnvShape); }
            }
        }
    }

    public override void Render(double[] mix, int start, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _noisePhase += _noiseHz / Rate;
            while (_noisePhase >= 1)
            {
                _noisePhase -= 1;
                var bit = (_lfsr ^ (_lfsr >> 3)) & 1;
                _lfsr = (_lfsr >> 1) | (bit << 16);
            }

            _envPhase += _envStepHz / Rate;
            while (_envPhase >= 1)
            {
                _envPhase -= 1;
                if (_envHold) { continue; }
                _envStep++;
                if (_envStep < 16) { _envLevel += _envUp ? 1 : -1; continue; }
                var cont = (_envShape & 8) != 0; var hold = (_envShape & 1) != 0; var alt = (_envShape & 2) != 0;
                var attack = (_envShape & 4) != 0;
                if (!cont) { _envLevel = 0; _envHold = true; }
                else if (hold) { _envLevel = attack ^ alt ? 15 : 0; _envHold = true; }
                else if (alt) { _envUp = !_envUp; _envLevel = _envUp ? 0 : 15; _envStep = 0; }
                else { _envLevel = _envUp ? 0 : 15; _envStep = 0; }
            }

            var noiseBit = (_lfsr & 1) != 0;
            var sum = 0.0;
            foreach (var v in _voices)
            {
                if (!v.Gate) { continue; }
                v.Phase += v.Hz / Rate; if (v.Phase >= 1) { v.Phase -= Math.Floor(v.Phase); }
                var tone = !v.Tone || v.Phase < 0.5;
                var noise = !v.Noise || noiseBit;
                var level = v.UseEnv ? Math.Clamp(_envLevel, 0, 15) : v.Level;
                sum += (tone && noise ? 1 : -1) * VolTable[Math.Clamp(level, 0, 15)];
            }

            mix[start + i] += sum / Math.Max(1, _voices.Length);
        }
    }
}

/// <summary>
/// 1-bit speaker (PC speaker via PIT, Apple II $C030): one monophonic voice, the first sounding track wins. The Mac Sound Manager
/// model mixes up to four channels in software (square or sampled), each at a quarter of full scale.
/// </summary>
public sealed class SquareSynth : ChipSynth
{
    public const int MacMixChannels = 4;

    private sealed class Voice
    {
        public double Phase, Hz, Duty = 0.5, Gain = 1, SamplePos, SampleAdvance;
        public bool On;
        public MacSndInstrument? Sample;
    }

    private readonly bool _mac;
    private readonly Voice[] _voices;

    public SquareSynth(SoundProject project, int rate, bool mac) : base(project, rate)
    {
        _mac = mac;
        _voices = Enumerable.Range(0, mac ? MacMixChannels : 1).Select(_ => new Voice()).ToArray();
    }

    public override double Gain => 7000;

    public override void Tick(TickFrame frame)
    {
        foreach (var v in _voices) { v.On = false; }
        var next = 0;
        foreach (var ch in frame.Channels)
        {
            if (!ch.Gate) { continue; } // speaker: the first sounding track wins; Mac: the first four are mixed
            if (next >= _voices.Length) { break; }
            var v = _voices[next++];
            var ins = Ins(ch.Instrument);
            var sp = ins.Speaker ?? new SpeakerInstrument();
            v.Duty = Math.Clamp(sp.Duty, 0.05, 0.95);
            v.Gain = ch.Gain;
            var note = ch.Note + (sp.Arpeggio.Count > 0 ? sp.Arpeggio[ch.TicksSinceTrigger % sp.Arpeggio.Count] : 0);
            var hz = SoundSynth.MidiToHz(note);
            if (_mac && ins.Mac is { Sampled: true, Sample.Length: > 0 } sample)
            {
                if (ch.Trigger || v.Sample != sample) { v.SamplePos = 0; }
                v.Sample = sample;
                v.SampleAdvance = sample.SampleRate * Math.Pow(2, (note - sample.BaseNote) / 12.0) / Rate;
            }
            else
            {
                v.Sample = null;
                v.Hz = _mac ? hz : 1193182.0 / SoundTables.PcSpeakerDivisor(hz) / 1.0;
            }

            v.On = true;
        }
    }

    public override void Render(double[] mix, int start, int count)
    {
        var active = _voices.Count(v => v.On);
        if (active == 0) { return; }
        var share = _mac ? 1.0 / Math.Min(MacMixChannels, Math.Max(1, Project.ChannelCount)) : 1.0;
        foreach (var v in _voices.Where(v => v.On))
        {
            for (var i = 0; i < count; i++)
            {
                if (v.Sample is { } s)
                {
                    var idx = (int)v.SamplePos;
                    if (idx >= s.Sample.Length) { continue; }
                    mix[start + i] += (sbyte)s.Sample[idx] / 128.0 * 0.6 * share * (_mac ? v.Gain : 1);
                    v.SamplePos += v.SampleAdvance;
                    continue;
                }

                v.Phase += v.Hz / Rate; if (v.Phase >= 1) { v.Phase -= Math.Floor(v.Phase); }
                mix[start + i] += (v.Phase < v.Duty ? 0.5 : -0.5) * share * (_mac ? v.Gain : 1);
            }
        }
    }
}
