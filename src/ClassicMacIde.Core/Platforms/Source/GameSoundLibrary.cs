using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The original tunes and sound effects of the example games, written as note data (nothing is copied from any recording
/// or game) and stored as each game's <c>.cmsound</c> document, which opens in the Music designer. The tune is channel 1 of
/// the order list; the effects are the effect list plus the "Jingle" patterns outside the order list (see
/// <see cref="GameSoundExporter"/>). Notes stay inside MIDI 36..83, the range every chip of the target platforms plays.
/// </summary>
internal static class GameSoundLibrary
{
    /// <summary>The chip the document is written for on a platform (the Music designer's chip list of that platform).</summary>
    public static string ChipFor(string platformId) => platformId switch
    {
        "c64" => "sid6581",
        "amiga" => "paula",
        "atari-st" => "ay8910",
        "archimedes" => "vidc",
        "dos-x86" => "pcspeaker",
        "mac" => "macsnd",
        "apple2" => "applespk",
        "atari8" => "pokey",
        "zx-spectrum" => "ay8910",
        "msx" => "msxpsg",
        "nes" => "nesapu",
        "sms" or "gamegear" => "sn76489",
        "megadrive" => "sn76496",
        "gameboy" => "gbapu",
        "lynx" => "mikey",
        _ => string.Empty,
    };

    /// <summary>Base template ids that have a sound document.</summary>
    public static IReadOnlyList<string> Games { get; } =
    [
        PortableGameTemplate.DepotId, PortableGameTemplate.TouchlineId, PortableGameTemplate.HarborId, PortableGameTemplate.WatershedId,
        "cellar-chase", PortableGameTemplate.ArcadeBaseId, PortableGameTemplate.LedgeBaseId, PortableGameTemplate.CanyonBaseId,
        PortableGameTemplate.CryptBaseId, PortableGameTemplate.HcmId, PortableGameTemplate.VectorArenaId, PortableGameTemplate.CryptDelveId,
        PortableGameTemplate.PongDuelId, PortableGameTemplate.MetroId, PortableGameTemplate.PinballBaseId,
        PortableGameTemplate.FlipId, PortableGameTemplate.TwentyOneId, PortableGameTemplate.ReelsId, PortableGameTemplate.RaceBaseId,
        PortableGameTemplate.CometBaseId,
        PortableGameTemplate.BellrootId, PortableGameTemplate.FloodplainId,
        PortableGameTemplate.KilnId, PortableGameTemplate.GlassId,
        PortableGameTemplate.MarsId,
        PortableGameTemplate.LanternId, PortableGameTemplate.ThistleId,
    ];

    /// <summary>
    /// Why an edition cannot play its sound, or null. These programs end within a few hundred bytes of what the machine's
    /// graphics memory map allows (measured with the cc65 link map: the sound layer costs 600 to 1000 bytes on the 6502),
    /// so the editions stay silent: Watershed Councils on the Apple II 128 KB and the Commodore 64, Breakwater Ledger and Ember
    /// Ledges and the three table games and Comet Courier on the Apple II, HCM on the Commodore 64. Their backend is built without the tone code (RETRO_NO_SOUND).
    /// </summary>
    public static string? SilentBecause(string baseId, string backend) =>
        backend == "retro_game_sorcerer.c" ? "the Exidy Sorcerer has no sound hardware." :
        (backend == "retro_gfx_apple2.c" && baseId is PortableGameTemplate.WatershedId or PortableGameTemplate.HarborId or PortableGameTemplate.LedgeBaseId or
            PortableGameTemplate.FlipId or PortableGameTemplate.TwentyOneId or PortableGameTemplate.ReelsId or
            PortableGameTemplate.CometBaseId) ||
        (backend == "retro_gfx_c64.c" && baseId is PortableGameTemplate.WatershedId or PortableGameTemplate.HcmId)
            ? "the program has no room left below the graphics memory for the sound code (see docs/games)."
            : null;

    /// <summary>
    /// The full music edition of a game on a backend: how many tune tracks (one per voice) its sound layer plays and, for the
    /// Commodore 64 Ultimate, how many SIDs. <c>Tracks</c> 0 keeps the classic one-voice tune. The games listed here were
    /// measured to have program memory and frame time to spare for the multi-voice sequencer (see docs/game-progress.md).
    /// </summary>
    public static (int Tracks, int Sids) FullEdition(string baseId, string backend, string? hardwareId = null)
    {
        if (backend == "retro_gfx_c64.c" && C64FullGames.Contains(baseId)) return (C64StockTracks, 1);
        // The Amiga has memory and a 50 Hz loop to spare in every game except the ones that draw their world per frame with the CPU.
        if (backend == "retro_gfx_amiga.c" && baseId is not (PortableGameTemplate.RaceBaseId or PortableGameTemplate.VectorArenaId or PortableGameTemplate.MetroId
            or PortableGameTemplate.LanternId or PortableGameTemplate.ThistleId)) return (AmigaTracks, 1);
        // The ST has three YM2149 channels: two tune voices and one for effects.
        if (backend == "retro_gfx_atarist.c" && baseId is not (PortableGameTemplate.RaceBaseId or PortableGameTemplate.VectorArenaId or PortableGameTemplate.MetroId)) return (AtariTracks, 1);
        return default;
    }

    /// <summary>Tune tracks of the full edition on one SID (two music voices and the stealable third) and on Paula (three music channels).</summary>
    public const int C64StockTracks = 3, AmigaTracks = 3, AtariTracks = 2;

    /// <summary>
    /// C64 games whose program, tables and the three-track score still end at least 768 bytes below the VIC data at $8800
    /// (measured with cc65 and the link map; see docs/game-progress.md for the table) and that are not bound by drawing. The
    /// games left out: Breakwater Ledger, Ember Ledges, Canyon Strike, Torchlight Crypt, Sunset Circuit, Flip Fields, Twenty-One
    /// Table and Lucky Reels (less than 768 bytes would remain), Watershed Councils and HCM (already silent), Vector Arena (line
    /// drawing runs at a few frames per second, so a fuller tune would only play slower).
    /// </summary>
    internal static readonly HashSet<string> C64FullGames =
    [
        PortableGameTemplate.DepotId, PortableGameTemplate.TouchlineId, "cellar-chase", PortableGameTemplate.ArcadeBaseId,
        PortableGameTemplate.CometBaseId, PortableGameTemplate.CryptDelveId, PortableGameTemplate.PongDuelId,
        PortableGameTemplate.BellrootId, PortableGameTemplate.FloodplainId, PortableGameTemplate.KilnId, PortableGameTemplate.GlassId,
    ];

    /// <summary>The sound document with the lead of <see cref="Create"/> and a supporting arrangement on <paramref name="tracks"/> tracks.</summary>
    public static SoundProject CreateFull(string baseId, string platformId, int tracks, int sids = 1)
    {
        var project = Create(baseId, platformId);
        MusicArranger.Arrange(project, tracks);
        project.ReserveEffectVoices = true;
        project.SidCount = SidLayout.Normalize(sids);
        return project;
    }

    /// <summary>File stem of the sound document (<c>depot.cmsound</c>), also its project name.</summary>
    public static string Stem(string baseId) => baseId switch
    {
        PortableGameTemplate.DepotId => "depot",
        PortableGameTemplate.TouchlineId => "touchline",
        PortableGameTemplate.HarborId => "harbor",
        PortableGameTemplate.WatershedId => "watershed",
        "cellar-chase" => "maze",
        PortableGameTemplate.ArcadeBaseId => "arcade",
        PortableGameTemplate.LedgeBaseId => "ledge",
        PortableGameTemplate.CanyonBaseId => "canyon",
        PortableGameTemplate.CryptBaseId => "crypt",
        PortableGameTemplate.VectorArenaId => "vector_arena",
        PortableGameTemplate.LanternId => "lantern",
        PortableGameTemplate.ThistleId => "thistle",
        PortableGameTemplate.CryptDelveId => "crypt_delve",
        PortableGameTemplate.PongDuelId => "pong_duel",
        PortableGameTemplate.MetroId => "metro",
        PortableGameTemplate.MarsId => "mars",
        PortableGameTemplate.PinballBaseId => "pinball",
        PortableGameTemplate.FlipId => "flip",
        PortableGameTemplate.TwentyOneId => "twentyone",
        PortableGameTemplate.ReelsId => "reels",
        PortableGameTemplate.RaceBaseId => "race",
        PortableGameTemplate.CometBaseId => "comet",
        PortableGameTemplate.BellrootId or PortableGameTemplate.FloodplainId or PortableGameTemplate.KilnId or PortableGameTemplate.GlassId =>
            WorkshopGameAssets.Stem(baseId)!,
        _ => "hcm",
    };

    public static SoundProject Create(string baseId, string platformId)
    {
        var project = baseId switch
        {
            PortableGameTemplate.DepotId => Depot(),
            PortableGameTemplate.TouchlineId => Touchline(),
            PortableGameTemplate.HarborId => Harbor(),
            PortableGameTemplate.WatershedId => Watershed(),
            "cellar-chase" => Maze(),
            PortableGameTemplate.ArcadeBaseId => Arcade(),
            PortableGameTemplate.LedgeBaseId => Ledge(),
            PortableGameTemplate.CanyonBaseId => Canyon(),
            PortableGameTemplate.CryptBaseId => Crypt(),
            PortableGameTemplate.HcmId => Hcm(),
            PortableGameTemplate.VectorArenaId => VectorArena(),
            PortableGameTemplate.CryptDelveId => CryptDelve(),
            PortableGameTemplate.PongDuelId => PongDuel(),
            PortableGameTemplate.MetroId => Metro(),
            PortableGameTemplate.MarsId => Mars(),
            PortableGameTemplate.LanternId => FlightContent.LanternSound(),
            PortableGameTemplate.ThistleId => FlightContent.ThistleSound(),
            PortableGameTemplate.PinballBaseId => PinballStarterAssets.CreateSound(),
            PortableGameTemplate.FlipId => Flip(),
            PortableGameTemplate.TwentyOneId => TwentyOne(),
            PortableGameTemplate.ReelsId => Reels(),
            PortableGameTemplate.RaceBaseId => Race(),
            PortableGameTemplate.CometBaseId => Comet(),
            PortableGameTemplate.BellrootId or PortableGameTemplate.FloodplainId or PortableGameTemplate.KilnId or PortableGameTemplate.GlassId =>
                WorkshopScore(baseId),
            _ => throw new ArgumentException("No sound document for " + baseId, nameof(baseId)),
        };
        project.Name = Stem(baseId);
        project.ChipId = ChipFor(platformId);
        return project;
    }

    // ---------------------------------------------------------------- notation

    /// <summary>
    /// A phrase in a small notation: <c>E4:2</c> is a note (name, optional # or b, octave with C4 = middle C, length in rows),
    /// <c>r:2</c> a rest, <c>@1</c> switches to instrument 1. Bars (|) are only for reading. A note of two or more rows is
    /// released on its last row, so repeated notes stay separate.
    /// </summary>
    internal static SoundPattern Phrase(string name, string notation, int channels = 1)
    {
        var tokens = notation.Split([' ', '|', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        var rows = tokens.Where(token => token[0] != '@').Sum(token => int.Parse(token[(token.IndexOf(':') + 1)..]));
        var pattern = SoundPattern.Create(name, rows, channels);
        var channel = pattern.Channels[0];
        var row = 0;
        var instrument = 0;
        foreach (var token in tokens)
        {
            if (token[0] == '@') { instrument = int.Parse(token[1..]); continue; }
            var split = token.IndexOf(':');
            var length = int.Parse(token[(split + 1)..]);
            if (token[0] != 'r')
            {
                channel[row] = new SoundNote { Pitch = Midi(token[..split]), Instrument = instrument, Volume = 15 };
                if (length >= 2) channel[row + length - 1] = new SoundNote { Pitch = SoundNote.Off };
            }

            row += length;
        }

        return pattern;
    }

    private static int Midi(string name)
    {
        var semitone = "C D EF G A B".IndexOf(name[0]);
        var at = 1;
        if (name[at] == '#') { semitone++; at++; }
        else if (name[at] == 'b') { semitone--; at++; }
        return 12 * (int.Parse(name[at..]) + 1) + semitone;
    }

    private static SoundProject Project(int tempo, params SoundInstrument[] instruments)
    {
        var project = new SoundProject { Tempo = tempo, RowsPerBeat = 4, ChannelCount = 1, FrameHz = 50 };
        project.Instruments.AddRange(instruments);
        return project;
    }

    private static SoundInstrument Voice(string name, SoundWaveform wave, int decay = 120, int sustain = 10, int release = 90, double width = 0.5) =>
        new() { Name = name, Waveform = wave, AttackMs = 4, DecayMs = decay, Sustain = sustain, ReleaseMs = release, PulseWidth = width };

    /// <summary>Adds the phrases and plays them in the given order (indexes into the phrase list); the song loops.</summary>
    private static void Song(SoundProject project, string[] phrases, int[] order)
    {
        for (var i = 0; i < phrases.Length; i++) project.Patterns.Add(Phrase("Phrase " + (char)('A' + i), phrases[i]));
        project.Order.AddRange(order);
        project.LoopIndex = 0;
    }

    private static void Jingle(SoundProject project, string name, string notation) => project.Patterns.Add(Phrase("Jingle " + name, notation, project.ChannelCount));

    private static SoundEffect Fx(string name, SoundWaveform wave, double from, double to, int ms, int volume = 15) =>
        new() { Name = name, Waveform = wave, StartHz = from, EndHz = to, DurationMs = ms, Volume = volume, DecayMs = Math.Max(10, ms / 2), ReleaseMs = 20 };

    private static SoundProject Mars()
    {
        var project = Project(116, Voice("Brass", SoundWaveform.Pulse), Voice("Dust snare", SoundWaveform.Noise));
        Song(project,
            ["E3:2 @1 C3:2 @0 B3:3 E4:3 G4:2 F#4:2 | E4:4 @1 C3:2 @0 B3:4 E3:6",
             "A3:4 E3:4 C4:3 B3:3 r:2 | F3:4 A3:4 Ab3:3 E3:3 r:2"], [0, 1]);
        project.Patterns[0].Name = "Red Plain";
        project.Patterns[1].Name = "Valley of Winds";
        project.Effects.AddRange(
        [
            Fx("Harvest", SoundWaveform.Triangle, 440, 780, 110),
            Fx("Complete", SoundWaveform.Pulse, 510, 760, 125),
            Fx("Ready", SoundWaveform.Triangle, 660, 880, 120),
            Fx("Placed", SoundWaveform.Pulse, 220, 280, 80),
            Fx("Shot", SoundWaveform.Noise, 155, 110, 75),
            Fx("Explosion", SoundWaveform.Noise, 190, 62, 180),
            Fx("Under attack", SoundWaveform.Pulse, 780, 390, 240),
        ]);
        Jingle(project, "Victory", "E4:2 G4:2 B4:2 E5:4");
        Jingle(project, "Defeat", "G3:3 Eb3:3 C3:5");
        return project;
    }

    private static SoundProject WorkshopScore(string game)
    {
        var (tempo, voice, wave, phraseA, phraseB, victory, defeat) = game switch
        {
            PortableGameTemplate.BellrootId => (100, "Bell Road", SoundWaveform.Triangle,
                "A3:4 C4:2 E4:2 G4:4 r:4 | E4:4 D4:2 G3:2 B3:4 D4:4",
                "C4:4 E4:4 A4:4 E4:4 | G4:4 E4:2 D4:2 C4:4 r:4",
                "A4:2 C5:2 E5:2 G5:5", "E4:3 C4:3 A3:5"),
            PortableGameTemplate.FloodplainId => (124, "Reed Signals", SoundWaveform.Pulse,
                "C3:2 C3:2 r:4 G3:4 r:4 | D3:2 D3:2 r:4 A3:4 r:4",
                "C3:2 G3:2 C4:4 r:4 Bb3:2 G3:2 | D3:4 F3:4 G3:4 r:4",
                "C4:2 G4:2 C5:2 D5:2 G5:3", "G3:2 F3:2 Db3:3 C3:4"),
            PortableGameTemplate.KilnId => (152, "Firing Line", SoundWaveform.Saw,
                "A2:2 D3:2 A2:2 r:2 F3:2 D3:2 r:2 G3:2 | G2:2 C3:2 Eb3:2 C3:2 r:2 D3:2 A2:2 r:2",
                "D3:2 F3:2 A3:4 F3:2 D3:2 C3:2 r:2 | Eb3:2 G3:2 A3:2 G3:2 F3:4 A2:2 r:2",
                "D4:2 F4:2 G4:2 D5:2 F5:3", "A3:2 F3:2 Eb3:2 D3:5"),
            _ => (82, "Glass Footsteps", SoundWaveform.Triangle,
                "E3:4 r:4 B3:3 G3:2 F#3:3 | D3:4 r:4 A3:4 r:4",
                "C3:4 E3:2 G3:2 C4:3 r:5 | F3:4 E3:4 C3:4 r:4",
                "E4:2 G4:2 B4:2 E5:4", "B3:2 Gb3:2 F3:3 E3:3"),
        };
        var project = Project(tempo, Voice(voice, wave, 85, 8, 45, 0.35));
        Song(project, [phraseA, phraseB], [0, 0, 1, 0]);
        project.Effects.AddRange(
        [
            Fx("UI", SoundWaveform.Pulse, 660, 760, 80),
            Fx("Hit", SoundWaveform.Noise, 180, 90, 130),
            Fx("Pickup", SoundWaveform.Triangle, 500, 930, 180),
            Fx("Alarm", SoundWaveform.Pulse, 900, 420, 270),
        ]);
        Jingle(project, "Victory", victory);
        Jingle(project, "Defeat", defeat);
        Jingle(project, "Quit", "E4:2 B3:3");
        return project;
    }

    // ---------------------------------------------------------------- the games

    /// <summary>Puzzle: a gentle looping tune in F, with push, undo, reset and level clear.</summary>
    private static SoundProject Depot()
    {
        var p = Project(92, Voice("Warm pulse", SoundWaveform.Pulse, 160, 8, 120, 0.25));
        Song(p,
        [
            "F4:4 A4:2 C5:2 A4:4 r:4 | G4:4 Bb4:2 D5:2 Bb4:4 r:4 | A4:4 C5:2 F5:2 C5:4 A4:4 | G4:6 F4:2 E4:4 r:4",
            "D4:4 F4:2 A4:2 F4:4 r:4 | E4:4 G4:2 C5:2 G4:4 r:4 | F4:4 A4:2 C5:2 D5:4 C5:4 | Bb4:4 A4:4 G4:4 F4:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Push", SoundWaveform.Pulse, 150, 110, 70));
        p.Effects.Add(Fx("Undo", SoundWaveform.Triangle, 520, 260, 110));
        p.Effects.Add(Fx("Reset", SoundWaveform.Pulse, 330, 165, 160));
        Jingle(p, "Level clear", "C5:2 E5:2 G5:2 C5:2 G5:2 B5:10");
        return p;
    }

    /// <summary>Sports: a brisk crowd march, the referee's whistle, a kick and a goal fanfare.</summary>
    private static SoundProject Touchline()
    {
        var p = Project(128, Voice("Brass pulse", SoundWaveform.Pulse, 110, 11, 80, 0.5));
        Song(p,
        [
            "C5:2 C5:2 E5:2 G5:2 B5:4 G5:4 | A5:2 A5:2 F5:2 A5:2 G5:4 E5:4 | D5:2 D5:2 F5:2 A5:2 B5:4 G5:4 | A5:2 G5:2 F5:2 E5:2 C5:8",
            "G4:2 G4:2 B4:2 D5:2 G5:4 D5:4 | F4:2 F4:2 A4:2 C5:2 F5:4 C5:4 | E5:2 D5:2 C5:2 B4:2 A4:4 G4:4 | C5:4 E5:4 G5:4 C5:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Whistle", SoundWaveform.Pulse, 2100, 2100, 90));
        p.Effects.Add(Fx("Kick", SoundWaveform.Noise, 320, 90, 70));
        p.Effects.Add(Fx("Tackle", SoundWaveform.Noise, 260, 70, 120));
        p.Effects.Add(Fx("Pass", SoundWaveform.Pulse, 440, 660, 60));
        Jingle(p, "Goal", "C5:2 E5:2 G5:2 C5:2 E5:2 G5:2 B5:4 r:2 G5:2 B5:2 B5:10");
        Jingle(p, "Full time", "G5:4 E5:4 C5:4 G4:12");
        return p;
    }

    /// <summary>Management: a calm rolling tune in A minor, coins, a confirmation, an alert and a new-day chime.</summary>
    private static SoundProject Harbor()
    {
        var p = Project(84, Voice("Soft triangle", SoundWaveform.Triangle, 200, 12, 140));
        Song(p,
        [
            "A4:6 C5:2 E5:4 C5:4 | D5:6 C5:2 B4:4 G4:4 | A4:6 C5:2 E5:4 A5:4 | G5:6 E5:2 D5:8",
            "F4:6 A4:2 C5:4 A4:4 | G4:6 B4:2 D5:4 B4:4 | E5:6 D5:2 C5:4 B4:4 | A4:12 r:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Coin", SoundWaveform.Pulse, 1320, 1760, 90));
        p.Effects.Add(Fx("Confirm", SoundWaveform.Triangle, 440, 880, 100));
        p.Effects.Add(Fx("Alert", SoundWaveform.Pulse, 220, 150, 220));
        p.Effects.Add(Fx("Sail", SoundWaveform.Triangle, 330, 660, 160));
        Jingle(p, "New day", "E5:4 A5:4 E5:8");
        Jingle(p, "Charter done", "A4:2 C5:2 E5:2 A5:2 E5:2 A5:8");
        return p;
    }

    /// <summary>Strategy: a slow, thoughtful tune in D dorian, soft clicks and a short fanfare for good news.</summary>
    private static SoundProject Watershed()
    {
        var p = Project(76, Voice("Reed", SoundWaveform.Triangle, 240, 12, 160));
        Song(p,
        [
            "D4:6 F4:2 A4:4 G4:4 | F4:6 E4:2 D4:8 | G4:6 B4:2 D5:4 C5:4 | A4:12 r:4",
            "A4:6 C5:2 D5:4 C5:4 | B4:6 A4:2 G4:8 | F4:6 A4:2 C5:4 B4:4 | D5:12 r:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Select", SoundWaveform.Pulse, 660, 880, 50));
        p.Effects.Add(Fx("Build", SoundWaveform.Pulse, 220, 440, 140));
        p.Effects.Add(Fx("Alert", SoundWaveform.Pulse, 300, 190, 200));
        p.Effects.Add(Fx("Clash", SoundWaveform.Noise, 380, 110, 160));
        Jingle(p, "Fanfare", "D5:2 D5:2 D5:2 A5:6 G5:2 A5:8");
        Jingle(p, "Defeat", "D5:4 A4:4 F4:4 D4:12");
        return p;
    }

    /// <summary>Maze chase: a bright, nervous chiptune riff, dot blips, a power pill rise, a ghost bite and a death sweep.</summary>
    private static SoundProject Maze()
    {
        var p = Project(144, Voice("Arcade pulse", SoundWaveform.Pulse, 70, 9, 50, 0.25));
        Song(p,
        [
            "A4:1 E5:1 A4:1 E5:1 A4:1 E5:1 C5:1 E5:1 | G4:1 D5:1 G4:1 D5:1 G4:1 D5:1 B4:1 D5:1 | F4:1 C5:1 F4:1 C5:1 A4:1 C5:1 F5:1 C5:1 | E4:2 G#4:2 B4:2 E5:2",
            "E5:2 E5:1 r:1 D5:2 C5:2 | B4:2 B4:1 r:1 A4:2 G#4:2 | A4:2 A4:1 r:1 C5:2 E5:2 | D5:4 B4:4",
            "C5:1 G4:1 C5:1 G4:1 C5:1 G4:1 E5:1 G4:1 | B4:1 F#4:1 B4:1 F#4:1 B4:1 F#4:1 D#5:1 F#4:1 | A4:1 E4:1 A4:1 E4:1 A4:1 E4:1 C5:1 E4:1 | G#4:2 B4:2 E5:4",
        ], [0, 1, 2]);
        p.Effects.Add(Fx("Dot", SoundWaveform.Pulse, 880, 880, 30, 10));
        p.Effects.Add(Fx("Power", SoundWaveform.Pulse, 330, 1320, 260));
        p.Effects.Add(Fx("Bite", SoundWaveform.Pulse, 1000, 250, 180));
        p.Effects.Add(Fx("Caught", SoundWaveform.Pulse, 880, 110, 700));
        Jingle(p, "Cleared", "C5:2 E5:2 G5:2 B5:2 G5:2 B5:2 B5:8");
        Jingle(p, "Game over", "E5:4 D5:4 C5:4 B4:4 A4:12");
        return p;
    }

    /// <summary>Shooter: a driving E minor riff, laser shots, explosions, a player hit and a wave fanfare.</summary>
    private static SoundProject Arcade()
    {
        var p = Project(152, Voice("Saw lead", SoundWaveform.Saw, 90, 9, 50), Voice("Hat", SoundWaveform.Noise, 20, 0, 20));
        Song(p,
        [
            "E4:2 E4:2 G4:2 E4:2 B4:2 E4:2 A4:2 E4:2 | E4:2 E4:2 G4:2 E4:2 D5:2 E4:2 B4:2 E4:2 | C4:2 C4:2 E4:2 C4:2 G4:2 C4:2 B4:2 C4:2 | D4:2 D4:2 F#4:2 D4:2 A4:2 D4:2 B4:2 A4:2",
            "B4:4 E5:2 D5:2 B4:4 G4:4 | A4:4 D5:2 C5:2 A4:4 F#4:4 | G4:4 B4:2 E5:2 D5:4 B4:4 | E5:8 B4:4 E4:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Shot", SoundWaveform.Pulse, 1500, 400, 90, 12));
        p.Effects.Add(Fx("Explode", SoundWaveform.Noise, 500, 80, 260));
        p.Effects.Add(Fx("Hit", SoundWaveform.Noise, 300, 60, 420));
        p.Effects.Add(Fx("Saucer", SoundWaveform.Pulse, 900, 1300, 160));
        Jingle(p, "Wave clear", "E5:2 G5:2 B5:2 E5:2 G5:2 B5:8");
        Jingle(p, "Game over", "B4:4 G4:4 E4:4 B3:12");
        return p;
    }

    /// <summary>Platformer: a bouncy C major tune, jump, gem, stomp, hurt and a door fanfare.</summary>
    private static SoundProject Ledge()
    {
        var p = Project(136, Voice("Bouncy pulse", SoundWaveform.Pulse, 70, 8, 60, 0.125));
        Song(p,
        [
            "C5:2 G4:2 E5:2 G4:2 C5:2 G4:2 E5:4 | F5:2 C5:2 A5:2 C5:2 F5:2 C5:2 A5:4 | G5:2 D5:2 B5:2 D5:2 G5:2 D5:2 B5:4 | C5:4 E5:4 G5:4 r:4",
            "A4:2 E5:2 A4:2 E5:2 C5:2 E5:2 A4:4 | G4:2 D5:2 G4:2 D5:2 B4:2 D5:2 G4:4 | F4:2 C5:2 F4:2 C5:2 A4:2 C5:2 F5:4 | G4:2 B4:2 D5:2 G5:2 B5:8",
        ], [0, 1]);
        p.Effects.Add(Fx("Jump", SoundWaveform.Pulse, 330, 880, 110));
        p.Effects.Add(Fx("Gem", SoundWaveform.Pulse, 1320, 1980, 90));
        p.Effects.Add(Fx("Stomp", SoundWaveform.Pulse, 600, 150, 100));
        p.Effects.Add(Fx("Hurt", SoundWaveform.Pulse, 520, 90, 380));
        Jingle(p, "Door", "C5:2 E5:2 G5:2 C5:2 E5:2 G5:2 B5:10");
        Jingle(p, "Game over", "G4:4 E4:4 C4:4 G3:12");
        return p;
    }

    /// <summary>Scrolling shooter: a fast D minor drive, guns, blasts, damage and a boss warning.</summary>
    private static SoundProject Canyon()
    {
        var p = Project(160, Voice("Drive lead", SoundWaveform.Saw, 80, 9, 40));
        Song(p,
        [
            "D4:2 D4:2 A4:2 D4:2 F4:2 D4:2 A4:2 C5:2 | D4:2 D4:2 A4:2 D4:2 G4:2 D4:2 A4:2 G4:2 | Bb3:2 Bb3:2 F4:2 Bb3:2 D4:2 Bb3:2 F4:2 A4:2 | C4:2 C4:2 G4:2 C4:2 E4:2 C4:2 G4:2 B4:2",
            "A4:4 D5:4 F5:4 E5:4 | D5:4 C5:4 Bb4:8 | A4:4 C5:4 E5:4 D5:4 | A4:8 D4:8",
        ], [0, 1]);
        p.Effects.Add(Fx("Shot", SoundWaveform.Pulse, 1700, 600, 70, 12));
        p.Effects.Add(Fx("Blast", SoundWaveform.Noise, 450, 70, 240));
        p.Effects.Add(Fx("Hit", SoundWaveform.Noise, 280, 60, 380));
        p.Effects.Add(Fx("Boss", SoundWaveform.Pulse, 160, 240, 420));
        Jingle(p, "Boss down", "D5:2 F5:2 A5:2 D5:2 F5:2 A5:2 B5:10");
        Jingle(p, "Game over", "A4:4 F4:4 D4:4 A3:12");
        return p;
    }

    /// <summary>Dungeon: a slow, dark C minor drone-and-motif loop, sword swings, hits, a key pickup and a vault door.</summary>
    private static SoundProject Crypt()
    {
        var p = Project(62, Voice("Hollow", SoundWaveform.Triangle, 400, 10, 500));
        Song(p,
        [
            "C4:12 r:4 | Eb4:8 D4:4 r:4 | C4:12 r:4 | Gb4:8 G4:8",
            "Ab3:12 r:4 | G3:8 Bb3:4 r:4 | C4:6 Eb4:6 Gb4:4 | G4:16",
        ], [0, 1]);
        p.Effects.Add(Fx("Swing", SoundWaveform.Noise, 700, 200, 90));
        p.Effects.Add(Fx("Hit", SoundWaveform.Noise, 300, 70, 160));
        p.Effects.Add(Fx("Hurt", SoundWaveform.Pulse, 330, 90, 320));
        p.Effects.Add(Fx("Pickup", SoundWaveform.Pulse, 880, 1320, 130));
        p.Effects.Add(Fx("Door", SoundWaveform.Noise, 140, 70, 400));
        Jingle(p, "Key", "G5:2 B5:2 G5:2 B5:8");
        Jingle(p, "Vault", "C5:2 Eb5:2 G5:2 C5:2 G5:6");
        Jingle(p, "You died", "G4:2 Eb4:2 C4:2 G3:8");
        return p;
    }

    /// <summary>Adventure: the museum nocturne (a slow bell motif in D) with clicks, clues and a closing-time alarm.</summary>
    private static SoundProject Hcm()
    {
        var p = Project(92, Voice("Gallery bell", SoundWaveform.Triangle, 300, 9, 220));
        Song(p,
        [
            "D5:2 F5:2 A5:2 B5:2 A5:2 F5:2 G5:2 D5:2 | E5:2 G5:2 B5:2 B5:2 B5:2 G5:2 A5:2 F5:2",
            "A4:4 D5:4 F5:4 A5:4 | G4:4 B4:4 D5:4 G5:4 | F4:4 A4:4 C5:4 F5:4 | E5:8 D5:8",
        ], [0, 1]);
        p.Effects.Add(Fx("Click", SoundWaveform.Pulse, 1200, 1200, 20, 10));
        p.Effects.Add(Fx("Clue", SoundWaveform.Triangle, 660, 1320, 150));
        p.Effects.Add(Fx("Wrong", SoundWaveform.Pulse, 220, 150, 180));
        p.Effects.Add(Fx("Alarm", SoundWaveform.Pulse, 440, 440, 120));
        Jingle(p, "Solved", "D5:2 F5:2 A5:2 D5:2 A5:2 B5:10");
        Jingle(p, "Closing time", "B5:4 G5:4 E5:4 B4:12");
        return p;
    }

    /// <summary>Wireframe shooter: a driving minor ostinato, a laser, an explosion and a hit, wave and loss jingles.</summary>
    private static SoundProject VectorArena()
    {
        var p = Project(132, Voice("Vector pulse", SoundWaveform.Pulse, 90, 10, 60, 0.25));
        Song(p,
        [
            "E4:2 E4:2 B4:2 E4:2 G4:2 E4:2 B4:2 G4:2 | D4:2 D4:2 A4:2 D4:2 F4:2 D4:2 A4:2 F4:2 | C4:2 C4:2 G4:2 C4:2 E4:2 C4:2 G4:2 E4:2 | B3:2 B3:2 F#4:2 B3:2 D4:2 B3:2 F#4:2 D4:2",
            "E5:2 B4:2 G4:2 B4:2 E5:2 B4:2 G4:2 B4:2 | D5:2 A4:2 F4:2 A4:2 D5:2 A4:2 F4:2 A4:2 | C5:2 G4:2 E4:2 G4:2 C5:2 G4:2 E4:2 G4:2 | B4:4 F#4:4 B4:4 r:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Shot", SoundWaveform.Pulse, 1500, 300, 80));
        p.Effects.Add(Fx("Explode", SoundWaveform.Noise, 400, 80, 220));
        p.Effects.Add(Fx("Hit", SoundWaveform.Noise, 220, 60, 320));
        Jingle(p, "Wave clear", "A4:2 C5:2 E5:2 A5:2 E5:2 A5:8");
        Jingle(p, "Arena cleared", "B4:2 E5:2 G5:2 B5:2 G5:2 B5:10");
        Jingle(p, "Ship lost", "E4:4 C4:4 A3:4 E3:12");
        return p;
    }

    /// <summary>Arcade duel: a bouncy square-wave march with a bat tick, a wall tick, a score blip and a serve.</summary>
    private static SoundProject PongDuel()
    {
        var p = Project(140, Voice("Square", SoundWaveform.Pulse, 100, 10, 60, 0.5));
        Song(p,
        [
            "C5:2 E5:2 G5:2 E5:2 C5:2 E5:2 G5:4 | A4:2 C5:2 F5:2 C5:2 A4:2 C5:2 F5:4 | G4:2 B4:2 D5:2 B4:2 G4:2 B4:2 D5:4 | C5:2 G4:2 E4:2 G4:2 C5:8",
            "D5:2 F5:2 A5:2 F5:2 D5:2 F5:2 A5:4 | E5:2 G5:2 B5:2 G5:2 E5:2 G5:2 B5:4 | C5:2 E5:2 G5:2 E5:2 C5:2 E5:2 G5:4 | G4:4 D5:4 G4:4 C5:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Bat", SoundWaveform.Pulse, 880, 880, 40));
        p.Effects.Add(Fx("Wall", SoundWaveform.Pulse, 220, 220, 40));
        p.Effects.Add(Fx("Score", SoundWaveform.Triangle, 660, 330, 160));
        p.Effects.Add(Fx("Serve", SoundWaveform.Pulse, 330, 660, 80));
        Jingle(p, "Match won", "G4:2 C5:2 E5:2 G5:2 E5:2 G5:10");
        return p;
    }

    /// <summary>Roguelike: a slow dark minor tune in D, a blade, a wound, a pickup, stairs, an escape and a fall.</summary>
    private static SoundProject CryptDelve()
    {
        var p = Project(70, Voice("Hollow", SoundWaveform.Triangle, 240, 12, 160));
        Song(p,
        [
            "D4:6 F4:2 A4:4 F4:4 | C4:6 E4:2 G4:4 E4:4 | Bb3:6 D4:2 F4:4 D4:4 | A3:8 C#4:4 E4:4",
            "A4:6 G4:2 F4:4 E4:4 | D4:6 F4:2 A4:4 D5:4 | C5:6 Bb4:2 A4:4 G4:4 | A4:12 r:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Strike", SoundWaveform.Noise, 300, 100, 80));
        p.Effects.Add(Fx("Hurt", SoundWaveform.Pulse, 200, 110, 160));
        p.Effects.Add(Fx("Pickup", SoundWaveform.Pulse, 880, 1320, 100));
        p.Effects.Add(Fx("Stairs", SoundWaveform.Triangle, 330, 165, 200));
        Jingle(p, "Escaped", "D5:2 F5:2 A5:2 A5:8");
        Jingle(p, "Fallen", "A4:2 F4:2 D4:2 A3:8");
        return p;
    }

    /// <summary>City builder: the document of the template (click, build, alarm, error, a calm tune) played twice, with two endings.</summary>
    private static SoundProject Metro()
    {
        var p = MetroTemplateAssets.CreateSound();
        p.Order.Add(0);
        Jingle(p, "City thrives", "C5:2 E5:2 G5:2 C5:2 E5:2 G5:2 B5:10");
        Jingle(p, "City falls", "G4:4 E4:4 C4:4 G3:12");
        return p;
    }

    /// <summary>Board game: a calm thoughtful tune in G, a disc placed, discs flipped, a pass, a refused move and three endings.</summary>
    private static SoundProject Flip()
    {
        var p = Project(96, Voice("Soft pulse", SoundWaveform.Pulse, 180, 9, 120, 0.25));
        Song(p,
        [
            "G4:4 B4:2 D5:2 B4:4 G4:4 | A4:4 C5:2 E5:2 C5:4 A4:4 | B4:4 D5:2 G5:2 D5:4 B4:4 | A4:6 F#4:2 G4:8",
            "E4:4 G4:2 B4:2 G4:4 E4:4 | F#4:4 A4:2 C5:2 A4:4 F#4:4 | G4:4 B4:2 D5:2 C5:4 A4:4 | G4:12 r:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Place", SoundWaveform.Pulse, 520, 400, 50));
        p.Effects.Add(Fx("Flip", SoundWaveform.Pulse, 700, 1000, 80));
        p.Effects.Add(Fx("Pass", SoundWaveform.Triangle, 330, 250, 120));
        p.Effects.Add(Fx("Illegal", SoundWaveform.Pulse, 150, 120, 100));
        Jingle(p, "Win", "G4:2 B4:2 D5:2 G5:2 D5:2 G5:10");
        Jingle(p, "Lose", "D5:4 B4:4 G4:4 D4:8");
        Jingle(p, "Draw", "G4:4 D5:4 G4:8");
        return p;
    }

    /// <summary>Card table: a light swinging lounge tune in C, a dealt card, a chip, stand, push, loss and bust, and four jingles.</summary>
    private static SoundProject TwentyOne()
    {
        var p = Project(112, Voice("Lounge pulse", SoundWaveform.Pulse, 130, 10, 90, 0.5));
        Song(p,
        [
            "C4:2 E4:2 G4:2 E4:2 A4:2 G4:2 E4:2 C4:2 | D4:2 F4:2 A4:2 F4:2 B4:2 A4:2 F4:2 D4:2 | E4:2 G4:2 B4:2 G4:2 C5:2 B4:2 G4:2 E4:2 | D4:2 F4:2 G4:2 B4:2 C5:8",
            "A4:2 C5:2 E5:2 C5:2 F5:2 E5:2 C5:2 A4:2 | G4:2 B4:2 D5:2 B4:2 E5:2 D5:2 B4:2 G4:2 | F4:2 A4:2 C5:2 A4:2 D5:2 C5:2 A4:2 F4:2 | G4:2 B4:2 D5:2 G4:2 C5:8",
        ], [0, 1]);
        p.Effects.Add(Fx("Deal", SoundWaveform.Noise, 900, 400, 40));
        p.Effects.Add(Fx("Chip", SoundWaveform.Pulse, 1760, 1760, 50));
        p.Effects.Add(Fx("Push", SoundWaveform.Triangle, 440, 440, 120));
        p.Effects.Add(Fx("Lose", SoundWaveform.Pulse, 250, 150, 200));
        p.Effects.Add(Fx("Bust", SoundWaveform.Noise, 300, 80, 250));
        Jingle(p, "Win", "C5:2 E5:2 G5:2 C5:8");
        Jingle(p, "Natural", "C5:2 E5:2 G5:2 C5:2 E5:2 G5:2 B5:10");
        Jingle(p, "Goal", "G4:2 C5:2 E5:2 G5:2 E5:2 G5:2 C5:2 B5:10");
        Jingle(p, "Broke", "E4:4 C4:4 A3:4 E3:8");
        return p;
    }

    /// <summary>Slot machine: a bright bouncy tune, a click, a hold, a spin whirr, a reel stop, a win and three jingles.</summary>
    private static SoundProject Reels()
    {
        var p = Project(136, Voice("Bell pulse", SoundWaveform.Pulse, 100, 10, 70, 0.25));
        Song(p,
        [
            "E5:2 G5:2 E5:2 C5:2 E5:2 G5:2 B5:4 | D5:2 F5:2 D5:2 B4:2 D5:2 F5:2 A5:4 | C5:2 E5:2 C5:2 A4:2 C5:2 E5:2 G5:4 | F4:2 A4:2 C5:2 F5:2 E5:8",
            "C5:2 C5:2 G4:2 C5:2 E5:2 C5:2 G5:4 | B4:2 B4:2 G4:2 B4:2 D5:2 B4:2 F5:4 | A4:2 A4:2 F4:2 A4:2 C5:2 A4:2 E5:4 | G4:4 B4:4 D5:4 G5:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Click", SoundWaveform.Pulse, 1200, 900, 30));
        p.Effects.Add(Fx("Hold", SoundWaveform.Pulse, 800, 800, 50));
        p.Effects.Add(Fx("Spin", SoundWaveform.Saw, 200, 900, 600));
        p.Effects.Add(Fx("Stop", SoundWaveform.Pulse, 300, 200, 50));
        p.Effects.Add(Fx("Win", SoundWaveform.Pulse, 880, 1320, 180));
        p.Effects.Add(Fx("Error", SoundWaveform.Pulse, 200, 160, 100));
        Jingle(p, "Big win", "C5:2 E5:2 G5:2 C5:2 E5:2 G5:2 B5:10");
        Jingle(p, "Jackpot", "G4:2 C5:2 E5:2 G5:2 E5:2 G5:2 C5:2 E5:2 B5:12");
        Jingle(p, "Out of credits", "E4:4 C4:4 A3:4 E3:8");
        return p;
    }

    /// <summary>Racing: a driving minor synth tune, a rev, a start, a checkpoint, a bump, a crash, a brake and three jingles.</summary>
    private static SoundProject Race()
    {
        var p = Project(150, Voice("Drive pulse", SoundWaveform.Pulse, 80, 10, 50, 0.25));
        Song(p,
        [
            "A3:2 E4:2 A4:2 E4:2 C5:2 A4:2 E4:2 A3:2 | F3:2 C4:2 F4:2 C4:2 A4:2 F4:2 C4:2 F3:2 | G3:2 D4:2 G4:2 D4:2 B4:2 G4:2 D4:2 G3:2 | E3:2 B3:2 E4:2 B3:2 G#4:2 E4:2 B3:2 E3:2",
            "E5:4 D5:2 C5:2 A4:4 C5:4 | D5:4 C5:2 A4:2 F4:4 A4:4 | B4:4 D5:2 G5:2 D5:4 B4:4 | E5:6 D5:2 B4:8",
        ], [0, 1]);
        p.Effects.Add(Fx("Rev", SoundWaveform.Saw, 100, 300, 300));
        p.Effects.Add(Fx("Go", SoundWaveform.Pulse, 440, 880, 150));
        p.Effects.Add(Fx("Checkpoint", SoundWaveform.Pulse, 988, 1319, 100));
        p.Effects.Add(Fx("Bump", SoundWaveform.Noise, 200, 100, 60));
        p.Effects.Add(Fx("Crash", SoundWaveform.Noise, 400, 60, 400));
        p.Effects.Add(Fx("Brake", SoundWaveform.Noise, 900, 500, 120));
        Jingle(p, "Lap", "A4:2 C5:2 E5:2 A5:8");
        Jingle(p, "Finish", "A4:2 C5:2 E5:2 A5:2 E5:2 A5:2 C5:2 A5:12");
        Jingle(p, "Race over", "E4:4 C4:4 A3:4 E3:8");
        return p;
    }

    /// <summary>Platformer: a bouncy major tune, a jump, a gem, a shot, a wound, a foe hit, a pickup, a door, and a win and a loss.</summary>
    private static SoundProject Comet()
    {
        var p = Project(144, Voice("Bounce pulse", SoundWaveform.Pulse, 90, 10, 60, 0.5));
        Song(p,
        [
            "C5:2 E5:2 G5:2 E5:2 C5:2 G4:2 C5:4 | F5:2 A5:2 C5:2 A5:2 F5:2 C5:2 F5:4 | G5:2 B5:2 D5:2 B5:2 G5:2 D5:2 G5:4 | C5:2 E5:2 G5:2 C5:2 G5:8",
            "A4:2 C5:2 E5:2 C5:2 A4:2 E4:2 A4:4 | G4:2 B4:2 D5:2 B4:2 G4:2 D4:2 G4:4 | F4:2 A4:2 C5:2 A4:2 F4:2 C4:2 F4:4 | G4:4 B4:4 D5:4 G5:4",
        ], [0, 1]);
        p.Effects.Add(Fx("Jump", SoundWaveform.Pulse, 260, 520, 70));
        p.Effects.Add(Fx("Gem", SoundWaveform.Pulse, 1320, 1760, 80));
        p.Effects.Add(Fx("Fire", SoundWaveform.Pulse, 1400, 500, 70));
        p.Effects.Add(Fx("Hurt", SoundWaveform.Pulse, 220, 110, 160));
        p.Effects.Add(Fx("Zap", SoundWaveform.Noise, 500, 150, 90));
        p.Effects.Add(Fx("Pickup", SoundWaveform.Pulse, 880, 1320, 90));
        p.Effects.Add(Fx("Door", SoundWaveform.Triangle, 220, 440, 150));
        Jingle(p, "Win", "C5:2 E5:2 G5:2 C5:2 E5:2 G5:2 B5:10");
        Jingle(p, "Lose", "G4:4 E4:4 C4:4 G3:8");
        return p;
    }
}
