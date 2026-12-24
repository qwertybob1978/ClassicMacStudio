using System.Text;

namespace ClassicMacIde.Core.Sound;

/// <summary>The imported song plus a human-readable account of what was kept, transposed, dropped or ignored.</summary>
public sealed record SoundImportResult(SoundProject Project, IReadOnlyList<string> Notes);

/// <summary>
/// Imports Standard MIDI Files (format 0 and 1) and ProTracker modules into a <see cref="SoundProject"/> for one chip.
/// Both formats are first reduced to timed notes; notes are quantised to rows and spread over the chip's voices. When more
/// notes sound at once than the chip has voices, the note with the lower priority is dropped (see
/// <see cref="SoundVoiceAllocator"/>). Implemented from the published SMF and ProTracker MOD format descriptions.
/// </summary>
public static class SoundImporter
{
    public const int RowsPerPattern = 64;
    public const int MaxRows = 64 * 64;

    /// <summary>Voices a chip offers to the tracker (the project allows at most 8 channels).</summary>
    public static int VoicesFor(string chipId) => Math.Clamp(SoundChips.ById(chipId)?.Channels ?? 3, 1, 8);

    /// <summary>The first chip of a platform (its default for the test tune and for imports).</summary>
    public static string DefaultChipFor(string platformId) => SoundChips.For(platformId).FirstOrDefault()?.Id ?? "sid6581";

    public static SoundImportResult FromMidi(byte[] data, string chipId, string name = "midi")
    {
        ArgumentNullException.ThrowIfNull(data);
        var chip = SoundChips.ById(chipId) ?? throw new ArgumentException($"Unknown chip '{chipId}'.", nameof(chipId));
        var notes = new List<string>();
        var midi = ParseMidi(data, notes);

        var bpm = Math.Clamp((int)Math.Round(60_000_000.0 / midi.TempoMap[0].Microseconds), 20, 400);
        var rowsPerSecond = bpm * 4 / 60.0;
        if (midi.TempoMap.Count > 1) { notes.Add("The tempo changes of the file are followed by the row timing, the project keeps the first tempo."); }

        int RowAt(long tick) => (int)Math.Round(SecondsAt(midi, tick) * rowsPerSecond);
        var events = new List<NoteEvent>();
        foreach (var note in midi.Notes)
        {
            var start = RowAt(note.StartTick);
            var end = Math.Max(start + 1, RowAt(note.EndTick));
            events.Add(new NoteEvent(start, end, note.Pitch, Math.Clamp(note.Velocity, 1, 127), note.Pitch < 48 ? 1 : 0, note.Track * 16 + note.Channel, 0));
        }

        if (midi.DrumNotes > 0) { notes.Add($"{midi.DrumNotes} percussion notes (channel 10) were skipped."); }
        var project = NewProject(name, chip, bpm, 0, ["Lead", "Bass"], [SoundWaveform.Pulse, SoundWaveform.Triangle]);
        Fill(project, chip, events, notes);
        return new SoundImportResult(project, notes);
    }

    public static SoundImportResult FromMod(byte[] data, string chipId, string name = "mod")
    {
        ArgumentNullException.ThrowIfNull(data);
        var chip = SoundChips.ById(chipId) ?? throw new ArgumentException($"Unknown chip '{chipId}'.", nameof(chipId));
        var notes = new List<string>();
        var module = ParseMod(data, notes, out var events, out var initialSpeed, out var initialTempo);

        var project = NewProject(name, chip, initialTempo, initialSpeed, [], []);
        project.Instruments.Clear();
        for (var i = 0; i < module.Samples.Count; i++)
        {
            var sample = module.Samples[i];
            var instrument = new SoundInstrument { Name = sample.Name.Length > 0 ? sample.Name : $"Sample {i + 1}", Waveform = SoundWaveform.Pulse };
            if (chip.Id == "paula" && sample.Data.Length > 2)
            {
                var loopStart = Math.Min(sample.LoopStart, sample.Data.Length);
                var loopLength = sample.LoopLength > 2 ? Math.Min(sample.LoopLength, sample.Data.Length - loopStart) : 0;
                instrument.Paula = new PaulaInstrument
                {
                    Sample = sample.Data, LoopStart = loopStart, LoopLength = loopLength > 2 ? loopLength : 0,
                    Volume = Math.Clamp(sample.Volume, 0, 64), Finetune = Math.Clamp(sample.Finetune, -8, 7), BaseNote = 48,
                };
            }
            else
            {
                SoundInstrumentConversion.EnsureBlock(instrument, chip.Id);
            }

            project.Instruments.Add(instrument);
        }

        if (project.Instruments.Count == 0) { project.Instruments.Add(new SoundInstrument()); }
        notes.Insert(0, $"{module.Channels}-channel module, {module.PatternCount} patterns, {module.Samples.Count(s => s.Data.Length > 2)} samples.");
        if (chip.Id == "paula" && module.Channels <= 4)
        {
            CopyModPatterns(data, module, project);
        }
        else
        {
            Fill(project, chip, events, notes);
        }

        return new SoundImportResult(project, notes);
    }

    /// <summary>
    /// Paula plays a module as it is: its order, patterns, channels and effect commands are taken over unchanged (other
    /// chips get the notes re-allocated to their voices and lose the effects).
    /// </summary>
    private static void CopyModPatterns(byte[] data, ModModule module, SoundProject project)
    {
        var songLength = Math.Clamp((int)data[950], 1, 128);
        project.Patterns.Clear();
        project.Order.Clear();
        for (var i = 0; i < songLength; i++) { project.Order.Add(data[952 + i]); }
        var lastSample = new int[module.Channels];
        for (var p = 0; p < module.PatternCount; p++)
        {
            var pattern = SoundPattern.Create($"Pattern {p}", 64, project.ChannelCount);
            for (var row = 0; row < 64; row++)
            {
                for (var c = 0; c < module.Channels && c < pattern.Channels.Count; c++)
                {
                    var at = 1084 + (p * 64 + row) * module.Channels * 4 + c * 4;
                    var sample = (data[at] & 0xF0) | (data[at + 2] >> 4);
                    var period = ((data[at] & 0x0F) << 8) | data[at + 1];
                    var effect = data[at + 2] & 0x0F;
                    int param = data[at + 3];
                    var note = pattern.Channels[c][row];
                    if (sample > 0) { lastSample[c] = sample; }
                    if (period > 0)
                    {
                        var used = Math.Clamp(lastSample[c], 1, module.Samples.Count);
                        note.Pitch = Math.Clamp((int)Math.Round(48 + 12 * Math.Log2(428.0 / period)), 0, 127);
                        note.Instrument = used - 1;
                        note.Volume = (int)Math.Round(module.Samples[used - 1].Volume * 15 / 64.0);
                    }

                    if (effect == SoundFx.PatternBreak) { param = (param >> 4) * 10 + (param & 15); }     // stored as decimal digits
                    if (effect != 0 || param != 0) { note.Effect = effect; note.Param = param; }
                }
            }

            project.Patterns.Add(pattern);
        }
    }

    // ---- shared pipeline -------------------------------------------------------------------------------------------

    internal static SoundProject NewProject(string name, SoundChip chip, int tempo, int speed, string[] instrumentNames, SoundWaveform[] waveforms)
    {
        var project = new SoundProject
        {
            Name = string.IsNullOrWhiteSpace(name) ? "imported" : name,
            Tempo = Math.Clamp(tempo, 20, 400),
            Speed = Math.Clamp(speed, 0, 31),
            RowsPerBeat = 4,
            ChannelCount = VoicesFor(chip.Id),
            ChipId = chip.Id,
            LoopIndex = -1,
        };
        for (var i = 0; i < instrumentNames.Length; i++)
        {
            var instrument = new SoundInstrument { Name = instrumentNames[i], Waveform = waveforms[i], PulseWidth = waveforms[i] == SoundWaveform.Pulse ? 0.5 : 0.5 };
            SoundInstrumentConversion.EnsureBlock(instrument, chip.Id);
            project.Instruments.Add(instrument);
        }

        return project;
    }

    internal static void Fill(SoundProject project, SoundChip chip, List<NoteEvent> events, List<string> notes)
    {
        if (project.Instruments.Count == 0) { project.Instruments.Add(new SoundInstrument()); }
        var instrumentCount = project.Instruments.Count;
        events = events.Select(e => e with { Instrument = Math.Clamp(e.Instrument, 0, instrumentCount - 1) }).ToList();
        var truncated = events.RemoveAll(e => e.StartRow >= MaxRows);
        for (var i = 0; i < events.Count; i++)
        {
            if (events[i].EndRow > MaxRows) { events[i] = events[i] with { EndRow = MaxRows }; }
        }

        if (truncated > 0) { notes.Add($"The song is longer than {MaxRows} rows; {truncated} notes after that were cut."); }
        var allocation = SoundVoiceAllocator.Allocate(events, project.ChannelCount, chip);
        var totalRows = Math.Max(1, allocation.Placed.Count == 0 ? 1 : allocation.Placed.Max(p => p.EndRow));
        var patternCount = (totalRows + RowsPerPattern - 1) / RowsPerPattern;
        project.Patterns.Clear();
        project.Order.Clear();
        for (var p = 0; p < patternCount; p++)
        {
            project.Patterns.Add(SoundPattern.Create($"Pattern {p}", RowsPerPattern, project.ChannelCount));
            project.Order.Add(p);
        }

        SoundNote Cell(int voice, int row) => project.Patterns[row / RowsPerPattern].Channels[voice][row % RowsPerPattern];
        foreach (var placed in allocation.Placed)
        {
            var cell = Cell(placed.Voice, placed.StartRow);
            cell.Pitch = placed.Pitch;
            cell.Instrument = placed.Instrument;
            cell.Volume = Math.Clamp((int)Math.Round(placed.Volume * 15 / 127.0), 1, 15);
        }

        foreach (var placed in allocation.Placed)
        {
            if (placed.EndRow < patternCount * RowsPerPattern && Cell(placed.Voice, placed.EndRow) is { Pitch: SoundNote.Empty } off)
            {
                off.Pitch = SoundNote.Off;
            }
        }

        notes.Add($"{allocation.Placed.Count} notes placed on {project.ChannelCount} {chip.Name} voice(s) in {totalRows} rows ({patternCount} patterns).");
        if (allocation.Dropped > 0) { notes.Add($"{allocation.Dropped} notes were dropped because more notes sounded at once than the chip has voices (lowest priority first)."); }
        if (allocation.Cut > 0) { notes.Add($"{allocation.Cut} sounding notes were cut short by a higher-priority note."); }
        if (allocation.Transposed > 0) { notes.Add($"{allocation.Transposed} notes were moved by whole octaves into the chip's range ({chip.LowestMidi}..{chip.HighestMidi})."); }
    }

    // ---- MIDI ---------------------------------------------------------------------------------------------------

    private sealed record MidiNote(int Track, int Channel, int Pitch, int Velocity, long StartTick, long EndTick);

    private sealed record TempoChange(long Tick, int Microseconds);

    private sealed record MidiData(int Division, List<TempoChange> TempoMap, List<MidiNote> Notes, int DrumNotes);

    private static double SecondsAt(MidiData midi, long tick)
    {
        double seconds = 0;
        long last = 0;
        var micros = midi.TempoMap[0].Microseconds;
        foreach (var change in midi.TempoMap.Skip(1))
        {
            if (change.Tick >= tick) { break; }
            seconds += (change.Tick - last) * micros / 1e6 / midi.Division;
            last = change.Tick;
            micros = change.Microseconds;
        }

        return seconds + (tick - last) * micros / 1e6 / midi.Division;
    }

    private static MidiData ParseMidi(byte[] data, List<string> notes)
    {
        if (data.Length < 14 || data[0] != 'M' || data[1] != 'T' || data[2] != 'h' || data[3] != 'd') { throw new InvalidDataException("Not a Standard MIDI File (no MThd header)."); }
        var headerLength = ReadInt(data, 4);
        if (headerLength < 6 || 8 + headerLength > data.Length) { throw new InvalidDataException("The MIDI header is truncated."); }
        var format = (data[8] << 8) | data[9];
        var trackCount = (data[10] << 8) | data[11];
        var division = (data[12] << 8) | data[13];
        if (format > 1) { throw new InvalidDataException($"MIDI format {format} (independent sequences) is not supported; use format 0 or 1."); }
        if ((division & 0x8000) != 0 || division == 0) { throw new InvalidDataException("SMPTE time division is not supported; use a ticks-per-quarter-note file."); }

        var tempoMap = new List<TempoChange>();
        var found = new List<MidiNote>();
        var drums = 0;
        var position = 8 + headerLength;
        var track = 0;
        while (position + 8 <= data.Length && track < trackCount)
        {
            var length = ReadInt(data, position + 4);
            var isTrack = data[position] == 'M' && data[position + 1] == 'T' && data[position + 2] == 'r' && data[position + 3] == 'k';
            var bodyStart = position + 8;
            if (length < 0 || bodyStart + length > data.Length) { length = data.Length - bodyStart; }
            if (isTrack)
            {
                ParseTrack(data, bodyStart, bodyStart + length, track, tempoMap, found, ref drums);
                track++;
            }

            position = bodyStart + length;
        }

        if (found.Count == 0) { throw new InvalidDataException("The MIDI file contains no notes."); }
        tempoMap.Sort((a, b) => a.Tick.CompareTo(b.Tick));
        if (tempoMap.Count == 0 || tempoMap[0].Tick > 0) { tempoMap.Insert(0, new TempoChange(0, tempoMap.Count == 0 ? 500_000 : tempoMap[0].Microseconds)); }
        notes.Add($"MIDI format {format}, {track} track(s), {division} ticks per quarter note, {found.Count + drums} notes.");
        return new MidiData(division, tempoMap, found, drums);
    }

    private static void ParseTrack(byte[] data, int start, int end, int track, List<TempoChange> tempoMap, List<MidiNote> found, ref int drums)
    {
        var position = start;
        var drumCount = 0;
        long tick = 0;
        var status = 0;
        var open = new Dictionary<(int Channel, int Pitch), Queue<(long Tick, int Velocity)>>();
        while (position < end)
        {
            tick += ReadVariable(data, ref position, end);
            if (position >= end) { break; }
            var first = data[position];
            if (first == 0xFF)
            {
                if (position + 1 >= end) { break; }
                var type = data[position + 1];
                position += 2;
                var length = (int)ReadVariable(data, ref position, end);
                if (position + length > end) { break; }
                if (type == 0x51 && length == 3) { tempoMap.Add(new TempoChange(tick, (data[position] << 16) | (data[position + 1] << 8) | data[position + 2])); }
                position += length;
                if (type == 0x2F) { break; }
                continue;
            }

            if (first == 0xF0 || first == 0xF7)
            {
                position++;
                var length = (int)ReadVariable(data, ref position, end);
                position += length;
                continue;
            }

            if ((first & 0x80) != 0) { status = first; position++; }
            else if (status == 0) { throw new InvalidDataException("MIDI data starts with a data byte (no running status)."); }
            var kind = status & 0xF0;
            var channel = status & 0x0F;
            var dataBytes = kind is 0xC0 or 0xD0 ? 1 : 2;
            if (position + dataBytes > end) { break; }
            var a = data[position];
            var b = dataBytes == 2 ? data[position + 1] : 0;
            position += dataBytes;
            if (kind == 0x90 && b > 0)
            {
                if (!open.TryGetValue((channel, a), out var queue)) { open[(channel, a)] = queue = new Queue<(long, int)>(); }
                queue.Enqueue((tick, b));
            }
            else if (kind == 0x80 || (kind == 0x90 && b == 0))
            {
                if (open.TryGetValue((channel, a), out var queue) && queue.Count > 0)
                {
                    var (startTick, velocity) = queue.Dequeue();
                    Add(startTick, tick, channel, a, velocity);
                }
            }
        }

        foreach (var ((channel, pitch), queue) in open)
        {
            while (queue.Count > 0)
            {
                var (startTick, velocity) = queue.Dequeue();
                Add(startTick, tick, channel, pitch, velocity);
            }
        }

        drums += drumCount;
        return;

        void Add(long startTick, long endTick, int channel, int pitch, int velocity)
        {
            if (channel == 9) { drumCount++; return; }
            found.Add(new MidiNote(track, channel, pitch, velocity, startTick, Math.Max(endTick, startTick + 1)));
        }
    }

    private static int ReadInt(byte[] data, int at) => (data[at] << 24) | (data[at + 1] << 16) | (data[at + 2] << 8) | data[at + 3];

    private static long ReadVariable(byte[] data, ref int position, int end)
    {
        long value = 0;
        for (var i = 0; i < 4 && position < end; i++)
        {
            var b = data[position++];
            value = (value << 7) | (uint)(b & 0x7F);
            if ((b & 0x80) == 0) { break; }
        }

        return value;
    }

    // ---- MOD ----------------------------------------------------------------------------------------------------

    private sealed record ModSample(string Name, byte[] Data, int Finetune, int Volume, int LoopStart, int LoopLength);

    private sealed record ModModule(int Channels, int PatternCount, List<ModSample> Samples);

    private static ModModule ParseMod(byte[] data, List<string> notes, out List<NoteEvent> events, out int initialSpeed, out int initialTempo)
    {
        if (data.Length < 1084) { throw new InvalidDataException("Not a ProTracker module (file is shorter than the 1084-byte header)."); }
        var signature = Encoding.ASCII.GetString(data, 1080, 4);
        var channels = signature switch
        {
            "M.K." or "M!K!" or "FLT4" or "4CHN" => 4,
            "6CHN" => 6,
            "8CHN" or "FLT8" or "OCTA" or "CD81" => 8,
            _ when signature.EndsWith("CH", StringComparison.Ordinal) && int.TryParse(signature[..2], out var n) && n is >= 1 and <= 32 => n,
            _ => throw new InvalidDataException($"Unknown module signature '{signature}'; only ProTracker-style modules (M.K., 4CHN, 6CHN, 8CHN, FLT4...) are supported."),
        };

        var songLength = Math.Clamp((int)data[950], 1, 128);
        var order = data.AsSpan(952, 128).ToArray();
        var patternCount = order.Max() + 1;
        var patternBytes = 64 * channels * 4;
        var sampleStart = 1084 + patternCount * patternBytes;
        if (data.Length < sampleStart) { throw new InvalidDataException("The module is truncated (pattern data ends early)."); }

        var samples = new List<ModSample>();
        var cursor = sampleStart;
        for (var s = 0; s < 31; s++)
        {
            var header = 20 + s * 30;
            var name = Encoding.ASCII.GetString(data, header, 22).TrimEnd('\0', ' ');
            var lengthBytes = ((data[header + 22] << 8) | data[header + 23]) * 2;
            var finetune = data[header + 24] & 0x0F;
            if (finetune > 7) { finetune -= 16; }
            var volume = Math.Min((int)data[header + 25], 64);
            var loopStart = ((data[header + 26] << 8) | data[header + 27]) * 2;
            var loopLength = ((data[header + 28] << 8) | data[header + 29]) * 2;
            var available = Math.Max(0, Math.Min(lengthBytes, data.Length - cursor));
            samples.Add(new ModSample(name, data.AsSpan(cursor, available).ToArray(), finetune, volume, loopStart, loopLength));
            cursor += lengthBytes;
        }

        events = [];
        initialSpeed = 6;
        initialTempo = 125;
        var speedSeen = false;
        var open = new NoteEvent?[channels];
        var lastSample = new int[channels];
        var lastVolume = new int[channels];
        var ignoredJumps = 0;
        var row = 0;
        var startRow = 0;
        for (var position = 0; position < songLength && row < MaxRows; position++)
        {
            var patternOffset = 1084 + order[position] * patternBytes;
            var nextStart = 0;
            var jumped = false;
            for (var r = startRow; r < 64 && row < MaxRows; r++, row++)
            {
                for (var c = 0; c < channels; c++)
                {
                    var at = patternOffset + (r * channels + c) * 4;
                    var sample = (data[at] & 0xF0) | (data[at + 2] >> 4);
                    var period = ((data[at] & 0x0F) << 8) | data[at + 1];
                    var effect = data[at + 2] & 0x0F;
                    var param = data[at + 3];
                    if (period > 0)
                    {
                        Close(open, c, row, events);
                        if (sample > 0) { lastSample[c] = sample; lastVolume[c] = samples[Math.Min(sample, 31) - 1].Volume; }
                        var volume = effect == 0x0C ? Math.Min((int)param, 64) : lastVolume[c];
                        var pitch = Math.Clamp((int)Math.Round(48 + 12 * Math.Log2(428.0 / period)), 0, 127);
                        if (volume > 0)
                        {
                            open[c] = new NoteEvent(row, row + 1, pitch, Math.Clamp(volume * 127 / 64, 1, 127), Math.Max(0, lastSample[c] - 1), c, 0);
                        }
                    }
                    else if (sample > 0) { lastSample[c] = sample; lastVolume[c] = samples[Math.Min(sample, 31) - 1].Volume; }

                    if (effect == 0x0C && period == 0 && param == 0) { Close(open, c, row, events); }
                    if (effect == 0x0E && (param >> 4) == 0x0C) { Close(open, c, row + (param & 0x0F), events); }
                    if (effect == 0x0D) { jumped = true; nextStart = Math.Min(63, (param >> 4) * 10 + (param & 0x0F)); }
                    if (effect == 0x0B) { ignoredJumps++; }
                    if (effect == 0x0F && param > 0 && !speedSeen)
                    {
                        speedSeen = true;
                        if (param < 32) { initialSpeed = param; } else { initialTempo = param; }
                    }
                }

                if (jumped) { row++; break; }
            }

            startRow = jumped ? nextStart : 0;
        }

        for (var c = 0; c < channels; c++) { Close(open, c, row, events); }
        if (ignoredJumps > 0) { notes.Add($"{ignoredJumps} position-jump commands (Bxx) were ignored; the song plays once through the order list."); }
        notes.Add("Only the first speed/tempo command (Fxx) is used; other effects (slides, vibrato, arpeggio) are not imported.");
        if (events.Count == 0) { throw new InvalidDataException("The module contains no notes."); }
        return new ModModule(channels, patternCount, samples);

        static void Close(NoteEvent?[] open, int channel, int endRow, List<NoteEvent> events)
        {
            if (open[channel] is { } note)
            {
                events.Add(note with { EndRow = Math.Max(note.StartRow + 1, endRow) });
                open[channel] = null;
            }
        }
    }
}

/// <summary>A note reduced to rows, before it is given a voice.</summary>
public sealed record NoteEvent(int StartRow, int EndRow, int Pitch, int Volume, int Instrument, int Source, int Voice);

/// <summary>Distributes timed notes over a chip's voices and drops the lowest-priority notes when it runs out.</summary>
public static class SoundVoiceAllocator
{
    public sealed record Result(List<NoteEvent> Placed, int Dropped, int Cut, int Transposed);

    /// <summary>
    /// Priority: loudness, plus a bonus for high notes (the melody) and for long notes. A new note takes a free voice
    /// (preferring the voice its source used), otherwise it steals the voice of the lowest-priority sounding note if its own
    /// priority is higher, otherwise it is dropped.
    /// </summary>
    public static int Priority(NoteEvent note) => note.Volume + note.Pitch / 4 + Math.Min(note.EndRow - note.StartRow, 16);

    public static Result Allocate(IEnumerable<NoteEvent> events, int voices, SoundChip chip)
    {
        var transposed = 0;
        var ordered = events
            .Select(e =>
            {
                var pitch = e.Pitch;
                while (pitch < chip.LowestMidi && pitch + 12 <= 127) { pitch += 12; }
                while (pitch > chip.HighestMidi && pitch - 12 >= 0) { pitch -= 12; }
                if (pitch != e.Pitch) { transposed++; }
                return e with { Pitch = pitch };
            })
            .OrderBy(e => e.StartRow).ThenByDescending(Priority).ThenBy(e => e.Source)
            .ToList();
        var slots = new NoteEvent?[voices];
        var placed = new List<NoteEvent>();
        var dropped = 0;
        var cut = 0;
        foreach (var note in ordered)
        {
            var voice = -1;
            var preferred = note.Source % voices;
            if (IsFree(slots[preferred], note.StartRow)) { voice = preferred; }
            else
            {
                for (var v = 0; v < voices && voice < 0; v++) { if (IsFree(slots[v], note.StartRow)) { voice = v; } }
            }

            if (voice < 0)
            {
                var victim = 0;
                for (var v = 1; v < voices; v++) { if (Priority(slots[v]!) < Priority(slots[victim]!)) { victim = v; } }
                if (Priority(slots[victim]!) >= Priority(note)) { dropped++; continue; }
                var old = slots[victim]!;
                placed.Remove(old);
                if (note.StartRow > old.StartRow)
                {
                    placed.Add(old with { EndRow = note.StartRow });
                    cut++;
                }
                else { dropped++; }

                voice = victim;
            }

            var assigned = note with { Voice = voice };
            slots[voice] = assigned;
            placed.Add(assigned);
        }

        return new Result(placed, dropped, cut, transposed);

        static bool IsFree(NoteEvent? slot, int row) => slot is null || slot.EndRow <= row;
    }
}

/// <summary>An original eight-bar test tune (A minor, Am F C G Am F G Am) for the Sound tab, reduced to each chip's voices.</summary>
public static class SoundDefaultTunes
{
    private static readonly int[][] Melody =
    [
        [69, 72, 76, 72, 74, 72, 69, 0],
        [72, 76, 79, 76, 72, 69, 72, 0],
        [76, 79, 76, 72, 74, 76, 72, 0],
        [74, 79, 81, 79, 76, 74, 71, 0],
        [69, 72, 76, 81, 79, 76, 72, 69],
        [72, 77, 81, 77, 76, 72, 69, 0],
        [74, 71, 74, 79, 78, 74, 71, 0],
        [69, 0, 0, 0, 0, 0, 0, 0],
    ];

    private static readonly int[][] Chords = [[57, 60, 64], [53, 57, 60], [55, 60, 64], [55, 59, 62], [57, 60, 64], [53, 57, 60], [55, 59, 62], [57, 60, 64]];
    private static readonly int[] Bass = [45, 41, 48, 43, 45, 41, 43, 45];

    /// <summary>The default chip of a platform, or <paramref name="chipId"/> when given.</summary>
    public static SoundImportResult ForPlatform(string platformId) => Create(SoundImporter.DefaultChipFor(platformId));

    public static SoundImportResult Create(string chipId)
    {
        var chip = SoundChips.ById(chipId) ?? throw new ArgumentException($"Unknown chip '{chipId}'.", nameof(chipId));
        var events = new List<NoteEvent>();
        for (var bar = 0; bar < 8; bar++)
        {
            var row = bar * 16;
            var last = bar == 7;
            for (var step = 0; step < 8; step++)
            {
                var pitch = Melody[bar][step];
                if (pitch > 0) { events.Add(new NoteEvent(row + step * 2, row + step * 2 + (last ? 16 : 2), pitch, 100, 0, 0, 0)); }
                if (!last || step == 0) { events.Add(new NoteEvent(row + step * 2, row + step * 2 + (last ? 16 : 2), Chords[bar][step % 3], 70, 2, 1, 0)); }
            }

            events.Add(new NoteEvent(row, row + (last ? 16 : 6), Bass[bar], 90, 1, 2, 0));
            if (!last) { events.Add(new NoteEvent(row + 8, row + 14, Bass[bar], 90, 1, 2, 0)); }
        }

        var notes = new List<string> { "Original test tune: melody, arpeggio and bass; extra voices are dropped by priority on chips with fewer voices." };
        var project = SoundImporter.NewProject("test-tune", chip, 120, 0, ["Lead", "Bass", "Arpeggio"], [SoundWaveform.Pulse, SoundWaveform.Triangle, SoundWaveform.Saw]);
        project.LoopIndex = 0;
        SoundImporter.Fill(project, chip, events, notes);
        return new SoundImportResult(project, notes);
    }
}
