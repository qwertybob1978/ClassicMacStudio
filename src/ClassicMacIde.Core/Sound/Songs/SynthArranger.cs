using System.Globalization;

namespace ClassicMacIde.Core.Sound.Songs;

/// <summary>
/// Writes a <see cref="SynthSong"/> as musical parts (lead, counter melody, bass, drums, arpeggio, pads, blips ...) and
/// maps them onto the voices of a machine. Small machines do not lose channels from the end: parts are combined (drums
/// with bass, counter melody in the gaps of the lead, chords as fast SID arpeggios), so melody, bass and rhythm stay.
/// </summary>
public static class SynthArranger
{
    private const int BarRows = 16;
    private const int PatternRows = 64;
    private static readonly string[] NoteNames = ["c", "c#", "d", "d#", "e", "f", "f#", "g", "g#", "a", "a#", "b"];

    /// <summary>One note of a part: where it starts and how long it sounds, in rows.</summary>
    private sealed record Ev(int Row, int Len, int Pitch, string Ins, int Volume, int Fx = -1, int Param = 0);

    private sealed record Chord(int Root, int[] Tones)
    {
        /// <summary>The SID / ProTracker arpeggio parameter that sounds the chord on one voice.</summary>
        public int Arpeggio => (Tones[1] << 4) | Tones[2];
    }

    private enum Part { Lead, Counter, Harmony, Echo, Bass, Sub, Kick, Snare, Hat, Arp, Arp2, Blip, Pad1, Pad2, Pad3, PadChord, Octave, Bell, Riser }

    private sealed class Score
    {
        public readonly Dictionary<Part, List<Ev>> Parts = Enum.GetValues<Part>().ToDictionary(p => p, _ => new List<Ev>());
        public readonly Dictionary<int, int> Cutoff = [];
        public int Rows;
        public int LoopRow;
        public void Add(Part part, Ev ev) => Parts[part].Add(ev);
    }

    // ------------------------------------------------------------------ text

    internal static int Midi(string note)
    {
        var name = note[..^1].ToLowerInvariant();
        var pc = name.Length == 2 && name[1] == 'b' ? (Array.IndexOf(NoteNames, name[..1]) + 11) % 12 : Array.IndexOf(NoteNames, name);
        if (pc < 0) { throw new FormatException("Unknown note " + note); }
        var midi = (note[^1] - '0' + 1) * 12 + pc;
        // cb and fb wrap into the previous pitch class; the octave written stays the one meant.
        return midi;
    }

    /// <summary>The bars of a melody, each as (row in the bar, length, pitch); -1 is a tie.</summary>
    internal static List<List<(int Row, int Len, int Pitch)>> Bars(string melody)
    {
        var bars = new List<List<(int, int, int)>>();
        foreach (var bar in melody.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var notes = new List<(int, int, int)>();
            var row = 0;
            foreach (var token in bar.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split(':');
                var length = int.Parse(parts[1], CultureInfo.InvariantCulture);
                if (parts[0] == "+") { notes.Add((row, length, -1)); }
                else if (parts[0] != "-") { notes.Add((row, length, Midi(parts[0]))); }
                row += length;
            }

            if (row != BarRows) { throw new FormatException($"A bar has {row} sixteenths, not 16: {bar}"); }
            bars.Add(notes);
        }

        return bars;
    }

    private static Chord ParseChord(string text)
    {
        var at = text.Length > 1 && text[1] is '#' or 'b' ? 2 : 1;
        var root = Midi(text[..at] + "0") % 12;
        int[] tones = text[at..] switch
        {
            "" => [0, 4, 7],
            "m" => [0, 3, 7],
            "7" => [0, 4, 10],
            "m7" => [0, 3, 10],
            "maj7" => [0, 4, 11],
            "sus2" => [0, 2, 7],
            "sus4" => [0, 5, 7],
            "add9" => [0, 4, 14],
            "madd9" => [0, 3, 14],
            "dim" => [0, 3, 6],
            var other => throw new FormatException("Unknown chord quality " + other),
        };
        return new Chord(root, tones);
    }

    /// <summary>The chord of every row of a section.</summary>
    private static Chord[] ChordRows(SynthSection section)
    {
        var bars = section.Chords.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rows = new Chord[section.Bars * BarRows];
        for (var bar = 0; bar < section.Bars; bar++)
        {
            var parts = bars[bar % bars.Length].Split(',');
            for (var i = 0; i < BarRows; i++) { rows[bar * BarRows + i] = ParseChord(parts[i * parts.Length / BarRows]); }
        }

        return rows;
    }

    /// <summary>The pitch of pitch class <paramref name="pc"/> at or above <paramref name="floor"/>.</summary>
    private static int Above(int pc, int floor) => floor + ((pc - floor) % 12 + 12) % 12;

    private static int ChordTone(Chord chord, int index, int floor)
    {
        var tone = chord.Tones[index % 3] + 12 * (index / 3);
        return Above(chord.Root, floor) + tone;
    }

    /// <summary>A third below the melody inside the scale, or the nearest chord tone below on the beat.</summary>
    private static int HarmonyBelow(SynthSong song, Chord chord, int pitch, bool onBeat)
    {
        if (onBeat)
        {
            for (var p = pitch - 3; p >= pitch - 9; p--)
            {
                if (chord.Tones.Any(t => (chord.Root + t) % 12 == p % 12)) { return p; }
            }
        }

        var steps = 0;
        for (var p = pitch - 1; p > pitch - 12; p--)
        {
            if (song.Scale.Contains(p % 12) && ++steps == 2) { return p; }
        }

        return pitch - 3;
    }

    // ------------------------------------------------------------------ the parts

    private static void Melody(Score score, Part part, string text, int start, int bars, string ins, int volume)
    {
        if (text.Length == 0) { return; }
        var melody = Bars(text);
        var list = score.Parts[part];
        for (var bar = 0; bar < bars; bar++)
        {
            foreach (var (row, len, pitch) in melody[bar % melody.Count])
            {
                var at = start + bar * BarRows + row;
                if (pitch < 0)
                {
                    if (list.Count > 0 && list[^1].Row + list[^1].Len >= at) { list[^1] = list[^1] with { Len = list[^1].Len + len }; }
                    continue;
                }

                list.Add(new Ev(at, len, pitch, ins, volume));
            }
        }
    }

    private static void Drums(Score score, SynthSong song, SynthSection section, int start)
    {
        if (section.Drums == Groove.None) { return; }
        var groove = section.Drums == Groove.Drive ? song.DriveDrums : song.MainDrums;
        for (var bar = 0; bar < section.Bars; bar++)
        {
            var fill = section.Fill && bar == section.Bars - 1;
            for (var i = 0; i < BarRows; i++)
            {
                var row = start + bar * BarRows + i;
                if (section.Drums != Groove.Hats && groove[0][i] == 'x' && !(fill && i >= 12)) { score.Add(Part.Kick, new Ev(row, 1, 50, "Kick", 14, SoundFx.PortaDown, 0x38)); }
                var snare = section.Drums is Groove.Main or Groove.Drive && groove[1][i] == 'x';
                if (fill && (i is 10 or >= 12)) { snare = true; }
                if (snare) { score.Add(Part.Snare, new Ev(row, 2, 62, "Snare", fill ? 9 + i / 3 : 12)); }
                if (groove[2][i] == 'x' && !(fill && i >= 12)) { score.Add(Part.Hat, new Ev(row, 1, 84, "Hat", i % 4 == 2 ? 8 : 5)); }
            }
        }
    }

    private static void Bass(Score score, SynthSong song, SynthSection section, Chord[] chords, int start)
    {
        if (section.Bass == 0) { return; }
        var figure = song.BassFigures[section.Bass - 1];
        for (var bar = 0; bar < section.Bars; bar++)
        {
            for (var i = 0; i < BarRows; i++)
            {
                if (figure[i] is '.' or '-') { continue; }
                var len = 1;
                while (i + len < BarRows && figure[i + len] == '-') { len++; }
                var chord = chords[bar * BarRows + i];
                var root = Above(chord.Root, 36);
                var pitch = figure[i] switch
                {
                    'o' => root + 12,
                    'f' => root + chord.Tones[2],
                    't' => root + chord.Tones[1],
                    _ => root,
                };
                score.Add(Part.Bass, new Ev(start + bar * BarRows + i, len, pitch, "Bass", i % 4 == 0 ? 13 : 11));
            }
        }
    }

    private static void Arpeggios(Score score, SynthSong song, SynthSection section, Chord[] chords, int start)
    {
        if (section.Arp == 0) { return; }
        var figure = song.ArpFigures[section.Arp - 1];
        for (var i = 0; i < chords.Length; i++)
        {
            var step = figure[i % BarRows];
            if (step == '.') { continue; }
            score.Add(Part.Arp, new Ev(start + i, 1, ChordTone(chords[i], step - '0', 60), "Arp", i % 4 == 0 ? 9 : 7));
            if (section.Wide)
            {
                var mirror = figure[BarRows - 1 - i % BarRows];
                if (mirror != '.') { score.Add(Part.Arp2, new Ev(start + i, 1, ChordTone(chords[i], mirror - '0', 72), "Arp", 5)); }
            }
        }
    }

    private static void Blips(Score score, SynthSection section, Chord[] chords, int start, int seed)
    {
        if (section.Blip == 0) { return; }
        var random = new Random(seed);
        for (var bar = 0; bar < section.Bars; bar++)
        {
            for (var i = 0; i < BarRows; i++)
            {
                var chord = chords[bar * BarRows + i];
                var row = start + bar * BarRows + i;
                switch (section.Blip)
                {
                    case 1 when i is 3 or 6 or 11 or 14:
                        score.Add(Part.Blip, new Ev(row, 1, Above(chord.Root, 72), "Blip", 8, SoundFx.Arpeggio, chord.Arpeggio));
                        break;
                    case 2:
                    {
                        // A bleeping computer: a seeded pattern that repeats every two bars.
                        if (i == 0 && bar % 2 == 0) { random = new Random(seed); }
                        if (random.Next(100) < 38) { score.Add(Part.Blip, new Ev(row, 1, ChordTone(chord, random.Next(6), 72), "Blip", 7)); }
                        break;
                    }
                    case 3 when i == 7 || i == 15 || (i == 13 && bar % 4 == 3):
                        score.Add(Part.Blip, new Ev(row, i == 15 ? 1 : 2, ChordTone(chord, i == 7 ? 2 : 3, 72), "Blip", 8, SoundFx.Retrigger, 2));
                        break;
                    case 4 when "x.xx..x.x..xx.x."[i] == 'x':
                        score.Add(Part.Blip, new Ev(row, 1, Above(i % 3 == 0 ? chord.Root + chord.Tones[2] : chord.Root, 72), "Blip", 7, SoundFx.Arpeggio, 0x0C));
                        break;
                }
            }
        }
    }

    private static void Pads(Score score, SynthSection section, Chord[] chords, int start)
    {
        if (!section.Pads) { return; }
        var from = 0;
        for (var i = 1; i <= chords.Length; i++)
        {
            if (i < chords.Length && i % BarRows != 0 && chords[i] == chords[from]) { continue; }
            var chord = chords[from];
            var voices = chord.Tones.Select(t => Above((chord.Root + t) % 12, 55)).Order().ToArray();
            var parts = new[] { Part.Pad1, Part.Pad2, Part.Pad3 };
            for (var v = 0; v < 3; v++) { score.Add(parts[v], new Ev(start + from, i - from, voices[v], "Pad", 6)); }
            score.Add(Part.PadChord, new Ev(start + from, i - from, Above(chord.Root, 60), "Pad", 7, SoundFx.Arpeggio, chord.Arpeggio));
            from = i;
        }
    }

    private static Score Compose(SynthSong song)
    {
        var score = new Score();
        var start = 0;
        var index = 0;
        var looped = false;
        foreach (var section in song.Played)
        {
            if (!looped && section.Name == song.LoopAt) { score.LoopRow = start; looped = true; }
            var chords = ChordRows(section);
            var leadFrom = score.Parts[Part.Lead].Count;
            Melody(score, Part.Lead, section.Lead, start, section.Bars, "Lead", 15);
            Melody(score, Part.Counter, section.Counter, start, section.Bars, "Counter", 11);
            var lead = score.Parts[Part.Lead].Skip(leadFrom).ToList();
            foreach (var ev in lead)
            {
                if (section.Harmony) { score.Add(Part.Harmony, ev with { Pitch = HarmonyBelow(song, chords[ev.Row - start], ev.Pitch, (ev.Row - start) % 4 == 0), Ins = "Harmony", Volume = 9 }); }
                if (section.Echo && ev.Row - start + 3 < chords.Length) { score.Add(Part.Echo, ev with { Row = ev.Row + 3, Len = Math.Min(ev.Len, 3), Ins = "Echo", Volume = 6 }); }
                if (section.Wide) { score.Add(Part.Octave, ev with { Pitch = ev.Pitch + 12 <= 96 ? ev.Pitch + 12 : ev.Pitch, Ins = "Octave", Volume = 6 }); }
            }

            Drums(score, song, section, start);
            Bass(score, song, section, chords, start);
            Arpeggios(score, song, section, chords, start);
            // The seed depends on the section's name, so a section sounds the same every time it is played.
            Blips(score, section, chords, start, section.Name.Sum(c => c) * 31 + song.Speed);
            Pads(score, section, chords, start);
            if (section.Bell)
            {
                for (var bar = 0; bar < section.Bars; bar += 2)
                {
                    score.Add(Part.Bell, new Ev(start + bar * BarRows, 8, ChordTone(chords[bar * BarRows], bar % 4 == 0 ? 2 : 3, 72), "Bell", 8));
                }
            }

            if (section.Wide)
            {
                for (var bar = 0; bar < section.Bars; bar++) { score.Add(Part.Sub, new Ev(start + bar * BarRows, BarRows, Above(chords[bar * BarRows].Root, 36), "Sub", 8)); }
            }

            if (section.Riser)
            {
                var from = start + (section.Bars - 2) * BarRows;
                score.Add(Part.Riser, new Ev(from, 2 * BarRows, 96, "Riser", 9));
                // Sixteenths climbing the chord, three octaves over the two bars.
                for (var i = 0; i < 2 * BarRows; i += 2)
                {
                    score.Add(Part.Blip, new Ev(from + i, 1, ChordTone(chords[from - start + i], i / 2 % 6 + (i >= BarRows ? 3 : 0), 60), "Blip", 5 + i / 4));
                }
            }

            if (section.SweepFrom >= 0)
            {
                for (var i = 0; i < chords.Length; i += 2)
                {
                    score.Cutoff[start + i] = section.SweepFrom + (section.SweepTo - section.SweepFrom) * i / Math.Max(1, chords.Length - 2);
                }
            }

            start += chords.Length;
            index++;
        }

        score.Rows = start;
        return score;
    }

    // ------------------------------------------------------------------ parts onto voices

    /// <summary>All parts on one voice: at a row the first part that has a note wins, and a note ends where the next one starts.</summary>
    private static List<Ev> Interleave(params List<Ev>[] parts)
    {
        var taken = new SortedDictionary<int, Ev>();
        foreach (var part in parts)
        {
            foreach (var ev in part) { taken.TryAdd(ev.Row, ev); }
        }

        var events = taken.Values.ToList();
        for (var i = 0; i + 1 < events.Count; i++)
        {
            if (events[i].Row + events[i].Len > events[i + 1].Row) { events[i] = events[i] with { Len = events[i + 1].Row - events[i].Row }; }
        }

        return events;
    }

    /// <summary><paramref name="main"/> with <paramref name="filler"/> where it rests.</summary>
    private static List<Ev> Gaps(List<Ev> main, params List<Ev>[] fillers)
    {
        var events = Interleave(main);
        foreach (var filler in fillers)
        {
            var busy = new HashSet<int>(events.SelectMany(e => Enumerable.Range(e.Row, e.Len)));
            events = Interleave(events, [.. filler.Where(e => !busy.Contains(e.Row))]);
        }

        return events;
    }

    private static List<List<Ev>> Voices(Score score, SynthVariant variant)
    {
        List<Ev> P(Part part) => score.Parts[part];
        var drums = Interleave(P(Part.Snare), P(Part.Kick), P(Part.Hat));
        return variant switch
        {
            SynthVariant.Sid1 =>
            [
                Gaps(P(Part.Lead), P(Part.Counter), P(Part.Bell)),
                Interleave(P(Part.Snare), P(Part.Kick), P(Part.Bass), P(Part.Hat)),
                Gaps(P(Part.Arp), P(Part.PadChord), P(Part.Blip), P(Part.Riser)),
            ],
            SynthVariant.Sid2 =>
            [
                Gaps(P(Part.Lead), P(Part.Bell)),
                Gaps(P(Part.Bass), P(Part.Sub)),
                Gaps(drums, P(Part.Riser)),
                Gaps(P(Part.Arp), P(Part.PadChord), P(Part.Blip)),
                Gaps(P(Part.Counter), P(Part.Harmony), P(Part.Blip), P(Part.PadChord), P(Part.Echo)),
            ],
            SynthVariant.Sid4 =>
            [
                P(Part.Lead), Gaps(P(Part.Bass), P(Part.Sub)), P(Part.Arp), Gaps(drums, P(Part.Riser)), P(Part.Counter),
                Gaps(P(Part.Harmony), P(Part.Echo), P(Part.Bell)),
                P(Part.PadChord),
                Gaps(P(Part.Blip), P(Part.Arp2)),
                Gaps(P(Part.Octave), P(Part.Echo), P(Part.Pad1)),
            ],
            SynthVariant.Sid8 =>
            [
                P(Part.Lead), P(Part.Bass), P(Part.Arp),
                P(Part.Kick), P(Part.Snare), P(Part.Hat),
                P(Part.Counter), P(Part.Harmony), P(Part.Echo),
                P(Part.Pad1), P(Part.Pad2), P(Part.Pad3),
                P(Part.Blip), P(Part.Arp2), P(Part.Sub),
                P(Part.Octave), P(Part.Bell), P(Part.Riser),
            ],
            SynthVariant.Paula =>
            [
                Gaps(P(Part.Lead), P(Part.Bell)),
                Gaps(P(Part.Bass), P(Part.Sub)),
                Gaps(drums, P(Part.Riser)),
                Gaps(P(Part.Counter), P(Part.PadChord), P(Part.Arp), P(Part.Blip)),
            ],
            _ =>
            [
                // Track order is priority: PC speaker 1 voice, Tandy 3, AdLib 9.
                P(Part.Lead), Gaps(P(Part.Bass), P(Part.Sub)), Gaps(Interleave(P(Part.Snare), P(Part.Kick)), P(Part.Riser)),
                P(Part.Arp), P(Part.Counter), P(Part.Hat), P(Part.Harmony), P(Part.Pad1), P(Part.Pad2),
                Gaps(P(Part.Blip), P(Part.Arp2), P(Part.Bell)),
                Gaps(P(Part.Echo), P(Part.Octave)),
                P(Part.Pad3),
            ],
        };
    }

    // ------------------------------------------------------------------ instruments

    private static readonly int[] AttackMs = [2, 8, 16, 24, 38, 56, 68, 80, 100, 250, 500, 800, 1000, 3000, 5000, 8000];

    private static SoundInstrument Instrument(string name, SoundWaveform wave, int a, int d, int s, int r, double width = 0.5,
        int sweep = 0, int then = 0, bool filtered = false, int cutoff = 140)
    {
        var sidWave = wave switch { SoundWaveform.Triangle or SoundWaveform.Sine => 1, SoundWaveform.Saw => 2, SoundWaveform.Noise => 8, _ => 4 };
        var sid = new SidInstrument
        {
            Waveform = sidWave, Attack = a, Decay = d, Sustain = s, Release = r, PulseWidth = (int)(width * 4095),
            FilterVoice = filtered, FilterMode = 1, Cutoff = cutoff << 3, Resonance = filtered ? 7 : 0,
        };
        if (then != 0) { sid.WaveTable = [new SidWaveStep { Waveform = sidWave }, new SidWaveStep { Waveform = then }]; }
        if (sweep != 0) { sid.PulseTable = [new SidPulseStep { Delta = sweep }]; }
        return new SoundInstrument
        {
            Name = name, Waveform = wave, AttackMs = AttackMs[a], DecayMs = AttackMs[d] * 3, Sustain = s, ReleaseMs = AttackMs[r] * 3,
            PulseWidth = width, Sid = sid,
        };
    }

    private static List<SoundInstrument> Instruments(SynthSong song, SynthVariant variant)
    {
        // With one or two SIDs the bass shares its voice (or its filter) with drums, which a low-pass would muffle.
        var filter = variant is SynthVariant.Sid4 or SynthVariant.Sid8;
        var soft = variant is SynthVariant.Sid1;
        return
        [
            Instrument("Lead", song.LeadWave, 1, 9, 11, 8, song.LeadWidth, song.LeadSweep),
            Instrument("Counter", SoundWaveform.Triangle, 2, 9, 11, 9),
            Instrument("Harmony", SoundWaveform.Pulse, 2, 9, 7, 8, 0.7, -14),
            Instrument("Echo", SoundWaveform.Triangle, 1, 8, 4, 7),
            Instrument("Bass", song.BassWave, 0, 9, 8, 5, 0.22, 9, 0, filter),
            Instrument("Sub", SoundWaveform.Triangle, 3, 9, 8, 8),
            Instrument("Kick", SoundWaveform.Pulse, 0, 7, 0, 5, 0.5, 0, 1),
            Instrument("Snare", SoundWaveform.Pulse, 0, 7, 0, 6, 0.5, 0, 8),
            Instrument("Hat", SoundWaveform.Noise, 0, 3, 0, 2),
            Instrument("Arp", SoundWaveform.Pulse, 0, 6, soft ? 6 : 4, 4, 0.14, 11),
            Instrument("Blip", SoundWaveform.Pulse, 0, 6, 5, 4, 0.5),
            Instrument("Pad", SoundWaveform.Saw, variant == SynthVariant.Sid1 ? 2 : 9, 9, 7, 10, 0.5, 0, 0, filter),
            Instrument("Octave", SoundWaveform.Pulse, 1, 8, 5, 7, 0.12, 6),
            Instrument("Bell", SoundWaveform.Triangle, 0, 10, 2, 10),
            Instrument("Riser", SoundWaveform.Noise, 12, 0, 8, 9),
        ];
    }

    // ------------------------------------------------------------------ the song document

    /// <summary>Folds a pitch by octaves into what the machine's voice can play.</summary>
    private static int Fold(int pitch, int low, int high)
    {
        while (pitch < low) { pitch += 12; }
        while (pitch > high) { pitch -= 12; }
        return pitch;
    }

    private static bool Sids(SynthVariant variant) => variant <= SynthVariant.Sid8;

    /// <summary>The song as an editable sound document for <paramref name="variant"/>.</summary>
    public static SoundProject Arrange(SynthSong song, SynthVariant variant)
    {
        var score = Compose(song);
        var voices = Voices(score, variant);
        var instruments = Instruments(song, variant);
        var sid = Sids(variant);
        var channels = voices.Count;
        var cells = new SoundNote[channels][];
        for (var c = 0; c < channels; c++)
        {
            cells[c] = [.. Enumerable.Range(0, score.Rows).Select(_ => new SoundNote())];
            var events = Interleave(voices[c]);
            for (var i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                var instrument = instruments.FindIndex(x => x.Name == ev.Ins);
                var pitch = variant == SynthVariant.Paula && ev.Ins is not ("Hat" or "Riser") ? Fold(ev.Pitch, 36, 83) : ev.Pitch;
                var fx = ev.Fx;
                // The falling pitch of the SID kick is part of the sample elsewhere.
                if (!sid && ev.Ins == "Kick") { fx = -1; }
                cells[c][ev.Row] = new SoundNote { Pitch = pitch, Instrument = instrument, Volume = Math.Clamp(ev.Volume, 0, 15), Effect = fx, Param = fx < 0 ? 0 : ev.Param };

                // Release: held sounds are let go when the note is over, percussive ones die by themselves.
                var end = ev.Row + ev.Len;
                if (end < score.Rows && (i + 1 >= events.Count || events[i + 1].Row > end) && instruments[instrument].Sustain > 0)
                {
                    cells[c][end] = new SoundNote { Pitch = SoundNote.Off };
                }

                // Vibrato on the long melody notes, where the player has it (the SID player moves the pulse width instead).
                if (!sid && fx < 0 && ev.Len >= 6 && ev.Ins is "Lead" or "Counter")
                {
                    for (var held = ev.Row + 3; held < end && held < score.Rows; held++) { cells[c][held] = new SoundNote { Effect = SoundFx.Vibrato, Param = 0x43 }; }
                }
            }
        }

        // The filter sweep rides on the bass voice (any free cell of it).
        if (sid && variant is SynthVariant.Sid4 or SynthVariant.Sid8)
        {
            foreach (var (row, cutoff) in score.Cutoff)
            {
                for (var c = 1; c < channels; c++)
                {
                    if (cells[c][row].Effect >= 0) { continue; }
                    cells[c][row].Effect = SoundFx.SetFilterCutoff;
                    cells[c][row].Param = Math.Clamp(cutoff, 0, 255);
                    break;
                }
            }
        }

        var sidCount = variant switch { SynthVariant.Sid2 => 2, SynthVariant.Sid4 => 4, SynthVariant.Sid8 => 8, _ => 1 };
        var project = new SoundProject
        {
            Version = SoundProject.CurrentVersion,
            Name = song.Id,
            Tempo = (int)Math.Round(song.Bpm),
            RowsPerBeat = 4,
            Speed = song.Speed,
            FrameHz = song.Hz,
            ChannelCount = channels,
            SidCount = sidCount,
            ReserveEffectVoices = sidCount > 1,
            ChipId = variant switch { SynthVariant.Paula => "paula", SynthVariant.Dos => "opl3", _ => "sid6581" },
            Instruments = instruments,
        };

        // Patterns of four bars; equal ones are stored once.
        var seen = new Dictionary<string, int>();
        for (var from = 0; from < score.Rows; from += PatternRows)
        {
            var rows = Math.Min(PatternRows, score.Rows - from);
            var key = string.Join(';', cells.Select(column => string.Join(',', column.Skip(from).Take(rows).Select(n => $"{n.Pitch}.{n.Instrument}.{n.Volume}.{n.Effect}.{n.Param}"))));
            if (!seen.TryGetValue(key, out var number))
            {
                number = project.Patterns.Count;
                seen.Add(key, number);
                project.Patterns.Add(new SoundPattern
                {
                    Name = $"Bar {from / BarRows + 1}",
                    Rows = rows,
                    Channels = [.. cells.Select(column => column.Skip(from).Take(rows).ToList())],
                });
            }

            project.Order.Add(number);
            if (from == score.LoopRow) { project.LoopIndex = project.Order.Count - 1; }
        }

        if (variant == SynthVariant.Paula)
        {
            // A sample holds its attack and decay: long decays would make a module too big to keep several on a floppy.
            var decays = instruments.Select(i => i.DecayMs).ToList();
            foreach (var i in instruments) { i.DecayMs = Math.Min(i.DecayMs, 300); }
            ModTrackerProject.MakeSamples(project);
            for (var i = 0; i < instruments.Count; i++) { instruments[i].DecayMs = decays[i]; }
        }
        return project;
    }
}
