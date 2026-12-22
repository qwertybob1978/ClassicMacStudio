using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class MidiRecorderTests
{
    private static SoundProject Song(string chip = "sid6581", int channels = 3)
    {
        var p = SoundProject.CreateDefault();
        p.ChipId = chip;
        p.ChannelCount = channels;
        p.Tempo = 120;
        p.RowsPerBeat = 4;
        p.FrameHz = 50;
        p.Patterns[0] = SoundPattern.Create("p", 16, channels);
        return p;
    }

    private static double Row(SoundProject p, double rows) => rows * MidiRecorder.MsPerRow(p);

    [Fact]
    public void MessagesDecodeLikeTheMidiSpecification()
    {
        var on = MidiMessage.FromPacked(5, 0x7F3C92); // note on, channel 3, note 60, velocity 127
        Assert.Equal(MidiKind.NoteOn, on.Kind);
        Assert.Equal(2, on.Channel);
        Assert.Equal(60, on.Data1);
        Assert.Equal(MidiKind.NoteOff, MidiMessage.FromPacked(0, 0x003C92).Kind); // velocity 0
        Assert.Equal(MidiKind.NoteOff, MidiMessage.NoteOff(0, 0, 60).Kind);
        Assert.Equal(MidiKind.ControlChange, MidiMessage.Control(0, 0, 64, 127).Kind);
        Assert.Equal(0, new MidiMessage(0, 0xE0, 0, 64).Bend);
    }

    [Fact]
    public void SettingsFilterChannelsAndRoundTrip()
    {
        var s = new MidiInputSettings { Channel = 2 };
        Assert.False(s.Accepts(MidiMessage.NoteOn(0, 0, 60, 90)));
        Assert.True(s.Accepts(MidiMessage.NoteOn(0, 1, 60, 90)));
        s.Channel = 0;
        Assert.True(s.Accepts(MidiMessage.NoteOn(0, 9, 60, 90)));
        var path = Path.Combine(Path.GetTempPath(), "cms-midi-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            new MidiInputSettings { DeviceName = "Keys", Quantise = 4, Overdub = false }.Save(path);
            var back = MidiInputSettings.Load(path);
            Assert.Equal("Keys", back.DeviceName);
            Assert.Equal(4, back.Quantise);
            Assert.False(back.Overdub);
            Assert.Equal("", MidiInputSettings.Load(path + ".missing").DeviceName);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NotesAreQuantisedToRowsWithVelocityAsVolume()
    {
        var p = Song();
        var options = new MidiInputSettings { Quantise = 1 };
        var r = new MidiRecorder(p, options);
        r.Feed(MidiMessage.NoteOn(Row(p, 2.2), 0, 60, 127));
        r.Feed(MidiMessage.NoteOff(Row(p, 4.1), 0, 60));
        r.Feed(MidiMessage.NoteOn(Row(p, 8.4), 0, 64, 64));
        r.Feed(MidiMessage.NoteOff(Row(p, 9.6), 0, 64));
        var result = r.Commit(p.Patterns);
        Assert.Equal(2, result.Written);
        var ch = p.Patterns[0].Channels[0];
        Assert.Equal(60, ch[2].Pitch);
        Assert.Equal(15, ch[2].Volume);
        Assert.Equal(SoundNote.Off, ch[4].Pitch);
        Assert.Equal(64, ch[8].Pitch);
        Assert.Equal(8, ch[8].Volume);
        Assert.Equal(SoundNote.Off, ch[10].Pitch);
    }

    [Fact]
    public void QuantiseSnapsToEveryFourthRow()
    {
        var p = Song();
        var r = new MidiRecorder(p, new MidiInputSettings { Quantise = 4 });
        r.Feed(MidiMessage.NoteOn(Row(p, 5.4), 0, 60, 100));
        r.Feed(MidiMessage.NoteOff(Row(p, 6.0), 0, 60));
        r.Commit(p.Patterns);
        Assert.Equal(60, p.Patterns[0].Channels[0][4].Pitch);
    }

    [Fact]
    public void ChordsSpreadOverFreeVoicesAndSurplusNotesAreDropped()
    {
        var p = Song(channels: 3);
        var r = new MidiRecorder(p, new MidiInputSettings());
        foreach (var pitch in new[] { 60, 64, 67, 72 })
        {
            r.Feed(MidiMessage.NoteOn(Row(p, 4), 0, pitch, 100));
        }

        foreach (var pitch in new[] { 60, 64, 67, 72 })
        {
            r.Feed(MidiMessage.NoteOff(Row(p, 8), 0, pitch));
        }

        var result = r.Commit(p.Patterns);
        Assert.Equal(3, result.Written); // SID has three voices
        Assert.Equal(1, result.Dropped);
        Assert.Equal(3, p.Patterns[0].Channels.Count(c => c[4].Pitch >= 0));
        Assert.Contains(p.Patterns[0].Channels, c => c[4].Pitch == 72); // the high melody note survives
    }

    [Fact]
    public void SustainPedalHoldsTheRelease()
    {
        var p = Song();
        var r = new MidiRecorder(p, new MidiInputSettings());
        r.Feed(MidiMessage.Control(0, 0, 64, 127));
        r.Feed(MidiMessage.NoteOn(Row(p, 1), 0, 60, 100));
        r.Feed(MidiMessage.NoteOff(Row(p, 2), 0, 60));
        r.Feed(MidiMessage.Control(Row(p, 6), 0, 64, 0));
        r.Commit(p.Patterns);
        Assert.Equal(SoundNote.Off, p.Patterns[0].Channels[0][6].Pitch);
        Assert.Equal(SoundNote.Empty, p.Patterns[0].Channels[0][2].Pitch);
    }

    [Fact]
    public void ProgramChangeSelectsTheInstrumentAndOtherChannelsCanBeFiltered()
    {
        var p = Song();
        p.Instruments.Add(new SoundInstrument { Name = "Bass" });
        var r = new MidiRecorder(p, new MidiInputSettings { Channel = 1 });
        r.Feed(MidiMessage.Program(0, 0, 1));
        r.Feed(MidiMessage.NoteOn(Row(p, 1), 0, 48, 100));
        r.Feed(MidiMessage.NoteOn(Row(p, 3), 5, 72, 100)); // channel 6: filtered
        r.Feed(MidiMessage.NoteOff(Row(p, 2), 0, 48));
        r.Commit(p.Patterns);
        Assert.Equal(1, p.Patterns[0].Channels[0][1].Instrument);
        Assert.DoesNotContain(p.Patterns[0].Channels, c => c[3].Pitch == 72);
    }

    [Fact]
    public void OverdubKeepsExistingNotesAndReplaceClearsThem()
    {
        var p = Song();
        p.Patterns[0].Channels[0][1] = new SoundNote { Pitch = 50 };
        var overdub = new MidiRecorder(p, new MidiInputSettings { Overdub = true });
        overdub.Feed(MidiMessage.NoteOn(Row(p, 1), 0, 60, 100));
        overdub.Feed(MidiMessage.NoteOff(Row(p, 2), 0, 60));
        overdub.Commit(p.Patterns);
        Assert.Equal(50, p.Patterns[0].Channels[0][1].Pitch);
        Assert.Contains(p.Patterns[0].Channels, c => c[1].Pitch == 60); // went to a free voice

        var replace = new MidiRecorder(p, new MidiInputSettings { Overdub = false });
        replace.Feed(MidiMessage.NoteOn(Row(p, 5), 0, 65, 100));
        replace.Feed(MidiMessage.NoteOff(Row(p, 6), 0, 65));
        replace.Commit(p.Patterns);
        Assert.All(p.Patterns[0].Channels, c => Assert.NotEqual(50, c[1].Pitch));
        Assert.Contains(p.Patterns[0].Channels, c => c[5].Pitch == 65);
        Assert.Empty(p.Validate());
    }

    [Fact]
    public void RecordingSpansPatternsAndWraps()
    {
        var p = Song();
        p.Patterns.Add(SoundPattern.Create("q", 16, 3));
        var r = new MidiRecorder(p, new MidiInputSettings { WriteNoteOff = false });
        r.Feed(MidiMessage.NoteOn(Row(p, 20), 0, 60, 100));
        r.Feed(MidiMessage.NoteOff(Row(p, 21), 0, 60));
        r.Feed(MidiMessage.NoteOn(Row(p, 33), 0, 62, 100)); // past 32 rows: wraps to row 1 of the first pattern
        r.Feed(MidiMessage.NoteOff(Row(p, 34), 0, 62));
        r.Commit(p.Patterns);
        Assert.Contains(p.Patterns[1].Channels, c => c[4].Pitch == 60);
        Assert.Contains(p.Patterns[0].Channels, c => c[1].Pitch == 62);
    }

    [Fact]
    public void ModWheelWritesVibratoOnlyWhereTheChipHasIt()
    {
        var p = Song("sid6581");
        var r = new MidiRecorder(p, new MidiInputSettings());
        r.Feed(MidiMessage.Control(Row(p, 0), 0, 1, 127));
        r.Feed(MidiMessage.NoteOn(Row(p, 2), 0, 60, 100));
        r.Feed(MidiMessage.NoteOff(Row(p, 4), 0, 60));
        r.Commit(p.Patterns);
        Assert.Equal(SoundFx.Vibrato, p.Patterns[0].Channels.Select(c => c[2]).First(n => n.Pitch == 60).Effect);

        var q = Song("pcspeaker", 1);
        var r2 = new MidiRecorder(q, new MidiInputSettings());
        r2.Feed(MidiMessage.Control(0, 0, 1, 127));
        r2.Feed(MidiMessage.NoteOn(Row(q, 2), 0, 60, 100));
        r2.Feed(MidiMessage.NoteOff(Row(q, 4), 0, 60));
        r2.Commit(q.Patterns);
        Assert.All(q.Patterns[0].Channels[0], n => Assert.Equal(SoundFx.None, n.Effect));
    }

    [Fact]
    public void StepEntryWritesAtTheCursorAndPlacesChordsOnTheSameRow()
    {
        var p = Song();
        var pattern = p.Patterns[0];
        var step = new MidiStepEntry();
        var o = new MidiInputSettings();
        var a = step.NoteOn(pattern, 3, 0, 60, 127, 0, o, 3);
        Assert.True(a.Advance && a.Written);
        var b = step.NoteOn(pattern, 4, 0, 64, 127, 0, o, 3); // cursor already moved, but the first key is still down
        Assert.Equal(3, b.Row);
        Assert.Equal(1, b.Channel);
        Assert.False(b.Advance);
        Assert.Equal(64, pattern.Channels[1][3].Pitch);
        Assert.Null(step.NoteOff(pattern, 60, 4, 0, o));
        Assert.Equal(4, step.NoteOff(pattern, 64, 4, 0, o));
        Assert.Equal(SoundNote.Off, pattern.Channels[0][4].Pitch);
        var next = step.NoteOn(pattern, 4, 0, 67, 127, 0, o, 3);
        Assert.True(next.Advance);
    }

    [Fact]
    public void MetronomeAddsACountInAndClicks()
    {
        var song = new short[8000];
        var mixed = MidiMetronome.Mix(song, 8000, 500, 2, true);
        Assert.Equal(8000 + 8000, mixed.Length);
        Assert.Contains(mixed.Take(100), s => s != 0);
        Assert.All(MidiMetronome.Mix(song, 8000, 500, 0, false), s => Assert.Equal(0, s));
    }
}
