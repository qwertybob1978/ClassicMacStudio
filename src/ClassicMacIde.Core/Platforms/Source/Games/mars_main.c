
#include "retro_game.h"
#include "retro_gfx.h"
#include "cfg_mars.h"
#include "mars_engine.h"
#include "mars_view.h"
#include "mars_target.h"
#include "mars_save.h"

#define KEY(action) (keys & (1U << cfg_mars_action_##action))

#ifdef __C128__
extern void retro_mars_vic_lock(void);
#endif

/* Pointer geometry in screen pixels. The 8-pixel-cell editions use the defaults; the native 1-bit editions
 * (mars_mono.h) define their own: 16-pixel cells, a map window at the top left and a wider side panel. */
#ifndef MARS_CELL
#define MARS_CELL 8
#endif
#ifndef MARS_MAP_X_PX
#define MARS_MAP_X_PX (mars_map_left * 8)
#endif
#ifndef MARS_MAP_Y_PX
#define MARS_MAP_Y_PX (mars_map_top * 8)
#endif
#ifndef MARS_PANEL_X
#define MARS_PANEL_X 192
#endif
#ifndef MARS_MENU_Y
#define MARS_MENU_Y (MARS_MENU_ROW * 8)
#endif
#ifndef MARS_MENU_END
#define MARS_MENU_END 160
#endif
#ifndef MARS_MENU_ROW_H
#define MARS_MENU_ROW_H 8
#endif

#if (!MARS_COMPACT && !defined(MARS_EDITION_ULTIMATE)) || defined(MARS_VIC_POINTER)
static unsigned char mars_drag, mars_drag_x, mars_drag_y, mars_mouse_buttons;
#endif

static void mars_choice_move(int delta)
{
    int choice = mars_choice;
    do {
        choice += delta;
        if (choice >= TECH_COUNT) choice = 1;
        if (choice < 1) choice = TECH_COUNT - 1;
    } while (choice == MARS_RAIDER || choice == MARS_DRILL_RIG);
    mars_choice = (unsigned char)choice;
}

static void mars_pick_build(void)
{
    if (!mars_available(0, mars_choice) || mars_stats[mars_choice].cost > mars_sides[0].credits) return;
    if (mars_stats[mars_choice].structure) mars_placing = mars_choice;
    else if (!mars_produce(0, mars_choice, mars_cursor_x, mars_cursor_y)) return;
    mars_menu = 0;
}

static void mars_place(void)
{
    if (mars_produce(0, mars_placing, mars_cursor_x, mars_cursor_y)) {
        mars_placing = MARS_NONE;
        mars_cue(MARS_EVENT_PLACED);
    }
}

/* One row of the unit order panel: Move and Attack wait for the next map click, Harvest and Stop act at once. */
static void mars_panel_order(unsigned char row, unsigned int cell)
{
    if (row == 0) mars_armed = mars_armed == MARS_MOVE ? 0 : MARS_MOVE;
    else if (row == 1) mars_armed = mars_armed == MARS_ATTACK ? 0 : MARS_ATTACK;
    else if (row == 2) { mars_order(MARS_WORK, cell); mars_armed = 0; }
    else if (row == 3) { mars_order(MARS_IDLE, cell); mars_armed = 0; }
}

#if (!MARS_COMPACT && !defined(MARS_EDITION_ULTIMATE)) || defined(MARS_VIC_POINTER)
static void mars_select_drag(unsigned char x, unsigned char y)
{
    unsigned char left = x < mars_drag_x ? x : mars_drag_x;
    unsigned char right = x > mars_drag_x ? x : mars_drag_x;
    unsigned char top = y < mars_drag_y ? y : mars_drag_y;
    unsigned char bottom = y > mars_drag_y ? y : mars_drag_y;
    mars_select(left, top, right, bottom, 0);
}

static unsigned char mars_pointer_event(void)
{
    short x = -1, y = -1;
    unsigned char buttons = mars_native_pointer(&x, &y);
    unsigned char pressed = buttons & (unsigned char)~mars_mouse_buttons;
    unsigned char release = mars_mouse_buttons & (unsigned char)~buttons;
    unsigned char handled = pressed != 0 || release != 0;
    short left = MARS_MAP_X_PX, top = MARS_MAP_Y_PX;
    unsigned char col, row, n, i;
    unsigned int cell;
    mars_mouse_buttons = buttons;
    if (pressed & 1 && x >= MARS_RADAR_X && x < MARS_RADAR_X + MARS_RADAR_SPAN &&
        y >= MARS_RADAR_Y && y < MARS_RADAR_Y + MARS_RADAR_SPAN) {
        mars_cursor_x = (unsigned char)((x - MARS_RADAR_X) * mars_size / MARS_RADAR_SPAN);
        mars_cursor_y = (unsigned char)((y - MARS_RADAR_Y) * mars_size / MARS_RADAR_SPAN);
        mars_center(mars_cursor_x, mars_cursor_y);
    } else if (pressed & 1 && x >= MARS_PANEL_X && y >= MARS_MENU_Y && y < MARS_MENU_END) {
        if (!mars_menu && !mars_ctx) mars_menu = 1;
        else if (!mars_menu && mars_ctx == 2) {
            row = (unsigned char)((y - MARS_MENU_Y) / MARS_MENU_ROW_H);
            mars_panel_order(row, mars_cell(mars_cursor_x, mars_cursor_y));
        } else {
            if (!mars_menu) mars_menu = 1;
            row = (unsigned char)((y - MARS_MENU_Y) / MARS_MENU_ROW_H);
            n = 0;
            for (i = 1; i < TECH_COUNT; ++i) {
                if (i == MARS_RAIDER || i == MARS_DRILL_RIG) continue;
#ifdef MARS_LIST_ROWS
                /* The native list scrolls with the choice (mars_menu_draw). */
                if (mars_choice >= MARS_LIST_ROWS && i < mars_choice - MARS_LIST_ROWS + 1) continue;
#endif
                if (n++ == row) { mars_choice = i; mars_pick_build(); break; }
            }
        }
    } else if (x >= left && y >= top && x < left + mars_columns * MARS_CELL && y < top + mars_rows * MARS_CELL) {
        col = (unsigned char)((x - left) / MARS_CELL + mars_view_x);
        row = (unsigned char)((y - top) / MARS_CELL + mars_view_y);
        if (col >= mars_size || row >= mars_size) return handled;
        if (buttons || release) { mars_cursor_x = col; mars_cursor_y = row; }
        if (pressed & 1) {
            if (mars_placing != MARS_NONE) mars_place();
            else if (mars_armed) { mars_order(mars_armed, mars_cell(col, row)); mars_armed = 0; }
            else { mars_drag = 1; mars_drag_x = col; mars_drag_y = row; }
        }
        if (release & 1 && mars_drag) mars_select_drag(col, row);
        if (pressed & 2) {
            cell = mars_cell(col, row);
            if (mars_occ[cell] && mars_actors[(mars_occ[cell] & 127) - 1].team)
                mars_order(MARS_ATTACK, cell);
            else mars_order(MARS_MOVE, cell);
        }
    }
    if (release & 1) mars_drag = 0;
    return handled;
}
#else
#define mars_pointer_event() 0
#endif

#ifndef MARS_NATIVE_MONO
static void mars_overview_draw(void)
{
    unsigned char x, y, color;
    unsigned int cell;
    for (y = 0; y < mars_size; ++y)
        for (x = 0; x < mars_size; ++x) {
            cell = mars_cell(x, y);
            color = 0;
            if (mars_bit(mars_fog[0], cell)) {
                color = mars_ground(cell) ? 12 : 11;
                if (mars_tile(cell) == 7) color = 8;
                if (mars_occ[cell]) color = mars_actors[(mars_occ[cell] & 127) - 1].team ? 3 : 7;
            }
            retro_gfx_fill((short)(64 + x * 2), (short)(26 + y * 2), 2, 2, color);
        }
    retro_gfx_frame((short)(64 + mars_cursor_x * 2), (short)(26 + mars_cursor_y * 2), 4, 4, 1);
    retro_gfx_text(0, 0, 7, "SURVEY MAP    V TO RETURN");
}
#endif

static void mars_input(unsigned int keys, int key)
{
    int dx, dy;
    unsigned char group, pointer = mars_pointer_event();
    unsigned short cell = mars_cell(mars_cursor_x, mars_cursor_y);
    if (key == 81 || key == 27) { mars_end = 4; return; }
#ifdef MARS_SAVE_ENABLED
    if (key == 80 || key == 79) {
        if (key == 80) mars_note = mars_save_game() ? "GAME SAVED                     " : "SAVE FAILED - CHECK THE DISK  ";
        else mars_note = mars_load_game() ? "GAME LOADED                    " : "NO SAVED GAME FOUND           ";
        mars_note_left = 12; mars_ctx = 0;
        if (key == 79) { retro_gfx_clear(0); mars_clear_view(); }
        return;
    }
#endif
    if (key == 77) {
        mars_mute = !mars_mute;
        if (mars_mute) { retro_gfx_tone(0, 0, 0); mars_song_wait = 0; }
    }
    if (KEY(overview)) {
        mars_overview = !mars_overview;
        retro_gfx_sprite(0, 0, 0, 255);
        retro_gfx_clear(0); mars_clear_view();
        if (mars_overview) mars_overview_draw();
    }
    if (KEY(cancel)) { mars_menu = 0; mars_placing = MARS_NONE; mars_armed = 0; }
    if (KEY(build)) { mars_menu = !mars_menu; mars_placing = MARS_NONE; }
    if (mars_menu) {
        if (KEY(up)) mars_choice_move(-1);
        if (KEY(down)) mars_choice_move(1);
        if (!pointer && (KEY(select) || KEY(confirm))) mars_pick_build();
        return;
    }
    dx = (KEY(right) != 0) - (KEY(left) != 0);
    dy = (KEY(down) != 0) - (KEY(up) != 0);
    if (dx || dy) mars_cursor_move(dx, dy);
    if (mars_overview) {
        if (dx || dy) { retro_gfx_clear(0); mars_overview_draw(); }
        return;
    }
    if (!pointer && KEY(select)) {
        if (mars_placing != MARS_NONE) mars_place();
        else if (mars_armed) { mars_order(mars_armed, cell); mars_armed = 0; }
        else mars_select(mars_cursor_x, mars_cursor_y, mars_cursor_x, mars_cursor_y, 0);
    }
    if (KEY(forces)) mars_select(0, 0, 0, 0, 1);
    if (KEY(attack) || KEY(confirm) || KEY(stop) || KEY(harvest)) mars_armed = 0;
    if (KEY(attack)) mars_order(MARS_ATTACK, cell);
    if (KEY(confirm) && mars_placing == MARS_NONE) mars_order(MARS_MOVE, cell);
    if (KEY(stop)) mars_order(MARS_IDLE, cell);
    if (KEY(harvest)) mars_order(MARS_WORK, cell);
    if (KEY(store)) mars_store = 1;
    if (KEY(group1) || (key >= 50 && key <= 52)) {
        group = KEY(group1) ? 0 : (unsigned char)(key - 49);
        if (mars_store) memcpy(mars_groups[group], mars_selection, sizeof(mars_selection));
        else memcpy(mars_selection, mars_groups[group], sizeof(mars_selection));
        mars_store = 0;
    }
#if !MARS_COMPACT
    if (KEY(upgrade) && mars_sides[0].owned[MARS_COLLEGIUM] && !mars_sides[0].upgrade && mars_sides[0].credits >= mars_econ->upgrade) {
        mars_sides[0].credits -= mars_econ->upgrade; mars_sides[0].upgrade = 1;
        mars_cue(MARS_EVENT_COMPLETE);
    }
#endif
}

#ifndef MARS_NATIVE_MONO
static void mars_briefing(const char *const *lines)
{
    unsigned char row = 7, i = 0;
    retro_gfx_clear(0);
    retro_gfx_tile(2, 2, MARS_ART_HEADING_EAGLE);
    retro_gfx_text(5, 2, 7, "MARS CONQUEST");
    retro_gfx_text(5, 3, 3, MARS_CAPTION);
    retro_gfx_line(16, 43, 239, 43, 7);
    while (lines[i][0] && row < 20) retro_gfx_text(1, row++, 1, lines[i++]);
    retro_gfx_text(1, 22, 7, "ENTER CONTINUE     Q QUIT");
    retro_gfx_present();
}
#endif

static int mars_wait_key(void)
{
    do {
        retro_input_poll();
#ifdef __C128__
        retro_mars_vic_lock();
#endif
        if (retro_input_key()) return retro_input_key();
        mars_sound_frame();
        retro_gfx_present();
    } while (1);
}

static void mars_start(unsigned char mission)
{
    mars_reset(mission,
#ifdef RETRO_TEST_HOOKS
        1
#else
        0
#endif
    );
    mars_cursor_x = mars_x(&mars_actors[mars_heads[0]]);
    mars_cursor_y = mars_y(&mars_actors[mars_heads[0]]);
    mars_center(mars_cursor_x, mars_cursor_y);
    mars_menu = mars_store = mars_overview = mars_ctx = mars_armed = 0;
#if (!MARS_COMPACT && !defined(MARS_EDITION_ULTIMATE)) || defined(MARS_VIC_POINTER)
    mars_drag = mars_mouse_buttons = 0;
#endif
    mars_placing = MARS_NONE;
    mars_choice = 1;
    mars_dust = mars_phase = mars_ui_alert = 0;
    mars_song_at = mars_mission_song(); mars_song_wait = 0;
    mars_native_stage();
    retro_gfx_clear(0);
}

/* Present at the machine's refresh rate. Host scripts advance one simulation tick per supplied frame. */
int main(void)
{
    int key;
    unsigned char mission = 0, dirty, active = 1;
    unsigned int keys;
    if (retro_gfx_open("Mars Conquest") != 0) return 1;
    mars_end = -1;
    retro_input_init(&cfg_mars);
    mars_native_open(); mars_load_tiles();
    mars_briefing(mars_story_intro);
    key = mars_wait_key();
#ifdef RETRO_TEST_HOOKS
    test_probe = key == 56;
#endif
    if (key == 81 || key == 27) { mars_end = 4; active = 0; }
    else if (key == RETRO_QUIT) active = 0;
    else if (key == 50) mission = 1;
    while (active) {
#ifndef RETRO_TEST_HOOKS
        mars_briefing(mission ? mars_story_brief2 : mars_story_brief1);
        key = mars_wait_key();
        if (key == 81 || key == 27 || key == RETRO_QUIT) { mars_end = 4; break; }
#endif
        mars_start(mission);
        while (mars_end < 0) {
            retro_input_poll();
#ifdef __C128__
            retro_mars_vic_lock();
#endif
            key = retro_input_key();
            if (key == RETRO_QUIT) {
#ifndef RETRO_TEST_HOOKS
                mars_end = 4;
#endif
                active = 0;
                break;
            }
            keys = retro_input_actions(1);
            mars_input(keys, key);
            if (mars_end >= 0) break;
            ++mars_phase;
#ifndef RETRO_TEST_HOOKS
            if (mars_phase >= MARS_FRAME_DIVISOR)
#endif
            {
                mars_phase = 0; mars_tick(); mars_cue(mars_event);
                if (mars_ui_alert) --mars_ui_alert;
                if (mars_note_left) --mars_note_left;
                mars_dust = (unsigned char)((mars_ticks >> 2) & 3);
            }
            dirty = (unsigned char)(!mars_phase || key != 0 || keys != 0);
            mars_ctx = mars_context();
            if (!mars_overview) { if (dirty) mars_map_view(); mars_native_panel(dirty); }
            mars_sound_frame(); retro_gfx_present();
        }
#ifdef RETRO_TEST_HOOKS
        active = 0;
#else
        if (mars_end == 0) {
            retro_gfx_sprite(0, 0, 0, 255);
            mars_briefing(mars_story_victory); key = mars_wait_key();
            if (key == 81 || key == 27 || key == RETRO_QUIT) { mars_end = 4; break; }
            mission = 1;
        } else active = 0;
#endif
    }
    if (mars_end >= 0 && mars_end != 4) {
        retro_gfx_sprite(0, 0, 0, 255);
        mars_briefing(mars_end == 0 || mars_end == 2 ? mars_story_victory : mars_story_defeat);
        mars_fx_at = mars_cues[mars_end == 0 || mars_end == 2 ? MARS_SFX_JINGLE_VICTORY : MARS_SFX_JINGLE_DEFEAT];
        mars_fx_wait = 0;
#ifndef RETRO_TEST_HOOKS
        mars_wait_key();
#endif
    }
    mars_native_close(); retro_gfx_close();
    return 0;
}
