using System.Text;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Tests;

public sealed class SoundImportTests
{
    // ---- generated Standard MIDI Files --------------------------------------------------------------------------

    private static void Variable(List<byte> bytes, int value)
    {
        var stack = new Stack<byte>();
        stack.Push((byte)(value & 0x7F));
        for (value >>= 7; value > 0; value >>= 7) { stack.Push((byte)((value & 0x7F) | 0x80)); }
        bytes.AddRange(stack);
    }

    /// <summary>One track: (delta, channel, pitch, velocity, on) events, optional tempo, using running status for repeated note-ons.</summary>
    private static byte[] Midi(int format, int division, int? microsPerQuarter, params (int Delta, int Channel, int Pitch, int Velocity, bool On)[][] tracks)
    {
        var file = new List<byte>();
        file.AddRange(Encoding.ASCII.GetBytes("MThd"));
        file.AddRange([0, 0, 0, 6, 0, (byte)format, 0, (byte)tracks.Length, (byte)(division >> 8), (byte)division]);
        var first = true;
        foreach (var events in tracks)
        {
            var body = new List<byte>();
            if (first && microsPerQuarter is { } tempo)
            {
                body.AddRange([0, 0xFF, 0x51, 3, (byte)(tempo >> 16), (byte)(tempo >> 8), (byte)tempo]);
            }

            first = false;
            foreach (var e in events)
            {
                Variable(body, e.Delta);
                body.Add((byte)((e.On ? 0x90 : 0x80) | e.Channel));
                body.AddRange([(byte)e.Pitch, (byte)e.Velocity]);
            }

            body.AddRange([0, 0xFF, 0x2F, 0]);
            file.AddRange(Encoding.ASCII.GetBytes("MTrk"));
            file.AddRange([(byte)(body.Count >> 24), (byte)(body.Count >> 16), (byte)(body.Count >> 8), (byte)body.Count]);
            file.AddRange(body);
        }

        return [.. file];
    }

    private static (int Delta, int Channel, int Pitch, int Velocity, bool On)[] Notes(params (int Start, int Length, int Pitch, int Velocity)[] notes)
    {
        var events = new List<(int Tick, int Order, int Pitch, int Velocity, bool On)>();
        foreach (var n in notes)
        {
            events.Add((n.Start, 1, n.Pitch, n.Velocity, true));
            events.Add((n.Start + n.Length, 0, n.Pitch, 0, false));
        }

        var result = new List<(int, int, int, int, bool)>();
        var last = 0;
        foreach (var e in events.OrderBy(e => e.Tick).ThenBy(e => e.Order))
        {
            result.Add((e.Tick - last, 0, e.Pitch, e.Velocity, e.On));
            last = e.Tick;
        }

        return [.. result];
    }

    private static SoundNote At(SoundProject project, int channel, int row) => project.Patterns[row / 64].Channels[channel][row % 64];

    [Fact]
    public void MidiNotesAreQuantisedToRowsAndTempoIsTaken()
    {
        // 96 ticks per quarter -> 24 ticks per row (4 rows per beat). 125 BPM = 480000 us per quarter.
        var file = Midi(0, 96, 480_000, Notes((0, 48, 60, 100), (96, 24, 64, 100), (121, 24, 67, 100)));

        var result = SoundImporter.FromMidi(file, "sid6581", "tune");

        var project = result.Project;
        Assert.Empty(project.Validate());
        Assert.Equal(125, project.Tempo);
        Assert.Equal(3, project.ChannelCount);
        Assert.Equal("sid6581", project.ChipId);
        Assert.Equal(60, At(project, 0, 0).Pitch);
        Assert.Equal(SoundNote.Off, At(project, 0, 2).Pitch);
        Assert.Equal(64, At(project, 0, 4).Pitch);
        Assert.Equal(67, At(project, 0, 5).Pitch);
        Assert.Equal(12, At(project, 0, 0).Volume);
    }

    [Fact]
    public void MidiFormat1MergesTracksAndSkipsDrums()
    {
        var melody = Notes((0, 24, 72, 90));
        var drums = new[] { (0, 9, 36, 100, true), (24, 9, 36, 0, false) };
        var bass = Notes((0, 24, 40, 90));
        var file = Midi(1, 96, null, melody, bass, drums);

        var result = SoundImporter.FromMidi(file, "ay8910");

        Assert.Equal(120, result.Project.Tempo);
        var pitches = Enumerable.Range(0, 3).Select(v => At(result.Project, v, 0).Pitch).Where(p => p >= 0).OrderBy(p => p).ToArray();
        Assert.Equal([40, 72], pitches);
        Assert.Contains(result.Notes, n => n.Contains("percussion"));
    }

    [Fact]
    public void MidiWithMoreNotesThanVoicesKeepsTheHigherPriorityOnes()
    {
        // Four notes at once on a one-voice chip: the loud high melody note must survive.
        var file = Midi(0, 96, null, Notes((0, 24, 84, 120), (0, 24, 60, 60), (0, 24, 48, 60), (0, 24, 36, 60)));

        var result = SoundImporter.FromMidi(file, "pcspeaker");

        Assert.Equal(1, result.Project.ChannelCount);
        Assert.Equal(84, At(result.Project, 0, 0).Pitch);
        Assert.Contains(result.Notes, n => n.Contains("3 notes were dropped"));
    }

    [Fact]
    public void MidiNotesOutsideTheChipRangeAreMovedByOctaves()
    {
        var file = Midi(0, 96, null, Notes((0, 24, 12, 100)));

        var result = SoundImporter.FromMidi(file, "paula");

        Assert.Equal(36, At(result.Project, 0, 0).Pitch);
        Assert.Contains(result.Notes, n => n.Contains("octaves"));
    }

    [Fact]
    public void MidiRejectsGarbageAndUnsupportedTiming()
    {
        Assert.Throws<InvalidDataException>(() => SoundImporter.FromMidi([1, 2, 3], "sid6581"));
        var smpte = Midi(0, 96, null, Notes((0, 24, 60, 100)));
        smpte[12] = 0xE7;
        Assert.Throws<InvalidDataException>(() => SoundImporter.FromMidi(smpte, "sid6581"));
        Assert.Throws<InvalidDataException>(() => SoundImporter.FromMidi(Midi(1, 96, null, Notes()), "sid6581"));
    }

    // ---- generated ProTracker modules ---------------------------------------------------------------------------

    private static byte[] Mod(string signature, int channels, Action<byte[], int> fillPattern, int sampleBytes = 64)
    {
        var data = new byte[1084 + 64 * channels * 4 + sampleBytes];
        Encoding.ASCII.GetBytes("test mod").CopyTo(data, 0);
        // Sample 1: length in words, volume 64, loop whole sample.
        data[20 + 22] = 0; data[20 + 23] = (byte)(sampleBytes / 2);
        data[20 + 25] = 64;
        data[20 + 26] = 0; data[20 + 27] = 0; data[20 + 28] = 0; data[20 + 29] = (byte)(sampleBytes / 2);
        data[950] = 1;
        Encoding.ASCII.GetBytes(signature).CopyTo(data, 1080);
        fillPattern(data, channels);
        for (var i = 0; i < sampleBytes; i++) { data[1084 + 64 * channels * 4 + i] = (byte)(sbyte)(i < sampleBytes / 2 ? 100 : -100); }
        return data;
    }

    private static void Cell(byte[] data, int channels, int row, int channel, int period, int sample, int effect = 0, int param = 0)
    {
        var at = 1084 + (row * channels + channel) * 4;
        data[at] = (byte)((sample & 0xF0) | (period >> 8));
        data[at + 1] = (byte)period;
        data[at + 2] = (byte)(((sample & 0x0F) << 4) | effect);
        data[at + 3] = (byte)param;
    }

    [Fact]
    public void ModImportToPaulaKeepsSamplesAndPitches()
    {
        var file = Mod("M.K.", 4, (d, c) =>
        {
            Cell(d, c, 0, 0, 428, 1, 0x0F, 5);   // C-2 (period 428) on channel 0, speed 5
            Cell(d, c, 4, 0, 214, 1);            // next note, one octave up, ends the first
        });

        var result = SoundImporter.FromMod(file, "paula", "song");

        var project = result.Project;
        Assert.Empty(project.Validate());
        Assert.Equal(4, project.ChannelCount);
        Assert.Equal(5, project.Speed);
        Assert.Equal(48, At(project, 0, 0).Pitch);
        Assert.Equal(60, At(project, 0, 4).Pitch);
        Assert.Equal(31, project.Instruments.Count);
        var paula = project.Instruments[0].Paula!;
        Assert.Equal(64, paula.Sample.Length);
        Assert.Equal(64, paula.Volume);
        Assert.Equal(64, paula.LoopLength);
    }

    [Fact]
    public void ModWithFourChannelsOnThreeVoicesDropsByPriority()
    {
        var file = Mod("4CHN", 4, (d, c) =>
        {
            for (var ch = 0; ch < 4; ch++) { Cell(d, c, 0, ch, ch switch { 0 => 214, 1 => 285, 2 => 428, _ => 856 }, 1, 0x0C, ch == 0 ? 64 : 20); }
        });

        var result = SoundImporter.FromMod(file, "sid6581");

        Assert.Equal(3, result.Project.ChannelCount);
        var row0 = Enumerable.Range(0, 3).Select(v => At(result.Project, v, 0).Pitch).Where(p => p >= 0).ToList();
        Assert.Equal(3, row0.Count);
        Assert.Contains(60, row0);          // the loud high channel survives
        Assert.DoesNotContain(36, row0);    // the quiet lowest note is the one dropped
        Assert.Contains(result.Notes, n => n.Contains("1 notes were dropped"));
        Assert.Empty(result.Project.Validate());
    }

    [Fact]
    public void ModEightChannelsAndBadSignature()
    {
        var eight = Mod("8CHN", 8, (d, c) => Cell(d, c, 0, 7, 428, 1));
        Assert.Equal(1, SoundImporter.FromMod(eight, "pcspeaker").Project.ChannelCount);
        var bad = Mod("XXXX", 4, (_, _) => { });
        Assert.Throws<InvalidDataException>(() => SoundImporter.FromMod(bad, "paula"));
        Assert.Throws<InvalidDataException>(() => SoundImporter.FromMod(new byte[100], "paula"));
    }

    [Fact]
    public void ModPatternBreakStartsTheNextPatternAtTheGivenRow()
    {
        var data = new byte[1084 + 2 * 64 * 4 * 4 + 64];
        Encoding.ASCII.GetBytes("M.K.").CopyTo(data, 1080);
        data[20 + 23] = 32; data[20 + 25] = 64;
        data[950] = 2; data[953] = 1;
        Cell(data, 4, 0, 0, 428, 1);
        Cell(data, 4, 2, 1, 0, 0, 0x0D, 0x04);       // break after row 2 to row 4 of pattern 1
        var patternOne = 1084 + 64 * 4 * 4;
        var at = patternOne + (4 * 4 + 0) * 4;
        data[at] = 0x00; data[at + 1] = 0xD6; data[at + 2] = 0x10;  // period 214, sample 1, at row 4 of pattern 1

        var result = SoundImporter.FromMod(data, "paula");

        // Paula keeps the module's own patterns and the break command.
        Assert.Equal(48, At(result.Project, 0, 0).Pitch);
        Assert.Equal((SoundFx.PatternBreak, 4), (result.Project.Patterns[0].Channels[1][2].Effect, result.Project.Patterns[0].Channels[1][2].Param));
        Assert.Equal(60, result.Project.Patterns[1].Channels[0][4].Pitch);

        // Other chips flatten the song: rows 0..2 come from pattern 0, the break continues at row 4 of pattern 1 (global row 3).
        Assert.Equal(60, At(SoundImporter.FromMod(data, "sid6581").Project, 0, 3).Pitch);
    }

    // ---- default tunes ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("c64")]
    [InlineData("amiga")]
    [InlineData("apple2")]
    [InlineData("dos-x86")]
    [InlineData("mac")]
    public void EveryPlatformHasAValidDefaultTestTune(string platformId)
    {
        var result = SoundDefaultTunes.ForPlatform(platformId);

        Assert.Empty(result.Project.Validate());
        Assert.Equal(SoundImporter.DefaultChipFor(platformId), result.Project.ChipId);
        Assert.Equal(2, result.Project.Patterns.Count);
        Assert.Contains(Enumerable.Range(0, 2).SelectMany(p => result.Project.Patterns[p].Channels[0]), n => n.Pitch >= 0);
        var chip = SoundChips.ById(result.Project.ChipId)!;
        Assert.All(result.Project.Patterns.SelectMany(p => p.Channels).SelectMany(c => c).Where(n => n.Pitch >= 0), n => Assert.True(chip.InRange(n.Pitch)));
        // The tune survives the .cmsound round trip and renders.
        var reloaded = SoundProject.FromJson(result.Project.ToJson());
        Assert.Equal(result.Project.Patterns.Count, reloaded.Patterns.Count);
    }

    [Theory]
    [InlineData("sid6581", 3)]
    [InlineData("ay8910", 3)]
    [InlineData("paula", 4)]
    [InlineData("pcspeaker", 1)]
    [InlineData("applespk", 1)]
    [InlineData("macsnd", 1)]
    [InlineData("opl2", 8)]
    public void DefaultTuneUsesTheChipsVoices(string chipId, int voices)
    {
        var project = SoundDefaultTunes.Create(chipId).Project;

        Assert.Equal(voices, project.ChannelCount);
        Assert.Empty(project.Validate());
    }

    [Fact]
    public void ImportedSongsExportForTheChip()
    {
        var file = Midi(0, 96, null, Notes((0, 24, 60, 100), (24, 24, 64, 100)));
        var project = SoundImporter.FromMidi(file, "paula").Project;
        Assert.NotEmpty(SoundExporters.Export(project, SoundExportFormat.Paula));
    }
}
