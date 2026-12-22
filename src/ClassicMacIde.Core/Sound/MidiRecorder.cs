namespace ClassicMacIde.Core.Sound;

/// <summary>Result of committing a take: how many notes were written and what the voice reduction had to drop.</summary>
public sealed record MidiRecordResult(int Written, int Dropped, int Cut, int Transposed, int Skipped)
{
    public string Describe() => $"Recorded {Written} note(s)" + (Dropped + Cut + Skipped + Transposed == 0 ? "." :
        $"; dropped {Dropped}, cut {Cut}, moved by octaves {Transposed}, occupied cells skipped {Skipped}.");
}

/// <summary>
/// Turns a timed stream of MIDI messages into pattern cells: notes are quantised to rows, polyphony is spread over the
/// chip's voices with the same priority logic as the MIDI import, the sustain pedal holds releases, program changes pick
/// instruments and the mod wheel can write vibrato. Times are milliseconds from the start of the take.
/// </summary>
public sealed class MidiRecorder
{
    private sealed record Held(double StartMs, int Velocity, int Instrument, int Channel, double? ReleasedMs);

    private readonly SoundProject _project;
    private readonly MidiInputSettings _options;
    private readonly Dictionary<(int Channel, int Pitch), Held> _held = [];
    private readonly List<(double Start, double End, int Pitch, int Velocity, int Instrument, int Channel)> _notes = [];
    private readonly List<(double Time, int Value)> _modWheel = [];
    private readonly bool[] _pedal = new bool[16];
    private int _instrument;

    public MidiRecorder(SoundProject project, MidiInputSettings options, int currentInstrument = 0)
    {
        _project = project;
        _options = options;
        _instrument = Math.Clamp(currentInstrument, 0, Math.Max(0, project.Instruments.Count - 1));
    }

    public int NoteCount => _notes.Count + _held.Count;

    /// <summary>Feeds one message; messages the settings filter out (channel) are ignored.</summary>
    public void Feed(MidiMessage message)
    {
        if (!_options.Accepts(message))
        {
            return;
        }

        var time = Math.Max(0, message.TimestampMs - _options.LatencyMs);
        var channel = message.Channel;
        switch (message.Kind)
        {
            case MidiKind.NoteOn:
                // The same key struck again while held (or pedalled): close the old note first.
                Release(channel, message.Data1, time, force: true);
                _held[(channel, message.Data1)] = new Held(time, message.Data2, _instrument, channel, null);
                break;
            case MidiKind.NoteOff:
                Release(channel, message.Data1, time, force: false);
                break;
            case MidiKind.ProgramChange when _options.ProgramChangeSelectsInstrument && _project.Instruments.Count > 0:
                _instrument = message.Data1 % _project.Instruments.Count;
                break;
            case MidiKind.ControlChange:
                if (message.Data1 == 64)
                {
                    var down = message.Data2 >= 64;
                    _pedal[channel] = down;
                    if (!down)
                    {
                        foreach (var key in _held.Where(pair => pair.Key.Channel == channel && pair.Value.ReleasedMs is not null).Select(pair => pair.Key).ToArray())
                        {
                            Close(key, time);
                        }
                    }
                }
                else if (message.Data1 == 1 && _options.ModWheelVibrato)
                {
                    _modWheel.Add((time, message.Data2));
                }

                break;
        }
    }

    private void Release(int channel, int pitch, double time, bool force)
    {
        if (!_held.TryGetValue((channel, pitch), out var held))
        {
            return;
        }

        if (!force && _pedal[channel])
        {
            _held[(channel, pitch)] = held with { ReleasedMs = time }; // the pedal keeps it sounding
            return;
        }

        Close((channel, pitch), time);
    }

    private void Close((int Channel, int Pitch) key, double time)
    {
        var held = _held[key];
        _held.Remove(key);
        _notes.Add((held.StartMs, Math.Max(time, held.StartMs), key.Pitch, held.Velocity, held.Instrument, held.Channel));
    }

    /// <summary>Ends the take: every note still sounding stops at <paramref name="endMs"/>.</summary>
    public void Finish(double endMs)
    {
        foreach (var key in _held.Keys.ToArray())
        {
            Close(key, Math.Max(endMs, _held[key].StartMs));
        }
    }

    /// <summary>Milliseconds per row for the project (tempo, speed and frame rate of the sequencer).</summary>
    public static double MsPerRow(SoundProject project)
    {
        var ticks = project.Speed > 0 ? project.Speed : SoundSequencer.TicksPerRow(project, project.Tempo);
        return 1000.0 * ticks / project.FrameHz;
    }

    /// <summary>
    /// Writes the take into <paramref name="patterns"/> (the patterns of the recorded range, in play order; time past the last
    /// one wraps around). Replace mode empties those patterns first.
    /// </summary>
    public MidiRecordResult Commit(IReadOnlyList<SoundPattern> patterns)
    {
        Finish(_notes.Count == 0 ? 0 : _notes.Max(n => n.End));
        var total = patterns.Sum(p => p.Rows);
        if (total == 0 || _notes.Count == 0)
        {
            return new MidiRecordResult(0, 0, 0, 0, 0);
        }

        var msPerRow = MsPerRow(_project);
        var quantise = Math.Max(1, _options.Quantise);
        var events = new List<NoteEvent>();
        foreach (var note in _notes.OrderBy(n => n.Start))
        {
            var start = (int)Math.Round(note.Start / msPerRow / quantise) * quantise;
            var end = (int)Math.Round(note.End / msPerRow / quantise) * quantise;
            end = Math.Max(end, start + 1);
            events.Add(new NoteEvent(start, end, note.Pitch, _options.VelocityToVolume ? VolumeOf(note.Velocity) : 15, note.Instrument, note.Channel, 0));
        }

        var chip = SoundChips.ById(_project.ChipId) ?? SoundChips.All[0];
        var voices = Math.Clamp(_project.ChannelCount, 1, 8);
        if (!_options.Overdub)
        {
            foreach (var pattern in patterns)
            {
                foreach (var channel in pattern.Channels.Take(voices)) { foreach (var cell in channel) { SoundPatternOps.ClearNote(cell); } }
            }
        }

        // Wrapped notes keep their order; absolute row -> (pattern, row).
        events = events.Select(e => e with { StartRow = e.StartRow % total, EndRow = e.StartRow % total + (e.EndRow - e.StartRow) }).ToList();
        var allocation = SoundVoiceAllocator.Allocate(events, voices, chip);
        int written = 0, skipped = 0;
        foreach (var note in allocation.Placed.OrderBy(n => n.StartRow))
        {
            var (startPattern, startRow) = Locate(patterns, note.StartRow);
            var channel = FreeChannel(startPattern, startRow, note.Voice, voices);
            if (channel < 0) { skipped++; continue; }
            var cell = startPattern.Channels[channel][startRow];
            cell.Pitch = note.Pitch;
            cell.Instrument = Math.Clamp(note.Instrument, 0, Math.Max(0, _project.Instruments.Count - 1));
            cell.Volume = Math.Clamp(note.Volume, 1, 15);
            cell.Effect = SoundFx.None;
            cell.Param = 0;
            written++;
            ApplyModWheel(startPattern, startRow, channel, note, msPerRow);
            if (_options.WriteNoteOff && note.EndRow < total)
            {
                var (endPattern, endRow) = Locate(patterns, note.EndRow);
                var off = endPattern.Channels[channel][endRow];
                if (off.Pitch == SoundNote.Empty)
                {
                    off.Pitch = SoundNote.Off;
                }
            }
        }

        return new MidiRecordResult(written, allocation.Dropped, allocation.Cut, allocation.Transposed, skipped);
    }

    private void ApplyModWheel(SoundPattern pattern, int row, int channel, NoteEvent note, double msPerRow)
    {
        if (_modWheel.Count == 0 || !SoundFx.ForChip(_project.ChipId).Contains(SoundFx.Vibrato))
        {
            return;
        }

        var at = note.StartRow * msPerRow;
        var wheel = _modWheel.Where(w => w.Time <= at + msPerRow * (note.EndRow - note.StartRow)).LastOrDefault();
        if (wheel.Value > 0 && wheel.Time >= at - 2000)
        {
            var cell = pattern.Channels[channel][row];
            cell.Effect = SoundFx.Vibrato;
            cell.Param = 0x40 | Math.Clamp(wheel.Value * 15 / 127, 1, 15);
        }
    }

    private int FreeChannel(SoundPattern pattern, int row, int preferred, int voices)
    {
        var count = Math.Min(voices, pattern.Channels.Count);
        if (preferred < count && pattern.Channels[preferred][row].Pitch == SoundNote.Empty) { return preferred; }
        for (var c = 0; c < count; c++) { if (pattern.Channels[c][row].Pitch == SoundNote.Empty) { return c; } }
        return -1;
    }

    private static (SoundPattern Pattern, int Row) Locate(IReadOnlyList<SoundPattern> patterns, int absoluteRow)
    {
        foreach (var pattern in patterns)
        {
            if (absoluteRow < pattern.Rows) { return (pattern, absoluteRow); }
            absoluteRow -= pattern.Rows;
        }

        var last = patterns[^1];
        return (last, Math.Clamp(absoluteRow, 0, last.Rows - 1));
    }

    /// <summary>Velocity 1..127 to the tracker's volume 1..15.</summary>
    public static int VolumeOf(int velocity) => Math.Clamp((int)Math.Round(velocity * 15 / 127.0), 1, 15);
}

/// <summary>Step entry from a keyboard: a note lands on the cursor row and the cursor advances; chord notes fill the next channels of the same row.</summary>
public sealed class MidiStepEntry
{
    private readonly HashSet<int> _down = [];
    private int _chordRow = -1;
    private int _chordChannels;

    /// <summary>Keys currently held down.</summary>
    public int HeldCount => _down.Count;

    public sealed record Step(int Row, int Channel, bool Advance, bool Written);

    /// <summary>Writes a note-on. <paramref name="row"/> and <paramref name="channel"/> are the cursor; the returned step says where it went.</summary>
    public Step NoteOn(SoundPattern pattern, int row, int channel, int pitch, int velocity, int instrument, MidiInputSettings options, int voices)
    {
        var chord = _down.Count > 0 && _chordRow >= 0;
        var writeRow = chord ? _chordRow : row;
        var writeChannel = chord ? channel + _chordChannels : channel;
        _down.Add(pitch);
        if (!chord) { _chordRow = row; _chordChannels = 0; }
        if (writeChannel >= Math.Min(voices, pattern.Channels.Count) || writeRow >= pattern.Rows)
        {
            return new Step(writeRow, writeChannel, false, false);
        }

        var cell = pattern.Channels[writeChannel][writeRow];
        cell.Pitch = Math.Clamp(pitch, 0, 127);
        cell.Instrument = instrument;
        cell.Volume = options.VelocityToVolume ? MidiRecorder.VolumeOf(velocity) : 15;
        _chordChannels++;
        return new Step(writeRow, writeChannel, !chord, true);
    }

    /// <summary>A key was released. When the last key of a chord is up and note-off writing is on, an OFF is written on the row below.</summary>
    public int? NoteOff(SoundPattern pattern, int pitch, int nextRow, int channel, MidiInputSettings options)
    {
        _down.Remove(pitch);
        if (_down.Count > 0) { return null; }
        _chordRow = -1;
        if (options.WriteNoteOff && nextRow < pattern.Rows && channel < pattern.Channels.Count && pattern.Channels[channel][nextRow].Pitch == SoundNote.Empty)
        {
            pattern.Channels[channel][nextRow].Pitch = SoundNote.Off;
            return nextRow;
        }

        return null;
    }
}

/// <summary>Click track for recording: mixes short clicks into the rendered song and prepends a count-in.</summary>
public static class MidiMetronome
{
    /// <summary>Returns the song PCM preceded by the count-in; clicks mark every beat (the first of a bar louder).</summary>
    public static short[] Mix(short[] song, int rate, double msPerBeat, int countInBeats, bool metronome)
    {
        var lead = (int)(countInBeats * msPerBeat * rate / 1000.0);
        var result = new short[lead + song.Length];
        Array.Copy(song, 0, result, lead, song.Length);
        if (!metronome && countInBeats == 0) { return result; }
        var beatSamples = msPerBeat * rate / 1000.0;
        for (var beat = 0; beat * beatSamples < result.Length; beat++)
        {
            var inCountIn = beat < countInBeats;
            if (!inCountIn && !metronome) { continue; }
            var accent = beat % 4 == 0;
            var start = (int)(beat * beatSamples);
            var hz = accent ? 1500.0 : 1000.0;
            for (var i = 0; i < rate / 50 && start + i < result.Length; i++)
            {
                var envelope = 1.0 - i / (rate / 50.0);
                var sample = Math.Sin(2 * Math.PI * hz * i / rate) * envelope * (accent ? 12000 : 8000);
                result[start + i] = (short)Math.Clamp(result[start + i] + sample, short.MinValue, short.MaxValue);
            }
        }

        return result;
    }
}
