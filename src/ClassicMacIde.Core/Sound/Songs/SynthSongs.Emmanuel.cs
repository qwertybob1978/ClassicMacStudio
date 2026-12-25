namespace ClassicMacIde.Core.Sound.Songs;

public static partial class SynthSongs
{
    // ------------------------------------------------------------------ 10

    /// <summary>
    /// The traditional Advent melody "Veni, veni, Emmanuel" (public domain) with chords, counter melody and arrangement
    /// written for ClassicStudio: one voice alone first, then layer by layer up to everything the machine can play.
    /// </summary>
    private static SynthSong Emmanuel()
    {
        // The first line alone: "O come, O come, Emmanuel, and ransom captive Israel".
        const string alone = "-:12 d5:4 | f5:4 a5:4 a5:4 a5:4 | g5:4 a#5:4 a5:4 g5:4 | f5:12 g5:4 | a5:4 f5:4 d5:4 e5:2 f5:2 | g5:4 e5:4 d5:4 c5:4 | d5:12 -:4 | -:16";
        const string verse = "-:12 d5:4 | f5:4 a5:4 a5:4 a5:4 | g5:4 a#5:4 a5:4 g5:4 | f5:12 g5:4 | a5:4 f5:4 d5:4 e5:2 f5:2 | g5:4 e5:4 d5:4 c5:4 |" +
                             "d5:12 g5:4 | g5:4 g5:4 d5:4 e5:4 | f5:4 e5:4 d5:4 c5:4 | +:8 f5:4 g5:4 | a5:4 a5:4 a5:4 g5:4 | a#5:4 a5:4 g5:4 f5:4";
        const string refrain = "+:8 c6:4 c6:4 | +:8 a5:4 a5:4 | +:8 a5:4 g5:4 | a#5:4 a5:4 g5:4 f5:4 | +:8 g5:4 a5:4 | f5:4 d5:4 e5:2 f5:2 g5:4 | e5:4 d5:4 c5:4 d5:4 | +:8 -:8";
        const string verseCounter = "-:16 | a4:8 f4:8 | d4:8 g4:8 | a4:8 f4:8 | f4:8 a4:8 | e4:8 g4:8 | f4:12 a4:4 | a#4:8 d5:8 | c5:8 e4:8 | e4:8 f4:8 | c5:8 a4:8 | d5:8 a4:8";
        const string refrainCounter = "f4:4 a4:4 g4:4 e4:4 | e4:4 g4:4 a4:4 c5:4 | c5:8 e5:8 | d5:4 a#4:4 a4:4 d5:4 | a4:8 e4:4 g4:4 | a4:4 d5:4 a#4:4 g4:4 | e4:4 g4:4 a4:4 f4:4 | f4:4 a4:4 d5:8";
        const string verseChords = "Dm Dm Gm Dm Dm C Dm Gm F,C C,Dm F Gm,Dm";
        const string refrainChords = "Dm,C C,F F,C Gm,Dm Dm,C Dm,Gm C,Dm Dm";
        return new SynthSong
        {
            Id = "emmanuel",
            Short = "EMMANUEL",
            Title = "O Come, O Come, Emmanuel",
            Melody = "Veni, veni, Emmanuel (traditional, public domain)",
            Character = "D minor, 100 BPM: a traditional Advent melody, from one lone voice to the full synth orchestra",
            Scale = [2, 4, 5, 7, 9, 10, 0],
            Hz = 60, Speed = 9,
            LeadWidth = 0.32, LeadSweep = 14,
            MainDrums = ["x.......x.x.....", Back, Eighths],
            DriveDrums = [Four, "....x.......x..x", Sixteen],
            BassFigures = ["r-------r-------", "r.r.o.r.r.r.f.o.", "r..r..o.r..r..f."],
            ArpFigures = ["0.1.2.3.4.3.2.1.", "0123454301234321"],
            Sections =
            [
                new("solo", 8, "Dm") { Lead = alone },
                new("v1", 12, verseChords) { Lead = verse, Pads = true, Bell = true, SweepFrom = 30, SweepTo = 90 },
                new("r1", 8, refrainChords) { Lead = refrain, Pads = true, Arp = 1, Echo = true, Bell = true, Blip = 1, SweepFrom = 90, SweepTo = 130 },
                new("v2", 12, verseChords) { Lead = verse, Counter = verseCounter, Pads = true, Arp = 1, Bass = 1, Drums = Groove.Kick, Blip = 2, Fill = true, SweepFrom = 90, SweepTo = 160 },
                new("r2", 8, refrainChords) { Lead = refrain, Counter = refrainCounter, Harmony = true, Pads = true, Arp = 2, Bass = 2, Drums = Groove.Main, Blip = 3, Fill = true, SweepFrom = 130, SweepTo = 190 },
                new("break", 4, "Bb C Dm Dm") { Pads = true, Arp = 1, Blip = 4, Bell = true, SweepFrom = 180, SweepTo = 50 },
                new("rise", 4, "Gm Gm A A") { Pads = true, Arp = 2, Bass = 2, Drums = Groove.Kick, Riser = true, Fill = true, SweepFrom = 50, SweepTo = 220 },
                new("v3", 12, verseChords) { Lead = verse, Counter = verseCounter, Harmony = true, Wide = true, Pads = true, Arp = 2, Bass = 3, Drums = Groove.Drive, Blip = 1, Fill = true, SweepFrom = 160, SweepTo = 210 },
                new("r3", 8, refrainChords) { Lead = refrain, Counter = refrainCounter, Harmony = true, Wide = true, Pads = true, Arp = 2, Bass = 3, Drums = Groove.Drive, Blip = 4, Bell = true, Fill = true, SweepFrom = 200, SweepTo = 220 },
                new("outro", 8, "Dm Dm Gm Dm Dm C Dm Dm") { Lead = alone, Pads = true, Bell = true, SweepFrom = 140, SweepTo = 20 },
            ],
            Form = "solo v1 r1 v2 r2 break rise v3 r3 outro",
            LoopAt = "v2",
        };
    }
}
