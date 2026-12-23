namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Builds a fuller arrangement around the lead of a song (track 1): bass, broken-chord pad, echo, percussion and further
/// layers, one track per voice of the voice budget. Everything is derived from the lead's own notes (the scale it uses and
/// the chord tones of every half bar), so the result is original to the tune and in its key; there is no stored third-party
/// melody. Track levels follow the balance model: the lead is the loudest, supporting tracks sit lower.
/// </summary>
public static class MusicArranger
{
    /// <summary>The supporting roles in the order tracks 2.. are added.</summary>
    public enum Role { Bass, Arpeggio, Echo, Percussion, Counter, PadRoot, PadThird, PadFifth, BassOctave, Arpeggio2, EchoHigh, HiHat, PadSeventh, Sub, Shimmer, LeadOctave, ArpeggioLow }

    /// <summary>Largest number of tracks the arranger writes (the lead plus its supporting roles).</summary>
    public static int MaxTracks => 1 + Enum.GetValues<Role>().Length;

    public static Role RoleOf(int track) => (Role)(track - 1);

    /// <summary>
    /// Adds tracks until the song has <paramref name="tracks"/> (capped at <see cref="MaxTracks"/>); the existing lead and any
    /// track that already has notes are kept. Returns the number of tracks added.
    /// </summary>
    public static int Arrange(SoundProject project, int tracks)
    {
        tracks = Math.Clamp(tracks, 1, Math.Min(SoundProject.MaxChannels, MaxTracks));
        var before = project.ChannelCount;
        if (tracks <= before) { return 0; }
        var scale = Scale(project);
        var rowsPerBeat = Math.Max(1, project.RowsPerBeat);
        var instruments = EnsureInstruments(project);
        foreach (var pattern in project.Patterns)
        {
            for (var c = pattern.Channels.Count; c < tracks; c++)
            {
                pattern.Channels.Add(Enumerable.Range(0, pattern.Rows).Select(_ => new SoundNote()).ToList());
            }
        }

        project.ChannelCount = tracks;
        foreach (var index in project.Order.Distinct())
        {
            var pattern = project.Patterns[index];
            for (var c = Math.Max(1, before); c < tracks; c++)
            {
                Fill(pattern, c, RoleOf(c), scale, rowsPerBeat, instruments);
            }
        }

        return tracks - before;
    }

    /// <summary>Pitch classes of the lead, most used first, at most seven: the scale the supporting tracks stay inside.</summary>
    public static IReadOnlyList<int> Scale(SoundProject project)
    {
        var counts = new int[12];
        foreach (var index in project.Order.Distinct())
        {
            foreach (var note in project.Patterns[index].Channels[0])
            {
                if (note.Pitch >= 0) { counts[note.Pitch % 12]++; }
            }
        }

        return [.. Enumerable.Range(0, 12).Where(pc => counts[pc] > 0).OrderByDescending(pc => counts[pc]).Take(7).OrderBy(pc => pc)];
    }

    private sealed record Instruments(int Bass, int Pad, int Percussion, int Echo, int Hat);

    private static Instruments EnsureInstruments(SoundProject project)
    {
        int Add(string name, SoundWaveform wave, int decay, int sustain, int release, double width)
        {
            var existing = project.Instruments.FindIndex(i => i.Name == name);
            if (existing >= 0) { return existing; }
            project.Instruments.Add(new SoundInstrument { Name = name, Waveform = wave, AttackMs = 3, DecayMs = decay, Sustain = sustain, ReleaseMs = release, PulseWidth = width });
            return project.Instruments.Count - 1;
        }

        return new Instruments(
            Add("Bass", SoundWaveform.Triangle, 140, 9, 60, 0.5),
            Add("Pad", SoundWaveform.Pulse, 90, 7, 70, 0.30),
            Add("Kick", SoundWaveform.Noise, 55, 0, 25, 0.5),
            Add("Echo", SoundWaveform.Triangle, 110, 6, 80, 0.5),
            Add("Hat", SoundWaveform.Noise, 25, 0, 10, 0.5));
    }

    /// <summary>The note a half bar is built on: the pitch class sounding longest in the lead during the rows.</summary>
    private static int? Root(SoundPattern pattern, int from, int to)
    {
        var lead = pattern.Channels[0];
        var weight = new int[12];
        var current = SoundNote.Empty;
        for (var r = 0; r < Math.Min(to, pattern.Rows); r++)
        {
            if (lead[r].Pitch >= 0) { current = lead[r].Pitch; }
            else if (lead[r].Pitch == SoundNote.Off) { current = SoundNote.Empty; }
            if (r >= from && current >= 0) { weight[current % 12]++; }
        }

        var best = Enumerable.Range(0, 12).OrderByDescending(pc => weight[pc]).First();
        return weight[best] > 0 ? best : null;
    }

    /// <summary>The pitch class <paramref name="steps"/> scale degrees above <paramref name="pc"/> (a third is 2 steps, a fifth 4).</summary>
    private static int Degree(IReadOnlyList<int> scale, int pc, int steps)
    {
        if (scale.Count == 0) { return pc; }
        var at = scale.ToList().IndexOf(pc);
        if (at < 0) { return pc; }
        return scale[(at + steps % scale.Count + scale.Count) % scale.Count];
    }

    private static int Above(int pc, int floor) { var n = floor - floor % 12 + pc; while (n < floor) { n += 12; } return n; }

    private static void Put(SoundPattern pattern, int channel, int row, int pitch, int instrument, int volume, int length)
    {
        if (row >= pattern.Rows) { return; }
        pattern.Channels[channel][row] = new SoundNote { Pitch = Math.Clamp(pitch, 36, 83), Instrument = instrument, Volume = volume };
        if (length >= 2 && row + length - 1 < pattern.Rows) { pattern.Channels[channel][row + length - 1] = new SoundNote { Pitch = SoundNote.Off }; }
    }

    private static void Fill(SoundPattern pattern, int channel, Role role, IReadOnlyList<int> scale, int beat, Instruments ins)
    {
        var half = 2 * beat;
        for (var from = 0; from < pattern.Rows; from += half)
        {
            if (Root(pattern, from, from + half) is not { } root) { continue; }
            var third = Degree(scale, root, 2);
            var fifth = Degree(scale, root, 4);
            switch (role)
            {
                case Role.Bass:
                    for (var b = 0; b < 2 && from + b * beat < pattern.Rows; b++)
                    {
                        Put(pattern, channel, from + b * beat, Above(b == 0 ? root : fifth, 36), ins.Bass, 12, beat - 1);
                    }
                    break;
                case Role.BassOctave:
                    Put(pattern, channel, from, Above(root, 48), ins.Bass, 8, half - 1);
                    break;
                case Role.Sub:
                    Put(pattern, channel, from, Above(root, 36), ins.Bass, 7, half - 1);
                    break;
                case Role.Arpeggio:
                case Role.Arpeggio2:
                case Role.ArpeggioLow:
                {
                    var tones = new[] { third, fifth, root, fifth };
                    var offset = role == Role.Arpeggio2 ? 1 : 0;
                    var floor = role == Role.ArpeggioLow ? 48 : role == Role.Arpeggio2 ? 72 - 12 : 60;
                    for (var step = 0; step < half / 2; step++)
                    {
                        Put(pattern, channel, from + step * 2 + offset, Above(tones[step % 4], floor), ins.Pad, role == Role.Arpeggio ? 8 : 6, 2);
                    }
                    break;
                }
                case Role.PadRoot: Put(pattern, channel, from, Above(root, 60), ins.Pad, 6, half - 1); break;
                case Role.PadThird: Put(pattern, channel, from, Above(third, 60), ins.Pad, 6, half - 1); break;
                case Role.PadFifth: Put(pattern, channel, from, Above(fifth, 60), ins.Pad, 6, half - 1); break;
                case Role.PadSeventh: Put(pattern, channel, from, Above(Degree(scale, root, 6), 60), ins.Pad, 5, half - 1); break;
                case Role.Counter:
                    Put(pattern, channel, from, Above(third, 67), ins.Echo, 7, half - 1);
                    break;
                case Role.Shimmer:
                    Put(pattern, channel, from + beat, Above(fifth, 72), ins.Echo, 4, beat - 1);
                    break;
                case Role.Percussion:
                    for (var b = 0; b < 2 && from + b * beat < pattern.Rows; b++)
                    {
                        Put(pattern, channel, from + b * beat, b == 0 ? 36 : 48, ins.Percussion, b == 0 ? 12 : 8, 1);
                    }
                    break;
                case Role.HiHat:
                    for (var step = 0; step < half; step += 2)
                    {
                        Put(pattern, channel, from + step + 1, 72, ins.Hat, 5, 1);
                    }
                    break;
            }
        }

        // Echo / octave lead: the lead's own notes again, later or an octave away, quieter.
        if (role is Role.Echo or Role.EchoHigh or Role.LeadOctave)
        {
            var delay = role == Role.Echo ? 2 : role == Role.EchoHigh ? 4 : 0;
            var shift = role == Role.Echo ? -12 : 12;
            var lead = pattern.Channels[0];
            for (var r = 0; r + delay < pattern.Rows; r++)
            {
                var note = lead[r];
                if (note.Pitch == SoundNote.Empty) { continue; }
                pattern.Channels[channel][r + delay] = new SoundNote
                {
                    Pitch = note.Pitch >= 0 ? Math.Clamp(note.Pitch + shift, 36, 83) : note.Pitch,
                    Instrument = ins.Echo,
                    Volume = role == Role.LeadOctave ? 6 : 5,
                };
            }
        }
    }
}
