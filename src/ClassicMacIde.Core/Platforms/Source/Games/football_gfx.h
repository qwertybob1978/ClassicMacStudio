/* Touchline Cup on the graphics layer: a 15 x 9 pitch of 16 x 16 cells with sprite players and a ball. */
#define RETRO_ART_TOUCHLINE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define PITCH_X 8
#define PITCH_Y 24
#define SPRITE_RING 0
#define SPRITE_BALL 7
#define PLAYER_TILES 16

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < TOUCH_PLAYER; ++i) art_define(i, art_touchline[i]);
    for (i = TOUCH_PLAYER; i < TOUCH_ART_COUNT; ++i) art_define2x((unsigned char)(PLAYER_TILES + 4 * (i - TOUCH_PLAYER)), art_touchline[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static void clear_screen(void)
{
    unsigned char x, y, tile;
    retro_gfx_clear(RETRO_BLACK);
    for (y = 0; y < FIELD_H; ++y) {
        for (x = 0; x < FIELD_W; ++x) {
            tile = (x == 0 || x == FIELD_W - 1) && y >= 3 && y <= 5 ? TOUCH_NET : (x & 1) ? TOUCH_GRASS_A : TOUCH_GRASS_B;
            retro_gfx_tile((unsigned char)(PITCH_X / 8 + 2 * x), (unsigned char)(PITCH_Y / 8 + 2 * y), tile);
            retro_gfx_tile((unsigned char)(PITCH_X / 8 + 2 * x + 1), (unsigned char)(PITCH_Y / 8 + 2 * y), tile);
            retro_gfx_tile((unsigned char)(PITCH_X / 8 + 2 * x), (unsigned char)(PITCH_Y / 8 + 2 * y + 1), tile);
            retro_gfx_tile((unsigned char)(PITCH_X / 8 + 2 * x + 1), (unsigned char)(PITCH_Y / 8 + 2 * y + 1), tile);
        }
    }
    retro_gfx_frame(PITCH_X, PITCH_Y, FIELD_W * 16, FIELD_H * 16, RETRO_WHITE);
    retro_gfx_line(PITCH_X + FIELD_W * 8, PITCH_Y, PITCH_X + FIELD_W * 8, PITCH_Y + FIELD_H * 16 - 1, RETRO_WHITE);
    retro_gfx_frame(PITCH_X, PITCH_Y + 32, 48, 80, RETRO_WHITE);
    retro_gfx_frame(PITCH_X + FIELD_W * 16 - 48, PITCH_Y + 32, 48, 80, RETRO_WHITE);
}

static void draw(void)
{
    char text[40];
    unsigned char i, tile;
    gfx_line(0, 0, 18, RETRO_YELLOW, "TOUCHLINE CUP");
    gfx_line(18, 0, 14, RETRO_LIGHT_GREY, "R RESET Q QUIT");
    sprintf(text, "%s %u:%u %s  %u/%u", clubs[0].name, (unsigned)score[0], (unsigned)score[1],
            clubs[1].name, elapsed, (unsigned)matches[0].turns);
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(0, 2, 32, RETRO_LIGHT_GREY, "I/K AIM  SPACE SHOOT  E WAIT");
    for (i = 0; i < 2 * TEAM_SIZE; ++i) {
        tile = keeper(side_of(i)) == i ? (side_of(i) == PLAYER ? TOUCH_KEEPER : TOUCH_RIVAL_KEEPER) :
               side_of(i) == PLAYER ? TOUCH_PLAYER : TOUCH_RIVAL;
        retro_gfx_sprite_ex((unsigned char)(1 + i), (short)(PITCH_X + position[i].x * 16),
                            (short)(PITCH_Y + position[i].y * 16), (unsigned char)(PLAYER_TILES + 4 * (tile - TOUCH_PLAYER)), 2, 2);
    }
    retro_gfx_sprite_ex(SPRITE_RING, (short)(PITCH_X + position[selected].x * 16), (short)(PITCH_Y + position[selected].y * 16),
                        (unsigned char)(PLAYER_TILES + 4 * (TOUCH_RING - TOUCH_PLAYER)), 2, 2);
    retro_gfx_sprite(SPRITE_BALL, (short)(PITCH_X + position[holder].x * 16 + 9), (short)(PITCH_Y + position[holder].y * 16 + 8), TOUCH_BALL);
    sprintf(text, "%s  AIM %s  %s", roster[selected].name, aim == 3 ? "TOP" : aim == 4 ? "MID" : "LOW",
            holder == selected ? "YOU HAVE THE BALL" : side_of(holder) == PLAYER ? "YOUR CLUB" : "RIVAL BALL");
    gfx_line(0, 21, 32, RETRO_WHITE, text);
    gfx_line(0, 22, 32, RETRO_LIGHT_GREY, "WASD MOVE G SWAP P PASS T TACKLE");
    gfx_line(0, 23, 32, RETRO_YELLOW, elapsed < matches[0].turns ? report :
             score[0] > score[1] ? "FULL TIME. YOU WIN! R REPLAY" :
             score[0] < score[1] ? "FULL TIME. RIVAL WINS. R REPLAY" : "FULL TIME. DRAW. R REPLAY");
    retro_gfx_present();
}
