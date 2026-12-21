using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>Per-chip instrument editors: SID, OPL2/OPL3 operators, Paula samples, AY, speaker and Mac snd.</summary>
public partial class MainWindow
{
    private void BuildInstrumentFields()
    {
        var panel = _soundInstrumentPanel!;
        panel.Children.Clear();
        if (_soundInstrumentBox!.SelectedIndex < 0 || _soundInstrumentBox.SelectedIndex >= _sound.Instruments.Count)
        {
            return;
        }

        var ins = _sound.Instruments[_soundInstrumentBox.SelectedIndex];
        var chip = SoundChipId;
        var shared = NewRow(panel, "Shared");
        AddSoundField(shared, "Name", ins.Name, v => { if (v != ins.Name) { PushSoundUndo(); ins.Name = v; } });
        AddSoundCombo(shared, Enum.GetValues<SoundWaveform>(), ins.Waveform, v => { if (v != ins.Waveform) { PushSoundUndo(); ins.Waveform = v; } });
        IntField(shared, "A ms", ins.AttackMs, 0, 60000, v => ins.AttackMs = v);
        IntField(shared, "D ms", ins.DecayMs, 0, 60000, v => ins.DecayMs = v);
        IntField(shared, "S 0-15", ins.Sustain, 0, 15, v => ins.Sustain = v);
        IntField(shared, "R ms", ins.ReleaseMs, 0, 60000, v => ins.ReleaseMs = v);
        AddSoundField(shared, "Pulse", ins.PulseWidth.ToString("0.##", CultureInfo.InvariantCulture), v => { if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 1 && n != ins.PulseWidth) { PushSoundUndo(); ins.PulseWidth = n; } });
        if (chip.Length == 0) { return; }

        SoundInstrumentConversion.EnsureBlock(ins, chip);
        switch (SoundInstrumentConversion.ChipFamily(chip))
        {
            case "sid" when ins.Sid is { } sid: BuildSidFields(panel, sid); break;
            case "opl" when ins.Opl is { } opl: BuildOplFields(panel, ins, opl, chip == "opl3"); break;
            case "paula" when ins.Paula is { } paula: BuildPaulaFields(panel, paula); break;
            case "ay" when ins.Ay is { } ay: BuildAyFields(panel, ay); break;
            case "speaker" when ins.Speaker is { } sp: BuildSpeakerFields(panel, sp); break;
            case "macsnd" when ins.Mac is { } mac: BuildMacFields(panel, mac); break;
        }
    }

    private static WrapPanel NewRow(StackPanel parent, string title)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
        row.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Width = 64, VerticalAlignment = VerticalAlignment.Center });
        parent.Children.Add(row);
        return row;
    }

    private void IntField(WrapPanel row, string label, int value, int min, int max, Action<int> apply)
    {
        row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        var box = new TextBox { Text = value.ToString(CultureInfo.InvariantCulture), MinWidth = 40, Margin = new Thickness(1) };
        box.LostFocus += (_, _) =>
        {
            if (int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max)
            {
                if (n != value) { PushSoundUndo(); apply(n); value = n; }
            }
            else
            {
                box.Text = value.ToString(CultureInfo.InvariantCulture);
            }
        };
        row.Children.Add(box);
    }

    private void FlagField(WrapPanel row, string label, bool value, Action<bool> apply, string? tip = null)
    {
        var check = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
        check.Click += (_, _) => { PushSoundUndo(); apply(check.IsChecked == true); };
        row.Children.Add(check);
    }

    private void TextField(WrapPanel row, string label, string value, Func<string, bool> apply, double width = 160)
    {
        row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        var box = new TextBox { Text = value, MinWidth = width, Margin = new Thickness(1) };
        box.LostFocus += (_, _) =>
        {
            if (box.Text == value) { return; }
            PushSoundUndo();
            if (apply(box.Text)) { value = box.Text; } else { _sUndo.Pop(); box.Text = value; _soundStatus!.Text = "Could not parse that table."; }
        };
        row.Children.Add(box);
    }

    private static bool TryParsePairs(string text, out List<(int A, int B)> result, int defaultB = 0)
    {
        result = [];
        foreach (var part in text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split(':');
            if (!int.TryParse(pieces[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var a)) { return false; }
            var b = defaultB;
            if (pieces.Length > 1 && !int.TryParse(pieces[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out b)) { return false; }
            result.Add((a, b));
        }

        return true;
    }

    private void BuildSidFields(StackPanel panel, SidInstrument sid)
    {
        var row = NewRow(panel, "SID");
        FlagField(row, "Tri", (sid.Waveform & 1) != 0, v => sid.Waveform = v ? sid.Waveform | 1 : sid.Waveform & ~1);
        FlagField(row, "Saw", (sid.Waveform & 2) != 0, v => sid.Waveform = v ? sid.Waveform | 2 : sid.Waveform & ~2);
        FlagField(row, "Pulse", (sid.Waveform & 4) != 0, v => sid.Waveform = v ? sid.Waveform | 4 : sid.Waveform & ~4);
        FlagField(row, "Noise", (sid.Waveform & 8) != 0, v => sid.Waveform = v ? sid.Waveform | 8 : sid.Waveform & ~8);
        IntField(row, "A", sid.Attack, 0, 15, v => sid.Attack = v);
        IntField(row, "D", sid.Decay, 0, 15, v => sid.Decay = v);
        IntField(row, "S", sid.Sustain, 0, 15, v => sid.Sustain = v);
        IntField(row, "R", sid.Release, 0, 15, v => sid.Release = v);
        IntField(row, "PW", sid.PulseWidth, 0, 4095, v => sid.PulseWidth = v);
        FlagField(row, "Ring", sid.Ring, v => sid.Ring = v, "Ring modulation from the previous voice");
        FlagField(row, "Sync", sid.Sync, v => sid.Sync = v, "Hard sync to the previous voice");
        var filter = NewRow(panel, "Filter");
        FlagField(filter, "Route voice", sid.FilterVoice, v => sid.FilterVoice = v);
        FlagField(filter, "LP", (sid.FilterMode & 1) != 0, v => sid.FilterMode = v ? sid.FilterMode | 1 : sid.FilterMode & ~1);
        FlagField(filter, "BP", (sid.FilterMode & 2) != 0, v => sid.FilterMode = v ? sid.FilterMode | 2 : sid.FilterMode & ~2);
        FlagField(filter, "HP", (sid.FilterMode & 4) != 0, v => sid.FilterMode = v ? sid.FilterMode | 4 : sid.FilterMode & ~4);
        IntField(filter, "Cutoff", sid.Cutoff, 0, 2047, v => sid.Cutoff = v);
        IntField(filter, "Resonance", sid.Resonance, 0, 15, v => sid.Resonance = v);
        TextField(filter, "Filter table ticks:delta", string.Join(", ", sid.FilterTable.Select(s => $"{s.Ticks}:{s.Delta}")), t =>
        {
            if (!TryParsePairs(t, out var p, 0)) { return false; }
            sid.FilterTable = p.Select(x => new SidFilterStep { Ticks = Math.Max(1, x.A), Delta = x.B }).ToList();
            return true;
        });
        var tables = NewRow(panel, "Tables");
        TextField(tables, "Wave table wave:semitones", string.Join(", ", sid.WaveTable.Select(s => $"{s.Waveform}:{s.Semitones}")), t =>
        {
            if (!TryParsePairs(t, out var p, 0) || p.Any(x => x.A is < 0 or > 15)) { return false; }
            sid.WaveTable = p.Select(x => new SidWaveStep { Waveform = x.A, Semitones = x.B }).ToList();
            return true;
        }, 200);
        IntField(tables, "Loop", sid.WaveLoop, -1, 63, v => sid.WaveLoop = v);
        TextField(tables, "Pulse table ticks:delta", string.Join(", ", sid.PulseTable.Select(s => $"{s.Ticks}:{s.Delta}")), t =>
        {
            if (!TryParsePairs(t, out var p, 0)) { return false; }
            sid.PulseTable = p.Select(x => new SidPulseStep { Ticks = Math.Max(1, x.A), Delta = x.B }).ToList();
            return true;
        });
    }

    private void BuildOplFields(StackPanel panel, SoundInstrument ins, OplInstrument opl, bool opl3)
    {
        var head = NewRow(panel, opl3 ? "OPL3" : "OPL2");
        head.Children.Add(new TextBlock { Text = "Preset", Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        var presets = new ComboBox { ItemsSource = OplInstrument.Presets.Select(p => p.Name).ToList(), MinWidth = 120, Margin = new Thickness(1) };
        presets.SelectionChanged += (_, _) =>
        {
            if (presets.SelectedIndex < 0) { return; }
            PushSoundUndo();
            ins.Opl = OplInstrument.Presets[presets.SelectedIndex].Instrument.Clone();
            BuildInstrumentFields();
        };
        head.Children.Add(presets);
        IntField(head, "Feedback", opl.Feedback, 0, 7, v => opl.Feedback = v);
        IntField(head, opl.FourOp ? "Algorithm 0-3" : "Connection 0-1", opl.Connection, 0, opl.FourOp ? 3 : 1, v => opl.Connection = v);
        if (opl3)
        {
            FlagField(head, "4-op", opl.FourOp, v =>
            {
                opl.FourOp = v;
                while (opl.Operators.Count < (v ? 4 : 2)) { opl.Operators.Add(new OplOperator { Tl = 63 }); }
                while (opl.Operators.Count > (v ? 4 : 2)) { opl.Operators.RemoveAt(opl.Operators.Count - 1); }
                opl.Connection = Math.Min(opl.Connection, v ? 3 : 1);
                BuildInstrumentFields();
            });
        }

        for (var k = 0; k < opl.Operators.Count; k++)
        {
            var o = opl.Operators[k];
            var row = NewRow(panel, $"Op {k + 1}" + (opl.FourOp ? string.Empty : k == 0 ? " mod" : " car"));
            FlagField(row, "AM", o.Am, v => o.Am = v);
            FlagField(row, "VIB", o.Vib, v => o.Vib = v);
            FlagField(row, "EG", o.Eg, v => o.Eg = v, "Sustained envelope");
            FlagField(row, "KSR", o.Ksr, v => o.Ksr = v);
            IntField(row, "MULT", o.Mult, 0, 15, v => o.Mult = v);
            IntField(row, "KSL", o.Ksl, 0, 3, v => o.Ksl = v);
            IntField(row, "TL", o.Tl, 0, 63, v => o.Tl = v);
            IntField(row, "AR", o.Ar, 0, 15, v => o.Ar = v);
            IntField(row, "DR", o.Dr, 0, 15, v => o.Dr = v);
            IntField(row, "SL", o.Sl, 0, 15, v => o.Sl = v);
            IntField(row, "RR", o.Rr, 0, 15, v => o.Rr = v);
            IntField(row, "WAVE", o.Wave, 0, opl3 ? 7 : 3, v => o.Wave = v);
        }
    }

    private void BuildPaulaFields(StackPanel panel, PaulaInstrument paula)
    {
        var row = NewRow(panel, "Paula");
        var info = new TextBlock { Text = paula.Sample.Length + " bytes", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        var import = new Button { Content = "Import WAV / raw 8-bit...", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
        import.Click += (_, _) => ImportSample(bytes => { paula.Sample = bytes; paula.LoopStart = 0; paula.LoopLength = 0; }, rate => paula.BaseNote = (int)Math.Round(48 + 12 * Math.Log2(rate / (SoundTables.PaulaClockPal / 428.0))));
        row.Children.Add(import);
        row.Children.Add(info);
        IntField(row, "Volume 0-64", paula.Volume, 0, 64, v => paula.Volume = v);
        IntField(row, "Finetune -8..7", paula.Finetune, -8, 7, v => paula.Finetune = v);
        IntField(row, "Loop start", paula.LoopStart, 0, Math.Max(0, paula.Sample.Length), v => paula.LoopStart = v);
        IntField(row, "Loop length", paula.LoopLength, 0, Math.Max(0, paula.Sample.Length), v => paula.LoopLength = v);
        IntField(row, "Base note", paula.BaseNote, 0, 127, v => paula.BaseNote = v);
    }

    private void BuildMacFields(StackPanel panel, MacSndInstrument mac)
    {
        var row = NewRow(panel, "Mac snd");
        FlagField(row, "Sampled", mac.Sampled, v => mac.Sampled = v);
        var import = new Button { Content = "Import WAV / raw 8-bit...", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
        import.Click += (_, _) => ImportSample(bytes => { mac.Sample = bytes; mac.Sampled = true; }, rate => mac.SampleRate = rate);
        row.Children.Add(import);
        IntField(row, "Rate Hz", mac.SampleRate, 2000, 48000, v => mac.SampleRate = v);
        IntField(row, "Base note", mac.BaseNote, 0, 127, v => mac.BaseNote = v);
    }

    private void BuildAyFields(StackPanel panel, AyInstrument ay)
    {
        var row = NewRow(panel, "AY-3-8910");
        FlagField(row, "Tone", ay.Tone, v => ay.Tone = v);
        FlagField(row, "Noise", ay.Noise, v => ay.Noise = v);
        IntField(row, "Noise period", ay.NoisePeriod, 0, 31, v => ay.NoisePeriod = v);
        IntField(row, "Volume", ay.Volume, 0, 15, v => ay.Volume = v);
        FlagField(row, "Envelope", ay.UseEnvelope, v => ay.UseEnvelope = v);
        IntField(row, "Shape", ay.EnvShape, 0, 15, v => ay.EnvShape = v);
        IntField(row, "Env period", ay.EnvPeriod, 0, 65535, v => ay.EnvPeriod = v);
        TextField(row, "Arpeggio (semitones)", string.Join(", ", ay.Arpeggio), t =>
        {
            if (!TryParsePairs(t, out var p, 0)) { return false; }
            ay.Arpeggio = p.Select(x => x.A).ToList();
            return true;
        }, 100);
    }

    private void BuildSpeakerFields(StackPanel panel, SpeakerInstrument sp)
    {
        var row = NewRow(panel, "Speaker");
        TextField(row, "Arpeggio (semitones per tick)", string.Join(", ", sp.Arpeggio), t =>
        {
            if (!TryParsePairs(t, out var p, 0)) { return false; }
            sp.Arpeggio = p.Select(x => x.A).ToList();
            return true;
        }, 120);
        AddSoundField(row, "Duty", sp.Duty.ToString("0.##", CultureInfo.InvariantCulture), v => { if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n is >= 0.05 and <= 0.95 && n != sp.Duty) { PushSoundUndo(); sp.Duty = n; } });
    }

    private void ImportSample(Action<byte[]> assign, Action<int> rate)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Samples (*.wav;*.raw;*.sb;*.8svx)|*.wav;*.raw;*.sb;*.8svx|All files|*.*" };
        if (dialog.ShowDialog() != true) { return; }
        try
        {
            var data = File.ReadAllBytes(dialog.FileName);
            PushSoundUndo();
            if (dialog.FileName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                var (imported, hz) = PaulaInstrument.FromWav(data);
                assign(imported.Sample);
                rate(hz);
            }
            else
            {
                var unsigned = dialog.FileName.EndsWith(".sb", StringComparison.OrdinalIgnoreCase); // DOS .SB/.VOC style raw data is unsigned; Amiga raw is signed
                assign(PaulaInstrument.FromRaw8(data, unsigned).Sample);
            }

            BuildInstrumentFields();
            _soundStatus!.Text = $"Imported {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _soundStatus!.Text = "Import failed: " + error.Message;
        }
    }
}
