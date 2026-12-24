/* Lantern Reach: the screens. The same code draws the colour editions on the 256 x 192 canvas and the native 1-bit
 * editions at 720 x 348 (Hercules) or 512 x 342 (Macintosh); only the sizes of flight_edition.h differ. */
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_input.h"
#include "game_sound.h"
#include "flight_common.h"
#include "lantern_engine.h"
#include "mesh_raider.h"
#include "mesh_lancer.h"
#include "mesh_lamp.h"
#include "mesh_pod.h"
#include "mesh_rock.h"
#include "mesh_skiff.h"

#define HUD_ROWS (FLIGHT_MONO ? 8 : 5)
#define VIEW_H (FLIGHT_H - HUD_ROWS * 8)
#define HUD_ROW (VIEW_H / 8)
#define STRIP_W (FLIGHT_MONO ? 224 : 96)
/* Lines of text in the HUD: the 1-bit screens have room for a blank line between them and start below the rule. */
#define HUD_LINE(n) (HUD_ROW + (FLIGHT_MONO ? 1 + 2 * (n) : (n)))
/* The message band at the top; the stars and ships never show in it. */
#define BAND_H 10
#define STRIP_X ((FLIGHT_W - STRIP_W) / 2)
#define ERASE_MAX (BODIES + 2)

static RetroMeshCamera view_camera;
static short erase[ERASE_MAX][4];
static unsigned char erase_count, shown_mode = 255, title_spin;

static void set_camera(short width, short height)
{
    view_camera.width = width;
    view_camera.height = height;
    view_camera.focal = (short)((long)mesh_skiff_camera.focal * width / 256);
    view_camera.near_z = mesh_skiff_camera.near_z;
    view_camera.far_z = mesh_skiff_camera.far_z;
    retro_mesh_set_camera(&view_camera);
}

/* Draws a wireframe and remembers its screen box, so the next frame erases only that. */
static void draw_body(const RetroMesh *mesh, short x, short y, short z, unsigned char ax, unsigned char ay, unsigned char az)
{
    unsigned short i;
    short sx, sy, left = 32767, top = 32767, right = -32767, bottom = -32767;
    for (i = 0; i < mesh->vertices; ++i) {
        if (!retro_mesh_project(mesh->v[i], x, y, z, ax, ay, az, &sx, &sy)) {
            left = 0; top = 0; right = view_camera.width; bottom = view_camera.height;
            break;
        }
        if (sx < left) left = sx;
        if (sx > right) right = sx;
        if (sy < top) top = sy;
        if (sy > bottom) bottom = sy;
    }
    retro_mesh_draw(mesh, x, y, z, ax, ay, az, RETRO_MESH_WIRE);
    if (left < 0) left = 0;
    if (top < 0) top = 0;
    if (right >= view_camera.width) right = (short)(view_camera.width - 1);
    if (bottom >= view_camera.height) bottom = (short)(view_camera.height - 1);
    if (erase_count < ERASE_MAX && left <= right && top <= bottom) {
        erase[erase_count][0] = left; erase[erase_count][1] = top;
        erase[erase_count][2] = (short)(right - left + 1); erase[erase_count][3] = (short)(bottom - top + 1);
        ++erase_count;
    }
}

static void erase_bodies(short x, short y)
{
    unsigned char i;
    for (i = 0; i < erase_count; ++i)
        retro_gfx_fill((short)(x + erase[i][0]), (short)(y + erase[i][1]), erase[i][2], erase[i][3], RETRO_BLACK);
    erase_count = 0;
}

static void draw_stars(void)
{
    unsigned char i, count = FLIGHT_MONO ? 90 : 36;
    short x, y, shift_x = (short)((unsigned short)yaw * (FLIGHT_MONO ? 14 : 5)), shift_y = (short)((signed char)pitch * (FLIGHT_MONO ? 12 : 4));
    static short old_x[90], old_y[90];
    for (i = 0; i < count; ++i) {
        x = (short)((unsigned short)(i * 211u + i * i * 17u + 4096u - (unsigned short)shift_x) % FLIGHT_W);
        y = (short)(BAND_H + (unsigned short)(i * 97u + 4096u + (unsigned short)shift_y) % (VIEW_H - BAND_H - 2));
        if (x != old_x[i] || y != old_y[i]) retro_gfx_fill(old_x[i], old_y[i], 1, 1, RETRO_BLACK);
        retro_gfx_fill(x, y, 1, 1, RETRO_LIGHT_GREY);
        old_x[i] = x; old_y[i] = y;
    }
}

/* The compass strip: bearing left to right (the ends are behind), the gauge at its side shows above and below. */
static void strip_mark(long x, long y, long z, unsigned char color, unsigned char tall)
{
    long side = labs(x), depth = labs(z), up = labs(y);
    long bearing = side + depth ? side * 256 / (side + depth) : 0;
    long climb = up + depth ? y * 256 / (up + depth) : 0;
    short mx, gy;
    if (z < 0) bearing = 512 - bearing;
    if (x < 0) bearing = -bearing;
    mx = (short)(STRIP_X + STRIP_W / 2 + bearing * (STRIP_W / 2 - 3) / 512);
    gy = (short)(VIEW_H + 16 - climb * 12 / 256);
    retro_gfx_fill((short)(mx - 1), (short)(VIEW_H + 10 - tall), 3, (short)(tall * 2 + 2), color);
    retro_gfx_fill((short)(STRIP_X + STRIP_W + 6), (short)(gy - 1), tall > 2 ? 5 : 3, 2, color);
}

static void draw_hud(void)
{
    char line[48], *at;
    int i;
    long x, y, z;
    retro_gfx_fill(STRIP_X - 2, VIEW_H + 1, STRIP_W + 18, 30, RETRO_BLACK);
    retro_gfx_frame(STRIP_X, VIEW_H + 2, STRIP_W, 18, RETRO_LIGHT_BLUE);
    retro_gfx_fill(STRIP_X + STRIP_W / 2, VIEW_H + 2, 1, 4, RETRO_LIGHT_BLUE);
    retro_gfx_frame(STRIP_X + STRIP_W + 4, VIEW_H + 2, 9, 29, RETRO_LIGHT_BLUE);
    for (i = 0; i < BODIES; ++i) {
        if (bodies[i].kind == BODY_NONE || bodies[i].kind == BODY_ROCK) continue;
        seen(bodies[i].x, bodies[i].y, bodies[i].z, &x, &y, &z);
        strip_mark(x, y, z, bodies[i].kind == BODY_POD ? RETRO_YELLOW : RETRO_RED, bodies[i].kind == BODY_POD ? 1 : 3);
    }
    seen(beacon_x, beacon_y, beacon_z, &x, &y, &z);
    strip_mark(x, y, z, RETRO_WHITE, 6);
    at = flight_add(line, "HULL ");
    flight_add_number(at, hull);
    flight_field(0, HUD_LINE(0), hurt ? RETRO_RED : RETRO_GREEN, line, 8);
    at = flight_add(line, "SPD ");
    flight_add_number(at, speed);
    flight_field(0, HUD_LINE(1), RETRO_CYAN, line, 8);
    flight_field(0, HUD_LINE(2), RETRO_ORANGE, "LASER", 6);
#if FLIGHT_MONO
    i = (HUD_ROW + 7) * 8 - 2;      /* between the last line of text and the bottom rule */
#else
    i = (HUD_ROW + 3) * 8 + 1;
#endif
    retro_gfx_fill(0, (short)i, 48, 6, RETRO_BLACK);
    retro_gfx_frame(0, (short)i, 48, 6, RETRO_ORANGE);
    retro_gfx_fill(1, (short)(i + 1), (short)(heat * 46 / 100), 4, RETRO_ORANGE);
    at = flight_add(line, "CR ");
    flight_add_number(at, credits);
    flight_field(FLIGHT_COLS - 8, HUD_LINE(0), RETRO_YELLOW, line, 8);
    at = flight_add(line, "KM ");
    seen(beacon_x, beacon_y, beacon_z, &x, &y, &z);
    flight_add_number(at, reach(x, y, z) / 100);
    flight_field(FLIGHT_COLS - 8, HUD_LINE(1), RETRO_WHITE, line, 8);
    at = flight_add(line, "HOLD ");
    flight_add_number(at, cargo_used());
    flight_field(FLIGHT_COLS - 8, HUD_LINE(2), RETRO_LIGHT_GREEN, line, 8);
    at = flight_add(line, "TO ");
    flight_add(at, ports[dest].name);
    flight_field((FLIGHT_COLS - 18) / 2, HUD_ROW + 4, RETRO_WHITE, line, 18);
#if FLIGHT_MONO
    flight_center(HUD_ROW + 6, RETRO_WHITE, "BEARING TO LANTERN");
    retro_gfx_fill(0, VIEW_H, FLIGHT_W, 1, RETRO_WHITE);
    retro_gfx_fill(0, FLIGHT_H - 2, FLIGHT_W, 1, RETRO_WHITE);
#endif
}

static void draw_flight(void)
{
    int i;
    long x, y, z;
    short cx = FLIGHT_W / 2, cy = VIEW_H / 2;
    if (shown_mode != MODE_FLIGHT) { retro_gfx_clear(RETRO_BLACK); erase_count = 0; }
    erase_bodies(0, 0);
    /* The sight and the laser beams of the last frame. */
    retro_gfx_line(8, VIEW_H - 1, cx, cy, RETRO_BLACK);
    retro_gfx_line(FLIGHT_W - 8, VIEW_H - 1, cx, cy, RETRO_BLACK);
    draw_stars();
    set_camera(FLIGHT_W, VIEW_H);
    seen(beacon_x, beacon_y, beacon_z, &x, &y, &z);
    if (z > view_camera.near_z && z < view_camera.far_z && reach(x, y, z) < 30000)
        draw_body(&mesh_lamp, (short)x, (short)y, (short)z, 0, (unsigned char)(title_spin - yaw), 0);
    for (i = 0; i < BODIES; ++i) {
        const RetroMesh *mesh;
        unsigned char kind = bodies[i].kind;
        if (kind == BODY_NONE) continue;
        seen(bodies[i].x, bodies[i].y, bodies[i].z, &x, &y, &z);
        if (z <= view_camera.near_z || z >= 12000 || reach(x, y, z) > 30000) continue;
        mesh = kind == BODY_RAIDER ? &mesh_raider : kind == BODY_LANCER ? &mesh_lancer : kind == BODY_POD ? &mesh_pod : &mesh_rock;
        if (kind == BODY_POD || kind == BODY_ROCK)
            draw_body(mesh, (short)x, (short)y, (short)z, bodies[i].spin, (unsigned char)(bodies[i].spin / 2), 0);
        else    /* raiders show their nose, rocking a little */
            draw_body(mesh, (short)x, (short)y, (short)z, (unsigned char)(retro_mesh_sine[bodies[i].spin] / 24),
                      (unsigned char)(128 + retro_mesh_sine[(unsigned char)(bodies[i].spin * 2)] / 20), (unsigned char)(retro_mesh_sine[bodies[i].spin] / 16));
    }
    ++title_spin;
    retro_gfx_fill(cx - 12, cy, 6, 1, RETRO_GREEN);
    retro_gfx_fill(cx + 7, cy, 6, 1, RETRO_GREEN);
    retro_gfx_fill(cx, cy - 10, 1, 5, RETRO_GREEN);
    retro_gfx_fill(cx, cy + 6, 1, 5, RETRO_GREEN);
    if (flash) {
        retro_gfx_line(8, VIEW_H - 1, cx, cy, RETRO_LIGHT_GREEN);
        retro_gfx_line(FLIGHT_W - 8, VIEW_H - 1, cx, cy, RETRO_LIGHT_GREEN);
    }
    retro_gfx_fill(0, 0, FLIGHT_W, BAND_H, RETRO_BLACK);
    flight_field((FLIGHT_COLS - 28) / 2, 0, hurt ? RETRO_RED : RETRO_WHITE, message_time ? text[message].line : "", 28);
    draw_hud();
}

static void draw_title(void)
{
    if (shown_mode != MODE_TITLE) {
        retro_gfx_clear(RETRO_BLACK);
        erase_count = 0;
        flight_center(1, RETRO_YELLOW, "LANTERN REACH");
        flight_center(3, RETRO_WHITE, text[TEXT_tagline].line);
        flight_center(FLIGHT_ROWS - 6, RETRO_CYAN, "A D TURN   W S PITCH");
        flight_center(FLIGHT_ROWS - 4, RETRO_CYAN, "R F SPEED  SPACE FIRE");
        flight_center(FLIGHT_ROWS - 2, RETRO_LIGHT_GREEN, text[TEXT_start].line);
    }
    erase_bodies(0, 0);
    set_camera(FLIGHT_W, FLIGHT_H);
    draw_body(&mesh_skiff, 0, -10, 330, 16, title_spin, 0);
    ++title_spin;
}

static void draw_dock(void)
{
    char line[48], *at;
    /* On the 1-bit screens the text keeps to the left and the skiff turns beside it. */
    unsigned char g, left = FLIGHT_MONO ? 4 : (unsigned char)((FLIGHT_COLS - 30) / 2), top = FLIGHT_MONO ? 4 : 1;
    unsigned char gap = FLIGHT_MONO ? 2 : 1;
    if (shown_mode != MODE_DOCK) retro_gfx_clear(RETRO_BLACK);
    flight_field((unsigned char)(left + (FLIGHT_MONO ? 2 : 10)), top, RETRO_YELLOW, ports[port].name, 16);
    flight_field(left, top + 2, RETRO_CYAN, "  CARGO    PRICE  HELD", 30);
    for (g = 0; g < GOODS; ++g) {
        at = flight_add(line, g == cursor ? "> " : "  ");
        at = flight_add(at, goods[g].name);
        while (at < line + 11) at = flight_add(at, " ");
        at = flight_add_number(at, price(port, g));
        while (at < line + 18) at = flight_add(at, " ");
        flight_add_number(at, cargo[g]);
        flight_field(left, (unsigned char)(top + 4 + g * 2), g == cursor ? RETRO_WHITE : RETRO_LIGHT_GREY, line, 30);
    }
    at = flight_add(line, "CREDITS ");
    at = flight_add_number(at, credits);
    at = flight_add(at, " OF ");
    flight_add_number(at, rule(RULES_goal_credits));
    flight_field(left, top + 13, RETRO_YELLOW, line, 30);
    at = flight_add(line, "HULL ");
    at = flight_add_number(at, hull);
    at = flight_add(at, "  HOLD ");
    at = flight_add_number(at, cargo_used());
    at = flight_add(at, "/");
    flight_add_number(at, rule(RULES_cargo));
    flight_field(left, (unsigned char)(top + 13 + gap), RETRO_GREEN, line, 30);
    flight_field(left, (unsigned char)(top + 14 + 2 * gap), RETRO_CYAN, "W S PICK  D BUY  A SELL", 30);
    at = flight_add(line, "R REPAIR 10 FOR ");
    flight_add_number(at, rule(RULES_repair_price));
    flight_field(left, (unsigned char)(top + 14 + 3 * gap), RETRO_CYAN, line, 30);
    flight_field(left, (unsigned char)(top + 14 + 4 * gap), RETRO_CYAN, "SPACE CHART  Q QUIT", 30);
    flight_field(left, (unsigned char)(top + 14 + 6 * gap), RETRO_LIGHT_GREEN, message_time ? text[message].line : "", 30);
#if FLIGHT_MONO
    erase_bodies(0, 0);
    set_camera(FLIGHT_W, FLIGHT_H);
    draw_body(&mesh_skiff, (short)(330L * ((FLIGHT_W + 272) / 2 - FLIGHT_W / 2) / view_camera.focal), 0, 330, 20, title_spin, 0);
    title_spin = (unsigned char)(title_spin + 3);
#endif
}

#define CHART_CELL_W (FLIGHT_MONO ? 24 : 14)
#define CHART_CELL_H (FLIGHT_MONO ? 24 : 12)
#define CHART_X ((FLIGHT_W - CHART_LEVEL_WIDTH * CHART_CELL_W) / 2)
#define CHART_Y (FLIGHT_MONO ? 40 : 24)

static void draw_chart(void)
{
    char line[48], *at;
    unsigned char p, x, y, hx, hy;
    retro_gfx_clear(RETRO_BLACK);
    flight_center(1, RETRO_YELLOW, "CHART OF THE REACH");
    retro_gfx_frame(CHART_X - 4, CHART_Y - 4, CHART_LEVEL_WIDTH * CHART_CELL_W + 8, CHART_LEVEL_HEIGHT * CHART_CELL_H + 8, RETRO_LIGHT_BLUE);
    chart_place(port, &hx, &hy);
    chart_place(dest, &x, &y);
    retro_gfx_line(CHART_X + hx * CHART_CELL_W + 4, CHART_Y + hy * CHART_CELL_H + 4,
                   CHART_X + x * CHART_CELL_W + 4, CHART_Y + y * CHART_CELL_H + 4, RETRO_DARK_GREY);
    for (p = 0; p < PORTS_COUNT; ++p) {
        short px, py;
        chart_place(p, &x, &y);
        px = (short)(CHART_X + x * CHART_CELL_W);
        py = (short)(CHART_Y + y * CHART_CELL_H);
        retro_gfx_fill(px + 2, py + 2, 5, 5, p == port ? RETRO_GREEN : p == dest ? RETRO_WHITE : RETRO_CYAN);
        if (p == dest) retro_gfx_frame(px - 2, py - 2, 13, 13, RETRO_WHITE);
#if FLIGHT_MONO
        {   /* the name stays inside the frame of the chart */
            short column = (short)(px / 8), last = (short)((CHART_X + CHART_LEVEL_WIDTH * CHART_CELL_W) / 8 - strlen(ports[p].name));
            retro_gfx_text((unsigned char)(column < last ? column : last), (unsigned char)(py / 8 + 2), RETRO_WHITE, ports[p].name);
        }
#endif
    }
    at = flight_add(line, "FROM ");
    at = flight_add(at, ports[port].name);
#if FLIGHT_MONO
    at = flight_add(at, "   TO ");
    flight_add(at, ports[dest].name);
    flight_center(FLIGHT_ROWS - 6, RETRO_WHITE, line);
#else
    flight_center(FLIGHT_ROWS - 6, RETRO_GREEN, line);
    at = flight_add(line, "TO ");
    flight_add(at, ports[dest].name);
    flight_center(FLIGHT_ROWS - 5, RETRO_WHITE, line);
#endif
    at = flight_add(line, "RAIDERS ");
    at = flight_add_number(at, ports[dest].danger);
    at = flight_add(at, "  RANGE ");
    flight_add_number(at, chart_distance(port, dest));
    flight_center(FLIGHT_ROWS - 4, RETRO_ORANGE, line);
    flight_center(FLIGHT_ROWS - 2, RETRO_CYAN, "A D CHOOSE  SPACE LAUNCH  S BACK");
}

static void lantern_draw(void)
{
    static long chart_key = -1;
    if (mode == MODE_TITLE) draw_title();
    else if (mode == MODE_DOCK) draw_dock();
    else if (mode == MODE_CHART) {
        if (shown_mode != MODE_CHART || chart_key != dest) { draw_chart(); chart_key = dest; }
    } else draw_flight();
    shown_mode = mode;
}

static void lantern_end(void)
{
    retro_gfx_fill(0, (FLIGHT_ROWS / 2 - 3) * 8, FLIGHT_W, 5 * 8, RETRO_BLACK);
    flight_center(FLIGHT_ROWS / 2 - 2, RETRO_YELLOW,
                  text[ending == 0 ? TEXT_won : ending == 1 ? TEXT_lost : TEXT_quit].line);
    flight_center(FLIGHT_ROWS / 2, RETRO_WHITE, "PRESS A KEY");
}

int main(void)
{
    unsigned int acts;
    int key, hull_before, kills_before, ending_before;
    unsigned char mode_before;
    if (retro_gfx_open("Lantern Reach") != 0) return 1;
    flight_no_pointer();
    lantern_new();
    retro_input_init(&cfg_controls);
    retro_music(1);
    do {
        lantern_draw();
        flight_present();
        retro_input_poll();
        key = retro_input_key();
        acts = retro_input_actions(1);
#ifdef RETRO_TEST_HOOKS
        if (key == 'Z') acts = lantern_pilot();
        if (key == RETRO_QUIT) break;
#else
        if (key == RETRO_QUIT || key == 27) ending = 2;
#endif
        hull_before = hull; kills_before = kills; ending_before = ending; mode_before = mode;
        lantern_step(acts);
        if (ending >= 0 && ending_before < 0) {
            if (ending == 0) retro_sfx(SFX_JINGLE_CONTRACT_PAID);
            else if (ending == 1) retro_sfx(SFX_JINGLE_SKIFF_LOST);
        } else if (hull < hull_before) retro_sfx(SFX_HIT);
        else if (kills != kills_before) retro_sfx(SFX_EXPLODE);
        else if (mode == MODE_DOCK && mode_before == MODE_FLIGHT) retro_sfx(SFX_JINGLE_DOCKED);
        else if (mode == MODE_FLIGHT && (acts & ACT(fire)) && flash == 2) retro_sfx(SFX_SHOT);
    } while (ending < 0);
    lantern_draw();
    lantern_end();
    flight_present();
#ifndef RETRO_TEST_HOOKS
    if (ending < 2) {
        for (key = 0; key < 40; ++key) { retro_input_poll(); retro_gfx_present(); }
        do { key = retro_gfx_poll_key(); retro_gfx_present(); } while (key == 0 || key == RETRO_REDRAW);
    }
#endif
    retro_music(0);
    retro_gfx_close();
    return 0;
}
