/* desk.h on GEM (Atari ST and STE): a menu bar built at run time, one AES window, evnt_multi, the file selector and
 * a canvas converted to the screen's own format (low resolution 16 colours, medium resolution and monochrome dithered). */
#include <gem.h>
#include <mint/osbind.h>
#include <string.h>
#include <stdlib.h>
#include <time.h>
#include "desk.h"
#include "st_sound.h"

#define MAX_ITEMS 48
#define MAX_OBJECTS (MAX_ITEMS + 40)

static short vdi_handle, window = -1, planes = 1;
static short char_w, char_h, box_w, box_h;
static GRECT desktop, work;
static short window_kind;
static void (*draw_handler)(void);
static int opened, pressed;
static short last_mx, last_my;
static char title_text[80];

/* ---- menu ---- */

static OBJECT tree[MAX_OBJECTS];
static int object_count;
static int item_ids[MAX_OBJECTS];
static char item_text[MAX_OBJECTS][28];
static int has_menu;

static int add_object(int parent, unsigned short type, long spec, int x, int y, int w, int h)
{
    int i = object_count++;
    OBJECT *o = &tree[i];
    o->ob_next = o->ob_head = o->ob_tail = -1;
    o->ob_type = type;
    o->ob_flags = 0;
    o->ob_state = 0;
    o->ob_spec.index = spec;
    o->ob_x = (short)x; o->ob_y = (short)y; o->ob_width = (short)w; o->ob_height = (short)h;
    if (parent >= 0) {
        o->ob_next = (short)parent;
        if (tree[parent].ob_head < 0) tree[parent].ob_head = (short)i;
        else tree[tree[parent].ob_tail].ob_next = (short)i;
        tree[parent].ob_tail = (short)i;
    }
    return i;
}

static char *keep_text(const char *before, const char *text, const char *after)
{
    char *kept = item_text[object_count];
    strcpy(kept, before);
    strncat(kept, text, 24);
    strncat(kept, after, 27 - strlen(kept));
    return kept;
}

static void build_menu(const desk_menu *menus, const char *name)
{
    static char about[28];
    short screen_x, screen_y, screen_w, screen_h;
    int bar, active, screen, m, i, x = 0, count = 1, box, n, width;
    int title_x[8], title_w[8];
    wind_get(0, WF_CURRXYWH, &screen_x, &screen_y, &screen_w, &screen_h);
    object_count = 0;
    memset(item_ids, 0, sizeof item_ids);
    add_object(-1, G_IBOX, 0, 0, 0, screen_w, screen_h);
    bar = add_object(0, G_BOX, 0x00001100L, 0, 0, screen_w, box_h);
    active = add_object(bar, G_IBOX, 0, char_w, 0, 0, box_h);
    title_w[0] = 6 * char_w;
    title_x[0] = 0;
    add_object(active, G_TITLE, (long)keep_text(" ", "Desk", " "), 0, 0, title_w[0], box_h);
    x = title_w[0];
    for (m = 0; menus[m].title && m < 6; ++m, ++count) {
        title_w[count] = (int)(strlen(menus[m].title) + 2) * char_w;
        title_x[count] = x;
        add_object(active, G_TITLE, (long)keep_text(" ", menus[m].title, " "), x, 0, title_w[count], box_h);
        x += title_w[count];
    }
    tree[active].ob_width = (short)x;
    screen = add_object(0, G_IBOX, 0, 0, box_h, screen_w, screen_h - box_h);

    /* the Desk menu: About, a line and the six places of the accessories */
    width = 20 * char_w;
    box = add_object(screen, G_BOX, 0x00FF1100L, char_w + title_x[0], 0, width, 8 * char_h);
    strcpy(about, "  About ");
    strncat(about, name, 14);
    add_object(box, G_STRING, (long)about, 0, 0, width, char_h);
    i = add_object(box, G_STRING, (long)"--------------------", 0, char_h, width, char_h);
    tree[i].ob_state = OS_DISABLED;
    for (n = 0; n < 6; ++n) add_object(box, G_STRING, (long)keep_text("  ", "Desk Accessory", ""), 0, (2 + n) * char_h, width, char_h);

    for (m = 0; menus[m].title && m < 6; ++m) {
        const desk_item *items = menus[m].items;
        int left, longest = 8, rows = 0;
        for (i = 0; items[i].text; ++i, ++rows)
            if ((int)strlen(items[i].text) + 3 > longest) longest = (int)strlen(items[i].text) + 3;
        width = longest * char_w;
        left = char_w + title_x[m + 1];
        if (left + width > screen_w - char_w) left = screen_w - char_w - width;
        box = add_object(screen, G_BOX, 0x00FF1100L, left, 0, width, rows * char_h);
        for (i = 0; i < rows && object_count < MAX_OBJECTS - 1; ++i) {
            int object;
            if (items[i].text[0] == '-') {
                static char line[41] = "----------------------------------------";
                object = add_object(box, G_STRING, (long)line + 40 - longest, 0, i * char_h, width, char_h);
                tree[object].ob_state = OS_DISABLED;
            } else {
                char *kept = keep_text("  ", items[i].text, "");
                object = add_object(box, G_STRING, (long)kept, 0, i * char_h, width, char_h);
                item_ids[object] = items[i].id;
            }
        }
    }
    tree[object_count - 1].ob_flags |= OF_LASTOB;
    menu_bar(tree, MENU_INSTALL);
    has_menu = 1;
}

/* ---- canvas ---- */

static const unsigned char *canvas;
static int canvas_w, canvas_h;
static const unsigned char (*canvas_rgb)[3];
static unsigned short *device;                 /* the canvas in the screen's format */
static int device_w, device_h, device_words;   /* words per line */
static short row_map[800];                     /* device line -> canvas line */
static short row_first[401];                   /* canvas line -> first device line */
static int scale_x;
static unsigned char dirty_cells[50][80];        /* canvases up to 640 x 400 */
static unsigned long spread[16];
static unsigned char dither_black[16][4];      /* colour and line & 3: the black pixels of eight */
static short saved_palette[16];
static int palette_set;
static unsigned char hw_of[16];

void desk_canvas(const unsigned char *pixels, int width, int height, const unsigned char (*rgb)[3])
{
    canvas = pixels;
    canvas_w = width;
    canvas_h = height;
    canvas_rgb = rgb;
    memset(dirty_cells, 1, sizeof dirty_cells);
}

static unsigned short st_rgb(const unsigned char *c)
{
    unsigned short result = 0, v;
    int i;
    for (i = 0; i < 3; ++i) {
        v = (unsigned short)((c[i] * 15u + 127u) / 255u);
        result = (unsigned short)((result << 4) | ((v & 1) << 3) | (v >> 1));
    }
    return result;
}

static void canvas_palette(int on)
{
    int i;
    if (planes != 4 || !canvas) return;
    if (on && !palette_set) {
        for (i = 0; i < 16; ++i) saved_palette[i] = Setcolor(i, -1);
        for (i = 0; i < 16; ++i) Setcolor(hw_of[i], st_rgb(canvas_rgb[i]));
        palette_set = 1;
    } else if (!on && palette_set) {
        for (i = 0; i < 16; ++i) Setcolor(i, saved_palette[i]);
        palette_set = 0;
    }
}

/* Keeps hw_of a permutation while giving one canvas colour a chosen hardware colour. */
static void place_colour(int colour, int hardware)
{
    int i;
    for (i = 0; i < 16; ++i)
        if (hw_of[i] == hardware) {
            hw_of[i] = hw_of[colour];
            hw_of[colour] = (unsigned char)hardware;
            return;
        }
}

static void canvas_tables(void)
{
    static const unsigned char bayer[4][4] = { {0, 8, 2, 10}, {12, 4, 14, 6}, {3, 11, 1, 9}, {15, 7, 13, 5} };
    int c, y, x, light = 0, dark = 0, lightest = -1, darkest = 256;
    /* The desktop draws with hardware colours 0 (paper) and 15 (ink): they get the canvas's lightest and darkest colour. */
    for (c = 0; c < 16; ++c) {
        int luma = (canvas_rgb[c][0] * 3 + canvas_rgb[c][1] * 6 + canvas_rgb[c][2]) / 10;
        hw_of[c] = (unsigned char)c;
        if (luma > lightest) { lightest = luma; light = c; }
        if (luma < darkest) { darkest = luma; dark = c; }
    }
    place_colour(light, 0);
    place_colour(dark, 15);
    for (c = 0; c < 16; ++c) {
        int h = hw_of[c], luma;
        spread[c] = ((h & 1) ? 0x01000000UL : 0) | ((h & 2) ? 0x00010000UL : 0) |
                    ((h & 4) ? 0x00000100UL : 0) | ((h & 8) ? 1UL : 0);
        luma = (canvas_rgb[c][0] * 3 + canvas_rgb[c][1] * 6 + canvas_rgb[c][2]) / 10;
        for (y = 0; y < 4; ++y) {
            unsigned char bits = 0;
            for (x = 0; x < 8; ++x)
                if (luma * 16 / 255 <= bayer[y][x & 3]) bits |= (unsigned char)(0x80 >> x);
            dither_black[c][y] = bits;
        }
    }
}

/* Chooses the scale for the room there is; surplus lines are taken from the last line of the text rows. */
static void canvas_layout(int room_w, int room_h)
{
    int i, y, n = 0, rows = canvas_h / 8, wanted, spare, taken = 0;
    scale_x = planes == 4 ? 1 : 2;
    if (canvas_w * scale_x > room_w) scale_x = 1;
    device_w = canvas_w * scale_x;
    wanted = canvas_h * (planes == 1 ? scale_x : 1);
    device_h = wanted > room_h ? room_h : wanted;
    spare = wanted - device_h;
    for (y = 0; y < canvas_h; ++y) {
        int times = planes == 1 ? scale_x : 1;
        row_first[y] = (short)n;
        if ((y & 7) == 7 && spare > 0) {
            /* spread the dropped lines evenly over the rows of cells */
            int row = y >> 3, due = (int)((long)(row + 1) * spare / rows);
            while (taken < due && times > 0) { --times; ++taken; }
        }
        for (i = 0; i < times && n < device_h; ++i) row_map[n++] = (short)y;
    }
    row_first[canvas_h] = (short)n;
    device_h = n;
    device_words = ((device_w + 15) >> 4) * planes;
    free(device);
    device = (unsigned short *)calloc((size_t)device_words * device_h, 2);
    canvas_tables();
    memset(dirty_cells, 1, sizeof dirty_cells);
}

/* Converts the canvas pixels x0 .. x1 (multiples of 8 device pixels) of one canvas line into all its device lines. */
static void convert_line(int y, int x0, int x1)
{
    int line, x, k;
    const unsigned char *src = canvas + y * canvas_w;
    for (line = row_first[y]; line < row_first[y + 1]; ++line) {
        unsigned char *out = (unsigned char *)(device + (long)line * device_words);
        for (x = x0; x < x1; x += 8 / scale_x) {
            int byte = x * scale_x >> 3;                      /* byte of one plane */
            unsigned char *at = out + (byte >> 1) * planes * 2 + (byte & 1);
            if (planes == 4) {
                unsigned long bits = 0;
                for (k = 0; k < 8 / scale_x; ++k) {
                    unsigned long one = spread[src[x + k] & 15];
                    bits <<= 1;
                    bits |= one;
                    if (scale_x == 2) { bits <<= 1; bits |= one; }
                }
                at[0] = (unsigned char)(bits >> 24);
                at[2] = (unsigned char)(bits >> 16);
                at[4] = (unsigned char)(bits >> 8);
                at[6] = (unsigned char)bits;
            } else {
                unsigned char black = 0, mask = scale_x == 2 ? 0xC0 : 0x80;
                for (k = 0; k < 8 / scale_x; ++k, mask >>= scale_x)
                    black |= (unsigned char)(dither_black[src[x + k] & 15][line & 3] & mask);
                at[0] = black;
                if (planes == 2) at[2] = black;
            }
        }
    }
}

/* ---- window and drawing ---- */

static int clip_to(const GRECT *a, const GRECT *b, GRECT *out)
{
    short x = a->g_x > b->g_x ? a->g_x : b->g_x, y = a->g_y > b->g_y ? a->g_y : b->g_y;
    short right = a->g_x + a->g_w < b->g_x + b->g_w ? a->g_x + a->g_w : b->g_x + b->g_w;
    short bottom = a->g_y + a->g_h < b->g_y + b->g_h ? a->g_y + a->g_h : b->g_y + b->g_h;
    out->g_x = x; out->g_y = y; out->g_w = right - x; out->g_h = bottom - y;
    return out->g_w > 0 && out->g_h > 0;
}

static void blit_canvas(const GRECT *visible)
{
    MFDB source, screen;
    short points[8];
    GRECT picture, part;
    picture.g_x = work.g_x; picture.g_y = work.g_y; picture.g_w = device_w; picture.g_h = device_h;
    if (clip_to(&picture, visible, &part)) {
        source.fd_addr = device;
        source.fd_w = device_w;
        source.fd_h = device_h;
        source.fd_wdwidth = device_words / planes;
        source.fd_stand = 0;
        source.fd_nplanes = planes;
        screen.fd_addr = 0;
        points[0] = part.g_x - work.g_x; points[1] = part.g_y - work.g_y;
        points[2] = points[0] + part.g_w - 1; points[3] = points[1] + part.g_h - 1;
        points[4] = part.g_x; points[5] = part.g_y;
        points[6] = part.g_x + part.g_w - 1; points[7] = part.g_y + part.g_h - 1;
        vro_cpyfm(vdi_handle, S_ONLY, points, &source, &screen);
    }
}

/* Paints every visible part of the area (screen coordinates): the window's rectangle list. */
static void paint(const GRECT *area)
{
    GRECT list, part, screen_part;
    short clip[4];
    if (window < 0 || !area) return;
    wind_update(BEG_UPDATE);
    graf_mouse(M_OFF, 0);
    wind_get_grect(window, WF_FIRSTXYWH, &list);
    while (list.g_w && list.g_h) {
        if (clip_to(&list, area, &part) && clip_to(&part, &desktop, &screen_part)) {
            clip[0] = screen_part.g_x; clip[1] = screen_part.g_y;
            clip[2] = screen_part.g_x + screen_part.g_w - 1; clip[3] = screen_part.g_y + screen_part.g_h - 1;
            vs_clip(vdi_handle, 1, clip);
            if (canvas) {
                /* a window wider or taller than the picture keeps white borders */
                if (screen_part.g_x + screen_part.g_w > work.g_x + device_w)
                    desk_fill(device_w, 0, work.g_w - device_w, work.g_h, DESK_WHITE);
                if (screen_part.g_y + screen_part.g_h > work.g_y + device_h)
                    desk_fill(0, device_h, work.g_w, work.g_h - device_h, DESK_WHITE);
                blit_canvas(&screen_part);
            } else if (draw_handler) {
                draw_handler();
            }
        }
        wind_get_grect(window, WF_NEXTXYWH, &list);
    }
    vs_clip(vdi_handle, 0, clip);
    graf_mouse(M_ON, 0);
    wind_update(END_UPDATE);
}

static void show_name(void)
{
    wind_set_str(window, WF_NAME, title_text);
}

void desk_title(const char *title)
{
    title_text[0] = ' ';
    strncpy(title_text + 1, title, sizeof title_text - 3);
    strcat(title_text, " ");
    if (window >= 0) show_name();
}

int desk_open(const char *title, const desk_menu *menus, int width, int height, int scroll)
{
    short work_in[11], work_out[57], i;
    GRECT want, outer;
    if (appl_init() < 0) return 1;
    vdi_handle = graf_handle(&char_w, &char_h, &box_w, &box_h);
    for (i = 0; i < 10; ++i) work_in[i] = 1;
    work_in[10] = 2;
    v_opnvwk(work_in, &vdi_handle, work_out);
    vq_extnd(vdi_handle, 1, work_out);
    planes = work_out[4];
    wind_get_grect(0, WF_WORKXYWH, &desktop);
    vst_alignment(vdi_handle, 0, 5, &i, &i);              /* text is placed by its top left corner */
    opened = 1;
    if (menus) {
        build_menu(menus, title);
    }
    graf_mouse(ARROW, 0);

    window_kind = NAME | CLOSER | MOVER;
    if (scroll) window_kind |= SIZER | FULLER | UPARROW | DNARROW | VSLIDE;
    wind_calc_grect(WC_WORK, window_kind, &desktop, &want);  /* the largest work area */
    if (canvas) {
        canvas_layout(want.g_w < canvas_w ? canvas_w : want.g_w + 2, want.g_h);
        width = device_w;
        height = device_h;
    }
    want.g_w = width && width < want.g_w ? width : (canvas ? width : want.g_w);
    want.g_h = height && height < want.g_h ? height : want.g_h;
    want.g_x = desktop.g_x + (desktop.g_w - want.g_w) / 2;
    if (want.g_x < 0) want.g_x = 0;
    want.g_x &= ~15;                                        /* word aligned blits */
    want.g_y = desktop.g_y + (desktop.g_h - want.g_h) / 2;
    wind_calc_grect(WC_BORDER, window_kind, &want, &outer);
    if (outer.g_y < desktop.g_y) outer.g_y = desktop.g_y;
    window = wind_create_grect(window_kind, &desktop);
    if (window < 0) {
        desk_close();
        return 1;
    }
    desk_title(title);
    wind_open_grect(window, &outer);
    wind_get_grect(window, WF_WORKXYWH, &work);
    canvas_palette(1);
    return 0;
}

void desk_close(void)
{
    if (!opened) return;
    desk_tone(0, 0, 0);
    desk_tone(1, 0, 0);
    canvas_palette(0);
    if (window >= 0) {
        wind_close(window);
        wind_delete(window);
        window = -1;
    }
    if (has_menu) menu_bar(tree, MENU_REMOVE);
    v_clsvwk(vdi_handle);
    appl_exit();
    free(device);
    device = 0;
    opened = 0;
}

void desk_draw_handler(void (*draw)(void)) { draw_handler = draw; }
void desk_size(int *width, int *height) { *width = work.g_w; *height = work.g_h; }
int desk_char_width(void) { return char_w; }
int desk_char_height(void) { return char_h; }

static short vdi_colour(int colour)
{
    static const short colours[6] = { 0, 1, 9, 4, 2, 3 };    /* white, black, dark grey, blue, red, green */
    if (planes == 1) return colour == DESK_WHITE ? 0 : 1;
    if (planes == 2) return colour == DESK_WHITE ? 0 : (colour == DESK_RED ? 2 : (colour == DESK_GREEN ? 3 : 1));
    return colours[colour];
}

void desk_fill(int x, int y, int width, int height, int colour)
{
    short box[4];
    if (width <= 0 || height <= 0) return;
    box[0] = work.g_x + x; box[1] = work.g_y + y;
    box[2] = box[0] + width - 1; box[3] = box[1] + height - 1;
    vswr_mode(vdi_handle, MD_REPLACE);
    vsf_perimeter(vdi_handle, 0);
    vsf_color(vdi_handle, vdi_colour(colour));
    if (colour == DESK_GREY && planes < 4) {
        vsf_color(vdi_handle, 1);
        vsf_interior(vdi_handle, FIS_PATTERN);
        vsf_style(vdi_handle, 2);
    } else {
        vsf_interior(vdi_handle, FIS_SOLID);
    }
    vr_recfl(vdi_handle, box);
}

void desk_text(int x, int y, const char *text, int length, int colour, int style)
{
    char line[96];
    int n = 0;
    while (text[n] && (length < 0 || n < length) && n < 95) { line[n] = text[n]; ++n; }
    line[n] = 0;
    vswr_mode(vdi_handle, MD_TRANS);
    vst_color(vdi_handle, vdi_colour(colour));
    vst_effects(vdi_handle, (style & DESK_BOLD ? 1 : 0) | (style & DESK_ITALIC ? 4 : 0) | (style & DESK_UNDERLINE ? 8 : 0));
    v_gtext(vdi_handle, work.g_x + x, work.g_y + y, line);
    vst_effects(vdi_handle, 0);
    vswr_mode(vdi_handle, MD_REPLACE);
}

void desk_refresh(int x, int y, int width, int height)
{
    GRECT area;
    area.g_x = work.g_x + x; area.g_y = work.g_y + y; area.g_w = width; area.g_h = height;
    paint(&area);
}

void desk_canvas_dirty(int x, int y, int width, int height)
{
    int col, row, right = (x + width + 7) >> 3, bottom = (y + height + 7) >> 3;
    x = x < 0 ? 0 : x >> 3;
    y = y < 0 ? 0 : y >> 3;
    for (row = y; row < bottom && row < canvas_h / 8; ++row)
        for (col = x; col < right && col < canvas_w / 8; ++col) dirty_cells[row][col] = 1;
}

void desk_canvas_present(void)
{
    int row, y, first, last;
    if (!canvas || !device) return;
    for (row = 0; row < canvas_h / 8; ++row) {
        GRECT area;
        for (first = 0; first < canvas_w / 8 && !dirty_cells[row][first]; ++first) {}
        if (first == canvas_w / 8) continue;
        for (last = canvas_w / 8 - 1; !dirty_cells[row][last]; --last) {}
        memset(dirty_cells[row], 0, sizeof dirty_cells[row]);
        for (y = row * 8; y < row * 8 + 8; ++y) convert_line(y, first * 8, (last + 1) * 8);
        area.g_x = work.g_x + first * 8 * scale_x;
        area.g_y = work.g_y + row_first[row * 8];
        area.g_w = (last - first + 1) * 8 * scale_x;
        area.g_h = row_first[row * 8 + 8] - row_first[row * 8];
        paint(&area);
    }
}

void desk_canvas_pointer(int *x, int *y)
{
    int line = *y;
    *x = scale_x ? *x / scale_x : *x;
    if (line >= 0 && line < device_h) *y = row_map[line];
}

static int scroll_lines, scroll_shown, scroll_at;

void desk_scroll_range(int total, int page, int position)
{
    long size = total > page ? (long)page * 1000 / total : 1000;
    long at = total > page ? (long)position * 1000 / (total - page) : 0;
    scroll_lines = total;
    scroll_shown = page;
    scroll_at = position;
    if (window < 0 || !(window_kind & VSLIDE)) return;
    wind_set(window, WF_VSLSIZE, (short)size, 0, 0, 0);
    wind_set(window, WF_VSLIDE, (short)(at > 1000 ? 1000 : at), 0, 0, 0);
}

/* ---- events ---- */

static int translate_key(unsigned short key)
{
    int scan = key >> 8, ascii = key & 0xFF;
    switch (scan) {
    case 0x48: return DESK_K_UP;
    case 0x50: return DESK_K_DOWN;
    case 0x4B: return DESK_K_LEFT;
    case 0x4D: return DESK_K_RIGHT;
    case 0x47: return DESK_K_HOME;
    case 0x53: return DESK_K_DELETE;
    default: break;
    }
    if (scan >= 0x3B && scan <= 0x44) return DESK_K_F1 + scan - 0x3B;
    return ascii;
}

static int message_event(const short *message, desk_event *event)
{
    GRECT r;
    switch (message[0]) {
    case MN_SELECTED:
        menu_tnormal(tree, message[3], 1);
        if (item_ids[message[4]]) {
            event->id = item_ids[message[4]];
            return event->type = DESK_MENU;
        }
        if (message[3] == 3) desk_alert("Made with ClassicStudio.", "OK");
        break;
    case WM_REDRAW:
        if (message[3] == window) {
            r.g_x = message[4]; r.g_y = message[5]; r.g_w = message[6]; r.g_h = message[7];
            paint(&r);
        }
        break;
    case WM_TOPPED:
    case WM_NEWTOP:
        wind_set(window, WF_TOP, 0, 0, 0, 0);
        break;
    case WM_CLOSED:
        return event->type = DESK_QUIT;
    case AP_TERM:
        return event->type = DESK_QUIT;
    case WM_MOVED:
    case WM_SIZED:
    case WM_FULLED:
        if (message[3] != window) break;
        r.g_x = message[4]; r.g_y = message[5]; r.g_w = message[6]; r.g_h = message[7];
        if (message[0] == WM_FULLED) r = desktop;
        {
            int old_w = work.g_w, old_h = work.g_h;
            wind_set_grect(window, WF_CURRXYWH, &r);
            wind_get_grect(window, WF_WORKXYWH, &work);
            if (old_w != work.g_w || old_h != work.g_h) {
                paint(&work);
                return event->type = DESK_RESIZE;
            }
        }
        break;
    case WM_ARROWED:
    case WM_VSLID:
        if (message[3] != window) break;
        {
            short at;
            int last = scroll_lines - scroll_shown, to = scroll_at;
            if (message[0] == WM_VSLID) {
                at = message[4];
                to = (int)((long)at * (last > 0 ? last : 0) / 1000);
            } else if (message[4] == WA_UPPAGE) to -= scroll_shown;
            else if (message[4] == WA_DNPAGE) to += scroll_shown;
            else if (message[4] == WA_UPLINE) --to;
            else if (message[4] == WA_DNLINE) ++to;
            event->position = to < 0 ? 0 : (to > last && last >= 0 ? last : to);
            return event->type = DESK_SCROLL;
        }
    default:
        break;
    }
    return 0;
}

int desk_wait(desk_event *event, int timeout)
{
    short message[8], mx, my, buttons, state, key, clicks, what, events;
    memset(event, 0, sizeof *event);
    for (;;) {
        events = MU_KEYBD | MU_MESAG;
        if (!pressed) events |= MU_BUTTON;
        if (timeout >= 0 || pressed) events |= MU_TIMER;
        what = evnt_multi(events, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, message,
                          (unsigned long)(pressed ? 20 : (timeout > 0 ? timeout : 0)), &mx, &my, &buttons, &state, &key, &clicks);
        if (what & MU_MESAG) {
            if (message_event(message, event)) return event->type;
        }
        if (what & MU_KEYBD) {
            event->key = translate_key((unsigned short)key);
            event->shift = (state & 3) != 0;
            return event->type = DESK_KEY;
        }
        if ((what & MU_BUTTON) && !pressed) {
            short top, a, b, c;
            wind_get(0, WF_TOP, &top, &a, &b, &c);
            if (top == window && mx >= work.g_x && mx < work.g_x + work.g_w && my >= work.g_y && my < work.g_y + work.g_h) {
                pressed = 1;
                last_mx = mx;
                last_my = my;
                event->x = mx - work.g_x;
                event->y = my - work.g_y;
                event->shift = (state & 3) != 0;
                return event->type = DESK_CLICK;
            }
        }
        if (pressed) {
            graf_mkstate(&mx, &my, &buttons, &state);
            if (!(buttons & 1)) pressed = 0;
            else if (mx != last_mx || my != last_my) {
                last_mx = mx;
                last_my = my;
                event->x = mx - work.g_x;
                event->y = my - work.g_y;
                return event->type = DESK_DRAG;
            }
        }
        if ((what & MU_TIMER) && !(pressed && timeout < 0)) return event->type = DESK_NONE;
    }
}

unsigned int desk_seconds(void)
{
    return (unsigned int)(clock() / CLOCKS_PER_SEC);
}

void desk_frame(void)
{
    Vsync();
}

int desk_pointer(int *x, int *y)
{
    short mx, my, buttons, state;
    graf_mkstate(&mx, &my, &buttons, &state);
    *x = mx - work.g_x;
    *y = my - work.g_y;
    if (*x < 0 || *y < 0 || *x >= work.g_w || *y >= work.g_h) return 0;
    return buttons & 3;
}

/* ---- dialogs ---- */

int desk_alert(const char *message, const char *buttons)
{
    char text[220];
    int column = 0, i, n;
    strcpy(text, "[1][");
    n = (int)strlen(text);
    for (i = 0; message[i] && n < 170; ++i) {
        char c = message[i];
        /* an alert line holds 30 characters */
        if (c == '\n' || (c == ' ' && column > 22)) { text[n++] = '|'; column = 0; continue; }
        if (c == '[' || c == ']' || c == '|') c = ' ';
        text[n++] = c;
        ++column;
    }
    text[n] = 0;
    strcat(text, "][");
    strncat(text, buttons, 36);
    strcat(text, "]");
    return form_alert(1, text) - 1;
}

int desk_ask_text(const char *question, char *value, int size)
{
    static OBJECT dialog[5];
    static TEDINFO field;
    static char text[32], template_text[32], valid[32], label[40];
    short x, y, w, h, hit;
    int i, width = 34 * char_w;
    strncpy(label, question, 32);
    memset(text, 0, sizeof text);
    strncpy(text, value, 30);
    for (i = 0; i < 30; ++i) { template_text[i] = '_'; valid[i] = 'X'; }
    template_text[30] = valid[30] = 0;
    field.te_ptext = text;
    field.te_ptmplt = template_text;
    field.te_pvalid = valid;
    field.te_font = 3;
    field.te_just = 0;
    field.te_color = 0x1180;
    field.te_thickness = 0;
    field.te_txtlen = 31;
    field.te_tmplen = 31;
    memset(dialog, 0, sizeof dialog);
    for (i = 0; i < 5; ++i) dialog[i].ob_next = (short)(i + 1), dialog[i].ob_head = dialog[i].ob_tail = -1;
    dialog[0].ob_next = -1; dialog[0].ob_head = 1; dialog[0].ob_tail = 4;
    dialog[0].ob_type = G_BOX; dialog[0].ob_state = OS_OUTLINED; dialog[0].ob_spec.index = 0x00021100L;
    dialog[0].ob_width = width; dialog[0].ob_height = 7 * char_h;
    dialog[1].ob_type = G_STRING; dialog[1].ob_spec.free_string = label;
    dialog[1].ob_x = 2 * char_w; dialog[1].ob_y = char_h; dialog[1].ob_width = 30 * char_w; dialog[1].ob_height = char_h;
    dialog[2].ob_type = G_FTEXT; dialog[2].ob_flags = OF_EDITABLE; dialog[2].ob_spec.tedinfo = &field;
    dialog[2].ob_x = 2 * char_w; dialog[2].ob_y = 3 * char_h; dialog[2].ob_width = 30 * char_w; dialog[2].ob_height = char_h;
    dialog[3].ob_type = G_BUTTON; dialog[3].ob_flags = OF_SELECTABLE | OF_DEFAULT | OF_EXIT; dialog[3].ob_spec.free_string = "OK";
    dialog[3].ob_x = 12 * char_w; dialog[3].ob_y = 5 * char_h; dialog[3].ob_width = 8 * char_w; dialog[3].ob_height = char_h;
    dialog[4].ob_next = 0;
    dialog[4].ob_type = G_BUTTON; dialog[4].ob_flags = OF_SELECTABLE | OF_EXIT | OF_LASTOB; dialog[4].ob_spec.free_string = "Cancel";
    dialog[4].ob_x = 23 * char_w; dialog[4].ob_y = 5 * char_h; dialog[4].ob_width = 8 * char_w; dialog[4].ob_height = char_h;
    form_center(dialog, &x, &y, &w, &h);
    wind_update(BEG_UPDATE);
    wind_update(BEG_MCTRL);
    form_dial(FMD_START, 0, 0, 0, 0, x, y, w, h);
    objc_draw(dialog, 0, 8, x, y, w, h);
    hit = form_do(dialog, 2) & 0x7FFF;
    dialog[hit].ob_state &= ~OS_SELECTED;
    form_dial(FMD_FINISH, 0, 0, 0, 0, x, y, w, h);
    wind_update(END_MCTRL);
    wind_update(END_UPDATE);
    if (hit != 3) return 0;
    strncpy(value, text, size - 1);
    value[size - 1] = 0;
    return 1;
}

int desk_ask_file(const char *title, char *path, int size, int save)
{
    static char directory[128], name[14];
    short button = 0;
    char *slash;
    (void)save;
    if (!directory[0]) {
        directory[0] = (char)('A' + Dgetdrv());
        directory[1] = ':';
        Dgetpath(directory + 2, 0);
        strcat(directory, "\\*.*");
    }
    slash = strrchr(path, '\\');
    memset(name, 0, sizeof name);
    strncpy(name, slash ? slash + 1 : path, 12);
    fsel_exinput(directory, name, &button, title);
    if (button != 1 || !name[0]) return 0;
    slash = strrchr(directory, '\\');
    {
        int head = slash ? (int)(slash - directory) + 1 : 0;
        if (head + (int)strlen(name) >= size) return 0;
        memcpy(path, directory, head);
        strcpy(path + head, name);
    }
    return 1;
}

void desk_tone(int voice, int note, int noise)
{
    st_tone((unsigned char)voice, (unsigned char)note, (unsigned char)noise, (unsigned char)(voice ? 13 : 11));
}
