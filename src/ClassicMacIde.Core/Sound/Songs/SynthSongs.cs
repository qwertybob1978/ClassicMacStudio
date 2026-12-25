namespace ClassicMacIde.Core.Sound.Songs;

/// <summary>
/// The synthesizer songs of ClassicStudio: nine originals and an arrangement of a traditional melody, written here note by
/// note and released under CC0 1.0. They are
/// sources: a project gets them as ordinary <c>.cmsound</c> documents that the Sound tab edits.
/// </summary>
public static partial class SynthSongs
{
    private static readonly string Four = "x...x...x...x...";
    private static readonly string Back = "....x.......x...";
    private static readonly string Off = "..x...x...x...x.";
    private static readonly string Eighths = "x.x.x.x.x.x.x.x.";
    private static readonly string Sixteen = "xxxxxxxxxxxxxxxx";

    public static IReadOnlyList<SynthSong> All => Songs.Value;

    private static readonly Lazy<IReadOnlyList<SynthSong>> Songs = new(() =>
        [ChromeTide(), GlassOrbit(), ArcadeNightline(), SolarHarbor(), VoltageRunner(), MidnightCircuit(), AuroraGate(), CopperSkyline(), LastSatellite(), Emmanuel()]);

    public static SynthSong? Find(string id) => All.FirstOrDefault(s => s.Id == id);

    public static SoundProject Arrange(string id, SynthVariant variant) =>
        SynthArranger.Arrange(Find(id) ?? throw new ArgumentException("Unknown song: " + id, nameof(id)), variant);

    // ------------------------------------------------------------------ 1

    private static SynthSong ChromeTide()
    {
        const string a = "d5:6 f5:2 a5:8 | a#5:4 a5:2 f5:2 d5:4 f5:4 | c5:6 f5:2 a5:4 c6:4 | g5:8 e5:4 c5:4 |" +
                         "d5:6 a5:2 d6:8 | a#5:4 d6:2 c6:2 a#5:4 f5:4 | a5:6 g5:2 f5:4 a5:4 | g5:4 a5:2 g5:2 e5:8";
        const string aCounter = "-:4 a4:4 -:4 f4:4 | d5:8 a#4:8 | -:4 a4:4 c5:8 | c5:4 b4:4 g4:8 |" +
                                "-:4 f4:4 a4:4 d5:4 | f5:8 d5:8 | c5:4 a4:4 f4:4 c5:4 | e5:4 d5:4 c5:8";
        const string b = "a#5:12 d6:4 | a5:12 f5:4 | f5:4 g5:4 a#5:4 d6:4 | c#6:12 a5:4 |" +
                         "g5:4 a#5:4 d6:6 c6:2 | a5:4 f5:4 d5:8 | d5:2 f5:2 a#5:4 a5:4 f5:4 | e5:8 a5:8";
        const string bCounter = "g4:4 a#4:4 d5:8 | f4:4 a4:4 d5:8 | a#4:8 d5:8 | e5:4 c#5:4 a4:8 |" +
                                "a#4:4 d5:4 g5:8 | f5:4 d5:4 a4:8 | f4:4 a#4:4 d5:8 | c#5:8 e5:8";
        const string still = "a5:16 | f5:16 | e5:12 g5:4 | f5:16 | d6:12 c6:4 | a#5:16 | a5:8 g5:8 | f5:16";
        const string answer = "-:8 d5:2 e5:2 f5:4 | -:8 a#4:2 c5:2 d5:4 | -:8 c5:2 d5:2 e5:4 | -:8 a4:2 c5:2 f5:4";
        return new SynthSong
        {
            Id = "chrome-tide",
            Short = "CHROMTID",
            Title = "Chrome Tide",
            Character = "D minor, 100 BPM: a slow, majestic sea of pads with a long-breathed theme",
            Scale = [2, 4, 5, 7, 9, 10, 0],
            Hz = 60, Speed = 9,
            LeadWidth = 0.28, LeadSweep = 17,
            MainDrums = ["x.......x.x.....", Back, Eighths],
            DriveDrums = ["x.....x.x.x.....", "....x.......x..x", Sixteen],
            BassFigures = ["r-------r---f---", "r.r.o.r.r.r.f.o.", "r..r..r.r..r..o."],
            ArpFigures = ["0.1.2.3.2.1.2.1.", "0123212301232123"],
            Sections =
            [
                new("intro", 8, "Dm Dm Bb Bb F F C C") { Pads = true, Blip = 1, Bell = true, SweepFrom = 24, SweepTo = 70 },
                new("build", 8, "Dm Bb F C") { Pads = true, Bass = 1, Arp = 1, Drums = Groove.Kick, Bell = true, SweepFrom = 70, SweepTo = 150, Fill = true },
                new("a", 8, "Dm Bb F C") { Lead = a, Pads = true, Bass = 2, Arp = 1, Drums = Groove.Main, Echo = true, SweepFrom = 120, SweepTo = 140 },
                new("a2", 8, "Dm Bb F C") { Lead = a, Counter = aCounter, Harmony = true, Pads = true, Bass = 2, Arp = 2, Drums = Groove.Main, Blip = 1, Fill = true },
                new("b", 8, "Gm Dm Bb A Gm Dm Bb A") { Lead = b, Counter = bCounter, Pads = true, Bass = 3, Arp = 1, Drums = Groove.Main, Echo = true, Blip = 3, SweepFrom = 110, SweepTo = 180, Fill = true },
                new("break", 8, "Bbmaj7 Bbmaj7 C C Am Am Dm Dm") { Counter = answer, Lead = still, Pads = true, Bell = true, Blip = 4, SweepFrom = 40, SweepTo = 90 },
                new("rise", 4, "Gm Gm A A") { Pads = true, Bass = 2, Arp = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 60, SweepTo = 220 },
                new("climax", 8, "Dm Bb F C") { Lead = a, Counter = aCounter, Harmony = true, Pads = true, Wide = true, Bass = 2, Arp = 2, Blip = 1, Drums = Groove.Drive, Fill = true, SweepFrom = 160, SweepTo = 200 },
                new("outro", 8, "Dm Bb Gm Dm") { Lead = still, Pads = true, Arp = 1, Bell = true, Blip = 1, SweepFrom = 140, SweepTo = 20 },
            ],
            Form = "intro build a a2 b break rise climax outro",
            LoopAt = "build",
        };
    }

    // ------------------------------------------------------------------ 2

    private static SynthSong GlassOrbit()
    {
        const string a = "e5:2 -:1 g5:1 b5:4 a5:2 g5:2 a5:4 | c#6:6 b5:2 a5:4 e5:4 | g5:2 -:1 b5:1 d6:4 b5:2 g5:2 e5:4 | f#5:4 a5:4 c#6:2 b5:2 a5:4 |" +
                         "e5:2 -:1 g5:1 b5:4 d6:2 e6:2 d6:4 | c#6:4 e6:2 c#6:2 a5:8 | g5:4 f#5:2 g5:2 b5:4 d6:4 | c#6:6 b5:2 a5:4 f#5:4";
        const string aCounter = "-:6 b4:2 d5:4 e5:4 | -:6 c#5:2 e5:4 a4:4 | -:6 g4:2 b4:4 d5:4 | -:4 c#5:4 a4:4 c#5:4";
        const string b = "g5:8 b5:4 e6:4 | d6:6 a5:2 f#5:8 | f#5:4 b5:4 d6:4 a5:4 | b5:12 g5:4 |" +
                         "e6:8 d6:4 b5:4 | a5:4 d6:4 f#6:4 e6:4 | d6:4 b5:4 a5:4 f#5:4 | e5:12 -:4";
        const string bCounter = "e5:2 g5:2 b4:4 e5:2 g5:2 b4:4 | d5:2 f#5:2 a4:4 d5:2 f#5:2 a4:4 | b4:2 d5:2 f#4:4 b4:2 d5:2 a4:4 | e5:4 d5:4 b4:8";
        const string float_ = "b5:12 a5:4 | g5:16 | a5:8 f#5:8 | e5:16";
        return new SynthSong
        {
            Id = "glass-orbit",
            Short = "GLASSORB",
            Title = "Glass Orbit",
            Character = "E dorian, 125 BPM: a bright running sequencer with a skipping melody",
            Scale = [4, 6, 7, 9, 11, 1, 2],
            Hz = 50, Speed = 6,
            LeadWidth = 0.45, LeadSweep = -18,
            MainDrums = [Four, Back, Off],
            DriveDrums = [Four, "....x.....x.x...", Sixteen],
            BassFigures = ["r.o.r.o.r.o.r.o.", "r..o..r.o..r..f.", "r-------f-------"],
            ArpFigures = ["0.2.1.3.2.4.3.5.", "0231342035423150"],
            Sections =
            [
                new("intro", 8, "Em7 Em7 A A") { Arp = 1, Blip = 2, Pads = true, SweepFrom = 30, SweepTo = 100 },
                new("build", 8, "Em7 A Em7 A") { Arp = 2, Bass = 1, Pads = true, Drums = Groove.Kick, Fill = true, SweepFrom = 80, SweepTo = 170 },
                new("a", 8, "Em7 A Em7 A") { Lead = a, Arp = 2, Bass = 2, Drums = Groove.Main, Pads = true, Echo = true },
                new("a2", 8, "Em7 A Em7 A") { Lead = a, Counter = aCounter, Harmony = true, Arp = 2, Bass = 2, Drums = Groove.Main, Blip = 1, Pads = true, Fill = true },
                new("b", 8, "Cmaj7 D Bm7 Em7") { Lead = b, Counter = bCounter, Arp = 1, Bass = 1, Drums = Groove.Main, Pads = true, Bell = true, SweepFrom = 100, SweepTo = 190, Fill = true },
                new("break", 8, "Cmaj7 G D Em7") { Lead = float_, Counter = aCounter, Arp = 1, Pads = true, Blip = 3, SweepFrom = 200, SweepTo = 40 },
                new("rise", 4, "Am7 Am7 Bm7 Bm7") { Arp = 2, Bass = 1, Drums = Groove.Kick, Pads = true, Riser = true, Fill = true, SweepFrom = 40, SweepTo = 230 },
                new("climax", 8, "Cmaj7 D Bm7 Em7") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Arp = 2, Bass = 2, Drums = Groove.Drive, Pads = true, Blip = 1, Fill = true },
                new("outro", 8, "Em7 A Em7 A") { Lead = float_, Arp = 1, Blip = 2, Pads = true, Bell = true, SweepFrom = 150, SweepTo = 25 },
            ],
            Form = "intro build a a2 b a break rise climax outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 3

    private static SynthSong ArcadeNightline()
    {
        const string a = "g5:3 g5:1 -:2 a#5:2 -:2 d6:2 c6:2 a#5:2 | a5:2 g5:2 -:2 f5:2 g5:4 -:4 | g5:3 a#5:1 -:2 d#6:2 -:2 d6:2 a#5:4 | c6:3 a5:1 -:2 f5:2 a5:4 c6:4 |" +
                         "d6:3 d6:1 -:2 g6:2 -:2 f6:2 d6:4 | c6:2 a#5:2 -:2 g5:2 a#5:4 d6:4 | d#6:4 d6:2 a#5:2 g5:4 a#5:4 | c6:2 -:2 d6:2 -:2 c6:2 a5:2 f5:4";
        const string aCounter = "-:8 d5:2 -:2 a#4:4 | -:8 c5:2 d5:2 a#4:4 | -:8 g4:2 -:2 a#4:4 | -:8 c5:2 a4:2 f4:4";
        const string b = "d#5:6 g5:2 c6:6 a#5:2 | a#5:6 g5:2 d5:8 | f#5:4 a5:4 d6:4 c6:4 | a#5:8 g5:4 d5:4 |" +
                         "g5:6 c6:2 d#6:6 d6:2 | d6:6 a#5:2 g5:8 | a5:4 c6:4 d6:4 f#6:4 | g6:12 -:4";
        const string bCounter = "c5:4 g4:4 d#5:4 g4:4 | a#4:4 g4:4 d5:4 g4:4 | a4:4 d5:4 f#5:4 d5:4 | d5:4 a#4:4 g4:8";
        const string talk = "-:2 d5:2 g5:2 -:2 a#5:2 -:6 | -:2 c6:2 a#5:2 g5:2 -:8 | -:2 g5:2 a#5:2 -:2 d#6:2 -:6 | -:2 f6:2 c6:2 a5:2 -:8";
        return new SynthSong
        {
            Id = "arcade-nightline",
            Short = "ARCNIGHT",
            Title = "Arcade Nightline",
            Character = "G minor, 112 BPM: a bouncy synth funk with a short-phrased, talking lead",
            Scale = [7, 9, 10, 0, 2, 3, 5],
            Hz = 60, Speed = 8,
            LeadWave = SoundWaveform.Saw,
            BassWave = SoundWaveform.Pulse,
            MainDrums = ["x..x....x.x.....", Back, "x.xxx.x.x.xxx.x."],
            DriveDrums = ["x..x..x.x.x..x..", "....x..x....x...", Sixteen],
            BassFigures = ["r..o.r...ro.r.f.", "r.ro..r.f.or.to.", "r---..o.r---..f."],
            ArpFigures = ["..1...2...1...3.", "0.230.230.232.45"],
            Sections =
            [
                new("intro", 8, "Gm Gm Eb F") { Bass = 1, Drums = Groove.Hats, Blip = 1, SweepFrom = 30, SweepTo = 120 },
                new("a", 8, "Gm Gm Eb F") { Lead = a, Bass = 1, Arp = 1, Drums = Groove.Main, Pads = true, Fill = true, SweepFrom = 110, SweepTo = 140 },
                new("b", 8, "Cm Gm D Gm") { Lead = b, Counter = bCounter, Bass = 2, Arp = 2, Drums = Groove.Main, Pads = true, Echo = true, Bell = true, Fill = true },
                new("a2", 8, "Gm Gm Eb F") { Lead = a, Counter = aCounter, Harmony = true, Bass = 2, Arp = 1, Drums = Groove.Main, Blip = 3, Pads = true },
                new("break", 8, "Gm Gm Eb F") { Lead = talk, Counter = aCounter, Bass = 3, Blip = 2, Drums = Groove.Kick, SweepFrom = 60, SweepTo = 100 },
                new("rise", 4, "Cm Cm D D") { Bass = 1, Arp = 2, Pads = true, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 50, SweepTo = 220 },
                new("climax", 8, "Cm Gm D Gm") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Bass = 2, Arp = 2, Pads = true, Drums = Groove.Drive, Blip = 1, Fill = true, SweepFrom = 180, SweepTo = 210 },
                new("outro", 8, "Gm Gm Eb F") { Lead = talk, Bass = 1, Drums = Groove.Main, Blip = 3, Pads = true, SweepFrom = 140, SweepTo = 30 },
            ],
            Form = "intro a b a2 break rise climax a2 outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 4

    private static SynthSong SolarHarbor()
    {
        const string a = "a5:8 -:2 g5:2 f5:4 | e5:6 a5:2 c6:8 | d6:8 -:2 c6:2 a#5:4 | g5:6 c6:2 e5:8 |" +
                         "f5:4 a5:4 c6:4 f6:4 | e6:8 c6:4 a5:4 | a#5:4 d6:4 f6:4 d6:4 | c6:12 g5:4";
        const string aCounter = "c5:4 f5:4 a4:8 | a4:4 c5:4 e5:8 | a#4:4 d5:4 f5:8 | g4:4 c5:4 e5:4 g5:4";
        const string b = "d6:6 e6:2 f6:8 | d6:4 a#5:4 f5:8 | c6:6 a5:2 f5:4 a5:4 | g5:8 c6:8 |" +
                         "f6:6 e6:2 d6:8 | a#5:4 d6:4 g6:8 | f6:4 c6:4 a5:4 c6:4 | c6:8 e6:8";
        const string bCounter = "f4:2 a4:2 d5:4 a4:8 | f4:2 a#4:2 d5:4 f5:8 | c5:2 f5:2 a5:4 c5:8 | c5:4 e5:4 g5:8";
        const string calm = "-:4 c6:4 a5:8 | -:4 b5:4 e5:8 | -:4 a#5:4 d6:8 | -:4 g5:4 e5:8";
        return new SynthSong
        {
            Id = "solar-harbor",
            Short = "SOLHARBR",
            Title = "Solar Harbor",
            Character = "F major, 90 BPM: a warm anthem ballad that opens out into a wide finale",
            Scale = [5, 7, 9, 10, 0, 2, 4],
            Hz = 60, Speed = 10,
            LeadWidth = 0.5, LeadSweep = 12,
            MainDrums = ["x.......x.......", "....x.......x...", Eighths],
            DriveDrums = ["x.....x.x.....x.", "....x.......x...", "x.xxx.xxx.xxx.xx"],
            BassFigures = ["r---------f-----", "r.....r.r...f.o.", "r..r..f.r..r..o."],
            ArpFigures = ["0...2...3...4...", "0.2.3.4.5.4.3.2."],
            Sections =
            [
                new("intro", 8, "F F Am Am Bb Bb C C") { Pads = true, Arp = 1, Bell = true, SweepFrom = 30, SweepTo = 80 },
                new("a", 8, "F Am Bb C F Am Bb C") { Lead = a, Pads = true, Arp = 1, Bass = 1, Drums = Groove.Hats, Echo = true, SweepFrom = 90, SweepTo = 120 },
                new("a2", 8, "F Am Bb C F Am Bb C") { Lead = a, Counter = aCounter, Pads = true, Arp = 2, Bass = 2, Drums = Groove.Main, Blip = 1, Fill = true },
                new("b", 8, "Dm Bb F C Dm Gm F C") { Lead = b, Counter = bCounter, Harmony = true, Pads = true, Arp = 2, Bass = 3, Drums = Groove.Main, Blip = 3, Fill = true, SweepFrom = 120, SweepTo = 180 },
                new("break", 8, "F Em Bb C") { Lead = calm, Pads = true, Bell = true, Blip = 4, SweepFrom = 50, SweepTo = 70 },
                new("rise", 4, "Bb Bb C C") { Counter = bCounter, Pads = true, Bass = 2, Arp = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 60, SweepTo = 220 },
                new("climax", 8, "Dm Bb F C Dm Gm F C") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Pads = true, Arp = 2, Bass = 3, Drums = Groove.Drive, Blip = 1, Fill = true, SweepFrom = 180, SweepTo = 210 },
                new("outro", 8, "F Am Bb F") { Lead = calm, Pads = true, Arp = 1, Bell = true, SweepFrom = 120, SweepTo = 20 },
            ],
            Form = "intro a a2 b break rise climax outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 5

    private static SynthSong VoltageRunner()
    {
        const string a = "f#5:2 c#6:2 -:2 a5:2 b5:1 a5:1 f#5:2 e5:2 f#5:2 | a5:2 d6:2 -:2 f#6:2 e6:2 d6:2 a5:4 | g#5:2 e6:2 -:2 b5:2 d#6:1 e6:1 b5:2 g#5:2 b5:2 | c#6:4 g#5:2 e5:2 g#5:2 c#6:2 e6:4 |" +
                         "f#6:2 c#6:2 -:2 a5:2 f#5:2 a5:2 c#6:4 | d6:3 e6:3 f#6:2 a6:4 f#6:4 | e6:3 b5:3 g#5:2 e6:4 g#6:4 | f#6:2 e6:2 c#6:2 g#5:2 c#6:4 -:4";
        const string aCounter = "-:4 a4:2 c#5:2 -:4 f#5:4 | -:4 a4:2 d5:2 -:4 f#5:4 | -:4 g#4:2 b4:2 -:4 e5:4 | -:4 g#4:2 c#5:2 e5:2 d#5:2 c#5:4";
        const string b = "d6:4 b5:4 f#5:4 b5:4 | a5:4 f#5:4 d6:6 e6:2 | e6:4 c#6:4 a5:4 c#6:4 | b5:4 g#5:4 e6:6 f#6:2 |" +
                         "f#6:4 d6:4 b5:4 d6:4 | f#6:4 a6:4 f#6:6 e6:2 | e6:4 a6:4 e6:4 c#6:4 | b5:8 g#6:8";
        const string bCounter = "b4:1 d5:1 f#5:2 d5:4 b4:1 d5:1 f#5:2 d5:4 | a4:1 d5:1 f#5:2 d5:4 a4:1 d5:1 f#5:2 d5:4 | a4:1 c#5:1 e5:2 c#5:4 a4:1 c#5:1 e5:2 c#5:4 | g#4:1 b4:1 e5:2 b4:4 g#4:1 b4:1 e5:2 b4:4";
        const string glide = "c#6:12 b5:4 | a5:12 f#5:4 | g#5:8 b5:8 | c#6:16";
        return new SynthSong
        {
            Id = "voltage-runner",
            Short = "VOLTRUN",
            Title = "Voltage Runner",
            Character = "F sharp minor, 150 BPM: a fast chip chase full of blips and octave jumps",
            Scale = [6, 8, 9, 11, 1, 2, 4],
            Hz = 50, Speed = 5,
            LeadWidth = 0.2, LeadSweep = 38,
            MainDrums = [Four, Back, Off],
            DriveDrums = ["x...x...x...x.x.", "....x.......x..x", Sixteen],
            BassFigures = ["rrorrrorrrorrrof", "r.o.r.o.r.o.f.o.", "r-------r-------"],
            ArpFigures = ["0303142414251425", "543210123450.3.5"],
            Sections =
            [
                new("intro", 8, "F#m D E C#m") { Blip = 2, Arp = 1, Drums = Groove.Hats, SweepFrom = 40, SweepTo = 110 },
                new("build", 8, "F#m D E C#m") { Blip = 4, Arp = 1, Bass = 1, Pads = true, Drums = Groove.Kick, Fill = true, SweepFrom = 60, SweepTo = 190 },
                new("a", 8, "F#m D E C#m") { Lead = a, Bass = 1, Drums = Groove.Main, Pads = true, Arp = 1, Echo = true, Fill = true },
                new("a2", 8, "F#m D E C#m") { Lead = a, Counter = aCounter, Harmony = true, Bass = 2, Drums = Groove.Main, Pads = true, Arp = 1, Blip = 1 },
                new("b", 8, "Bm D A E") { Lead = b, Counter = bCounter, Bass = 2, Drums = Groove.Main, Pads = true, Arp = 2, Bell = true, Fill = true, SweepFrom = 100, SweepTo = 190 },
                new("break", 8, "D E F#m F#m") { Lead = glide, Counter = aCounter, Pads = true, Blip = 3, Arp = 2, SweepFrom = 180, SweepTo = 40 },
                new("rise", 4, "D D E E") { Bass = 1, Arp = 1, Drums = Groove.Kick, Pads = true, Riser = true, Fill = true, SweepFrom = 40, SweepTo = 240 },
                new("climax", 8, "Bm D A E") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Bass = 1, Arp = 2, Drums = Groove.Drive, Pads = true, Blip = 1, Fill = true, SweepFrom = 180, SweepTo = 220 },
                new("outro", 8, "F#m D E F#m") { Lead = glide, Arp = 1, Bass = 3, Blip = 2, Drums = Groove.Hats, Pads = true, SweepFrom = 160, SweepTo = 30 },
            ],
            Form = "intro build a a2 b a2 break rise climax b climax outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 6

    private static SynthSong MidnightCircuit()
    {
        const string a = "g5:6 d#6:6 d6:4 | c6:6 g#5:6 d#5:4 | g5:4 a#5:2 d#6:6 g6:4 | f6:6 d6:2 a#5:8 |" +
                         "c6:6 g6:6 f6:4 | d#6:4 c6:2 g#5:6 c6:4 | a#5:6 g5:2 d#5:4 a#5:4 | d6:10 -:2 a#5:2 d6:2";
        const string aCounter = "-:4 c5:2 d#5:2 g5:8 | -:4 g#4:2 c5:2 d#5:8 | -:4 a#4:2 d#5:2 g5:8 | -:4 d5:2 f5:2 a#4:8";
        const string b = "g#5:3 c6:3 f6:2 d#6:4 c6:4 | g5:3 c6:3 d#6:2 d6:4 c6:4 | d#6:3 c6:3 g#5:2 c6:4 d#6:4 | d6:8 b5:4 g5:4 |" +
                         "f6:3 g#6:3 f6:2 c6:4 f6:4 | g6:3 d#6:3 c6:2 g5:4 c6:4 | d#6:4 g#6:4 g6:4 d#6:4 | f6:8 g6:4 b5:4";
        const string bCounter = "f4:4 g#4:4 c5:4 f5:4 | d#5:4 c5:4 g4:8 | g#4:4 c5:4 d#5:8 | b4:4 d5:4 g5:8";
        const string low = "c5:12 d#5:4 | g#4:12 c5:4 | a#4:8 g5:8 | f5:16";
        return new SynthSong
        {
            Id = "midnight-circuit",
            Short = "MIDCIRC",
            Title = "Midnight Circuit",
            Character = "C minor, 129 BPM: a night drive over a pumping bass with a wide-leaping lead",
            Scale = [0, 2, 3, 5, 7, 8, 10],
            Hz = 60, Speed = 7,
            LeadWave = SoundWaveform.Saw,
            MainDrums = [Four, Back, "..x...x...x...xx"],
            DriveDrums = [Four, Back, "x.xxx.xxx.xxx.xx"],
            BassFigures = [".rrr.rrr.rrr.rrr", "r.r.r.o.r.r.f.o.", "r---------------"],
            ArpFigures = ["0.3.2.3.1.3.2.3.", "0123453210123453"],
            Sections =
            [
                new("intro", 8, "Cm Cm Ab Ab") { Pads = true, Bass = 3, Blip = 4, SweepFrom = 20, SweepTo = 90 },
                new("build", 8, "Cm Ab Eb Bb") { Pads = true, Bass = 1, Arp = 1, Drums = Groove.Kick, Fill = true, SweepFrom = 30, SweepTo = 180 },
                new("a", 8, "Cm Ab Eb Bb") { Lead = a, Bass = 1, Arp = 1, Pads = true, Drums = Groove.Main, Echo = true, SweepFrom = 100, SweepTo = 130 },
                new("a2", 8, "Cm Ab Eb Bb") { Lead = a, Counter = aCounter, Harmony = true, Bass = 2, Arp = 1, Pads = true, Drums = Groove.Main, Blip = 1, Fill = true },
                new("b", 8, "Fm Cm Ab G") { Lead = b, Counter = bCounter, Bass = 2, Arp = 2, Pads = true, Drums = Groove.Main, Bell = true, Blip = 3, Fill = true, SweepFrom = 110, SweepTo = 200 },
                new("break", 8, "Cm Ab Eb Bb") { Counter = low, Pads = true, Arp = 1, Blip = 2, SweepFrom = 200, SweepTo = 50 },
                new("rise", 4, "Fm Fm G G") { Pads = true, Bass = 1, Arp = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 40, SweepTo = 230 },
                new("climax", 8, "Fm Cm Ab G") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Pads = true, Bass = 2, Arp = 2, Drums = Groove.Drive, Blip = 1, Fill = true, SweepFrom = 180, SweepTo = 220 },
                new("outro", 8, "Cm Ab Cm Cm") { Lead = low, Pads = true, Bass = 1, Drums = Groove.Hats, Arp = 1, SweepFrom = 140, SweepTo = 20 },
            ],
            Form = "intro build a a2 b a2 break rise climax b outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 7

    private static SynthSong AuroraGate()
    {
        const string a = "c#6:4 e6:4 a5:6 b5:2 | b5:4 g#5:4 e5:8 | a5:4 c#6:4 f#6:6 e6:2 | d6:4 a5:4 f#5:8 |" +
                         "e6:4 c#6:2 e6:2 a6:8 | g#6:4 e6:4 b5:8 | a5:2 c#6:2 f#6:4 e6:4 c#6:4 | d6:6 e6:2 f#6:4 d6:4";
        const string aCounter = "a4:2 c#5:2 e5:2 c#5:2 -:8 | g#4:2 b4:2 e5:2 b4:2 -:8 | a4:2 c#5:2 f#5:2 c#5:2 -:8 | a4:2 d5:2 f#5:2 d5:2 -:8";
        const string b = "b5:2 d6:4 f#6:2 -:4 d6:4 | a5:2 d6:4 f#6:2 -:4 a6:4 | c#6:2 e6:4 a6:2 -:4 e6:4 | b5:6 a5:2 g#5:4 b5:4 |" +
                         "d6:2 f#6:4 b6:2 -:4 f#6:4 | a6:2 f#6:4 d6:2 -:4 a5:4 | e6:4 c#6:4 a5:4 c#6:4 | e6:8 g#6:8";
        const string bCounter = "f#5:8 d5:4 b4:4 | d5:8 a4:4 f#4:4 | e5:8 c#5:4 a4:4 | b4:8 e5:8";
        const string hush = "e5:6 a5:2 c#6:8 | b5:16 | a5:6 f#5:2 d5:8 | e5:16";
        return new SynthSong
        {
            Id = "aurora-gate",
            Short = "AURGATE",
            Title = "Aurora Gate",
            Character = "A major, 107 BPM: an optimistic climb with call and answer between two voices",
            Scale = [9, 11, 1, 2, 4, 6, 8],
            Hz = 50, Speed = 7,
            LeadWidth = 0.38, LeadSweep = 26,
            MainDrums = ["x.......x.x...x.", Back, Off],
            DriveDrums = ["x...x...x...x...", "....x.......x.x.", Sixteen],
            BassFigures = ["r.....f.o.....f.", "r..r..r.o..f..t.", "r---------------"],
            ArpFigures = ["012.345.012.345.", "0.1.2.1.3.2.4.2."],
            Sections =
            [
                new("intro", 8, "A A E E F#m F#m D D") { Arp = 2, Pads = true, Blip = 3, SweepFrom = 30, SweepTo = 100 },
                new("build", 8, "A E F#m D") { Arp = 1, Bass = 3, Pads = true, Counter = aCounter, Drums = Groove.Kick, Fill = true, SweepFrom = 70, SweepTo = 160 },
                new("a", 8, "A E F#m D A E F#m D") { Lead = a, Arp = 2, Bass = 1, Pads = true, Drums = Groove.Main, Echo = true },
                new("a2", 8, "A E F#m D A E F#m D") { Lead = a, Counter = aCounter, Harmony = true, Arp = 1, Bass = 2, Pads = true, Drums = Groove.Main, Blip = 1, Fill = true },
                new("b", 8, "Bm D A Esus4,E Bm D A E") { Lead = b, Counter = bCounter, Arp = 2, Bass = 2, Pads = true, Drums = Groove.Main, Bell = true, Blip = 4, Fill = true, SweepFrom = 110, SweepTo = 190 },
                new("break", 8, "D D A A Bm Bm E E") { Lead = hush, Pads = true, Arp = 2, Bell = true, SweepFrom = 160, SweepTo = 50 },
                new("rise", 4, "D D E E") { Counter = aCounter, Pads = true, Arp = 1, Bass = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 50, SweepTo = 230 },
                new("climax", 8, "A E F#m D A E F#m D") { Lead = a, Counter = bCounter, Harmony = true, Wide = true, Pads = true, Arp = 1, Bass = 2, Drums = Groove.Drive, Blip = 1, Fill = true, SweepFrom = 180, SweepTo = 220 },
                new("outro", 8, "A E F#m D") { Lead = hush, Pads = true, Arp = 2, Blip = 3, Bell = true, SweepFrom = 140, SweepTo = 30 },
            ],
            Form = "intro build a a2 b break rise climax b outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 8

    private static SynthSong CopperSkyline()
    {
        const string a = "b5:12 c#6:2 d6:2 | d6:10 b5:2 g5:4 | a5:12 d6:2 f#6:2 | e6:10 c#6:2 a5:4 |" +
                         "f#6:12 e6:2 d6:2 | b5:8 d6:4 g6:4 | f#6:10 a5:2 d6:4 | c#6:8 e6:4 a6:4";
        const string aCounter = "-:4 f#4:2 b4:2 d5:8 | -:4 g4:2 b4:2 d5:8 | -:4 f#4:2 a4:2 d5:8 | -:4 e4:2 a4:2 c#5:8";
        const string b = "g5:4 b5:2 e6:2 g6:8 | f#6:4 d6:2 b5:2 f#5:8 | g5:4 b5:2 d6:2 g6:4 f#6:4 | f#6:8 a#5:4 c#6:4 |" +
                         "e6:4 g6:2 b6:2 g6:8 | d6:4 f#6:2 b6:2 f#6:8 | b5:4 d6:4 g6:4 d6:4 | c#6:8 f#6:8";
        const string bCounter = "e5:6 d5:2 b4:8 | d5:6 c#5:2 b4:8 | b4:6 d5:2 g5:8 | a#4:6 c#5:2 f#5:8";
        const string mist = "f#5:16 | g5:8 d6:8 | a5:16 | e5:8 a5:8";
        return new SynthSong
        {
            Id = "copper-skyline",
            Short = "COPSKY",
            Title = "Copper Skyline",
            Character = "B minor, 94 BPM: a cinematic half-time march with long soaring notes",
            Scale = [11, 1, 2, 4, 6, 7, 9],
            Hz = 50, Speed = 8,
            LeadWidth = 0.6, LeadSweep = 15,
            MainDrums = ["x.........x.....", "........x.......", Eighths],
            DriveDrums = ["x.....x...x..x..", "........x.....x.", Sixteen],
            BassFigures = ["r-----r-r-------", "r..r..r...r.f.o.", "r---------------"],
            ArpFigures = ["0..2..3..4..3.2.", "0231023103420534"],
            Sections =
            [
                new("intro", 8, "Bm Bm G G") { Pads = true, Bass = 3, Bell = true, Blip = 3, SweepFrom = 20, SweepTo = 70 },
                new("build", 8, "Bm G D A") { Pads = true, Bass = 1, Arp = 1, Counter = aCounter, Drums = Groove.Kick, Fill = true, SweepFrom = 60, SweepTo = 150 },
                new("a", 8, "Bm G D A") { Lead = a, Pads = true, Bass = 1, Arp = 1, Drums = Groove.Main, Echo = true, Fill = true },
                new("a2", 8, "Bm G D A") { Lead = a, Counter = aCounter, Harmony = true, Pads = true, Bass = 2, Arp = 2, Drums = Groove.Main, Blip = 1 },
                new("b", 8, "Em Bm G F# Em Bm G F#") { Lead = b, Counter = bCounter, Pads = true, Bass = 2, Arp = 2, Drums = Groove.Main, Bell = true, Blip = 4, Fill = true, SweepFrom = 100, SweepTo = 190 },
                new("break", 8, "Bm G D A") { Lead = mist, Counter = aCounter, Pads = true, Blip = 2, SweepFrom = 120, SweepTo = 40 },
                new("rise", 4, "G G F# F#") { Pads = true, Arp = 2, Bass = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 40, SweepTo = 220 },
                new("climax", 8, "Em Bm G F# Em Bm G F#") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Pads = true, Arp = 2, Bass = 2, Drums = Groove.Drive, Blip = 1, Fill = true, SweepFrom = 180, SweepTo = 210 },
                new("outro", 8, "Bm G D Bm") { Lead = mist, Pads = true, Arp = 1, Bell = true, SweepFrom = 130, SweepTo = 20 },
            ],
            Form = "intro build a a2 b break rise climax outro",
            LoopAt = "a",
        };
    }

    // ------------------------------------------------------------------ 9

    private static SynthSong LastSatellite()
    {
        const string a = "g#5:6 c#6:6 e6:4 | c#6:6 e6:2 a6:8 | g#6:6 e6:6 b5:4 | d#6:6 f#6:2 b5:8 |" +
                         "e6:6 g#6:6 c#6:4 | e6:4 c#6:4 a5:8 | b5:6 e6:6 g#6:4 | f#6:8 d#6:8";
        const string aCounter = "-:2 c#5:2 e5:2 g#5:2 -:8 | -:2 a4:2 c#5:2 e5:2 -:8 | -:2 b4:2 e5:2 g#5:2 -:8 | -:2 b4:2 d#5:2 f#5:2 -:8";
        const string b = "a5:4 c#6:4 f#6:8 | g#5:4 c#6:4 e6:8 | a5:2 b5:2 c#6:4 e6:4 a6:4 | g#6:8 c6:4 d#6:4 |" +
                         "f#6:4 a6:4 c#6:8 | e6:4 g#6:4 c#6:8 | e6:2 f#6:2 e6:4 c#6:4 a5:4 | c6:8 g#6:8";
        const string bCounter = "f#5:4 e5:4 c#5:8 | e5:4 d#5:4 c#5:8 | c#5:4 e5:4 a5:8 | g#4:4 c5:4 d#5:8";
        const string far = "c#6:16 | -:8 e6:8 | b5:16 | -:8 f#5:8";
        return new SynthSong
        {
            Id = "last-satellite",
            Short = "LASTSAT",
            Title = "Last Satellite",
            Character = "C sharp minor, 83 BPM: a weightless drift that gathers into a slow, big ending",
            Scale = [1, 3, 4, 6, 8, 9, 11],
            Hz = 50, Speed = 9,
            LeadWave = SoundWaveform.Triangle,
            MainDrums = ["x.......x.......", "....x.......x...", "..x...x...x...x."],
            DriveDrums = ["x......xx.x.....", "....x.......x...", Sixteen],
            BassFigures = ["r---------------", "r.....r.f.....o.", "r..r..r.r..r..f."],
            ArpFigures = ["0.....2.....3...", "0.1.2.3.4.3.2.1."],
            Sections =
            [
                new("intro", 8, "C#m C#m A A") { Pads = true, Arp = 1, Bell = true, Blip = 2, SweepFrom = 20, SweepTo = 60 },
                new("a", 8, "C#m A E B") { Lead = a, Pads = true, Arp = 2, Bass = 1, Echo = true, SweepFrom = 60, SweepTo = 100 },
                new("a2", 8, "C#m A E B") { Lead = a, Counter = aCounter, Pads = true, Arp = 2, Bass = 2, Drums = Groove.Main, Blip = 1, Fill = true },
                new("b", 8, "F#m C#m A G# F#m C#m A G#") { Lead = b, Counter = bCounter, Harmony = true, Pads = true, Arp = 2, Bass = 3, Drums = Groove.Main, Bell = true, Fill = true, SweepFrom = 100, SweepTo = 180 },
                new("break", 8, "A B C#m C#m") { Lead = far, Counter = aCounter, Pads = true, Blip = 4, SweepFrom = 140, SweepTo = 40 },
                new("rise", 4, "A A G# G#") { Pads = true, Arp = 2, Bass = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 40, SweepTo = 220 },
                new("climax", 8, "F#m C#m A G# F#m C#m A G#") { Lead = b, Counter = bCounter, Harmony = true, Wide = true, Pads = true, Arp = 2, Bass = 3, Drums = Groove.Drive, Blip = 3, Fill = true, SweepFrom = 170, SweepTo = 220 },
                new("outro", 8, "C#m A E C#m") { Lead = far, Pads = true, Arp = 1, Bell = true, SweepFrom = 120, SweepTo = 16 },
            ],
            Form = "intro a a2 b break rise climax outro",
            LoopAt = "a",
        };
    }
}
