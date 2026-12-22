using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class SoundTests
{
    private static SoundProject Song()
    {
        var p = SoundProject.CreateDefault();
        p.Patterns[0].Channels[0][0] = new SoundNote { Pitch = 69, Instrument = 0, Volume = 15 };
        p.Patterns[0].Channels[1][4] = new SoundNote { Pitch = 57, Instrument = 0, Volume = 8 };
        return p;
    }

    [Fact]
    public void NoteMathMatchesChipFormulas()
    {
        Assert.Equal(440.0, SoundTables.MidiToHz(69), 6);
        Assert.Equal(7493, SoundTables.SidFrequency(440));      // 440 * 2^24 / 985248
        Assert.Equal((580, 4), SoundTables.OplFrequency(440));
        Assert.Equal(252, SoundTables.PaulaPeriod(440, 32));
        Assert.Equal(443, SoundTables.PaulaPeriodForRate(8000));
        Assert.Equal(2712, SoundTables.PcSpeakerDivisor(440));
        Assert.Equal(284, SoundTables.PsgPeriod(220));
        Assert.Equal(1160, SoundTables.AppleHalfPeriodCycles(440));
        Assert.Equal(856, SoundTables.ProTrackerPeriods[0]);
        Assert.Equal("A-4", SoundTables.NoteName(69));
    }

    [Fact]
    public void JsonRoundTripKeepsEverything()
    {
        var p = Song();
        p.Effects[0].Waveform = SoundWaveform.Noise;
        var back = SoundProject.FromJson(p.ToJson());
        Assert.Equal(p.ToJson(), back.ToJson());
        Assert.Equal(SoundWaveform.Noise, back.Effects[0].Waveform);
        Assert.Equal(69, back.Patterns[0].Channels[0][0].Pitch);
    }

    [Fact]
    public void ValidationRejectsBadData()
    {
        var p = Song();
        p.Instruments[0].Sustain = 20;
        Assert.NotEmpty(p.Validate());
        Assert.Throws<ArgumentException>(() => SoundExporters.Export(p, SoundExportFormat.Sid));
        var v = Song();
        v.Version = 99;
        Assert.Throws<InvalidDataException>(() => SoundProject.FromJson(v.ToJson()));
    }

    [Fact]
    public void PcmLengthIsDurationPlusRelease()
    {
        var fx = new SoundEffect { DurationMs = 100, ReleaseMs = 50 };
        Assert.Equal(22050 * 150 / 1000, SoundSynth.RenderEffect(fx).Length);
        Assert.Contains(SoundSynth.RenderEffect(fx), s => s != 0);
        var wav = SoundSynth.ToWav(new short[10]);
        Assert.Equal(44 + 20, wav.Length);
        Assert.Equal((byte)'R', wav[0]);
    }

    [Fact]
    public void SongRenderCoversAllRows()
    {
        var p = Song();
        var pcm = SoundSynth.RenderSong(p);
        var rowSamples = (int)(22050 * 60.0 / (120 * 4));
        Assert.Equal(16 * rowSamples + 22050 / 2, pcm.Length);
        Assert.Contains(pcm, s => s != 0);
    }

    [Fact]
    public void SidExportContainsTablesAndEffect()
    {
        var text = System.Text.Encoding.UTF8.GetString(SoundExporters.Export(Song(), SoundExportFormat.Sid)[0].Data);
        Assert.Contains("0x45", text);   // low byte of 7493 = 0x1D45
        Assert.Contains("_sid_instruments", text);
        var ins = SoundExporters.SidInstrumentBytes(new SoundInstrument { AttackMs = 2, DecayMs = 6, Sustain = 15, ReleaseMs = 6, Waveform = SoundWaveform.Saw, PulseWidth = 0.5 });
        Assert.Equal(new byte[] { 0x00, 0xF0, 0x20, 0x00, 0x08 }, ins);
        var frames = SoundExporters.SidEffectFrames(new SoundEffect { DurationMs = 100, ReleaseMs = 40, Waveform = SoundWaveform.Pulse });
        Assert.Equal(7 * 3, frames.Length);
        Assert.Equal(0x41, frames[2]);
        Assert.Equal(0x40, frames[^1]);
    }

    [Fact]
    public void OplRegistersAreCorrect()
    {
        var note = SoundExporters.OplNote(440, 2, true);
        Assert.Equal(0xA2, note.LowReg);
        Assert.Equal(580 & 0xFF, note.Low);
        Assert.Equal(0xB2, note.HighReg);
        Assert.Equal(0x20 | (4 << 2) | (580 >> 8), note.High);
        var regs = SoundExporters.OplInstrument(new SoundInstrument { Waveform = SoundWaveform.Saw }, 1);
        Assert.Contains((0xE0 + 1, 1), regs);
        Assert.Contains((0xC1, 0), regs);
        Assert.Contains((0x40 + 4, 0), regs);   // carrier of channel 1 at full volume
    }

    [Fact]
    public void ModFileHasExpectedLayout()
    {
        var mod = SoundExporters.BuildMod(Song());
        Assert.Equal(1084 + 1024 + 32, mod.Length);
        Assert.Equal("M.K.", System.Text.Encoding.ASCII.GetString(mod, 1080, 4));
        Assert.Equal(1, mod[950]);                   // song length
        var period = ((mod[1084] & 0x0F) << 8) | mod[1085];
        Assert.Equal(SoundExporters.ModPeriod(69), period);
        Assert.Equal(16, mod[42 + 1]);               // first sample length in words
    }

    [Fact]
    public void SndResourcesHaveExactBytes()
    {
        var f1 = SoundExporters.BuildSndFormat1([(60, 500), (-1, 100)]);
        Assert.Equal(new byte[]
        {
            0, 1, 0, 1, 0, 1, 0, 0, 0, 0, 0, 2,
            0, 40, 0x03, 0xE8, 0, 0, 0, 60,
            0, 41, 0, 200, 0, 0, 0, 0,
        }, f1);
        var f2 = SoundExporters.BuildSndFormat2([1, 2, 3], 22050);
        Assert.Equal(new byte[] { 0, 2, 0, 0, 0, 1, 0x80, 0x51, 0, 0, 0, 0, 0, 14 }, f2[..14]);
        Assert.Equal(14 + 22 + 3, f2.Length);
        Assert.Equal(new byte[] { 0x56, 0x22, 0, 0 }, f2[22..26]);
    }

    [Fact]
    public void EveryFormatExportsAndPlatformsAreGated()
    {
        var p = Song();
        foreach (var format in Enum.GetValues<SoundExportFormat>())
        {
            Assert.NotEmpty(SoundExporters.Export(p, format));
        }

        Assert.True(SoundEditorAvailability.IsVisible("cpm-z80"));
        Assert.Empty(SoundEditorAvailability.Formats("cpm-z80"));
        Assert.All(new[] { "c64", "amiga", "apple2", "dos-x86", "mac" }, id => Assert.True(SoundEditorAvailability.IsVisible(id)));
        Assert.Contains(SoundChips.For("dos-x86"), c => c.Id == "opl2");
        Assert.Equal(7493, SoundChips.ById("sid6581")!.PitchRegister(69));
        Assert.Contains(SoundCardCatalog.ForEmulator("pcem"), c => c.Id == "sb16" && c.Has(SoundCardCapability.Fm));
        Assert.True(SoundCardCatalog.WithChip("opl2").Count() >= 5);
    }
}
