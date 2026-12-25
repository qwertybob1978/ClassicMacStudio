/* Lucky Reels for the Game Boy: three reels, one pay line. The symbols, reel strips, pay table and stakes are
 * reels.cmdata (Data editor); the pictures are reels.cmsprites (Sprites editor), one per symbol in table order.
 * The credits are kept in save RAM. */
#include <string.h>
#include "retro_gb.h"
#include "gb_art.h"
#include "reels_engine.h"
#include "game_sound.h"

#define REEL_X(r) ((uint8_t)(3 + 6 * (r)))
#define ROW_Y 3

static void draw_symbol(uint8_t reel, uint8_t row, uint8_t symbol)
{
    gb_tile16(REEL_X(reel), (uint8_t)(ROW_Y + 3 * row), (uint8_t)(ART_SYMBOL_0 + 4 * symbol));
}

static void draw_reel(uint8_t reel)
{
    int8_t row;
    for (row = -1; row <= 1; ++row) draw_symbol(reel, (uint8_t)(row + 1), reel_show(reel, row));
}

static void line(uint8_t row, const char *text)
{
    char out[GB_COLS + 1];
    uint8_t i;
    memset(out, ' ', GB_COLS);
    out[GB_COLS] = 0;
    for (i = 0; i < GB_COLS && text[i]; ++i) out[i] = text[i];
    gb_text(0, row, out);
}

static void draw_info(void)
{
    uint8_t i;
    line(0, "CREDITS      BET");
    gb_number(8, 0, (uint32_t)credits, 4);
    gb_number(17, 0, (uint32_t)bet, 3);
    for (i = 0; i < REELS_REELS; ++i) gb_text(REEL_X(i), 12, held[i] ? "HD" : "  ");
    gb_text(0, ROW_Y + 3, ">");
    gb_text(19, ROW_Y + 3, "<");
    if (phase == REELS_OVER) line(14, session_end == REELS_END_WIN ? "   JACKPOT TARGET!" : "   OUT OF CREDITS");
    else if (last_win > 0) { line(14, "      WIN"); gb_number(11, 14, (uint32_t)last_win, 4); }
    else line(14, spins ? "    TRY AGAIN" : "    GOOD LUCK");
    line(16, phase == REELS_OVER ? "A NEW GAME" : "A SPIN  UP BET+ B-");
    line(17, phase == REELS_OVER ? "" : "HOLD < v >");
}

static void title(void)
{
    gb_cls();
    gb_center(2, "LUCKY REELS");
    gb_tile16(3, 5, ART_SYMBOL_0 + 4 * 0);
    gb_tile16(9, 5, ART_SYMBOL_0 + 4 * 5);
    gb_tile16(15, 5, ART_SYMBOL_0 + 4 * 6);
    gb_center(9, "REACH");
    gb_number(8, 10, tuning[0].target, 4);
    gb_center(11, "CREDITS");
    gb_center(15, "A START");
}

static void spin(void)
{
    uint8_t i, frame, kept[REELS_REELS];
    memcpy(kept, held, sizeof kept);
    if (hold_spent) memset(kept, 0, sizeof kept);
    if (!reels_spin()) { retro_sfx(SFX_ERROR); return; }
    retro_sfx(SFX_SPIN);
    line(14, "");
    for (frame = 1; frame <= 36; ++frame) {
        for (i = 0; i < REELS_REELS; ++i) {
            if (kept[i]) continue;
            if (frame == 18 + 9 * i) { draw_reel(i); retro_sfx(SFX_STOP); }
            else if (frame < 18 + 9 * i && (frame & 1)) {
                uint8_t row;
                for (row = 0; row < 3; ++row) draw_symbol(i, row, reel_symbol(i, (uint8_t)(frame / 2 + row + 5 * i)));
            }
        }
        retro_gfx_present();
    }
    for (i = 0; i < REELS_REELS; ++i) draw_reel(i);
    if (phase == REELS_OVER) retro_sfx(session_end == REELS_END_WIN ? SFX_JINGLE_JACKPOT : SFX_JINGLE_OUT_OF_CREDITS);
    else if (win_kind == 3) retro_sfx(SFX_JINGLE_BIG_WIN);
    else if (last_win > 0) retro_sfx(SFX_WIN);
}

static void new_game(uint16_t seed)
{
    uint8_t i;
    uint16_t stored;
    reels_new_session(seed);
    if (gb_load(&stored, sizeof stored) && stored >= tuning[0].bet_min && stored < tuning[0].target) credits = stored;
    gb_cls();
    for (i = 0; i < REELS_REELS; ++i) draw_reel(i);
    draw_info();
}

void main(void)
{
    int key;
    uint16_t waited = 0, stored;
    gb_open();
    retro_music(1);
    title();
    while (retro_gfx_poll_key() != ' ') { ++waited; retro_gfx_present(); }
    new_game((uint16_t)(waited + DIV_REG));
    for (;;) {
        key = retro_gfx_poll_key();
        if (key) {
            if (phase == REELS_OVER) {
                if (key == ' ') new_game(DIV_REG);
            } else {
                if (key == ' ') spin();
                else if (key == 'w') {
                    reels_change_bet(bet >= tuning[0].bet_max ? tuning[0].bet_min - (int)bet : 1);
                    retro_sfx(SFX_CLICK);
                } else if (key == 'e') { reels_change_bet(-1); retro_sfx(SFX_CLICK); }
                else if (key == 'a' || key == 's' || key == 'd') {
                    if (reels_toggle_hold(key == 'a' ? 0 : key == 's' ? 1 : 2)) retro_sfx(SFX_HOLD);
                    else retro_sfx(SFX_ERROR);
                }
                draw_info();
                stored = phase == REELS_OVER ? 0 : (uint16_t)credits;
                gb_save(&stored, sizeof stored);
            }
        }
        retro_gfx_present();
    }
}
