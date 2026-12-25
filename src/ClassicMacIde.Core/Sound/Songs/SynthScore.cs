namespace ClassicMacIde.Core.Sound.Songs;

/// <summary>The hardware a <see cref="SynthSong"/> is arranged for.</summary>
public enum SynthVariant
{
    /// <summary>One SID: three voices (C64, C128).</summary>
    Sid1,
    /// <summary>Two SIDs: five tune voices and one for effects (C64 Ultimate).</summary>
    Sid2,
    /// <summary>Four SIDs: nine tune voices and three for effects.</summary>
    Sid4,
    /// <summary>Eight SIDs: eighteen tune voices and six for effects.</summary>
    Sid8,
    /// <summary>The four Paula channels of the Amiga, with samples computed for the song.</summary>
    Paula,
    /// <summary>Twelve tracks for the PC sound cards; a card with fewer voices plays the first ones.</summary>
    Dos,
}

/// <summary>The drum groove of a section.</summary>
public enum Groove
{
    None,
    /// <summary>Hats only.</summary>
    Hats,
    /// <summary>Kick and hats, no snare: the start of a build.</summary>
    Kick,
    /// <summary>The song's main groove.</summary>
    Main,
    /// <summary>The song's busier groove for the climax.</summary>
    Drive,
}

/// <summary>
/// One section of a song. Chords are one per bar (<c>"Am F C G"</c>; <c>"Am,G"</c> splits a bar), repeated over the bars.
/// Melodies are bars separated by <c>|</c> of tokens <c>note:sixteenths</c> (<c>a4:6</c>, rest <c>-:4</c>, tie <c>+:2</c>),
/// also repeated over the bars.
/// </summary>
public sealed record SynthSection(string Name, int Bars, string Chords)
{
    public string Lead { get; init; } = "";
    public string Counter { get; init; } = "";
    public Groove Drums { get; init; } = Groove.None;
    /// <summary>1-based bass figure of the song, 0 none.</summary>
    public int Bass { get; init; }
    /// <summary>1-based arpeggio figure of the song, 0 none.</summary>
    public int Arp { get; init; }
    /// <summary>Blip texture 1..4, 0 none.</summary>
    public int Blip { get; init; }
    public bool Pads { get; init; }
    public bool Harmony { get; init; }
    public bool Echo { get; init; }
    public bool Bell { get; init; }
    /// <summary>The climax layers: octave-doubled lead, second arpeggio and a sub bass.</summary>
    public bool Wide { get; init; }
    /// <summary>A noise swell and a rising line in the last two bars.</summary>
    public bool Riser { get; init; }
    /// <summary>A drum fill in the last bar.</summary>
    public bool Fill { get; init; }
    /// <summary>SID filter cutoff (high byte, 0..255) at the start and end of the section; -1 keeps the song's.</summary>
    public int SweepFrom { get; init; } = -1;
    public int SweepTo { get; init; } = -1;
}

/// <summary>
/// An original song of ClassicStudio: key, tempo, sound and sections. <see cref="SynthArranger"/> turns it into an editable
/// <see cref="SoundProject"/> for each machine.
/// </summary>
public sealed record SynthSong
{
    public required string Id { get; init; }
    /// <summary>Up to eight characters, used for the DOS song file names.</summary>
    public required string Short { get; init; }
    public required string Title { get; init; }
    /// <summary>The traditional tune the song arranges; null for an original composition.</summary>
    public string? Melody { get; init; }
    /// <summary>One line: key, tempo and mood.</summary>
    public required string Character { get; init; }
    /// <summary>Pitch classes of the scale, for the harmony line.</summary>
    public required int[] Scale { get; init; }
    public required int Hz { get; init; }
    public required int Speed { get; init; }
    public SoundWaveform LeadWave { get; init; } = SoundWaveform.Pulse;
    public SoundWaveform BassWave { get; init; } = SoundWaveform.Saw;
    /// <summary>Pulse width of the lead (0..1) and how fast it moves (SID register units per frame).</summary>
    public double LeadWidth { get; init; } = 0.35;
    public int LeadSweep { get; init; } = 20;
    /// <summary>Sixteen steps of <c>x</c> (hit) or <c>.</c> for kick, snare and hat of the two grooves.</summary>
    public required string[] MainDrums { get; init; }
    public required string[] DriveDrums { get; init; }
    /// <summary>Sixteen steps: r root, o octave, f fifth, t third, - hold, . rest.</summary>
    public required string[] BassFigures { get; init; }
    /// <summary>Sixteen steps of chord tone numbers 0..5 (root, third, fifth, octave, third, fifth above) or <c>.</c>.</summary>
    public required string[] ArpFigures { get; init; }
    public required SynthSection[] Sections { get; init; }
    /// <summary>Section names in playing order.</summary>
    public required string Form { get; init; }
    /// <summary>The section the song returns to after its end.</summary>
    public required string LoopAt { get; init; }

    public double Bpm => Hz * 60.0 / (Speed * 4);

    public IEnumerable<SynthSection> Played => Form.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => Sections.Single(s => s.Name == n));

    public double Seconds => Played.Sum(s => s.Bars) * 16.0 * Speed / Hz;
}
