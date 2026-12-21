namespace ClassicMacIde.Core.Sound;

/// <summary>Host-side PCM rendering for the preview: pulse/triangle/saw/sine/noise with ADSR.</summary>
public static class SoundSynth
{
    public const int DefaultRate = 22050;

    public static double MidiToHz(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    public static double MidiToHz(double midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    /// <summary>Stateless single-cycle waveform lookup (phase 0..1 to -1..1).</summary>
    public sealed class WaveShape
    {
        public double At(SoundWaveform wave, double phase, double width) => wave switch
        {
            SoundWaveform.Pulse => phase < width ? 1 : -1,
            SoundWaveform.Triangle => phase < 0.5 ? 4 * phase - 1 : 3 - 4 * phase,
            SoundWaveform.Saw => 2 * phase - 1,
            SoundWaveform.Sine => Math.Sin(2 * Math.PI * phase),
            _ => (Math.Sin(phase * 12345.678) * 43758.5453 % 1.0) * 2 - 1 is var n && double.IsFinite(n) ? n : 0,
        };
    }

    private sealed class Voice
    {
        public double Phase;
        public int Lfsr = 0x7FFF;
        public double NoiseValue;

        public double Next(SoundWaveform wave, double hz, double width, int rate)
        {
            Phase += hz / rate;
            var wrapped = false;
            if (Phase >= 1) { Phase -= Math.Floor(Phase); wrapped = true; }
            switch (wave)
            {
                case SoundWaveform.Pulse: return Phase < width ? 1 : -1;
                case SoundWaveform.Triangle: return Phase < 0.5 ? 4 * Phase - 1 : 3 - 4 * Phase;
                case SoundWaveform.Saw: return 2 * Phase - 1;
                case SoundWaveform.Sine: return Math.Sin(2 * Math.PI * Phase);
                default:
                    if (wrapped || NoiseValue == 0)
                    {
                        var bit = (Lfsr ^ (Lfsr >> 1)) & 1;
                        Lfsr = (Lfsr >> 1) | (bit << 14);
                        NoiseValue = (Lfsr & 1) == 0 ? 1 : -1;
                    }

                    return NoiseValue;
            }
        }
    }

    /// <summary>Envelope level 0..1 at sample <paramref name="i"/> for a note held <paramref name="holdSamples"/> samples.</summary>
    public static double Envelope(SoundInstrument ins, int i, int holdSamples, int rate)
    {
        var a = Math.Max(1, ins.AttackMs * rate / 1000);
        var d = Math.Max(1, ins.DecayMs * rate / 1000);
        var r = Math.Max(1, ins.ReleaseMs * rate / 1000);
        var sustain = ins.Sustain / 15.0;
        double Hold(int t) => t < a ? (double)t / a : t < a + d ? 1 - (1 - sustain) * (t - a) / d : sustain;
        if (i < holdSamples) { return Hold(i); }
        var level = Hold(holdSamples);
        var k = i - holdSamples;
        return k >= r ? 0 : level * (1 - (double)k / r);
    }

    public static int NoteSampleCount(SoundInstrument ins, int holdMs, int rate) => (holdMs + ins.ReleaseMs) * rate / 1000;

    public static short[] RenderEffect(SoundEffect fx, int rate = DefaultRate)
    {
        var ins = fx.ToInstrument();
        var hold = fx.DurationMs * rate / 1000;
        var total = hold + fx.ReleaseMs * rate / 1000;
        var pcm = new short[total];
        var voice = new Voice();
        for (var i = 0; i < total; i++)
        {
            var t = Math.Min(1.0, (double)i / Math.Max(1, hold));
            var hz = fx.StartHz * Math.Pow(fx.EndHz / fx.StartHz, t);
            var s = voice.Next(fx.Waveform, hz, fx.PulseWidth, rate) * Envelope(ins, i, hold, rate) * fx.Volume / 15.0;
            pcm[i] = (short)(s * 12000);
        }

        return pcm;
    }

    public static double RowSeconds(SoundProject project) => 60.0 / (project.Tempo * project.RowsPerBeat);

    public static short[] RenderSong(SoundProject project, int rate = DefaultRate)
    {
        var rowSamples = (int)(rate * RowSeconds(project));
        var totalRows = project.Order.Sum(o => project.Patterns[o].Rows);
        var tail = rate / 2;
        var mix = new double[totalRows * rowSamples + tail];
        for (var c = 0; c < project.ChannelCount; c++)
        {
            var row = 0;
            foreach (var index in project.Order)
            {
                var pattern = project.Patterns[index];
                for (var r = 0; r < pattern.Rows; r++, row++)
                {
                    var note = pattern.Channels[c][r];
                    if (note.Pitch < 0 || project.Instruments.Count == 0) { continue; }
                    var ins = project.Instruments[note.Instrument];
                    // Hold until the next note or off command on this channel, else to the end of the row.
                    var held = 1;
                    while (r + held < pattern.Rows && pattern.Channels[c][r + held].Pitch == SoundNote.Empty) { held++; }
                    var holdSamples = held * rowSamples;
                    var count = Math.Min(holdSamples + ins.ReleaseMs * rate / 1000, mix.Length - row * rowSamples);
                    var voice = new Voice();
                    var hz = MidiToHz(note.Pitch);
                    for (var i = 0; i < count; i++)
                    {
                        mix[row * rowSamples + i] += voice.Next(ins.Waveform, hz, ins.PulseWidth, rate) * Envelope(ins, i, holdSamples, rate) * note.Volume / 15.0;
                    }
                }
            }
        }

        var scale = 12000.0 / Math.Max(1, project.ChannelCount);
        return mix.Select(v => (short)Math.Clamp(v * scale, short.MinValue, short.MaxValue)).ToArray();
    }

    /// <summary>16-bit mono PCM WAV.</summary>
    public static byte[] ToWav(short[] pcm, int rate = DefaultRate)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + pcm.Length * 2); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(pcm.Length * 2);
        foreach (var s in pcm) { w.Write(s); }
        w.Flush();
        return stream.ToArray();
    }
}
