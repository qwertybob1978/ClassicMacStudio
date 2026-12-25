namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Game Gear layouts: each game's board and text placed on the 20 x 18 tiles the console shows. The game rules and
/// the art are the shared ones; only the positions, the camera of Comet Courier and the wording change.
/// </summary>
internal static partial class SegaProject
{
    private static (string File, string From, string To)[] GameGearLayout(string game) => game switch
    {
        PortableGameTemplate.DepotId => DepotLayout,
        PortableGameTemplate.FlipId => FlipLayout,
        PortableGameTemplate.TwentyOneId => TwentyOneLayout,
        PortableGameTemplate.ReelsId => ReelsLayout,
        PortableGameTemplate.CometBaseId => CometLayout,
        PortableGameTemplate.BellrootId => BellrootLayout,
        PortableGameTemplate.FloodplainId => FloodplainLayout,
        PortableGameTemplate.GlassId => GlassLayout,
        _ => [],
    };

    // The 9 x 7 board of 16 x 16 cells fills 18 x 14 tiles.
    private static readonly (string File, string From, string To)[] DepotLayout =
    [
        ("depot_gfx.h", "#define DEPOT_BOARD_COL 7", "#define DEPOT_BOARD_COL 1"),
        ("depot_gfx.h", "#define DEPOT_BOARD_ROW 4", "#define DEPOT_BOARD_ROW 2"),
        ("depot_gfx.h", """
                gfx_line(1, 0, 30, RETRO_YELLOW, "DEPOT SHIFT");
                sprintf(text, "LEVEL %u/%u  %s", (unsigned)level_index + 1, (unsigned)LEVELS_COUNT, levels[level_index].name);
                gfx_line(1, 1, 30, RETRO_LIGHT_GREEN, text);
                sprintf(text, "MOVES %lu  PUSHES %lu", moves, pushes);
                gfx_line(1, 2, 30, RETRO_WHITE, text);
            """, """
                sprintf(text, "L%u/%u M%lu P%lu", (unsigned)level_index + 1, (unsigned)LEVELS_COUNT, moves, pushes);
                gfx_line(0, 0, 20, RETRO_LIGHT_GREEN, text);
            """),
        ("depot_gfx.h", """
                gfx_line(1, 19, 30, RETRO_LIGHT_GREY, "WASD MOVE  U UNDO  R RESET");
                gfx_line(1, 20, 30, RETRO_LIGHT_GREY, "Q QUIT");
                gfx_line(1, 22, 30, RETRO_YELLOW, solved() ? (level_index + 1 == LEVELS_COUNT ? "ALL LEVELS CLEAR!" : "LEVEL CLEAR! N FOR NEXT LEVEL") : notice);
            """, """
                gfx_line(0, 17, 20, RETRO_YELLOW, solved() ? (level_index + 1 == LEVELS_COUNT ? "ALL LEVELS CLEAR!" : "CLEAR! PRESS START") :
                         *notice ? notice : "2 UNDO  1+ST RESET");
            """),
    ];

    // The 8 x 8 board of 16 x 16 squares fills 16 x 16 tiles.
    private static readonly (string File, string From, string To)[] FlipLayout =
    [
        ("table_ui.h", "#define UI_COLS 32", "#define UI_COLS 20"),
        ("main.c", """
            #define BOARD_ROW 4
            #define NOTICE_ROW 20
            #define HELP_ROW 21
            #define RESULT_ROW 23
            """, """
            #define BOARD_ROW 1
            #define NOTICE_ROW 17
            """),
        ("main.c", "art_cell2x((unsigned char)(8 + 2 * (cell % FLIP_N))", "art_cell2x((unsigned char)(2 + 2 * (cell % FLIP_N))"),
        ("main.c", """
                ui_line(0, 2, UI_WHITE, "TRAP YOUR RIVAL'S DISCS BETWEEN");
                ui_line(0, 3, UI_WHITE, "TWO OF YOURS AND FLIP THEM.");
                ui_line(0, 4, UI_WHITE, "MOST DISCS WHEN THE BOARD IS");
                ui_line(0, 5, UI_WHITE, "FULL WINS. YOU PLAY DARK (X).");
                ui_line(0, 7, UI_GREEN, "1 PLAY EASY COMPUTER");
                ui_line(0, 8, UI_GREEN, "2 PLAY MEDIUM COMPUTER");
                ui_line(0, 9, UI_GREEN, "3 PLAY HARD COMPUTER");
                ui_line(0, 10, UI_GREEN, "P TWO PLAYERS");
                sprintf(text, "N START: %s", flip_names[start_index]);
                ui_line(0, 12, UI_CYAN, text);
                ui_line(0, 14, UI_GREY, "H HINTS ON/OFF   Q QUIT");
                ui_line(0, 15, UI_GREY, hints ? "HINTS ARE ON" : "HINTS ARE OFF");
            """, """
                ui_line(0, 2, UI_WHITE, "TRAP YOUR RIVAL'S");
                ui_line(0, 3, UI_WHITE, "DISCS BETWEEN TWO");
                ui_line(0, 4, UI_WHITE, "OF YOURS. MOST");
                ui_line(0, 5, UI_WHITE, "DISCS WINS. YOU X.");
                ui_line(0, 7, UI_GREEN, "START: PLAY");
                ui_line(0, 9, UI_GREY, "2  HINTS ON/OFF");
                sprintf(text, "OPENING %s", flip_names[start_index]);
                ui_line(0, 11, UI_CYAN, text);
                ui_line(0, 13, UI_GREY, hints ? "HINTS ARE ON" : "HINTS ARE OFF");
            """),
        ("main.c", """
                sprintf(text, "DARK X %u   LIGHT O %u", (unsigned)flip_discs(board, FLIP_DARK), (unsigned)flip_discs(board, FLIP_LIGHT));
                ui_line(0, 0, UI_YELLOW, "FLIP FIELDS");
                ui_line(0, 1, UI_WHITE, text);
                ui_line(0, 2, UI_GREEN, status_text());
                draw_board();
                ui_line(0, NOTICE_ROW, UI_YELLOW, notice);
                ui_line(0, HELP_ROW, UI_GREY, "WASD MOVE  SPACE PLAY  H HINTS");
                ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "M MENU  Q QUIT");
                if (finished) {
                    result_text(text);
                    ui_line(0, RESULT_ROW, UI_YELLOW, text);
                } else {
                    ui_line(0, RESULT_ROW, UI_YELLOW, "");
                }
            """, """
                sprintf(text, "X %u  O %u", (unsigned)flip_discs(board, FLIP_DARK), (unsigned)flip_discs(board, FLIP_LIGHT));
                ui_line(0, 0, UI_WHITE, text);
                draw_board();
                if (finished) result_text(text);
                else strcpy(text, *notice ? notice : status_text());
                ui_line(0, NOTICE_ROW, UI_YELLOW, text);
            """),
    ];

    private static readonly (string File, string From, string To)[] TwentyOneLayout =
    [
        ("table_ui.h", "#define UI_COLS 32", "#define UI_COLS 20"),
        ("main.c", """
            #define TOTAL_ROW_DEALER 3
            #define DEALER_ROW 5
            #define TOTAL_ROW_YOU 9
            #define YOU_ROW 11
            #define MSG_ROW 15
            #define HELP_ROW 20
            """, """
            #define TOTAL_ROW_DEALER 2
            #define DEALER_ROW 4
            #define TOTAL_ROW_YOU 7
            #define YOU_ROW 9
            #define MSG_ROW 12
            #define HELP_ROW 15
            """),
        // Cards are three tiles wide; with more than four in a hand they stand edge to edge.
        ("main.c", "for (i = 0; i < hand_size[who] && i < 7; ++i)\n        draw_card((unsigned char)(1 + 4 * i)",
            "for (i = 0; i < hand_size[who] && i < 6; ++i)\n        draw_card((unsigned char)(1 + (hand_size[who] > 5 ? 3 : 4) * i)"),
        ("main.c", """
                ui_line(0, 2, UI_WHITE, "BEAT THE DEALER TO 21 WITHOUT");
                ui_line(0, 3, UI_WHITE, "GOING OVER. ACES COUNT 1 OR 11,");
                ui_line(0, 4, UI_WHITE, "FACES 10. DEALER STANDS ON 17.");
                sprintf(text, "START WITH %ld CHIPS, REACH %ld.", (long)TWENTYONE_RULE_START_CHIPS, (long)TWENTYONE_RULE_TARGET_CHIPS);
                ui_line(0, 6, UI_WHITE, text);
                ui_line(0, 7, UI_WHITE, "A NATURAL 21 PAYS 3 TO 2.");
                ui_line(0, 10, UI_GREEN, "SPACE SIT DOWN AND DEAL");
                ui_line(0, 12, UI_GREY, "THE WAIT BEFORE YOUR FIRST KEY");
                ui_line(0, 13, UI_GREY, "SEEDS THE SHUFFLE.");
                ui_line(0, 15, UI_GREY, "Q QUIT");
            """, """
                ui_line(0, 2, UI_WHITE, "BEAT THE DEALER TO");
                ui_line(0, 3, UI_WHITE, "21. ACES 1 OR 11,");
                ui_line(0, 4, UI_WHITE, "FACES 10. DEALER");
                ui_line(0, 5, UI_WHITE, "STANDS ON 17.");
                sprintf(text, "%ld CHIPS, GOAL %ld", (long)TWENTYONE_RULE_START_CHIPS, (long)TWENTYONE_RULE_TARGET_CHIPS);
                ui_line(0, 7, UI_WHITE, text);
                ui_line(0, 9, UI_WHITE, "NATURAL 21 PAYS 3:2");
                ui_line(0, 12, UI_GREEN, "1 SIT DOWN AND DEAL");
            """),
        ("main.c", "sprintf(text, \"CHIPS %ld  BET %ld  GOAL %ld\", chips, bet, (long)TWENTYONE_RULE_TARGET_CHIPS);",
            "sprintf(text, \"CHIPS %ld BET %ld\", chips, bet);"),
        ("main.c", "if (phase == BJ_BET) ui_line(0, MSG_ROW, UI_YELLOW, \"PLACE YOUR BET\");", """
                ui_line(0, MSG_ROW + 1, UI_YELLOW, "");
                if (phase == BJ_BET) ui_line(0, MSG_ROW, UI_YELLOW, "PLACE YOUR BET");
            """),
        ("main.c", "else if (phase == BJ_SESSION_OVER) ui_line(0, MSG_ROW, UI_YELLOW, session_end == BJ_END_WIN ? \"YOU REACHED THE GOAL! YOU WIN\" : \"YOU CANNOT COVER A BET. GAME OVER\");",
            "else if (phase == BJ_SESSION_OVER) ui_line(0, MSG_ROW, UI_YELLOW, session_end == BJ_END_WIN ? \"GOAL! YOU WIN\" : \"NO CHIPS. GAME OVER\");"),
        ("main.c", """
                if (phase == BJ_BET) {
                    ui_line(0, HELP_ROW, UI_GREY, "A/D LOWER/RAISE BET  SPACE DEAL");
                    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "Q QUIT");
                } else if (phase == BJ_PLAY) {
                    ui_line(0, HELP_ROW, UI_GREY, bj_can_double() ? "H HIT  S STAND  D DOUBLE DOWN" : "H HIT  S STAND");
                    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "Q QUIT");
                } else {
                    ui_line(0, HELP_ROW, UI_GREY, phase == BJ_SESSION_OVER ? "R NEW GAME  Q QUIT" : "SPACE NEXT HAND  Q QUIT");
                    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "");
                }
            """, """
                if (phase == BJ_BET) {
                    ui_line(0, HELP_ROW, UI_GREY, "LEFT/RIGHT: BET");
                    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "1: DEAL");
                } else if (phase == BJ_PLAY) {
                    ui_line(0, HELP_ROW, UI_GREY, "2 HIT  DOWN STAND");
                    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, bj_can_double() ? "RIGHT DOUBLE" : "");
                } else {
                    ui_line(0, HELP_ROW, UI_GREY, phase == BJ_SESSION_OVER ? "1+START NEW GAME" : "1: NEXT HAND");
                    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "");
                }
            """),
        ("main.c", "case BJ_PUSH: return \"PUSH: YOUR BET IS RETURNED\";", "case BJ_PUSH: return \"PUSH: BET RETURNED\";"),
        ("main.c", "case BJ_NATURAL: return \"TWENTY-ONE! YOU WIN BIG\";", "case BJ_NATURAL: return \"TWENTY-ONE! BIG WIN\";"),
        ("main.c", "case BJ_BUST: return \"BUST OVER 21: YOU LOSE\";", "case BJ_BUST: return \"BUST: YOU LOSE\";"),
        ("main.c", "case BJ_DEALER_BUST: return \"DEALER BUSTS: YOU WIN\";", "case BJ_DEALER_BUST: return \"DEALER BUSTS: WIN\";"),
    ];

    private static readonly (string File, string From, string To)[] ReelsLayout =
    [
        ("table_ui.h", "#define UI_COLS 32", "#define UI_COLS 20"),
        ("main.c", """
            #define MSG_ROW 12
            #define HELP_ROW 19
            """, """
            #define MSG_ROW 10
            #define HELP_ROW 13
            """),
        ("reels_gfx.h", "#define REEL_COL(reel) (7 + 7 * (reel))", "#define REEL_COL(reel) (3 + 6 * (reel))"),
        ("reels_gfx.h", "#define REEL_ROW 4", "#define REEL_ROW 3"),
        ("main.c", """
                gfx_line(4, 6, 2, UI_RED, ">>");
                gfx_line(27, 6, 2, UI_RED, "<<");
            """, """
                gfx_line(0, 5, 2, UI_RED, ">>");
                gfx_line(18, 5, 2, UI_RED, "<<");
            """),
        ("main.c", """
                sprintf(text, "%s %-7s %5s %4s %4s", " ", "SYMBOL", "THREE", "TWO", "ONE");
            """, """
                strcpy(text, " SYMBOL  3   2   1");
            """),
        ("main.c", "sprintf(text, \"%s %-7s %5u %4u %4u\", ", "sprintf(text, \"%s%-7s%4u%4u%4u\", "),
        ("main.c", """
                ui_line(0, 12, UI_GREY, "PAYS ARE TIMES YOUR BET, READ");
                ui_line(0, 13, UI_GREY, "FROM THE LEFT REEL ON THE LINE.");
                ui_line(0, 15, UI_GREEN, "ANY KEY GOES BACK");
            """, """
                ui_line(0, 12, UI_GREY, "PAYS TIMES THE BET,");
                ui_line(0, 13, UI_GREY, "FROM THE LEFT REEL.");
                ui_line(0, 15, UI_GREEN, "ANY KEY GOES BACK");
            """),
        ("main.c", """
                ui_line(0, 2, UI_WHITE, "THREE REELS, ONE PAY LINE.");
                sprintf(text, "START WITH %u CREDITS.", (unsigned)tuning[0].start_credits);
                ui_line(0, 3, UI_WHITE, text);
                sprintf(text, "REACH %u CREDITS TO WIN.", (unsigned)tuning[0].target);
                ui_line(0, 4, UI_WHITE, text);
                ui_line(0, 5, UI_WHITE, "RUN OUT AND THE MACHINE WINS.");
                ui_line(0, 8, UI_GREEN, "SPACE START PLAYING");
                ui_line(0, 9, UI_GREEN, "P PAY TABLE");
                ui_line(0, 11, UI_GREY, "THE WAIT BEFORE YOUR FIRST KEY");
                ui_line(0, 12, UI_GREY, "SEEDS THE REELS.");
                ui_line(0, 14, UI_GREY, "Q QUIT");
            """, """
                ui_line(0, 2, UI_WHITE, "3 REELS, 1 LINE.");
                sprintf(text, "START %u CREDITS", (unsigned)tuning[0].start_credits);
                ui_line(0, 4, UI_WHITE, text);
                sprintf(text, "REACH %u TO WIN", (unsigned)tuning[0].target);
                ui_line(0, 5, UI_WHITE, text);
                ui_line(0, 8, UI_GREEN, "1 START PLAYING");
                ui_line(0, 9, UI_GREEN, "START: PAY TABLE");
            """),
        ("main.c", "sprintf(text, \"CREDITS %ld  BET %ld  GOAL %u\", credits, bet, (unsigned)tuning[0].target);",
            "sprintf(text, \"CREDITS %ld BET %ld\", credits, bet);"),
        ("main.c", """
                ui_line(0, HELP_ROW, UI_GREY, "W/S BET  SPACE SPIN");
                ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "1 2 3 HOLD  P PAYS  Q QUIT");
                if (phase == REELS_OVER) ui_line(0, (unsigned char)(HELP_ROW + 2), UI_GREEN, session_end == REELS_END_WIN ? "JACKPOT TARGET! R NEW GAME" : "OUT OF CREDITS. R NEW GAME");
                else ui_line(0, (unsigned char)(HELP_ROW + 2), UI_GREEN, "");
            """, """
                ui_line(0, HELP_ROW, UI_GREY, "UP/2 BET  1 SPIN");
                ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "LEFT DOWN RIGHT HOLD");
                ui_line(0, (unsigned char)(HELP_ROW + 2), UI_GREY, "START PAY TABLE");
                if (phase == REELS_OVER) ui_line(0, (unsigned char)(HELP_ROW + 3), UI_GREEN, session_end == REELS_END_WIN ? "JACKPOT! 1+ST NEW" : "NO CREDITS 1+ST NEW");
                else ui_line(0, (unsigned char)(HELP_ROW + 3), UI_GREEN, "");
            """),
    ];

    // The view narrows to 20 x 16 tiles and the camera follows the courier inside it.
    private static readonly (string File, string From, string To)[] CometLayout =
    [
        ("comet_engine.h", "#define CMT_VIEW_W 32", "#define CMT_VIEW_W 20"),
        ("comet_engine.h", "#define CMT_VIEW_H 20", "#define CMT_VIEW_H 16"),
        ("comet_engine.h", "if (sx > 152 &&", "if (sx > 96 &&"),
        ("comet_engine.h", "else if (sx < 88 &&", "else if (sx < 56 &&"),
        ("comet_engine.h", "if (sy > 104 &&", "if (sy > 72 &&"),
        ("comet_gfx.h", """
                gfx_line(0, 0, 32, RETRO_YELLOW, "COMET COURIER");
                gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "AD RUN W JUMP S STOP SPACE FIRE");
            """, ""),
        ("comet_gfx.h", """
                text[16] = 'G';
                cmt_digits(text + 17, cm.gems, 2);
                text[19] = '/';
                cmt_digits(text + 20, cm.gems_total, 2);
                if (cm.key) memcpy(text + 23, "KEY", 3);
                gfx_line(0, 1, 32, RETRO_WHITE, text);
                gfx_line(14, 0, 18, RETRO_YELLOW, cm.outcome > 0 ? (cm.outcome > 1 ? "PERFECT RUN! R" : "COURIER DONE! R") : cm.outcome < 0 ? "OUT OF LIVES. R" :
                         paused ? "PAUSED" : cm.ready ? "GET READY" : "");
            """, """
                gfx_line(0, 1, 20, RETRO_WHITE, text);
                memset(text, ' ', 20);
                text[20] = 0;
                text[0] = 'G';
                cmt_digits(text + 1, cm.gems, 2);
                text[3] = '/';
                cmt_digits(text + 4, cm.gems_total, 2);
                if (cm.key) memcpy(text + 7, "KEY", 3);
                gfx_line(0, 0, 20, RETRO_YELLOW, cm.outcome > 0 ? (cm.outcome > 1 ? "PERFECT RUN!" : "COURIER DONE!") : cm.outcome < 0 ? "OUT OF LIVES" :
                         paused ? "PAUSED" : cm.ready ? "GET READY" : text);
            """),
        ("comet_gfx.h", "(unsigned short)(x + 8) > 264 || (unsigned short)y > 160", "(unsigned short)(x + 8) > 168 || (unsigned short)y > 128"),
    ];

    private static readonly (string File, string From, string To)[] BellrootLayout =
    [
        ("bellroot_engine.h", "Find the bell keeper (E).", "Find the keeper (1)."),
        ("bellroot_engine.h", "Tonic packed. I uses one.", "Tonic: START uses."),
        ("bellroot_engine.h", "retro_gfx_frame(163, 16, 74, 56, 11);", "retro_gfx_frame(99, 16, 56, 48, 11);"),
        ("bellroot_engine.h", "(short)(180 + px * 5), (short)(24 + py * 5)", "(short)(104 + px * 5), (short)(20 + py * 5)"),
        ("bellroot_engine.h", """
                    TEXT(1, EXP_ROW(10, 19), 3, notice);
                    TEXT(1, EXP_ROW(11, 20), 1, "WASD move  E use  F back");
            """, """
                    retro_sega_wrap(1, 10, 3, notice, 2);
                    TEXT(1, 12, 1, "1 use  1+ST back");
            """),
        ("bellroot_engine.h", """
                        row = 5 + i;
                        TEXT(2, row, 1, party[i].name);
                        number(12, row, hp[i]);
            """, """
                        row = 8 + i;
                        TEXT(2, row, 1, party[i].name);
                        number(12, row, hp[i]);
            """),
        ("bellroot_engine.h", """
                    TEXT(1, 9, 1, "E hit K skill I tonic F flee");
                    TEXT(1, 10, 1, "N next hero    Charges");
                    number(29, 10, skill);
                }
                TEXT(1, EXP_ROW(13, 22), 1, "Lv    XP      Gold    Tonic");
                number(4, EXP_ROW(13, 22), level + 1);
                number(10, EXP_ROW(13, 22), xp);
                number(20, EXP_ROW(13, 22), coins);
                number(29, EXP_ROW(13, 22), tonics);
                if (ending == GAME_WIN) TEXT(1, EXP_ROW(15, 23), 7, "The bell rings over the moor.");
                if (ending == GAME_LOSE) TEXT(1, EXP_ROW(15, 23), 2, "The caravan has fallen.");
                if (ending == GAME_QUIT) TEXT(1, EXP_ROW(15, 23), 1, "The caravan turns back.");
            """, """
                    TEXT(1, 11, 1, "Charges");
                    number(10, 11, skill);
                    TEXT(1, 12, 1, "1 hit  2 skill");
                    TEXT(1, 13, 1, "START tonic");
                    TEXT(1, 14, 1, "1+ST flee 2+ST next");
                }
                TEXT(1, 15, 1, "Lv  XP   Gold Tonic");
                number(1, 16, level + 1);
                number(5, 16, xp);
                number(10, 16, coins);
                number(15, 16, tonics);
                if (ending == GAME_WIN) TEXT(1, 17, 7, "The bell rings!");
                if (ending == GAME_LOSE) TEXT(1, 17, 2, "Caravan fallen.");
                if (ending == GAME_QUIT) TEXT(1, 17, 1, "Turned back.");
            """),
    ];

    private static readonly (string File, string From, string To)[] FloodplainLayout =
    [
        ("floodplain_engine.h", "E select/move/attack  N end", "1 act 2 end turn"),
        ("floodplain_engine.h", """
                TEXT(18, 3, 1, "Turn");
                number(23, 3, turn);
                TEXT(18, 4, 7, scenarios[scenario].flag ? "Reach flag" : "Rout rival");
            """, """
                TEXT(10, 2, 1, "Turn");
                number(15, 2, turn);
                TEXT(10, 3, 7, scenarios[scenario].flag ? "Reach flag" : "Rout rival");
            """),
        ("floodplain_engine.h", """
                    TEXT(18, 6, 3, classes[units[at].kind].name);
                    TEXT(18, 7, 1, "HP");
                    number(21, 7, units[at].hp);
                    TEXT(18, 8, 1, "Move / Reach");
                    number(18, 9, classes[units[at].kind].move);
                    number(25, 9, classes[units[at].kind].range);
                }
                TEXT(1, EXP_ROW(14, 19), 1, notice);
                if (ending == GAME_WIN) TEXT(1, EXP_ROW(15, 21), 7, "All signals restored.");
                if (ending == GAME_LOSE) TEXT(1, EXP_ROW(15, 21), 2, "The floodplain goes dark.");
                if (ending == GAME_QUIT) TEXT(1, EXP_ROW(15, 21), 1, "Command withdrawn.");
            """, """
                    TEXT(10, 5, 3, classes[units[at].kind].name);
                    TEXT(10, 6, 1, "HP");
                    number(15, 6, units[at].hp);
                    TEXT(10, 7, 1, "Move");
                    number(15, 7, classes[units[at].kind].move);
                    TEXT(10, 8, 1, "Reach");
                    number(16, 8, classes[units[at].kind].range);
                }
                retro_sega_wrap(1, 13, 1, notice, 3);
                if (ending == GAME_WIN) TEXT(1, 17, 7, "Signals restored.");
                if (ending == GAME_LOSE) TEXT(1, 17, 2, "The plain is dark.");
                if (ending == GAME_QUIT) TEXT(1, 17, 1, "Command withdrawn.");
            """),
    ];

    private static readonly (string File, string From, string To)[] GlassLayout =
    [
        ("glass_archive_engine.h", """
                TEXT(EXP_ROW(17, 1), EXP_ROW(3, 19), 1, card ? "Card: held" : "Card: missing");
                TEXT(17, EXP_ROW(5, 19), 2, alarm ? "ALARM" : "Quiet");
                if (alarm) number(23, EXP_ROW(5, 19), alarm);
                TEXT(1, EXP_ROW(12, 21), 1, "WASD move  E wait  Q quit");
                TEXT(1, EXP_ROW(13, 22), 3, notice);
                if (ending == GAME_WIN) TEXT(1, EXP_ROW(15, 23), 7, "Archive secured. You slip out.");
                if (ending == GAME_LOSE) TEXT(1, EXP_ROW(15, 23), 2, "Caught in the gallery.");
                if (ending == GAME_QUIT) TEXT(1, EXP_ROW(15, 23), 1, "The archive stays sealed.");
            """, """
                TEXT(14, 2, 1, "Card");
                TEXT(14, 3, 1, card ? "held" : "none");
                TEXT(14, 5, 2, alarm ? "ALARM" : "Quiet");
                if (alarm) number(14, 6, alarm);
                TEXT(1, 11, 1, "Pad move  1 wait");
                retro_sega_wrap(1, 13, 3, notice, 2);
                if (ending == GAME_WIN) TEXT(1, 16, 7, "You slip out!");
                if (ending == GAME_LOSE) TEXT(1, 16, 2, "Caught.");
                if (ending == GAME_QUIT) TEXT(1, 16, 1, "Sealed.");
            """),
    ];
}
