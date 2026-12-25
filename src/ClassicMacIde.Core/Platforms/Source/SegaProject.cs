using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// What a Master System or Game Gear project holds besides the shared game sources: the hardware header, the palette and
/// the header made from it, the pad mapping of the game, on-screen texts that name the pad instead of a keyboard and, on
/// the Game Gear, each game's layout for 20 x 18 tiles.
/// </summary>
internal static partial class SegaProject
{
    private const string Backend = "retro_gfx_sega.c";

    /// <summary>The files of a program that is not one of the games: the backend, its headers and the banked data.</summary>
    public static void AddRuntime(Dictionary<string, string> files, string platformId)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_gfx.h", Backend, "retro_sega.h", "retro_hgr_font.h"))
        {
            files[name] = text;
        }

        files["bank2.c"] = Sega.BankSource.ReplaceLineEndings("\n") + "\n";
        AddPalette(files, platformId);
    }

    public static void Add(Dictionary<string, string> files, string game, string platformId)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_sega.h", "retro_hgr_font.h"))
        {
            files[name] = text;
        }

        AddPalette(files, platformId);
        var defines = string.Concat(Keys(game).Select(key => $"#define RETRO_SEGA_KEY_{key.Button} {key.Value}\n"));
        if (game == PortableGameTemplate.BellrootId)
        {
            defines += "#define RETRO_SEGA_ON_RELEASE 1\n";
        }

        files[Backend] = defines + files[Backend];
        var gameGear = platformId == Sega.GameGearId;
        // The Master System takes the NES edition's cheaper map drawing (one row a frame): its CPU needs it too. The
        // Game Gear offers none of those games.
        var changes = gameGear
            ? GameGearLayout(game)
            : [.. Texts(game), .. NesProject.Drawing(game).Select(c => (c.File, c.From, c.To.Replace("nes_", "sega_", StringComparison.Ordinal)))];
        foreach (var (file, from, to) in changes)
        {
            var source = files.GetValueOrDefault(file)?.ReplaceLineEndings("\n");
            var find = from.ReplaceLineEndings("\n");
            if (source is null || !source.Contains(find, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Sega edition of {game}: '{from}' is not in {file}.");
            }

            files[file] = source.Replace(find, to.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        }
    }

    /// <summary>The palette asset the Palette editor opens and the header made from it.</summary>
    private static void AddPalette(Dictionary<string, string> files, string platformId)
    {
        var palette = SegaArt.DefaultPalette(platformId);
        files[SegaArt.PaletteFile] = palette.ToJson();
        files[SegaArt.HeaderFile] = SegaArt.Header(platformId, palette);
    }

    /// <summary>
    /// The characters the pad sends where they differ from button 1 = space, button 2 = e, Start = p and button 1 with
    /// Start = r.
    /// </summary>
    private static (string Button, string Value)[] Keys(string game) => game switch
    {
        PortableGameTemplate.ArcadeBaseId => [("STOP", "'s'")],
        PortableGameTemplate.LedgeBaseId => [("STOP", "'s'"), ("1", "'w'")],
        PortableGameTemplate.CanyonBaseId or PortableGameTemplate.CryptBaseId => [("STOP", "'x'")],
        PortableGameTemplate.CometBaseId => [("STOP", "'s'"), ("1", "'w'"), ("2", "' '")],
        PortableGameTemplate.DepotId => [("2", "'u'"), ("START", "'n'")],
        PortableGameTemplate.FlipId => [("2", "'h'"), ("START", "'2'"), ("1_START", "'m'")],
        PortableGameTemplate.TwentyOneId => [("2", "'h'")],
        PortableGameTemplate.ReelsId => [("2", "'s'"), ("LEFT", "'1'"), ("DOWN", "'2'"), ("RIGHT", "'3'")],
        PortableGameTemplate.BellrootId => [("2", "'k'"), ("START", "'i'"), ("1_START", "'f'"), ("2_START", "'n'")],
        PortableGameTemplate.FloodplainId => [("2", "'n'")],
        PortableGameTemplate.KilnId => [("2", "'f'"), ("START", "'h'"), ("1_START", "'m'")],
        _ => [],
    };

    /// <summary>Lines of the shared sources that name keys, with what the Master System edition shows instead.</summary>
    private static (string File, string From, string To)[] Texts(string game) => game switch
    {
        "cellar-chase" =>
        [
            ("maze_gfx.h", "WASD STEER P PAUSE R NEW Q QUIT", "PAD STEER  PAUSE  1+PAUSE NEW"),
            ("maze_gfx.h", "R FOR ANOTHER", "1+PAUSE: AGAIN"),
            ("maze_gfx.h", "R TO RETRY", "PRESS 1+PAUSE"),
        ],
        PortableGameTemplate.ArcadeBaseId =>
        [
            ("arcade_gfx.h", "A D MOVE S STOP SPACE FIRE P R Q", "PAD MOVE  1 FIRE  PAUSE"),
            ("arcade_gfx.h", "R FOR ANOTHER", "1+PAUSE: AGAIN"),
            ("arcade_gfx.h", "R TO RETRY", "PRESS 1+PAUSE"),
        ],
        PortableGameTemplate.LedgeBaseId =>
        [
            ("ledge_gfx.h", "A D WALK S STOP W JUMP P R Q", "PAD WALK  1 JUMP  PAUSE"),
            ("ledge_gfx.h", "ALL LEVELS DONE! R", "ALL LEVELS DONE!"),
            ("ledge_gfx.h", "OUT OF LIVES. R", "OUT OF LIVES"),
        ],
        PortableGameTemplate.CanyonBaseId =>
        [
            ("canyon_gfx.h", "WASD FLY X STOP SPACE FIRE P R Q", "PAD FLY  1 FIRE  PAUSE"),
            ("canyon_gfx.h", "CANYON CLEARED! R", "CANYON CLEARED!"),
            ("canyon_gfx.h", "SHOT DOWN. R", "SHOT DOWN"),
        ],
        PortableGameTemplate.CryptBaseId =>
        [
            ("crypt_gfx.h", "WASD WALK X STOP SPACE SWORD P R Q", "PAD WALK  1 SWORD  PAUSE"),
            ("crypt_gfx.h", "TREASURE FOUND! R", "TREASURE FOUND!"),
            ("crypt_gfx.h", "YOU FELL. R TO RETRY", "YOU FELL: 1+PAUSE"),
        ],
        PortableGameTemplate.CometBaseId =>
        [
            ("comet_gfx.h", "AD RUN W JUMP S STOP SPACE FIRE", "PAD RUN  1 JUMP  2 FIRE"),
            ("comet_gfx.h", "PERFECT RUN! R", "PERFECT RUN!"),
            ("comet_gfx.h", "COURIER DONE! R", "COURIER DONE!"),
            ("comet_gfx.h", "OUT OF LIVES. R", "OUT OF LIVES"),
        ],
        PortableGameTemplate.DepotId =>
        [
            ("depot_gfx.h", "#define DEPOT_BOARD_COL 7", "#define DEPOT_BOARD_COL 8"),
            ("depot_gfx.h", "WASD MOVE  U UNDO  R RESET", "PAD MOVE 2 UNDO 1+PAUSE RESET"),
            ("depot_gfx.h", "\"Q QUIT\"", "\"\""),
            ("depot_gfx.h", "LEVEL CLEAR! N FOR NEXT LEVEL", "LEVEL CLEAR! PRESS PAUSE"),
        ],
        PortableGameTemplate.FlipId =>
        [
            ("main.c", "1 PLAY EASY COMPUTER", "PRESS PAUSE TO PLAY THE"),
            ("main.c", "2 PLAY MEDIUM COMPUTER", "COMPUTER."),
            ("main.c", "3 PLAY HARD COMPUTER", ""),
            ("main.c", "P TWO PLAYERS", ""),
            ("main.c", "H HINTS ON/OFF   Q QUIT", "2 HINTS ON/OFF  1+PAUSE MENU"),
            ("main.c", "WASD MOVE  SPACE PLAY  H HINTS", "PAD MOVE  1 PLAY  2 HINTS"),
            ("main.c", "M MENU  Q QUIT", "1+PAUSE MENU"),
            ("main.c", "N START: %s", "OPENING: %s"),
        ],
        PortableGameTemplate.TwentyOneId =>
        [
            ("main.c", "SPACE SIT DOWN AND DEAL", "1 SIT DOWN AND DEAL"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "A/D LOWER/RAISE BET  SPACE DEAL", "LEFT/RIGHT BET   1 DEAL"),
            ("main.c", "H HIT  S STAND  D DOUBLE DOWN", "2 HIT  DOWN STAND  RIGHT DOUBLE"),
            ("main.c", "H HIT  S STAND", "2 HIT  DOWN STAND"),
            ("main.c", "R NEW GAME  Q QUIT", "1+PAUSE NEW GAME"),
            ("main.c", "SPACE NEXT HAND  Q QUIT", "1 NEXT HAND"),
        ],
        PortableGameTemplate.ReelsId =>
        [
            ("main.c", "SPACE START PLAYING", "1 START PLAYING"),
            ("main.c", "P PAY TABLE", "PAUSE PAY TABLE"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "W/S BET  SPACE SPIN", "UP/2 BET  1 SPIN"),
            ("main.c", "1 2 3 HOLD  P PAYS  Q QUIT", "LEFT DOWN RIGHT HOLD  PAUSE PAYS"),
            ("main.c", "JACKPOT TARGET! R NEW GAME", "JACKPOT! 1+PAUSE NEW"),
            ("main.c", "OUT OF CREDITS. R NEW GAME", "NO CREDITS. 1+PAUSE"),
        ],
        PortableGameTemplate.BellrootId =>
        [
            ("bellroot_engine.h", "Find the bell keeper (E).", "Find the bell keeper (1)."),
            ("bellroot_engine.h", "Tonic packed. I uses one.", "Tonic packed: PAUSE uses."),
            ("bellroot_engine.h", "WASD move  E use  F back", "PAD move 1 use 1+PAUSE back"),
            ("bellroot_engine.h", "E hit K skill I tonic F flee", "1 hit  2 skill  PAUSE tonic"),
            ("bellroot_engine.h", "N next hero    Charges", "1+P flee 2+P next  Chg"),
        ],
        PortableGameTemplate.FloodplainId => [("floodplain_engine.h", "E select/move/attack  N end", "1 select/move/attack  2 end")],
        PortableGameTemplate.KilnId =>
        [
            ("kiln_circuit_engine.h", "M mode   H difficulty", "1+PAUSE mode  PAUSE level"),
            ("kiln_circuit_engine.h", "E start  Q quit", "1 start"),
            ("kiln_circuit_engine.h", "P1 AD E/F/G/R   P2 JL U/I/O/P", "1 hit 2 kick DN block UP spark"),
        ],
        PortableGameTemplate.GlassId => [("glass_archive_engine.h", "WASD move  E wait  Q quit", "PAD move  1 wait")],
        _ => [],
    };
}
