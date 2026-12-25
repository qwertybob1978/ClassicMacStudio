namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Per-row effect commands. Numbering follows the ProTracker/FastTracker command set where one exists (0 arpeggio, 1/2 slides,
/// 3 tone portamento, 4 vibrato, A volume slide, B jump, C volume, D break, F speed/tempo); chip-specific commands
/// (pulse width, filter, retrigger) use 0x10 and up as in GoatTracker/SID-Wizard-style trackers.
/// </summary>
public static class SoundFx
{
    public const int None = -1;
    public const int Arpeggio = 0x00;
    public const int PortaUp = 0x01;
    public const int PortaDown = 0x02;
    public const int TonePorta = 0x03;
    public const int Vibrato = 0x04;
    public const int TonePortaSlide = 0x05;
    public const int VibratoSlide = 0x06;
    public const int Tremolo = 0x07;
    public const int SampleOffset = 0x09;
    public const int VolumeSlide = 0x0A;
    public const int PositionJump = 0x0B;
    public const int SetVolume = 0x0C;
    public const int PatternBreak = 0x0D;
    public const int SetSpeed = 0x0F;
    public const int PulseSlide = 0x10;
    public const int FilterSweep = 0x11;
    public const int Retrigger = 0x12;
    public const int NoteCut = 0x13;
    public const int SetFilterCutoff = 0x14;
    public const int SetPulse = 0x15;

    public static string Name(int code) => code switch
    {
        Arpeggio => "Arpeggio (xy = semitones)",
        PortaUp => "Portamento up (1/16 semitone per tick)",
        PortaDown => "Portamento down",
        TonePorta => "Tone portamento to the row's note",
        Vibrato => "Vibrato (x speed, y depth)",
        VolumeSlide => "Volume slide (x up, y down)",
        PositionJump => "Jump to order position",
        SetVolume => "Set volume 0..F",
        PatternBreak => "Pattern break to row",
        SetSpeed => "Set speed (<20h ticks per row) or tempo (>=20h BPM)",
        TonePortaSlide => "Tone portamento with volume slide",
        VibratoSlide => "Vibrato with volume slide",
        Tremolo => "Tremolo (x speed, y depth)",
        SampleOffset => "Sample offset (xx00h bytes)",
        0x0E => "MOD extended (E1/E2 fine slide, E6 loop, E9 retrigger, EC cut, ED delay, EE pattern delay)",
        PulseSlide => "Pulse width slide (signed)",
        FilterSweep => "Filter cutoff sweep (signed)",
        Retrigger => "Retrigger every x ticks",
        NoteCut => "Note cut after x ticks",
        SetFilterCutoff => "Set filter cutoff (high bits)",
        SetPulse => "Set pulse width (high bits)",
        _ => "None",
    };

    /// <summary>Effect letter used in the pattern grid: hex digit for 0..F, then G.. for the extended commands.</summary>
    public static char Letter(int code) => code switch
    {
        < 0 => '-',
        < 10 => (char)('0' + code),
        < 16 => (char)('A' + code - 10),
        _ => (char)('G' + code - 16),
    };

    public static int FromLetter(char c)
    {
        c = char.ToUpperInvariant(c);
        return c switch
        {
            '-' or '.' => None,
            >= '0' and <= '9' => c - '0',
            >= 'A' and <= 'F' => 10 + c - 'A',
            >= 'G' and <= 'Z' => 16 + c - 'G',
            _ => None,
        };
    }

    /// <summary>The commands a chip's player implements (the pattern editor only offers these).</summary>
    public static IReadOnlyList<int> ForChip(string chipId) => SoundInstrumentConversion.ChipFamily(chipId) switch
    {
        "sid" => [Arpeggio, PortaUp, PortaDown, TonePorta, Vibrato, VolumeSlide, PositionJump, SetVolume, PatternBreak, SetSpeed, PulseSlide, FilterSweep, Retrigger, NoteCut, SetFilterCutoff, SetPulse],
        "opl" => [Arpeggio, PortaUp, PortaDown, TonePorta, Vibrato, VolumeSlide, PositionJump, SetVolume, PatternBreak, SetSpeed, Retrigger, NoteCut],
        "paula" => [Arpeggio, PortaUp, PortaDown, TonePorta, Vibrato, VolumeSlide, PositionJump, SetVolume, PatternBreak, SetSpeed, Retrigger, NoteCut],
        "ay" => [Arpeggio, PortaUp, PortaDown, TonePorta, Vibrato, VolumeSlide, PositionJump, SetVolume, PatternBreak, SetSpeed, Retrigger, NoteCut],
        "speaker" => [Arpeggio, PortaUp, PortaDown, PositionJump, PatternBreak, SetSpeed, NoteCut],
        "macsnd" => [SetVolume, PositionJump, PatternBreak, SetSpeed, NoteCut],
        _ => [Arpeggio, PortaUp, PortaDown, TonePorta, Vibrato, VolumeSlide, PositionJump, SetVolume, PatternBreak, SetSpeed],
    };

    public static string Format(SoundNote note) => note.Effect < 0 ? "..." : $"{Letter(note.Effect)}{note.Param:X2}";
}

/// <summary>What one channel does during one player tick, after effects are applied.</summary>
public sealed class ChannelTick
{
    public bool Gate;
    public bool Trigger;
    public int Instrument;
    /// <summary>Fractional MIDI note with portamento, vibrato and arpeggio applied.</summary>
    public double Note;
    /// <summary>0..15.</summary>
    public double Volume;
    public int TicksSinceTrigger;
    /// <summary>Track level from the voice budget, 0..1 relative to the loudest voice (see <see cref="MixBalance"/>).</summary>
    public double Gain = 1;
    /// <summary>Accumulated pulse-width and filter-cutoff offsets from effect commands.</summary>
    public int PulseAdd;
    public int CutoffAdd;
    public int PulseSet = -1;
    public int CutoffSet = -1;
}

public sealed class TickFrame
{
    public int OrderIndex;
    public int Row;
    public int Tick;
    public ChannelTick[] Channels = [];
}

/// <summary>Runs a song's order list at tracker tick resolution (speed, tempo, effects, mute/solo) and yields per-tick channel state.</summary>
public static class SoundSequencer
{
    private sealed class State
    {
        public double Note; public double Target; public bool HasNote;
        public int Instrument; public double Volume = 15; public bool Gate; public int SinceTrigger;
        public int Fx = SoundFx.None; public int Param;
        public int PortaSpeed; public int VibSpeed, VibDepth, VibPos;
        public int PulseAdd, CutoffAdd, PulseSlide, CutoffSlide, PulseSet = -1, CutoffSet = -1;
    }

    public static int TicksPerRow(SoundProject p, int tempo) => Math.Max(1, (int)Math.Round(60.0 / (tempo * p.RowsPerBeat) * p.FrameHz));

    /// <summary>One pass of the order list in seconds. A song without a row speed takes it from its tempo, as the players do.</summary>
    public static double Seconds(SoundProject project)
    {
        var rows = project.Order.Sum(pattern => project.Patterns[pattern].Rows);
        var speed = project.Speed > 0 ? project.Speed : TicksPerRow(project, project.Tempo);
        return project.FrameHz > 0 ? rows * speed / (double)project.FrameHz : 0;
    }

    public static IReadOnlyList<TickFrame> Run(SoundProject project, int maxTicks = 400_000)
    {
        var frames = new List<TickFrame>();
        if (project.Order.Count == 0) { return frames; }
        var states = Enumerable.Range(0, project.ChannelCount).Select(_ => new State()).ToArray();
        var solo = project.SoloChannels.Count > 0;
        bool Enabled(int c) => solo ? project.SoloChannels.Contains(c) : !project.MutedChannels.Contains(c);
        var tempo = project.Tempo;
        var speed = project.Speed > 0 ? project.Speed : TicksPerRow(project, tempo);
        var visited = new HashSet<(int, int)>();
        int order = 0, row = 0;
        while (order < project.Order.Count && frames.Count < maxTicks)
        {
            var pattern = project.Patterns[project.Order[order]];
            if (row >= pattern.Rows) { order++; row = 0; continue; }
            if (!visited.Add((order, row)))
            {
                break; // jumped back onto an already played row: the song loops, a render stops here
            }

            int jumpOrder = -1, breakRow = -1;
            for (var c = 0; c < project.ChannelCount; c++)
            {
                var s = states[c];
                var n = pattern.Channels[c][row];
                s.Fx = n.Effect;
                s.Param = n.Param;
                var tonePorta = n.Effect == SoundFx.TonePorta && n.Pitch >= 0 && s.HasNote;
                if (n.Pitch >= 0)
                {
                    s.Instrument = n.Instrument;
                    s.Volume = n.Volume;
                    if (tonePorta) { s.Target = n.Pitch; }
                    else { s.Note = s.Target = n.Pitch; s.HasNote = true; s.Gate = true; s.SinceTrigger = 0; s.PulseAdd = s.CutoffAdd = 0; s.PulseSet = s.CutoffSet = -1; s.VibPos = 0; s.PulseSlide = s.CutoffSlide = 0; }
                }
                else if (n.Pitch == SoundNote.Off) { s.Gate = false; }

                switch (n.Effect)
                {
                    case SoundFx.PortaUp or SoundFx.PortaDown or SoundFx.TonePorta when n.Param != 0: s.PortaSpeed = n.Param; break;
                    case SoundFx.Vibrato:
                        if (n.Param >> 4 != 0) { s.VibSpeed = n.Param >> 4; }
                        if ((n.Param & 15) != 0) { s.VibDepth = n.Param & 15; }
                        break;
                    case SoundFx.SetVolume: s.Volume = Math.Min(15, n.Param & 15); break;
                    case SoundFx.PositionJump: jumpOrder = n.Param; break;
                    case SoundFx.PatternBreak: breakRow = n.Param; break;
                    case SoundFx.SetSpeed:
                        if (n.Param is > 0 and < 0x20) { speed = n.Param; }
                        else if (n.Param >= 0x20) { tempo = n.Param; speed = project.Speed > 0 ? project.Speed : TicksPerRow(project, tempo); }
                        break;
                    case SoundFx.PulseSlide: s.PulseSlide = (sbyte)n.Param; break;
                    case SoundFx.FilterSweep: s.CutoffSlide = (sbyte)n.Param; break;
                    case SoundFx.SetPulse: s.PulseSet = n.Param << 4; s.PulseAdd = 0; s.PulseSlide = 0; break;
                    case SoundFx.SetFilterCutoff: s.CutoffSet = n.Param << 3; s.CutoffAdd = 0; s.CutoffSlide = 0; break;
                }
            }

            for (var tick = 0; tick < speed; tick++)
            {
                var frame = new TickFrame { OrderIndex = order, Row = row, Tick = tick, Channels = new ChannelTick[project.ChannelCount] };
                for (var c = 0; c < project.ChannelCount; c++)
                {
                    var s = states[c];
                    ApplyTick(s, tick);
                    var offset = 0.0;
                    if (s.Fx == SoundFx.Arpeggio && s.Param != 0) { offset = (tick % 3) switch { 1 => s.Param >> 4, 2 => s.Param & 15, _ => 0 }; }
                    if (s.Fx == SoundFx.Vibrato) { offset += Math.Sin(2 * Math.PI * s.VibPos / 64.0) * s.VibDepth / 12.0; }
                    var gate = s.Gate && Enabled(c);
                    if (s.Fx == SoundFx.NoteCut && tick >= (s.Param & 15)) { s.Gate = false; gate = false; }
                    var trigger = tick == 0 && pattern.Channels[c][row].Pitch >= 0 && s.SinceTrigger == 0 && s.Fx != SoundFx.TonePorta;
                    if (s.Fx == SoundFx.Retrigger && (s.Param & 15) > 0 && tick > 0 && tick % (s.Param & 15) == 0) { trigger = true; s.SinceTrigger = 0; }
                    frame.Channels[c] = new ChannelTick
                    {
                        Gate = gate, Trigger = trigger && Enabled(c), Instrument = s.Instrument, Note = s.Note + offset, Volume = Math.Clamp(s.Volume * SoundMixer.Gain(project, c), 0, 15),
                        TicksSinceTrigger = s.SinceTrigger, PulseAdd = s.PulseAdd, CutoffAdd = s.CutoffAdd, PulseSet = s.PulseSet, CutoffSet = s.CutoffSet,
                    };
                    s.SinceTrigger++;
                }

                frames.Add(frame);
            }

            if (jumpOrder >= 0) { order = jumpOrder; row = breakRow >= 0 ? breakRow : 0; if (order >= project.Order.Count) { break; } }
            else if (breakRow >= 0) { order++; row = breakRow; }
            else { row++; }
        }

        return frames;
    }

    private static void ApplyTick(State s, int tick)
    {
        if (tick == 0) { return; }
        switch (s.Fx)
        {
            case SoundFx.PortaUp: s.Note += s.PortaSpeed / 16.0; s.Target = s.Note; break;
            case SoundFx.PortaDown: s.Note -= s.PortaSpeed / 16.0; s.Target = s.Note; break;
            case SoundFx.TonePorta:
                var step = s.PortaSpeed / 16.0;
                s.Note = s.Note < s.Target ? Math.Min(s.Target, s.Note + step) : Math.Max(s.Target, s.Note - step);
                break;
            case SoundFx.Vibrato: s.VibPos = (s.VibPos + s.VibSpeed) & 63; break;
            case SoundFx.VolumeSlide: s.Volume = Math.Clamp(s.Volume + ((s.Param >> 4) != 0 ? s.Param >> 4 : -(s.Param & 15)) * 0.5, 0, 15); break;
        }

        if (s.PulseSlide != 0) { s.PulseAdd += s.PulseSlide; }
        if (s.CutoffSlide != 0) { s.CutoffAdd += s.CutoffSlide; }
    }
}
