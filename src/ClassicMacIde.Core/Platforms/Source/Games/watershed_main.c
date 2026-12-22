/* Watershed Councils: settle the basin or capture the Highland capital. */
#include <stdio.h>
#include "strategy_engine.h"

static unsigned char selected;
static const char *notice;

#if !RETRO_GRAPHICS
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
    unsigned char old = (unsigned char)strlen(screen[row]);
    unsigned char n = 0, length;
    while (*text && n < 38) line[n++] = *text++;
    line[n] = 0;
    if (strcmp(screen[row], line) == 0) return;
    length = n;
    memcpy(screen[row], line, length + 1);
    while (n < old) line[n++] = ' ';
    line[n] = 0;
    retro_text(1, row, line);
}
#endif

static int selected_unit(void)
{
    return selected < UNIT_LIMIT && units[selected].cell != NO_CELL &&
           units[selected].side == PLAYER;
}

static void select_next(void)
{
    unsigned char attempt;
    for (attempt = 0; attempt < UNIT_LIMIT; ++attempt) {
        selected = (selected + 1) % UNIT_LIMIT;
        if (selected_unit()) return;
    }
    selected = UNIT_LIMIT;
}

#if RETRO_GRAPHICS
#include "game_sound.h"
#include "watershed_gfx.h"
#else
static void draw_map(void)
{
    static const char terrain[] = ".*^~+";
    unsigned char x, y, cell;
    int unit, town;
    char row[WIDTH * 2 + 1];
    row[WIDTH * 2] = 0;
    for (y = 0; y < HEIGHT; ++y) {
        for (x = 0; x < WIDTH; ++x) {
            cell = y * WIDTH + x;
            row[x * 2] = explored[cell] ? terrain[watershed_terrain[cell]] : '?';
            row[x * 2 + 1] = ' ';
            if (!sight[cell]) continue;
            town = town_at(cell);
            unit = unit_at(cell);
            if (town >= 0) row[x * 2] = towns[town].side == PLAYER ? 'C' : 'X';
            if (unit >= 0) {
                row[x * 2 + 1] = units[unit].side == RIVAL ? '!' :
                    unit == selected ? '@' : units[unit].type == SCOUT ? 'S' : 'G';
            }
        }
        line_at(2 + y, row);
    }
}

static void draw(void)
{
    char text[80];
    const Faction *player = &factions[PLAYER];
    const Unit *unit = selected_unit() ? &units[selected] : 0;
    line_at(0, "WATERSHED COUNCILS");
    sprintf(text, "TURN %u/%u  GOLD %u  TOWNS %u",
            year, (unsigned)WATERSHED_S0_TURNS, player->treasury, (unsigned)controlled(PLAYER));
    line_at(1, text);
    draw_map();
    if (unit) {
        sprintf(text, "%s MOVES %u HP %u  %s %u/9", unit->type == SCOUT ? "SCOUT" : "GUARD",
                (unsigned)unit->moves, (unsigned)unit->strength,
                player->tech == ALL_TECH ? "DONE" : player->study == CROPS ? "CROPS" : "METAL",
                (unsigned)player->science);
    } else {
        sprintf(text, "NO UNIT  %s %u/9", player->tech == ALL_TECH ? "DONE" :
                player->study == CROPS ? "CROPS" : "METAL", (unsigned)player->science);
    }
    line_at(11, text);
    line_at(12, "WASD MOVE G NEXT F FOUND E END");
    line_at(13, "B GUARD  N SCOUT  R STUDY  Q QUIT");
    line_at(14, outcome > 0 ? "COUNCILS UNITED!  1 RESTART" :
                outcome < 0 ? "THE COUNCIL FELL.  1 RESTART" : notice);
}
#endif

static void new_game(void)
{
    reset_realm();
    selected = 0;
    if (!selected_unit()) select_next();
    notice = "FOUND TOWNS, TAKE RIVAL CAPITAL";
    clear_screen();
}

static void march(unsigned char direction)
{
    enum MoveResult result;
    if (!selected_unit()) { notice = "RECRUIT A UNIT AT THE CAPITAL"; return; }
    result = move_unit(selected, direction);
    switch (result) {
    case MOVED: notice = "UNIT MOVED"; break;
    case CANNOT_ENTER: notice = "THAT TERRAIN IS IMPASSABLE"; break;
    case NEED_MOVES: notice = "END TURN TO RESTORE MOVEMENT"; break;
    case UNIT_BLOCKED: notice = "CELL BLOCKED OR SCOUT CANNOT FIGHT"; break;
    case DEFEATED: notice = "UNIT DEFEATED"; select_next(); break;
    }
    retro_sfx(result == MOVED ? SFX_SELECT : result == DEFEATED ? SFX_CLASH : SFX_ALERT);
    refresh_sight();
}

static void train(unsigned char type)
{
    int index = recruit(PLAYER, type);
    if (index < 0) { notice = "NEED GOLD AND AN EMPTY CAPITAL"; retro_sfx(SFX_ALERT); return; }
    retro_sfx(SFX_BUILD);
    selected = (unsigned char)index;
    notice = "UNIT JOINS NEXT TURN";
    refresh_sight();
}

int main(void)
{
    int key, before;
    if (!retro_open("Watershed Councils")) return 1;
    retro_music(1);
    new_game();
    draw();
    for (;;) {
        key = retro_poll_key();
        if (!key) { retro_wait_frame(); continue; }
        if (key == 'q' || key == 'Q' || key == RETRO_QUIT) {
            retro_close();
            return 0;
        }
        if (key == '1') new_game();
        else if (key == RETRO_REDRAW) clear_screen();
        else if (!outcome) {
            before = outcome;
            switch (key) {
            case 'w': case 'W': march(0); break;
            case 'd': case 'D': march(1); break;
            case 's': case 'S': march(2); break;
            case 'a': case 'A': march(3); break;
            case 'g': case 'G': select_next(); retro_sfx(SFX_SELECT); break;
            case 'f': case 'F':
                if (selected_unit() && found_town(selected)) {
                    notice = "TOWN FOUNDED";
                    select_next();
                    refresh_sight();
                    retro_sfx(SFX_BUILD);
                } else { notice = "SCOUT + 4 GOLD + OPEN LAND NEEDED"; retro_sfx(SFX_ALERT); }
                break;
            case 'b': case 'B': train(GUARD); break;
            case 'n': case 'N': train(SCOUT); break;
            case 'r': case 'R':
                if (!factions[PLAYER].tech) factions[PLAYER].study ^= ALL_TECH;
                notice = "ONE ADVANCE COSTS NINE SCIENCE";
                retro_sfx(SFX_SELECT);
                break;
            case 'e': case 'E':
                end_turn();
                if (!selected_unit()) select_next();
                notice = "TOWNS GREW; THE RIVAL HAS MOVED";
                retro_sfx(SFX_BUILD);
                break;
            default: continue;
            }
            if (outcome != before) {
                retro_sfx(outcome > 0 ? SFX_JINGLE_FANFARE : SFX_JINGLE_DEFEAT);
#if !RETRO_GRAPHICS
                if (outcome > 0) retro_beep();
#endif
            }
        }
        draw();
    }
}

