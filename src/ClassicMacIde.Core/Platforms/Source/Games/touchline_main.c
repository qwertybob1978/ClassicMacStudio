/* Touchline Cup: a compact turn-based football match. */
#include <stdio.h>
#include <string.h>
#include "football_engine.h"

#if RETRO_GRAPHICS
#include "game_sound.h"
#include "football_gfx.h"
#else
#include "retro_game.h"
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)

static char screen[16][39];

static void clear_screen(void)
{
    retro_clear();
    memset(screen, 0, sizeof screen);
}

static void line_at(unsigned char row, const char *text)
{
    char line[39];
    unsigned char n = 0, old = (unsigned char)strlen(screen[row]);
    while (*text && n < 38) line[n++] = *text++;
    line[n] = 0;
    if (strcmp(screen[row], line) == 0) return;
    memcpy(screen[row], line, n + 1);
    while (n < old) line[n++] = ' ';
    line[n] = 0;
    retro_text(1, row, line);
}

static void draw_pitch(void)
{
    static const char marks[] = "12KABK";
    char row[FIELD_W * 2 + 1];
    unsigned char x, y;
    int at;
    row[FIELD_W * 2] = 0;
    for (y = 0; y < FIELD_H; ++y) {
        for (x = 0; x < FIELD_W; ++x) {
            at = occupant(x, y);
            row[x * 2] = at >= 0 ? marks[at] :
                (x == 0 || x == FIELD_W - 1) ? (y >= 3 && y <= 5 ? ':' : '|') :
                (y == 0 || y == FIELD_H - 1) ? '-' : x == FIELD_W / 2 ? ':' : '.';
            row[x * 2 + 1] = at < 0 ? ' ' :
                at == holder ? (at == selected ? '@' : 'o') : at == selected ? '^' : ' ';
        }
        line_at(2 + y, row);
    }
}

static void draw(void)
{
    char text[80];
    line_at(0, "TOUCHLINE CUP");
    sprintf(text, "%s %u:%u %s  %u/%u", clubs[0].name, (unsigned)score[0], (unsigned)score[1],
            clubs[1].name, elapsed, (unsigned)matches[0].turns);
    line_at(1, text);
    draw_pitch();
    sprintf(text, "%s  AIM %s  %s", roster[selected].name, aim == 3 ? "TOP" : aim == 4 ? "MID" : "LOW",
            holder == selected ? "YOU HAVE THE BALL" : side_of(holder) == PLAYER ? "YOUR CLUB" : "RIVAL BALL");
    line_at(11, text);
    line_at(12, "WASD MOVE G SWITCH P PASS T TACKLE");
    line_at(13, "I/K AIM SPACE SHOOT E WAIT R RESET");
    line_at(14, elapsed < matches[0].turns ? report :
            score[0] > score[1] ? "FULL TIME. YOU WIN! R REPLAY" :
            score[0] < score[1] ? "FULL TIME. RIVAL WINS. R REPLAY" : "FULL TIME. DRAW. R REPLAY");
    line_at(15, "Q QUIT  @ YOU WITH BALL  o BALL");
}
#endif

static int step(int x, int y)
{
    if (!move_athlete(selected, position[selected].x + x, position[selected].y + y)) {
        report = "THAT SQUARE IS BLOCKED";
        return 0;
    }
    report = "PLAYER MOVED";
    return 1;
}

int main(void)
{
    int key, action, goals;
    unsigned char turn;
    if (!retro_open("Touchline Cup")) return 1;
    retro_music(1);
    retro_sfx(SFX_WHISTLE);
    reset_match();
    clear_screen();
    draw();
    for (;;) {
        key = retro_poll_key();
        if (!key) { retro_wait_frame(); continue; }
        if (key == 'q' || key == 'Q' || key == RETRO_QUIT) {
            retro_close();
            return 0;
        }
        action = 0;
        turn = elapsed < matches[0].turns;
        goals = score[0] + score[1];
        if (key == 'r' || key == 'R') { reset_match(); retro_sfx(SFX_WHISTLE); }
        else if (key == RETRO_REDRAW) clear_screen();
        else if (elapsed < matches[0].turns) {
            switch (key) {
            case 'w': case 'W': action = step(0, -1); break;
            case 's': case 'S': action = step(0, 1); break;
            case 'a': case 'A': action = step(-1, 0); break;
            case 'd': case 'D': action = step(1, 0); break;
            case 'g': case 'G': selected = 1 - selected; break;
            case 'i': case 'I': if (aim > 3) --aim; break;
            case 'k': case 'K': if (aim < 5) ++aim; break;
            case 'p': case 'P': if (!(action = pass_ball())) report = "SELECT THE BALL CARRIER FIRST"; break;
            case 't': case 'T': if (!(action = tackle(selected))) report = "MOVE BESIDE THE RIVAL CARRIER"; break;
            case ' ': if (!(action = shoot(selected, aim))) report = "TAKE THE BALL WITHIN SIX OF GOAL"; break;
            case 'e': case 'E':
                if (holder == keeper(PLAYER)) {
                    holder = selected;
                    report = "YOUR KEEPER DISTRIBUTED";
                } else report = "YOU HELD POSITION";
                action = 1;
                break;
            default: continue;
            }
        }
        if (action) {
            advance_match(action == 2);
            if (score[0] + score[1] != goals) {
                retro_sfx(SFX_JINGLE_GOAL);
#if !RETRO_GRAPHICS
                retro_beep();
#endif
            }
            else if (turn && elapsed >= matches[0].turns) retro_sfx(SFX_JINGLE_FULL_TIME);
            else if (key == 'p' || key == 'P') retro_sfx(SFX_PASS);
            else if (key == 't' || key == 'T') retro_sfx(SFX_TACKLE);
            else if (key == ' ') retro_sfx(SFX_KICK);
        }
        draw();
    }
}

