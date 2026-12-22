namespace ClassicMacIde.Core.Sound;

/// <summary>Editing operations of the Music designer on a pattern; ranges are inclusive and clamped to the pattern.</summary>
public static class SoundPatternOps
{
    /// <summary>Empties one cell.</summary>
    public static void ClearNote(SoundNote note)
    {
        note.Pitch = SoundNote.Empty;
        note.Instrument = 0;
        note.Volume = 15;
        note.Effect = SoundFx.None;
        note.Param = 0;
    }

    /// <summary>Empties a range of cells and returns how many were cleared.</summary>
    public static int Clear(SoundPattern pattern, int row1, int row2, int channel1, int channel2) =>
        ForRange(pattern, row1, row2, channel1, channel2, ClearNote);

    /// <summary>Moves every note of the range by <paramref name="semitones"/> (clamped to MIDI 0..127); returns the notes moved.</summary>
    public static int Transpose(SoundPattern pattern, int row1, int row2, int channel1, int channel2, int semitones)
    {
        var moved = 0;
        ForRange(pattern, row1, row2, channel1, channel2, note =>
        {
            if (note.Pitch >= 0)
            {
                note.Pitch = Math.Clamp(note.Pitch + semitones, 0, 127);
                moved++;
            }
        });
        return moved;
    }

    /// <summary>
    /// Fades the volume of the notes between the first and the last note of each channel in the range linearly from the
    /// first note's volume to the last one's. Returns the notes changed.
    /// </summary>
    public static int InterpolateVolume(SoundPattern pattern, int row1, int row2, int channel1, int channel2)
    {
        var changed = 0;
        (row1, row2) = (Math.Max(0, Math.Min(row1, row2)), Math.Min(pattern.Rows - 1, Math.Max(row1, row2)));
        (channel1, channel2) = (Math.Max(0, Math.Min(channel1, channel2)), Math.Min(pattern.Channels.Count - 1, Math.Max(channel1, channel2)));
        for (var c = channel1; c <= channel2; c++)
        {
            var notes = Enumerable.Range(row1, row2 - row1 + 1).Where(r => pattern.Channels[c][r].Pitch >= 0).ToArray();
            if (notes.Length < 3)
            {
                continue;
            }

            var first = pattern.Channels[c][notes[0]].Volume;
            var last = pattern.Channels[c][notes[^1]].Volume;
            for (var i = 1; i < notes.Length - 1; i++)
            {
                var volume = (int)Math.Round(first + (last - first) * (notes[i] - notes[0]) / (double)(notes[^1] - notes[0]));
                pattern.Channels[c][notes[i]].Volume = Math.Clamp(volume, 0, 15);
                changed++;
            }
        }

        return changed;
    }

    /// <summary>Inserts an empty row before <paramref name="row"/> in every channel; the last row falls off.</summary>
    public static void InsertRow(SoundPattern pattern, int row)
    {
        row = Math.Clamp(row, 0, pattern.Rows - 1);
        foreach (var channel in pattern.Channels)
        {
            channel.Insert(row, new SoundNote());
            channel.RemoveAt(channel.Count - 1);
        }
    }

    /// <summary>Deletes <paramref name="row"/> in every channel; the rows below move up and an empty row ends the pattern.</summary>
    public static void DeleteRow(SoundPattern pattern, int row)
    {
        row = Math.Clamp(row, 0, pattern.Rows - 1);
        foreach (var channel in pattern.Channels)
        {
            channel.RemoveAt(row);
            channel.Add(new SoundNote());
        }
    }

    /// <summary>Changes the length of the pattern (1..64 rows, as the tracker offers); returns false when out of range.</summary>
    public static bool Resize(SoundPattern pattern, int rows)
    {
        if (rows is < 1 or > 64)
        {
            return false;
        }

        foreach (var channel in pattern.Channels)
        {
            while (channel.Count > rows) { channel.RemoveAt(channel.Count - 1); }
            while (channel.Count < rows) { channel.Add(new SoundNote()); }
        }

        pattern.Rows = rows;
        return true;
    }

    private static int ForRange(SoundPattern pattern, int row1, int row2, int channel1, int channel2, Action<SoundNote> action)
    {
        var count = 0;
        var r1 = Math.Max(0, Math.Min(row1, row2));
        var r2 = Math.Min(pattern.Rows - 1, Math.Max(row1, row2));
        var c1 = Math.Max(0, Math.Min(channel1, channel2));
        var c2 = Math.Min(pattern.Channels.Count - 1, Math.Max(channel1, channel2));
        for (var c = c1; c <= c2; c++)
        {
            for (var r = r1; r <= r2; r++)
            {
                action(pattern.Channels[c][r]);
                count++;
            }
        }

        return count;
    }
}
