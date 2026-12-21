using System.Security.Cryptography;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class SoundChipTests
{
    private static SoundProject Held(int pitch, string chip, Action<SoundInstrument>? setup = null, int channels = 1)
    {
        var p = new SoundProject { ChannelCount = channels, ChipId = chip, Tempo = 125, RowsPerBeat = 4, Speed = 6 };
        var ins = new SoundInstrument { Waveform = SoundWaveform.Pulse, Sustain = 15, AttackMs = 2, DecayMs = 6, ReleaseMs = 20 };
        SoundInstrumentConversion.EnsureBlock(ins, chip);
        setup?.Invoke(ins);
        p.Instruments.Add(ins);
        var pattern = SoundPattern.Create("p", 32, channels);
        pattern.Channels[0][0] = new SoundNote { Pitch = pitch, Instrument = 0, Volume = 15 };
        p.Patterns.Add(pattern);
        p.Order.Add(0);
        return p;
    }

    /// <summary>Frequency by counting rising zero crossings over the middle of the render.</summary>
    private static double Measure(short[] pcm, int rate)
    {
        var from = rate / 4;
        var to = Math.Min(pcm.Length, rate * 3 / 2);
        var crossings = 0;
        double first = -1, last = -1;
        for (var i = from + 1; i < to; i++)
        {
            if (pcm[i - 1] < 0 && pcm[i] >= 0)
            {
                var frac = -pcm[i - 1] / (double)(pcm[i] - pcm[i - 1]);
                var t = i - 1 + frac;
                if (first < 0) { first = t; }
                last = t;
                crossings++;
            }
        }

        return crossings < 2 ? 0 : (crossings - 1) * rate / (last - first);
    }

    [Theory]
    [InlineData("sid6581", 440, 1.0)]
    [InlineData("sid8580", 880, 1.0)]
    [InlineData("ay8910", 440, 0.6)]
    [InlineData("pcspeaker", 440, 0.6)]
    [InlineData("macsnd", 440, 0.6)]
    public void SquareChipsPlayTheRequestedPitch(string chip, int hz, double tolerancePercent)
    {
        var midi = (int)Math.Round(69 + 12 * Math.Log2(hz / 440.0));
        var pcm = SoundChipRenderer.RenderSong(Held(midi, chip), chip, 44100);
        var measured = Measure(pcm, 44100);
        Assert.InRange(measured, hz * (1 - tolerancePercent / 100), hz * (1 + tolerancePercent / 100));
    }

    [Fact]
    public void OplCarrierPlaysTheFnumberPitch()
    {
        var pcm = SoundChipRenderer.RenderSong(Held(69, "opl2", i => { i.Opl!.Operators[0].Tl = 63; i.Opl.Operators[1].Wave = 0; }), "opl2", 44100);
        Assert.InRange(Measure(pcm, 44100), 436, 444);
    }

    [Fact]
    public void PaulaFollowsPeriodAndOctaveRelation()
    {
        double At(int note)
        {
            var project = Held(note, "paula");
            var pcm = SoundChipRenderer.RenderSong(project, "paula", 44100);
            return Measure(pcm, 44100);
        }

        var low = At(48);
        var high = At(60);
        var expected = SoundTables.PaulaClockPal / PaulaSynth.PeriodFor(48, 48, 0) / 64;
        Assert.InRange(low, expected * 0.97, expected * 1.03);
        Assert.InRange(high / low, 1.97, 2.03);
    }

    [Theory]
    [InlineData("sid6581")]
    [InlineData("opl3")]
    [InlineData("paula")]
    [InlineData("ay8910")]
    [InlineData("pcspeaker")]
    public void RendersAreDeterministic(string chip)
    {
        string Hash() => Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(SoundChipRenderer.RenderSong(Held(60, chip), chip).AsSpan())));
        var a = Hash();
        Assert.Equal(a, Hash());
        Assert.NotEqual(Convert.ToHexString(SHA256.HashData(new byte[SoundChipRenderer.RenderSong(Held(60, chip), chip).Length * 2])), a);
    }

    [Fact]
    public void SidAdsrDelayAndSustain()
    {
        var project = Held(60, "sid6581", i => { i.Sid!.Attack = 0; i.Sid.Decay = 4; i.Sid.Sustain = 8; });
        var pcm = SoundChipRenderer.RenderSong(project, "sid6581", 22050);
        short Peak(int from, int len) => pcm.Skip(from).Take(len).Max(s => Math.Abs(s));
        Assert.True(Peak(22050 / 2, 2000) > 1000, "sustain level audible");
        Assert.True(Peak(22050 / 2, 2000) < Peak(200, 400) + 1, "decays below the attack peak");
    }

    [Fact]
    public void SidFilterDarkensTheSound()
    {
        short[] Render(bool filter, int cutoff)
        {
            var project = Held(60, "sid6581", i => { i.Sid!.Waveform = 2; i.Sid.FilterVoice = filter; i.Sid.FilterMode = 1; i.Sid.Cutoff = cutoff; });
            return SoundChipRenderer.RenderSong(project, "sid6581", 44100);
        }

        double Rms(short[] p) => Math.Sqrt(p.Skip(20000).Take(20000).Average(s => (double)s * s));
        Assert.True(Rms(Render(true, 80)) < Rms(Render(false, 80)) * 0.7);
    }

    [Fact]
    public void SidWaveTableAndPulseSweepChangeTheSound()
    {
        short[] Render(Action<SidInstrument> setup) => SoundChipRenderer.RenderSong(Held(60, "sid6581", i => setup(i.Sid!)), "sid6581", 22050);
        var plain = Render(_ => { });
        var swept = Render(s => s.PulseTable = [new SidPulseStep { Ticks = 10, Delta = 60 }]);
        var table = Render(s => { s.WaveTable = [new SidWaveStep { Waveform = 8 }, new SidWaveStep { Waveform = 4 }]; });
        Assert.False(plain.SequenceEqual(swept));
        Assert.False(plain.SequenceEqual(table));
    }

    [Fact]
    public void OplAlgorithmsDiffer()
    {
        short[] Render(int conn)
        {
            var project = Held(57, "opl3", i => { i.Opl = SoundInstrumentConversion.OplFromShared(i); i.Opl.FourOp = true; i.Opl.Operators = [new OplOperator { Tl = 10 }, new OplOperator { Mult = 2, Tl = 10 }, new OplOperator { Mult = 3, Tl = 5 }, new OplOperator()]; i.Opl.Connection = conn; });
            return SoundChipRenderer.RenderSong(project, "opl3", 22050);
        }

        var all = Enumerable.Range(0, 4).Select(c => Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(Render(c).AsSpan())))).Distinct().Count();
        Assert.Equal(4, all);
    }

    [Fact]
    public void AyEnvelopeShapesAndNoise()
    {
        var withEnv = Held(60, "ay8910", i => { i.Ay!.UseEnvelope = true; i.Ay.EnvShape = 14; i.Ay.EnvPeriod = 30; });
        var noise = Held(60, "ay8910", i => { i.Ay!.Tone = false; i.Ay.Noise = true; });
        var a = SoundChipRenderer.RenderSong(withEnv, "ay8910", 22050);
        var b = SoundChipRenderer.RenderSong(noise, "ay8910", 22050);
        Assert.True(a.Max() > 500 && b.Max() > 500);
        Assert.NotEqual(Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan()))), Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.AsSpan()))));
    }

    [Fact]
    public void SequencerAppliesEffects()
    {
        var p = Held(60, "sid6581");
        p.Patterns[0].Channels[0][0] = new SoundNote { Pitch = 60, Effect = SoundFx.Arpeggio, Param = 0x47 };
        p.Patterns[0].Channels[0][1] = new SoundNote { Effect = SoundFx.SetSpeed, Param = 3 };
        p.Patterns[0].Channels[0][2] = new SoundNote { Pitch = 62, Effect = SoundFx.PortaUp, Param = 0x10 };
        var frames = SoundSequencer.Run(p);
        Assert.Equal(60, frames[0].Channels[0].Note);
        Assert.Equal(64, frames[1].Channels[0].Note);
        Assert.Equal(67, frames[2].Channels[0].Note);
        Assert.Equal(3, frames.Count(f => f.Row == 2));                 // set speed 3 took effect after row 1 (row 1 plays at speed 3)
        var porta = frames.Where(f => f.Row == 2).Select(f => f.Channels[0].Note).ToArray();
        Assert.Equal([62.0, 63.0, 64.0], porta);                        // 0x10 = 16/16 semitone per tick
    }

    [Fact]
    public void SequencerHonoursJumpBreakMuteAndSolo()
    {
        var p = Held(60, "sid6581", channels: 2);
        p.Patterns.Add(SoundPattern.Create("q", 4, 2));
        p.Patterns[0].Channels[0][3] = new SoundNote { Effect = SoundFx.PatternBreak, Param = 1 };
        p.Order = [0, 1];
        var frames = SoundSequencer.Run(p);
        Assert.Contains(frames, f => f.OrderIndex == 1 && f.Row == 1);
        Assert.DoesNotContain(frames, f => f.OrderIndex == 0 && f.Row == 4);
        p.MutedChannels.Add(0);
        Assert.All(SoundSequencer.Run(p), f => Assert.False(f.Channels[0].Gate));
        p.MutedChannels.Clear(); p.SoloChannels.Add(1);
        Assert.All(SoundSequencer.Run(p), f => Assert.False(f.Channels[0].Gate));
    }

    [Fact]
    public void SequencerStopsOnBackwardJump()
    {
        var p = Held(60, "sid6581");
        p.Patterns[0].Channels[0][5] = new SoundNote { Effect = SoundFx.PositionJump, Param = 0 };
        Assert.True(SoundSequencer.Run(p).Count < 1000);
    }

    [Fact]
    public void ConversionKeepsTheNeutralSound()
    {
        var ins = new SoundInstrument { Waveform = SoundWaveform.Saw, AttackMs = 24, DecayMs = 300, Sustain = 9, ReleaseMs = 1500 };
        SoundInstrumentConversion.Convert(ins, "shared", "sid6581");
        Assert.Equal(2, ins.Sid!.Waveform);
        Assert.Equal(3, ins.Sid.Attack);
        Assert.Equal(9, ins.Sid.Sustain);
        Assert.Equal(10, ins.Sid.Release);
        SoundInstrumentConversion.Convert(ins, "sid6581", "opl2");
        Assert.Equal(6, ins.Opl!.Operators[1].Sl);
        SoundInstrumentConversion.Convert(ins, "opl2", "ay8910");
        Assert.NotNull(ins.Ay);
        Assert.Empty(SoundProject.FromJson(new SoundProject { Instruments = { ins }, Patterns = { SoundPattern.Create("a", 4, 3) }, Order = { 0 } }.ToJson()).Validate());
    }

    [Fact]
    public void PaulaWavImportAndJson()
    {
        var pcm = new short[400];
        for (var i = 0; i < pcm.Length; i++) { pcm[i] = (short)(Math.Sin(i / 10.0) * 20000); }
        var wav = SoundSynth.ToWav(pcm, 8000);
        var (ins, rate) = PaulaInstrument.FromWav(wav);
        Assert.Equal(8000, rate);
        Assert.Equal(400, ins.Sample.Length);
        Assert.True(ins.Sample.Max(b => Math.Abs((sbyte)b)) > 60);
        var project = new SoundProject { Instruments = { new SoundInstrument { Paula = ins } }, Patterns = { SoundPattern.Create("a", 4, 3) }, Order = { 0 } };
        Assert.Equal(400, SoundProject.FromJson(project.ToJson()).Instruments[0].Paula!.Sample.Length);
        Assert.Throws<InvalidDataException>(() => PaulaInstrument.FromWav([1, 2, 3]));
    }

    [Fact]
    public void Version1FilesStillLoad()
    {
        var json = SoundProject.CreateDefault().ToJson().Replace("\"Version\": 2", "\"Version\": 1");
        var p = SoundProject.FromJson(json);
        Assert.Equal(SoundFx.None, p.Patterns[0].Channels[0][0].Effect);
    }
}

public sealed class SoundCardConfigTests
{
    [Fact]
    public void PcemLinesUseTheCardTableNames()
    {
        Assert.Equal(["sndcard = sb16"], SoundCardConfig.PcemLines("sb16"));
        Assert.Equal(["sndcard = none", "gus = 1"], SoundCardConfig.PcemLines("gus"));
        Assert.Equal(["sndcard = none", "ssi2001 = 1"], SoundCardConfig.PcemLines("ssi2001"));
        Assert.Empty(SoundCardConfig.PcemLines("vice-6581"));
        // every plain catalogue id must exist in PCem's own sound card table (skipped when PCem sources are not installed)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, ".local-tools", "pcem", "src", "sound.c"))) { dir = dir.Parent; }
        if (dir is null) { return; }
        var table = File.ReadAllText(Path.Combine(dir.FullName, ".local-tools", "pcem", "src", "sound.c"));
        foreach (var card in SoundCardCatalog.ForEmulator("pcem"))
        {
            foreach (var line in SoundCardConfig.PcemLines(card.Id).Where(l => l.StartsWith("sndcard", StringComparison.Ordinal)))
            {
                Assert.Contains("\"" + line[10..] + "\"", table);
            }
        }
    }

    [Fact]
    public void DosboxAndViceSettings()
    {
        Assert.Contains("sbtype = sb16", SoundCardConfig.DosboxLines("sb16"));
        Assert.Contains("gus = true", SoundCardConfig.DosboxLines("gus"));
        Assert.Equal(["-sidengine", "1", "-sidmodel", "1"], SoundCardConfig.ViceArguments("vice-8580"));
        var profile = ClassicMacIde.Core.TargetProfileCatalog.Find("dos-8088-hercules")!;
        var conf = ClassicMacIde.Core.Platforms.Emulators.DosboxXRunner.CreateConfig(profile, "A.EXE", "sbprov2");
        Assert.Contains("oplmode = opl3", conf);
        Assert.Contains("[autoexec]", conf);
        var launch = new ClassicMacIde.Core.Platforms.Emulators.ViceRunner("c64").CreateLaunch("x64sc.exe", new ClassicMacIde.Core.Platforms.Emulators.EmulatorRunRequest(@"C:\p", @"C:\p\a.prg", ClassicMacIde.Core.TargetProfileCatalog.Find("c64-pal")!, null, "vice-8580"));
        Assert.Contains("-sidmodel", launch.Arguments);
    }

    [Fact]
    public void CapabilitiesNameChipsAndExporters()
    {
        var (chips, exporters) = SoundCardConfig.Capabilities("sbprov2");
        Assert.Contains(chips, c => c.Id == "opl3");
        Assert.Contains(SoundExportFormat.AdLib, exporters);
        Assert.Contains("OPL3", SoundCardConfig.Describe("sbprov2"));
        Assert.NotEmpty(SoundCardConfig.CardsFor("c64"));
    }
}

public sealed class SoundPlayerTests
{
    private static string? Cc65Bin()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, ".local-tools", "cc65", "bin", "ca65.exe"))) { dir = dir.Parent; }
        return dir is null ? null : Path.Combine(dir.FullName, ".local-tools", "cc65", "bin");
    }

    internal static SoundProject SidSong()
    {
        var p = new SoundProject { Name = "demo", ChannelCount = 3, Speed = 6, ChipId = "sid6581", LoopIndex = 0 };
        p.Instruments.Add(new SoundInstrument { Name = "Lead", Sid = new SidInstrument { Waveform = 4, Attack = 0, Decay = 6, Sustain = 12, Release = 6, PulseWidth = 1024, PulseTable = [new SidPulseStep { Ticks = 1, Delta = 20 }] } });
        p.Instruments.Add(new SoundInstrument { Name = "Bass", Sid = new SidInstrument { Waveform = 2, Attack = 0, Decay = 9, Sustain = 8, Release = 5 } });
        var pat = SoundPattern.Create("a", 16, 3);
        pat.Channels[0][0] = new SoundNote { Pitch = 69, Instrument = 0 };
        pat.Channels[0][8] = new SoundNote { Pitch = 76, Instrument = 0, Effect = SoundFx.Arpeggio, Param = 0x47 };
        pat.Channels[1][0] = new SoundNote { Pitch = 45, Instrument = 1 };
        pat.Channels[1][8] = new SoundNote { Pitch = 52, Instrument = 1, Effect = SoundFx.PortaUp, Param = 0x04 };
        p.Patterns.Add(pat);
        p.Order.Add(0);
        return p;
    }

    [Fact]
    public void SidPlayerSourcesAssembleAndPsidHeaderIsValid()
    {
        var files = SoundExporters.Export(SidSong(), SoundExportFormat.SidPlayer);
        Assert.Contains(files, f => f.FileName == "song.inc");
        var inc = System.Text.Encoding.UTF8.GetString(files.First(f => f.FileName == "song.inc").Data);
        Assert.Contains("SONG_SPEED = 6", inc);
        Assert.Contains("freqlo:", inc);
        var bin = Cc65Bin();
        if (bin is null) { return; }
        var (prg, sid) = SoundTrackerExporters.BuildSid(files, bin, SidSong());
        Assert.Equal(0x01, prg[0]); Assert.Equal(0x08, prg[1]);           // load address $0801
        Assert.Equal("PSID", System.Text.Encoding.ASCII.GetString(sid, 0, 4));
        Assert.Equal(0x10, sid[0x0A]); Assert.Equal(0x03, sid[0x0D]);     // init $1000, play $1003
        Assert.Equal(0x00, sid[0x7C]); Assert.Equal(0x10, sid[0x7D]);     // data load address $1000
        var outDir = Environment.GetEnvironmentVariable("CMS_SID_OUT");
        if (!string.IsNullOrEmpty(outDir)) { Directory.CreateDirectory(outDir); File.WriteAllBytes(Path.Combine(outDir, "demo.prg"), prg); File.WriteAllBytes(Path.Combine(outDir, "demo.sid"), sid); }
    }

    [Fact]
    public void OplStreamAndModExportsAreWellFormed()
    {
        var p = SoundProject.CreateDefault();
        p.ChipId = "opl2";
        p.Instruments[0].Opl = OplInstrument.Presets[0].Instrument.Clone();
        p.Patterns[0].Channels[0][0] = new SoundNote { Pitch = 60 };
        p.Patterns[0].Channels[0][8] = new SoundNote { Pitch = SoundNote.Off };
        var files = SoundExporters.Export(p, SoundExportFormat.OplStream);
        var imf = files.First(f => f.FileName == "song.imf").Data;
        var length = imf[0] | (imf[1] << 8);
        Assert.Equal(imf.Length - 2, length);
        Assert.Equal(0, length % 4);
        Assert.Contains("dosopl.c", files.Select(f => f.FileName));
        // key-on write for channel 0 exists: register B0 with bit 5 set
        Assert.Contains(Enumerable.Range(0, length / 4).Select(i => (imf[2 + i * 4], imf[3 + i * 4])), r => r.Item1 == 0xB0 && (r.Item2 & 0x20) != 0);

        var mod = SoundTrackerExporters.BuildTrackerMod(p);
        Assert.Equal("M.K.", System.Text.Encoding.ASCII.GetString(mod, 1080, 4));
    }
}
