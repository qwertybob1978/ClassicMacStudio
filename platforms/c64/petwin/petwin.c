/* petwin - character-cell windowing toolkit: Commodore 64 / 128 and VIC-20 (cc65), Atari 8-bit (cc65) and
   ZX Spectrum (Z88DK). See petwin.h. MIT licence. */
#include <stdlib.h>
#include <string.h>
#ifdef __SPECTRUM__
#include <malloc.h>
#include "ss_term.h"
#else
#include <conio.h>
#endif
#ifdef PW_CBM
#include <cbm.h>
#endif
#ifdef __C128__
#include <c128.h>
#endif
#include "petwin.h"

#define PW_MAXWIN 8

#define PW_SRAM ((volatile unsigned char *)0x0400)
#define PW_CRAM ((volatile unsigned char *)0xD800)
#define VIC_BORDER (*(volatile unsigned char *)0xD020)
#define VIC_BG (*(volatile unsigned char *)0xD021)
#define VDC_ADDR (*(volatile unsigned char *)0xD600)
#define VDC_DATA (*(volatile unsigned char *)0xD601)

unsigned char pw_cols = PW_COLUMNS, pw_rows = PW_ROWS;
unsigned char pw_theme[PW_R_COUNT];
void (*pw_idle)(void);
#ifdef __SPECTRUM__
long heap;                      /* the allocator state the Z88DK classic library expects the program to define */
#endif
unsigned char pw_menu_index, pw_item_index;

static unsigned char vdc, graphics;
static unsigned rowoff[25];
static unsigned vdc_attr;
static pw_win *stack[PW_MAXWIN];
static unsigned char nstack, quitflag;

/* VIC colour number -> VDC (RGBI) colour number */
static const unsigned char vdcmap[16] = { 0, 15, 8, 6, 10, 4, 2, 13, 12, 12, 9, 1, 14, 5, 3, 14 };

/* VIC colour number -> VIC-20 character colour (the VIC-20 has eight) */
#ifdef __VIC20__
static const unsigned char vicmap[16] = { 0, 1, 2, 3, 4, 5, 6, 7, 7, 2, 2, 0, 6, 5, 6, 1 };
static volatile unsigned char *pw_sram, *pw_cram;
#undef PW_SRAM
#undef PW_CRAM
#define PW_SRAM pw_sram
#define PW_CRAM pw_cram
#define VIC20_COLOURS (*(volatile unsigned char *)0x900F)
#endif

/* frame glyph sets: top-left, top, top-right, left, right, bottom-left, bottom, bottom-right.
   Bit 7 toggles reverse video for that cell (used by the heavy frame's half blocks).
   On the Commodore machines these are screen codes; the Atari and Spectrum use G_* glyph numbers below 32 and
   ASCII above (the Spectrum draws them from its own glyph table, the Atari maps them to its graphics characters). */
#ifdef PW_CBM
#define G_LINE_H 0x40
#define G_LINE_V 0x5D
#define G_SPACE 0x20
#define FILL_GLYPH 0x20
#define G_SHADE 0x66
#define G_HALF 0x61
#define G_DOWN 0x16
#define G_CHECK_L 0x1B
#define G_CHECK_MARK 0x18
#define G_CHECK_R 0x1D
#define G_RADIO_L 0x28
#define G_RADIO_MARK 0x2A
#define G_RADIO_R 0x29
#define G_LESS 0x3C
#define G_MORE 0x3E
static const unsigned char frames[4][8] = {
    { 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20 },
    { 0x70, 0x40, 0x6E, 0x5D, 0x5D, 0x6D, 0x40, 0x7D },
    { 0xA0, 0xE2, 0xA0, 0x61, 0xE1, 0xA0, 0x62, 0xA0 },
    { 0x55, 0x40, 0x49, 0x5D, 0x5D, 0x4B, 0x40, 0x4A }
};
#else
#define G_TL 1
#define G_LINE_H 2
#define G_TR 3
#define G_LINE_V 4
#define G_BL 5
#define G_BR 6
#define G_SHADE 7
#define G_HALF 8
#define G_DOWN 9
#define G_SPACE ' '
#define FILL_GLYPH ' '
#define G_CHECK_L '['
#define G_CHECK_MARK 'x'
#define G_CHECK_R ']'
#define G_RADIO_L '('
#define G_RADIO_MARK '*'
#define G_RADIO_R ')'
#define G_LESS '<'
#define G_MORE '>'
#define G_BOX { G_TL, G_LINE_H, G_TR, G_LINE_V, G_LINE_V, G_BL, G_LINE_H, G_BR }
static const unsigned char frames[4][8] = {
    { ' ', ' ', ' ', ' ', ' ', ' ', ' ', ' ' }, G_BOX, G_BOX, G_BOX
};
#endif

/* ------------------------------------------------------------------ raw screen access */

#if defined(PW_CBM)

static void vdc_wr(unsigned char r, unsigned char v)
{
    VDC_ADDR = r;
    while (!(VDC_ADDR & 0x80)) { }
    VDC_DATA = v;
}

static unsigned char vdc_rd(unsigned char r)
{
    VDC_ADDR = r;
    while (!(VDC_ADDR & 0x80)) { }
    return VDC_DATA;
}

static void vdc_seek(unsigned a)
{
    vdc_wr(18, (unsigned char)(a >> 8));
    vdc_wr(19, (unsigned char)a);
}

/* a raw cell is (screen byte, attribute byte) exactly as the hardware stores them */
static void raw_get(unsigned char x, unsigned char y, unsigned char *sc, unsigned char *at)
{
    unsigned o = rowoff[y] + x;
    if (vdc) {
        vdc_seek(o);
        *sc = vdc_rd(31);
        vdc_seek(vdc_attr + o);
        *at = vdc_rd(31);
    } else {
        *sc = PW_SRAM[o];
        *at = PW_CRAM[o] & 15;
    }
}

static void raw_put(unsigned char x, unsigned char y, unsigned char sc, unsigned char at)
{
    unsigned o = rowoff[y] + x;
    if (vdc) {
        vdc_seek(o);
        vdc_wr(31, sc);
        vdc_seek(vdc_attr + o);
        vdc_wr(31, at);
    } else {
        PW_SRAM[o] = sc;
        PW_CRAM[o] = at;
    }
}

#ifdef __C128__
/* A rectangle on the 80 column screen: one character and attribute per row, repeated by the VDC itself (register 30).
   Far faster than a cell at a time, which needs six register writes per character. */
static void vdc_run(unsigned a, unsigned char value, unsigned char n)
{
    vdc_seek(a);
    vdc_wr(31, value);
    if (n > 1) {
        vdc_wr(30, (unsigned char)(n - 1));
    }
}

static void vdc_fill(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char sc, unsigned char attr)
{
    unsigned char rev = (attr & PW_REV) != 0;
    if (x >= pw_cols || y >= pw_rows || !w) {
        return;
    }
    if (w > (unsigned char)(pw_cols - x)) {
        w = (unsigned char)(pw_cols - x);
    }
    if (h > (unsigned char)(pw_rows - y)) {
        h = (unsigned char)(pw_rows - y);
    }
    if (sc & 0x80) {
        rev = !rev;
        sc &= 0x7F;
    }
    attr = (unsigned char)(vdcmap[attr & 15] | (rev ? 0x40 : 0) | (graphics ? 0 : 0x80));
    vdc_wr(24, (unsigned char)(vdc_rd(24) & 0x7F));      /* block operations fill, they do not copy */
    for (; h; --h, ++y) {
        vdc_run(rowoff[y] + x, sc, w);
        vdc_run(vdc_attr + rowoff[y] + x, attr, w);
    }
}
#endif

static void hw_cell(unsigned char x, unsigned char y, unsigned char sc, unsigned char attr)
{
    unsigned char rev = (attr & PW_REV) != 0;
    unsigned char col = attr & 15;
    if (sc & 0x80) {
        rev = !rev;
        sc &= 0x7F;
    }
    if (vdc) {
        raw_put(x, y, sc, (unsigned char)(vdcmap[col] | (rev ? 0x40 : 0) | (graphics ? 0 : 0x80)));
    } else {
#ifdef __VIC20__
        col = vicmap[col];
#endif
        raw_put(x, y, (unsigned char)(rev ? (sc | 0x80) : sc), col);
    }
}

#elif defined(__ATARI__)

/* GR.0: one screen byte per cell (internal character code, bit 7 reverses it) and one colour for the whole screen. */
static unsigned char *screen_memory;
/* ATASCII graphics (internal codes) for the glyph numbers: corners, lines, shade, half block, arrow. */
static const unsigned char atari_glyph[10] = { 0x00, 0x51, 0x52, 0x45, 0x7C, 0x5A, 0x43, 0x54, 0x59, 0x7F };

static void raw_get(unsigned char x, unsigned char y, unsigned char *sc, unsigned char *at)
{
    *sc = screen_memory[rowoff[y] + x];
    *at = 0;
}

static void raw_put(unsigned char x, unsigned char y, unsigned char sc, unsigned char at)
{
    (void)at;
    screen_memory[rowoff[y] + x] = sc;
}

static void hw_cell(unsigned char x, unsigned char y, unsigned char sc, unsigned char attr)
{
    unsigned char rev = (unsigned char)((attr & PW_REV) != 0);
    unsigned char code;
    if (sc & 0x80) {
        rev = (unsigned char)!rev;
        sc &= 0x7F;
    }
    if (sc < 10) {
        code = atari_glyph[sc];
    } else if (sc < 0x60) {
        code = (unsigned char)(sc - 0x20);
    } else {
        code = sc;
    }
    raw_put(x, y, (unsigned char)(rev ? (code | 0x80) : code), 0);
}

#else /* ZX Spectrum */

/* The display is a bitmap with a colour attribute per cell; a shadow of character and attribute lets windows save and
   restore what is under them. */
static unsigned char shadow_chars[PW_COLUMNS * PW_ROWS];
static unsigned char shadow_attrs[PW_COLUMNS * PW_ROWS];

/* VIC colour number -> Spectrum ink, plus 8 for BRIGHT */
static const unsigned char zxmap[16] = { 0, 15, 2, 5, 3, 4, 1, 14, 6, 2, 10, 1, 1, 12, 9, 7 };

static const unsigned char zx_glyph[10][8] = {
    { 0, 0, 0, 0, 0, 0, 0, 0 },
    { 0x00, 0x00, 0x00, 0x1F, 0x10, 0x10, 0x10, 0x10 },
    { 0x00, 0x00, 0x00, 0xFF, 0x00, 0x00, 0x00, 0x00 },
    { 0x00, 0x00, 0x00, 0xF0, 0x10, 0x10, 0x10, 0x10 },
    { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x10 },
    { 0x10, 0x10, 0x10, 0x1F, 0x00, 0x00, 0x00, 0x00 },
    { 0x10, 0x10, 0x10, 0xF0, 0x00, 0x00, 0x00, 0x00 },
    { 0xAA, 0x55, 0xAA, 0x55, 0xAA, 0x55, 0xAA, 0x55 },
    { 0xF0, 0xF0, 0xF0, 0xF0, 0xF0, 0xF0, 0xF0, 0xF0 },
    { 0x00, 0x00, 0x7C, 0x38, 0x10, 0x00, 0x00, 0x00 }
};

static void raw_put(unsigned char x, unsigned char y, unsigned char sc, unsigned char at)
{
    unsigned char *screen = (unsigned char *)(0x4000 + ((y & 0x18) << 8) + ((y & 7) << 5) + x);
    const unsigned char *glyph;
    unsigned char line;
    unsigned o = rowoff[y] + x;
    shadow_chars[o] = sc;
    shadow_attrs[o] = at;
    if (sc < 10) {
        glyph = zx_glyph[sc];
    } else {
        glyph = (const unsigned char *)(0x3D00 + ((unsigned)(sc - 32) << 3));
    }
    for (line = 0; line < 8; ++line) {
        *screen = glyph[line];
        screen += 256;
    }
    *((unsigned char *)0x5800 + o) = at;
}

static void raw_get(unsigned char x, unsigned char y, unsigned char *sc, unsigned char *at)
{
    *sc = shadow_chars[rowoff[y] + x];
    *at = shadow_attrs[rowoff[y] + x];
}

static void hw_cell(unsigned char x, unsigned char y, unsigned char sc, unsigned char attr)
{
    unsigned char rev = (unsigned char)((attr & PW_REV) != 0);
    unsigned char colour = zxmap[attr & 15];
    unsigned char ink, paper, at;
    if (sc & 0x80) {
        rev = (unsigned char)!rev;
        sc &= 0x7F;
    }
    if (rev) {
        paper = (unsigned char)(colour & 7);
        ink = (unsigned char)((paper == 0 || paper == 1 || paper == 2) ? 7 : 0);
    } else {
        ink = (unsigned char)(colour & 7);
        paper = (unsigned char)(zxmap[pw_theme[PW_R_DESKTOP] & 15] & 7);
    }
    at = (unsigned char)((paper << 3) | ink | ((colour & 8) ? 0x40 : 0));
    raw_put(x, y, sc, at);
}

#endif

/* ------------------------------------------------------------------ screen layer */

#ifndef PW_CBM
/* ASCII is the screen code here: hw_cell translates it. */
unsigned char pw_sc(unsigned char c)
{
    return (unsigned char)((c >= 0x20 && c < 0x7F) ? c : ' ');
}
#else
unsigned char pw_sc(unsigned char c)
{
    unsigned char s;
    if (c < 0x20) {
        return 0x20;
    } else if (c < 0x40) {
        s = c;
    } else if (c < 0x60) {
        s = (unsigned char)(c - 0x40);
    } else if (c < 0x80) {
        s = (unsigned char)(c - 0x20);
    } else if (c < 0xA0) {
        return 0x20;
    } else if (c < 0xC0) {
        s = (unsigned char)(c - 0x40);
    } else {
        s = (unsigned char)(c - 0x80);
    }
    if (graphics && s >= 0x41 && s <= 0x5A) {
        s = (unsigned char)(s - 0x40);   /* shifted letters show as the upper-case glyphs */
    }
    return s;
}
#endif

void pw_theme_default(void)
{
#ifdef __ATARI__
    /* One colour: reverse video marks buttons, the title and the bars; the focused widget gets > < markers. */
    unsigned char i;
    for (i = 0; i < PW_R_COUNT; ++i) {
        pw_theme[i] = 0;
    }
    pw_theme[PW_R_TITLE] = PW_REV;
    pw_theme[PW_R_BUTTON] = PW_REV;
    pw_theme[PW_R_FOCUS] = PW_REV;
    pw_theme[PW_R_INPUT] = PW_REV;
    pw_theme[PW_R_SELECT] = PW_REV;
    pw_theme[PW_R_MENU] = PW_REV;
    pw_theme[PW_R_BARFILL] = PW_REV;
    pw_theme[PW_R_STATUS] = PW_REV;
    return;
#else
    pw_theme[PW_R_DESKTOP] = PW_BLUE;
    pw_theme[PW_R_WINDOW] = PW_LGREY | PW_REV;
    pw_theme[PW_R_TITLE] = PW_WHITE | PW_REV;
    pw_theme[PW_R_FRAME] = PW_WHITE | PW_REV;
    pw_theme[PW_R_TEXT] = PW_LGREY | PW_REV;
    pw_theme[PW_R_BUTTON] = PW_CYAN | PW_REV;
    pw_theme[PW_R_FOCUS] = PW_YELLOW | PW_REV;
    pw_theme[PW_R_DISABLED] = PW_DGREY | PW_REV;
    pw_theme[PW_R_INPUT] = PW_WHITE | PW_REV;
    pw_theme[PW_R_SELECT] = PW_LGREEN | PW_REV;
    pw_theme[PW_R_MENU] = PW_LGREY | PW_REV;
    pw_theme[PW_R_MENUSEL] = PW_YELLOW | PW_REV;
    pw_theme[PW_R_BAR] = PW_MGREY | PW_REV;
    pw_theme[PW_R_BARFILL] = PW_GREEN | PW_REV;
    pw_theme[PW_R_SHADOW] = PW_BLACK | PW_REV;
    pw_theme[PW_R_STATUS] = PW_CYAN | PW_REV;
#endif
}

void pw_theme_mono(unsigned char fg)
{
    unsigned char i;
    for (i = 0; i < PW_R_COUNT; ++i) {
        pw_theme[i] = (unsigned char)(fg | PW_REV);
    }
    pw_theme[PW_R_DESKTOP] = PW_BLACK;
    pw_theme[PW_R_FOCUS] = fg;
    pw_theme[PW_R_SELECT] = fg;
    pw_theme[PW_R_MENUSEL] = fg;
    pw_theme[PW_R_BARFILL] = fg;
    pw_theme[PW_R_SHADOW] = fg;
}

static void apply_desktop(void)
{
#if defined(__C64__) || defined(__C128__)
    unsigned char bg = (unsigned char)(pw_theme[PW_R_DESKTOP] & 15);
    if (vdc) {
        vdc_wr(26, (unsigned char)((vdcmap[PW_WHITE] << 4) | vdcmap[bg]));
    } else {
        VIC_BORDER = bg;
        VIC_BG = bg;
    }
#elif defined(__VIC20__)
    unsigned char bg = vicmap[pw_theme[PW_R_DESKTOP] & 15];
    VIC20_COLOURS = (unsigned char)((bg << 4) | 0x08 | bg);
#endif
}

void pw_init(unsigned char mode, unsigned char charset)
{
    unsigned char y;
    graphics = (unsigned char)(charset == PW_CHARSET_GRAPHICS);
    vdc = 0;
    pw_cols = PW_COLUMNS;
#ifdef __C128__
    if (mode == PW_MODE_80) {
        videomode(VIDEOMODE_80COL);
        fast();                                          /* 2 MHz: the 40 column chip is not shown */
        vdc = 1;
        pw_cols = 80;
    } else {
        videomode(VIDEOMODE_40COL);
    }
#else
    (void)mode;
#endif
    pw_rows = PW_ROWS;
    for (y = 0; y < PW_ROWS; ++y) {
        rowoff[y] = (unsigned)y * pw_cols;
    }
#if defined(__C64__) || defined(__C128__)
    if (vdc) {
        vdc_attr = ((unsigned)vdc_rd(20) << 8) | vdc_rd(21);
        if (vdc_attr == 0) {
            vdc_attr = 0x0800;
        }
    } else {
        cbm_k_bsout(8);                                   /* lock the SHIFT+C= charset switch */
        cbm_k_bsout((unsigned char)(graphics ? 142 : 14));  /* the kernal also keeps $D018 right on the C128 */
    }
#elif defined(__VIC20__)
    y = *(volatile unsigned char *)648;                    /* the screen moves with the memory expansion */
    pw_sram = (volatile unsigned char *)((unsigned)y << 8);
    pw_cram = (volatile unsigned char *)(0x9400 + ((unsigned)(y & 2) << 8));
    cbm_k_bsout(8);
    cbm_k_bsout((unsigned char)(graphics ? 142 : 14));
#elif defined(__ATARI__)
    clrscr();
    cursor(0);
    screen_memory = *(unsigned char **)88;                 /* SAVMSC */
    *(unsigned char *)752 = 1;                             /* no OS cursor */
#else
    static unsigned char pool[PW_HEAP];
    mallinit();
    sbrk(pool, PW_HEAP);
    term_init();
#endif
    nstack = 0;
    pw_idle = 0;
    pw_theme_default();
    apply_desktop();
    pw_fill(0, 0, pw_cols, pw_rows, G_SPACE, PW_R_DESKTOP);
}

void pw_done(void)
{
#if defined(__C64__) || defined(__C128__)
#ifdef __C128__
    if (vdc) {
        slow();
    }
#endif
    if (!vdc) {
        cbm_k_bsout(14);
        cbm_k_bsout(9);
        VIC_BORDER = PW_LBLUE;
        VIC_BG = PW_BLUE;
    }
    clrscr();
#elif defined(__VIC20__)
    cbm_k_bsout(142);
    cbm_k_bsout(9);
    VIC20_COLOURS = 0x1B;                                  /* the power-on white screen with a cyan border */
    clrscr();
#elif defined(__ATARI__)
    *(unsigned char *)752 = 0;
    clrscr();
#else
    term_done();
#endif
}

void pw_put(unsigned char x, unsigned char y, unsigned char sc, unsigned char role)
{
    if (x < pw_cols && y < pw_rows) {
        hw_cell(x, y, sc, pw_theme[role]);
    }
}

void pw_fill(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char sc, unsigned char role)
{
    unsigned char i, j;
    unsigned char attr = pw_theme[role];
#ifdef __C128__
    if (vdc) {
        vdc_fill(x, y, w, h, sc, attr);
        return;
    }
#endif
    for (j = 0; j < h; ++j) {
        for (i = 0; i < w; ++i) {
            if ((unsigned char)(x + i) < pw_cols && (unsigned char)(y + j) < pw_rows) {
                hw_cell((unsigned char)(x + i), (unsigned char)(y + j), sc, attr);
            }
        }
    }
}

/* draws exactly maxw cells, padding with spaces; '\n' ends the text */
void pw_text(unsigned char x, unsigned char y, const char *s, unsigned char maxw, unsigned char role)
{
    unsigned char i;
    unsigned char attr = pw_theme[role];
    unsigned char ended = 0;
    if (y >= pw_rows) {
        return;
    }
    for (i = 0; i < maxw && (unsigned char)(x + i) < pw_cols; ++i) {
        unsigned char sc = 0x20;
        if (!ended && s != 0) {
            if (*s == 0 || *s == '\n') {
                ended = 1;
            } else {
                sc = pw_sc((unsigned char)*s++);
            }
        }
        hw_cell((unsigned char)(x + i), y, sc, attr);
    }
}

void pw_frame(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char style, unsigned char role)
{
    const unsigned char *f;
    unsigned char i;
    if (style == PW_FRAME_NONE || w < 2 || h < 2) {
        return;
    }
    if (style == PW_FRAME_ROUND && !graphics) {
        style = PW_FRAME_SINGLE;
    }
    f = frames[style];
    pw_put(x, y, f[0], role);
    pw_put((unsigned char)(x + w - 1), y, f[2], role);
    pw_put(x, (unsigned char)(y + h - 1), f[5], role);
    pw_put((unsigned char)(x + w - 1), (unsigned char)(y + h - 1), f[7], role);
    for (i = 1; i + 1 < w; ++i) {
        pw_put((unsigned char)(x + i), y, f[1], role);
        pw_put((unsigned char)(x + i), (unsigned char)(y + h - 1), f[6], role);
    }
    for (i = 1; i + 1 < h; ++i) {
        pw_put(x, (unsigned char)(y + i), f[3], role);
        pw_put((unsigned char)(x + w - 1), (unsigned char)(y + i), f[4], role);
    }
}

/* ------------------------------------------------------------------ save / restore under windows */

static unsigned char *save_rect(unsigned char x, unsigned char y, unsigned char w, unsigned char h)
{
    unsigned char *buf = (unsigned char *)malloc((unsigned)w * h * 2);
    unsigned char i, j;
    unsigned char *p = buf;
    if (buf == 0) {
        return 0;
    }
    for (j = 0; j < h; ++j) {
        for (i = 0; i < w; ++i) {
            raw_get((unsigned char)(x + i), (unsigned char)(y + j), p, p + 1);
            p += 2;
        }
    }
    return buf;
}

static void restore_rect(unsigned char *buf, unsigned char x, unsigned char y, unsigned char w, unsigned char h)
{
    unsigned char i, j;
    unsigned char *p = buf;
    if (buf == 0) {
        return;
    }
    for (j = 0; j < h; ++j) {
        for (i = 0; i < w; ++i) {
            raw_put((unsigned char)(x + i), (unsigned char)(y + j), p[0], p[1]);
            p += 2;
        }
    }
    free(buf);
}

static unsigned char shadow_w(const pw_win *win)
{
    return (unsigned char)((win->flags & PW_WF_SHADOW) && (unsigned char)(win->x + win->w) < pw_cols ? 1 : 0);
}

static unsigned char shadow_h(const pw_win *win)
{
    return (unsigned char)((win->flags & PW_WF_SHADOW) && (unsigned char)(win->y + win->h) < pw_rows ? 1 : 0);
}

/* ------------------------------------------------------------------ widgets: drawing */

static unsigned char is_top(const pw_widget *w)
{
    return (unsigned char)(w->win != 0 && w->win->shown && nstack > 0 && stack[nstack - 1] == w->win);
}

static unsigned char on_page(const pw_widget *w)
{
    return (unsigned char)(!(w->flags & PW_F_HIDDEN) && (w->page == PW_PAGE_ALL || w->win == 0 || w->page == w->win->page));
}

static unsigned char focusable(const pw_widget *w)
{
    switch (w->kind) {
    case PW_K_BUTTON: case PW_K_CHECK: case PW_K_RADIO: case PW_K_INPUT: case PW_K_SPIN:
    case PW_K_LIST: case PW_K_DROPDOWN: case PW_K_MENUBAR: case PW_K_SCROLLBAR: case PW_K_TABS:
        return (unsigned char)(!(w->flags & PW_F_DISABLED) && on_page(w));
    default:
        return 0;
    }
}

static unsigned char has_focus(const pw_widget *w)
{
    return (unsigned char)(w->win != 0 && w->win->focus < w->win->count && &w->win->widgets[w->win->focus] == w);
}

static unsigned char strlen8(const char *s)
{
    unsigned char n = 0;
    while (*s && n < 250) {
        ++n;
        ++s;
    }
    return n;
}

/* x position of menu bar title i */
static unsigned char menu_x(const pw_widget *w, unsigned char i)
{
    unsigned char x = (unsigned char)(w->x + 1), k;
    for (k = 0; k < i; ++k) {
        x = (unsigned char)(x + strlen8(w->items[k]) + 2);
    }
    return x;
}

static void draw_text_lines(const pw_widget *w, unsigned char role)
{
    const char *s = w->text ? w->text : "";
    unsigned char row = 0;
    do {
        pw_text(w->x, (unsigned char)(w->y + row), s, w->w, role);
        while (*s && *s != '\n') {
            ++s;
        }
        if (*s == '\n') {
            ++s;
        }
        ++row;
    } while (*s && row < w->h);
}

static void list_scrollbar(pw_widget *w)
{
    unsigned char i, thumb;
    unsigned char rows = w->h;
    if (w->nitems <= rows) {
        return;
    }
    thumb = (unsigned char)((unsigned)w->sel * (rows - 1) / (w->nitems - 1));
    for (i = 0; i < rows; ++i) {
        pw_put((unsigned char)(w->x + w->w - 1), (unsigned char)(w->y + i), (unsigned char)(i == thumb ? G_SPACE : G_SHADE),
               (unsigned char)(i == thumb ? PW_R_BARFILL : PW_R_BAR));
    }
}

static void draw_progress(pw_widget *w)
{
    unsigned char vert = (unsigned char)((w->flags & PW_F_VERT) != 0);
    unsigned char len = (unsigned char)(vert ? w->h : w->w), half, full, k;
    int max = w->max > 0 ? w->max : 100;
    long v = w->value < 0 ? 0 : (w->value > max ? max : w->value);
    half = (unsigned char)(v * len * 2 / max);
    full = (unsigned char)(half / 2);
    for (k = 0; k < len; ++k) {
        unsigned char sc = G_SHADE, r = PW_R_BAR;
        if (k < full) {
            sc = FILL_GLYPH;
            r = PW_R_BARFILL;
        } else if (k == full && (half & 1) && !vert) {
            sc = G_HALF;
            r = PW_R_BARFILL;
        }
        if (vert) {
            pw_put(w->x, (unsigned char)(w->y + w->h - 1 - k), sc, r);
        } else {
            pw_put((unsigned char)(w->x + k), w->y, sc, r);
        }
    }
}

static void draw_scrollbar(pw_widget *w)
{
    unsigned char vert = (unsigned char)((w->flags & PW_F_VERT) != 0);
    unsigned char len = (unsigned char)(vert ? w->h : w->w), thumb = 0, i;
    int span = w->max - w->min;
    if (span > 0 && len > 1) {
        thumb = (unsigned char)((long)(w->value - w->min) * (len - 1) / span);
    }
    for (i = 0; i < len; ++i) {
        unsigned char sc = (unsigned char)(i == thumb ? FILL_GLYPH : G_SHADE);
        unsigned char role = (unsigned char)(i == thumb ? PW_R_BARFILL : PW_R_BAR);
        if (vert) {
            pw_put(w->x, (unsigned char)(w->y + i), sc, role);
        } else {
            pw_put((unsigned char)(w->x + i), w->y, sc, role);
        }
    }
}

void pw_widget_draw(pw_widget *w)
{
    unsigned char focus, role, i;
    char num[8];
    if (!is_top(w) || !on_page(w)) {
        return;
    }
    focus = has_focus(w);
    switch (w->kind) {
    case PW_K_LABEL:
        draw_text_lines(w, (w->flags & PW_F_DISABLED) ? PW_R_DISABLED : PW_R_TEXT);
        break;
    case PW_K_BUTTON: {
        unsigned char len = strlen8(w->text ? w->text : ""), pad;
        role = (w->flags & PW_F_DISABLED) ? PW_R_DISABLED : (focus ? PW_R_FOCUS : PW_R_BUTTON);
        pw_fill(w->x, w->y, w->w, w->h, 0x20, role);
        pad = (unsigned char)(w->w > len ? (w->w - len) / 2 : 0);
        pw_text((unsigned char)(w->x + pad), (unsigned char)(w->y + w->h / 2), w->text, (unsigned char)(w->w - pad), role);
#ifdef __ATARI__
        if (focus && w->w > len + 1) {
            pw_put(w->x, (unsigned char)(w->y + w->h / 2), G_MORE, role);
            pw_put((unsigned char)(w->x + w->w - 1), (unsigned char)(w->y + w->h / 2), G_LESS, role);
        }
#endif
        break;
    }
    case PW_K_CHECK:
    case PW_K_RADIO:
        role = (w->flags & PW_F_DISABLED) ? PW_R_DISABLED : PW_R_TEXT;
        pw_fill(w->x, w->y, w->w, 1, 0x20, role);
        {
            unsigned char mr = focus ? PW_R_FOCUS : role;
            pw_put(w->x, w->y, (unsigned char)(w->kind == PW_K_CHECK ? G_CHECK_L : G_RADIO_L), mr);
            pw_put((unsigned char)(w->x + 1), w->y,
                   (unsigned char)((w->flags & PW_F_CHECKED) ? (w->kind == PW_K_CHECK ? G_CHECK_MARK : G_RADIO_MARK) : G_SPACE), mr);
            pw_put((unsigned char)(w->x + 2), w->y, (unsigned char)(w->kind == PW_K_CHECK ? G_CHECK_R : G_RADIO_R), mr);
        }
        pw_text((unsigned char)(w->x + 4), w->y, w->text, (unsigned char)(w->w > 4 ? w->w - 4 : 0), role);
        break;
    case PW_K_INPUT: {
        unsigned char len = w->buf ? strlen8(w->buf) : 0;
        role = (w->flags & PW_F_DISABLED) ? PW_R_DISABLED : PW_R_INPUT;
        if (w->b > w->a) {
            w->b = w->a;
        }
        if (w->a >= (unsigned char)(w->b + w->w)) {
            w->b = (unsigned char)(w->a - w->w + 1);
        }
        pw_text(w->x, w->y, (w->buf && w->b < len) ? w->buf + w->b : "", w->w, role);
        if (focus) {
            unsigned char cx = (unsigned char)(w->x + w->a - w->b);
            unsigned char ch = (unsigned char)((w->buf && w->a < len) ? pw_sc((unsigned char)w->buf[w->a]) : 0x20);
            if (cx < (unsigned char)(w->x + w->w)) {
                pw_put(cx, w->y, (unsigned char)(ch | 0x80), PW_R_FOCUS);
            }
        }
        break;
    }
    case PW_K_SPIN: {
        unsigned char len;
        role = (w->flags & PW_F_DISABLED) ? PW_R_DISABLED : (focus ? PW_R_FOCUS : PW_R_INPUT);
        itoa(w->value, num, 10);
        len = strlen8(num);
        pw_fill(w->x, w->y, w->w, 1, 0x20, role);
        pw_put(w->x, w->y, G_LESS, role);
        pw_put((unsigned char)(w->x + w->w - 1), w->y, G_MORE, role);
        pw_text((unsigned char)(w->x + (w->w > len ? (w->w - len) / 2 : 0)), w->y, num, len, role);
        break;
    }
    case PW_K_LIST: {
        unsigned char tw = (unsigned char)(w->nitems > w->h ? w->w - 1 : w->w);
        for (i = 0; i < w->h; ++i) {
            unsigned char idx = (unsigned char)(w->top + i);
            role = PW_R_INPUT;
            if (idx < w->nitems && idx == w->sel) {
                role = focus ? PW_R_FOCUS : PW_R_SELECT;
            }
            pw_text(w->x, (unsigned char)(w->y + i), idx < w->nitems ? w->items[idx] : "", tw, role);
        }
        list_scrollbar(w);
        break;
    }
    case PW_K_DROPDOWN:
        role = (w->flags & PW_F_DISABLED) ? PW_R_DISABLED : (focus ? PW_R_FOCUS : PW_R_INPUT);
        pw_text(w->x, w->y, w->nitems ? w->items[w->sel] : "", (unsigned char)(w->w - 1), role);
        pw_put((unsigned char)(w->x + w->w - 1), w->y, G_DOWN, role);
        break;
    case PW_K_MENUBAR:
        pw_fill(w->x, w->y, w->w, 1, 0x20, PW_R_MENU);
        for (i = 0; i < w->nitems; ++i) {
            unsigned char mx = menu_x(w, i);
            unsigned char len = strlen8(w->items[i]);
            if (focus && i == w->sel) {
                pw_fill((unsigned char)(mx - 1), w->y, (unsigned char)(len + 2), 1, 0x20, PW_R_MENUSEL);
                pw_text(mx, w->y, w->items[i], len, PW_R_MENUSEL);
            } else {
                pw_text(mx, w->y, w->items[i], len, PW_R_MENU);
            }
        }
        break;
    case PW_K_PROGRESS:
        draw_progress(w);
        break;
    case PW_K_SCROLLBAR:
        draw_scrollbar(w);
        break;
    case PW_K_TABS: {
        unsigned char x = w->x;
        pw_fill(w->x, w->y, w->w, 1, 0x20, PW_R_WINDOW);
        for (i = 0; i < w->nitems; ++i) {
            unsigned char len = strlen8(w->items[i]);
            role = (i == w->sel) ? (focus ? PW_R_FOCUS : PW_R_SELECT) : PW_R_BUTTON;
            pw_fill(x, w->y, (unsigned char)(len + 2), 1, 0x20, role);
            pw_text((unsigned char)(x + 1), w->y, w->items[i], len, role);
            x = (unsigned char)(x + len + 3);
        }
        break;
    }
    case PW_K_STATUS:
        pw_fill(w->x, w->y, w->w, 1, 0x20, PW_R_STATUS);
        pw_text((unsigned char)(w->x + 1), w->y, w->text, (unsigned char)(w->w > 1 ? w->w - 1 : 0), PW_R_STATUS);
        break;
    case PW_K_HRULE:
        pw_fill(w->x, w->y, w->w, 1, G_LINE_H, PW_R_FRAME);
        break;
    case PW_K_VRULE:
        pw_fill(w->x, w->y, 1, w->h, G_LINE_V, PW_R_FRAME);
        break;
    case PW_K_PANEL:
        pw_frame(w->x, w->y, w->w, w->h, w->a ? w->a : PW_FRAME_SINGLE, PW_R_FRAME);
        if (w->text && w->w > 4) {
            pw_put((unsigned char)(w->x + 1), w->y, 0x20, PW_R_FRAME);
            pw_text((unsigned char)(w->x + 2), w->y, w->text, (unsigned char)(w->w - 4), PW_R_TITLE);
        }
        break;
    default:
        break;
    }
}

/* ------------------------------------------------------------------ windows */

void pw_win_redraw(pw_win *win)
{
    unsigned char i, sw, sh;
    if (!win->shown) {
        return;
    }
    pw_fill(win->x, win->y, win->w, win->h, 0x20, win->role);
    if (win->frame != PW_FRAME_NONE) {
        pw_frame(win->x, win->y, win->w, win->h, win->frame, PW_R_FRAME);
        if (win->title && win->w > 6) {
            unsigned char len = strlen8(win->title);
            if (len > win->w - 6) {
                len = (unsigned char)(win->w - 6);
            }
            pw_put((unsigned char)(win->x + 2), win->y, 0x20, PW_R_TITLE);
            pw_text((unsigned char)(win->x + 3), win->y, win->title, len, PW_R_TITLE);
            pw_put((unsigned char)(win->x + 3 + len), win->y, 0x20, PW_R_TITLE);
        }
    }
    sw = shadow_w(win);
    sh = shadow_h(win);
    if (sw) {
        pw_fill((unsigned char)(win->x + win->w), (unsigned char)(win->y + 1), 1, (unsigned char)(win->h - 1 + sh), 0x20, PW_R_SHADOW);
    }
    if (sh) {
        pw_fill((unsigned char)(win->x + 1), (unsigned char)(win->y + win->h), (unsigned char)(win->w - 1), 1, 0x20, PW_R_SHADOW);
    }
    for (i = 0; i < win->count; ++i) {
        win->widgets[i].win = win;
    }
    for (i = 0; i < win->count; ++i) {
        pw_widget_draw(&win->widgets[i]);
    }
}

static void fix_focus(pw_win *win)
{
    unsigned char i;
    if (win->focus < win->count && focusable(&win->widgets[win->focus])) {
        return;
    }
    for (i = 0; i < win->count; ++i) {
        if (focusable(&win->widgets[i])) {
            win->focus = i;
            return;
        }
    }
    win->focus = 255;
}

pw_win *pw_top(void)
{
    return nstack ? stack[nstack - 1] : 0;
}

void pw_win_show(pw_win *win)
{
    unsigned char i;
    if (win->shown || nstack >= PW_MAXWIN) {
        return;
    }
    for (i = 0; i < win->count; ++i) {
        win->widgets[i].win = win;
    }
    if (win->flags & PW_WF_BASE) {
        win->save = 0;
    } else {
        win->save = save_rect(win->x, win->y, (unsigned char)(win->w + shadow_w(win)), (unsigned char)(win->h + shadow_h(win)));
    }
    stack[nstack++] = win;
    win->shown = 1;
    fix_focus(win);
    pw_win_redraw(win);
}

static void restore_win(pw_win *win)
{
    restore_rect(win->save, win->x, win->y, (unsigned char)(win->w + shadow_w(win)), (unsigned char)(win->h + shadow_h(win)));
    win->save = 0;
    win->shown = 0;
}

void pw_win_hide(pw_win *win)
{
    pw_win *above[PW_MAXWIN];
    unsigned char idx, n, i;
    if (!win->shown) {
        return;
    }
    for (idx = 0; idx < nstack && stack[idx] != win; ++idx) { }
    n = (unsigned char)(nstack - idx - 1);
    for (i = 0; i < n; ++i) {
        above[i] = stack[nstack - 1];
        restore_win(above[i]);
        --nstack;
    }
    restore_win(win);
    --nstack;
    for (i = n; i > 0; --i) {
        pw_win_show(above[i - 1]);
    }
}

void pw_win_raise(pw_win *win)
{
    if (win->shown && stack[nstack - 1] != win) {
        pw_win_hide(win);
        pw_win_show(win);
    }
}

/* ------------------------------------------------------------------ widget access */

void pw_set_text(pw_widget *w, const char *text)
{
    w->text = text;
    pw_widget_draw(w);
}

void pw_set_value(pw_widget *w, int value)
{
    if (w->kind == PW_K_SPIN || w->kind == PW_K_SCROLLBAR) {
        if (value < w->min) {
            value = w->min;
        } else if (value > w->max) {
            value = w->max;
        }
    }
    w->value = value;
    pw_widget_draw(w);
}

int pw_get_value(const pw_widget *w)
{
    return w->value;
}

void pw_set_checked(pw_widget *w, unsigned char checked)
{
    if (checked) {
        w->flags |= PW_F_CHECKED;
    } else {
        w->flags &= (unsigned char)~PW_F_CHECKED;
    }
    pw_widget_draw(w);
}

unsigned char pw_is_checked(const pw_widget *w)
{
    return (unsigned char)((w->flags & PW_F_CHECKED) != 0);
}

void pw_set_enabled(pw_widget *w, unsigned char enabled)
{
    if (enabled) {
        w->flags &= (unsigned char)~PW_F_DISABLED;
    } else {
        w->flags |= PW_F_DISABLED;
    }
    pw_widget_draw(w);
}

static void scroll_to_sel(pw_widget *w)
{
    if (w->sel < w->top) {
        w->top = w->sel;
    } else if (w->sel >= (unsigned char)(w->top + w->h)) {
        w->top = (unsigned char)(w->sel - w->h + 1);
    }
}

void pw_set_sel(pw_widget *w, unsigned char sel)
{
    if (w->nitems && sel >= w->nitems) {
        sel = (unsigned char)(w->nitems - 1);
    }
    w->sel = sel;
    if (w->kind == PW_K_LIST) {
        scroll_to_sel(w);
    }
    pw_widget_draw(w);
}

static void set_focus_index(pw_win *win, unsigned char idx)
{
    unsigned char old = win->focus;
    if (idx == old) {
        return;
    }
    win->focus = idx;
    if (old < win->count) {
        pw_widget_draw(&win->widgets[old]);
    }
    if (idx < win->count) {
        pw_widget_draw(&win->widgets[idx]);
    }
}

void pw_focus(pw_widget *w)
{
    if (w->win != 0 && focusable(w)) {
        set_focus_index(w->win, (unsigned char)(w - w->win->widgets));
    }
}

void pw_set_page(pw_win *win, unsigned char page)
{
    win->page = page;
    fix_focus(win);
    pw_win_redraw(win);
}

/* ------------------------------------------------------------------ input */

#ifdef PW_JOYSTICK
static unsigned char joyprev;
static unsigned char joy_key(void)
{
    unsigned char j = (unsigned char)(~(*(volatile unsigned char *)0xDC00) & 0x1F);
    unsigned char k = 0;
    if (j != joyprev) {
        joyprev = j;
        if (j & 1) k = PW_KEY_UP;
        else if (j & 2) k = PW_KEY_DOWN;
        else if (j & 4) k = PW_KEY_LEFT;
        else if (j & 8) k = PW_KEY_RIGHT;
        else if (j & 16) k = PW_KEY_RETURN;
    }
    return k;
}
#endif

#ifdef PW_MOUSE1351
/* 1351 proportional mouse in port 1: SID paddle registers give two 6-bit counters, left button on the fire line.
   Moving the mouse produces cursor keys; the left button produces RETURN. (Not verified on hardware.) */
static unsigned char mx_prev, my_prev, mbtn_prev;
static signed char mx_acc, my_acc;
static signed char mouse_delta(unsigned char cur, unsigned char prev)
{
    signed char d = (signed char)((((cur >> 1) - (prev >> 1)) & 0x3F));
    return (signed char)(d >= 32 ? d - 64 : d);
}
static unsigned char mouse_key(void)
{
    unsigned char mx, my, btn;
    *(volatile unsigned char *)0xDC00 = (unsigned char)((*(volatile unsigned char *)0xDC00 & 0x3F) | 0x40);
    mx = *(volatile unsigned char *)0xD419;
    my = *(volatile unsigned char *)0xD41A;
    btn = (unsigned char)(!(*(volatile unsigned char *)0xDC01 & 0x10));
    mx_acc = (signed char)(mx_acc + mouse_delta(mx, mx_prev));
    my_acc = (signed char)(my_acc - mouse_delta(my, my_prev));
    mx_prev = mx;
    my_prev = my;
    if (mx_acc >= 4) { mx_acc = 0; return PW_KEY_RIGHT; }
    if (mx_acc <= -4) { mx_acc = 0; return PW_KEY_LEFT; }
    if (my_acc >= 4) { my_acc = 0; return PW_KEY_DOWN; }
    if (my_acc <= -4) { my_acc = 0; return PW_KEY_UP; }
    if (btn && !mbtn_prev) { mbtn_prev = 1; return PW_KEY_RETURN; }
    if (!btn) { mbtn_prev = 0; }
    return 0;
}
#endif

#ifdef PW_KEYSCRIPT
/* Test hook: -DPW_KEYSCRIPT="133,17,13" feeds these keys first (used for unattended emulator screenshots). */
static const unsigned char keyscript[] = { PW_KEYSCRIPT, 0 };
static unsigned char keyscript_pos;
#endif

#ifndef PW_CBM
/* Translates the machine's keys to the PW_KEY_ codes (which are the Commodore ones); 0 when nothing is waiting. */
static unsigned char read_key(void)
{
#ifdef __ATARI__
    unsigned char k;
    if (!kbhit()) {
        return 0;
    }
    k = (unsigned char)cgetc();
    switch (k) {
    case CH_CURS_UP: return PW_KEY_UP;
    case CH_CURS_DOWN: return PW_KEY_DOWN;
    case CH_CURS_LEFT: return PW_KEY_LEFT;
    case CH_CURS_RIGHT: return PW_KEY_RIGHT;
    case CH_ENTER: return PW_KEY_RETURN;
    case CH_DEL: return PW_KEY_DEL;
    case CH_ESC: return PW_KEY_F1;              /* ESC opens the menu and closes popups */
    case 0x7F: return PW_KEY_F3;                /* TAB: the next widget */
    default: return k;
    }
#else
    int k = term_poll();
    switch (k) {
    case 0: return 0;
    case K_UP: return PW_KEY_UP;
    case K_DOWN: return PW_KEY_DOWN;
    case K_LEFT: return PW_KEY_LEFT;
    case K_RIGHT: return PW_KEY_RIGHT;
    case K_ENTER: return PW_KEY_RETURN;
    case K_BS: return PW_KEY_DEL;
    case K_ESC: return PW_KEY_F1;               /* BREAK opens the menu and closes popups */
    default: return (unsigned char)k;
    }
#endif
}
#endif

unsigned char pw_getkey(void)
{
    for (;;) {
        unsigned char k = 0;
#ifdef PW_KEYSCRIPT
        if (keyscript[keyscript_pos]) {
            return keyscript[keyscript_pos++];
        }
#endif
#ifdef PW_CBM
        if (kbhit()) {
            return (unsigned char)cgetc();
        }
#else
        k = read_key();
        if (k) {
            return k;
        }
#endif
#ifdef PW_JOYSTICK
        k = joy_key();
#endif
#ifdef PW_MOUSE1351
        if (!k) {
            k = mouse_key();
        }
#endif
        if (k) {
            return k;
        }
        if (pw_idle) {
            pw_idle();
        }
    }
}

/* ------------------------------------------------------------------ popups, menus, dialogs */

#define POP_CANCEL 255
#define POP_LEFT 254
#define POP_RIGHT 253

static unsigned char popup_ex(unsigned char x, unsigned char y, unsigned char w, const char *const *items,
                              unsigned char count, unsigned char sel, unsigned char lr)
{
    unsigned char i, rows, top = 0, key, result = POP_CANCEL, len, redraw = 1;
    unsigned char *save;
    if (count == 0) {
        return POP_CANCEL;
    }
    if (w == 0) {
        for (i = 0; i < count; ++i) {
            len = strlen8(items[i]);
            if (len > w) {
                w = len;
            }
        }
        w = (unsigned char)(w + 2);
    }
    rows = count;
    if (rows > pw_rows - y - 3) {
        rows = (unsigned char)(pw_rows - y - 3);
    }
    if ((unsigned)x + w + 3 > pw_cols) {
        x = (unsigned char)(pw_cols - w - 3);
    }
    save = save_rect(x, y, (unsigned char)(w + 3), (unsigned char)(rows + 3));
    pw_frame(x, y, (unsigned char)(w + 2), (unsigned char)(rows + 2), PW_FRAME_SINGLE, PW_R_MENU);
    pw_fill((unsigned char)(x + w + 2), (unsigned char)(y + 1), 1, (unsigned char)(rows + 2), 0x20, PW_R_SHADOW);
    pw_fill((unsigned char)(x + 1), (unsigned char)(y + rows + 2), (unsigned char)(w + 1), 1, 0x20, PW_R_SHADOW);
    for (;;) {
        if (redraw) {
            if (sel < top) {
                top = sel;
            } else if (sel >= (unsigned char)(top + rows)) {
                top = (unsigned char)(sel - rows + 1);
            }
            for (i = 0; i < rows; ++i) {
                unsigned char idx = (unsigned char)(top + i);
                pw_fill((unsigned char)(x + 1), (unsigned char)(y + 1 + i), w, 1, 0x20, idx == sel ? PW_R_MENUSEL : PW_R_MENU);
                pw_text((unsigned char)(x + 2), (unsigned char)(y + 1 + i), items[idx], (unsigned char)(w - 1),
                        idx == sel ? PW_R_MENUSEL : PW_R_MENU);
            }
            redraw = 0;
        }
        key = pw_getkey();
        if (key == PW_KEY_DOWN && sel + 1 < count) {
            ++sel;
            redraw = 1;
        } else if (key == PW_KEY_UP && sel > 0) {
            --sel;
            redraw = 1;
        } else if (key == PW_KEY_RETURN || key == ' ') {
            result = sel;
            break;
        } else if (key == PW_KEY_STOP || key == PW_KEY_F1 || key == 27) {
            break;
        } else if (lr && key == PW_KEY_LEFT) {
            result = POP_LEFT;
            break;
        } else if (lr && key == PW_KEY_RIGHT) {
            result = POP_RIGHT;
            break;
        }
    }
    restore_rect(save, x, y, (unsigned char)(w + 3), (unsigned char)(rows + 3));
    return result;
}

unsigned char pw_popup(unsigned char x, unsigned char y, unsigned char w, const char *const *items, unsigned char count, unsigned char sel)
{
    return popup_ex(x, y, w, items, count, sel, 0);
}

static void run_menubar(pw_widget *w)
{
    const pw_menu *menus = (const pw_menu *)w->menus;
    unsigned char r;
    if (menus == 0 || w->nitems == 0) {
        return;
    }
    for (;;) {
        pw_widget_draw(w);
        r = popup_ex((unsigned char)(menu_x(w, w->sel) - 1), (unsigned char)(w->y + 1), 0, menus[w->sel].items,
                     menus[w->sel].count, 0, 1);
        if (r == POP_LEFT) {
            w->sel = (unsigned char)(w->sel == 0 ? w->nitems - 1 : w->sel - 1);
        } else if (r == POP_RIGHT) {
            w->sel = (unsigned char)(w->sel + 1 >= w->nitems ? 0 : w->sel + 1);
        } else {
            if (r != POP_CANCEL) {
                pw_menu_index = w->sel;
                pw_item_index = r;
                if (w->on) {
                    w->on();
                }
            }
            break;
        }
    }
    pw_widget_draw(w);
}

static void box_lines(const char *msg, unsigned char *lines, unsigned char *width)
{
    unsigned char cur = 0;
    *lines = 1;
    *width = 0;
    for (; *msg; ++msg) {
        if (*msg == '\n') {
            ++*lines;
            cur = 0;
        } else {
            ++cur;
            if (cur > *width) {
                *width = cur;
            }
        }
    }
}

static unsigned char dialog(const char *title, const char *msg, const char *b1, const char *b2)
{
    unsigned char lines, width, tw, w, h, x, y, i, row, sel = 0, key, nb = b2 ? 2 : 1, l1, l2 = 0, bw;
    const char *s;
    unsigned char *save;
    box_lines(msg, &lines, &width);
    tw = (unsigned char)(strlen8(title) + 6);
    l1 = strlen8(b1);
    if (b2) {
        l2 = strlen8(b2);
    }
    bw = (unsigned char)(l1 + l2 + 4 + (b2 ? 3 : 0));
    w = width;
    if (tw > w) w = tw;
    if (bw > w) w = bw;
    w = (unsigned char)(w + 4);
    if (w > pw_cols) w = pw_cols;
    h = (unsigned char)(lines + 5);
    x = (unsigned char)((pw_cols - w) / 2);
    y = (unsigned char)((pw_rows - h) / 2);
    save = save_rect(x, y, (unsigned char)(w + 1), (unsigned char)(h + 1));
    pw_fill(x, y, w, h, 0x20, PW_R_WINDOW);
    pw_frame(x, y, w, h, PW_FRAME_SINGLE, PW_R_FRAME);
    pw_fill((unsigned char)(x + w), (unsigned char)(y + 1), 1, h, 0x20, PW_R_SHADOW);
    pw_fill((unsigned char)(x + 1), (unsigned char)(y + h), (unsigned char)(w - 1), 1, 0x20, PW_R_SHADOW);
    pw_text((unsigned char)(x + 2), y, title, (unsigned char)(w - 4), PW_R_TITLE);
    s = msg;
    for (row = 0; row < lines; ++row) {
        pw_text((unsigned char)(x + 2), (unsigned char)(y + 2 + row), s, (unsigned char)(w - 4), PW_R_TEXT);
        while (*s && *s != '\n') ++s;
        if (*s == '\n') ++s;
    }
    for (;;) {
        unsigned char bx = (unsigned char)(x + (w - bw) / 2);
        for (i = 0; i < nb; ++i) {
            unsigned char len = (i == 0) ? l1 : l2;
            unsigned char role = (i == sel) ? PW_R_FOCUS : PW_R_BUTTON;
            pw_fill(bx, (unsigned char)(y + h - 2), (unsigned char)(len + 4), 1, 0x20, role);
            pw_text((unsigned char)(bx + 2), (unsigned char)(y + h - 2), i == 0 ? b1 : b2, len, role);
            bx = (unsigned char)(bx + len + 7);
        }
        key = pw_getkey();
        if (key == PW_KEY_LEFT || key == PW_KEY_UP) {
            sel = (unsigned char)(sel > 0 ? sel - 1 : 0);
        } else if (key == PW_KEY_RIGHT || key == PW_KEY_DOWN) {
            sel = (unsigned char)(sel + 1 < nb ? sel + 1 : sel);
        } else if (key == PW_KEY_RETURN || key == ' ') {
            break;
        } else if ((key == PW_KEY_STOP || key == PW_KEY_F1) && b2) {
            sel = 1;
            break;
        } else if (b2 && (key == 'y' || key == 'Y' || key == 0xD9)) {
            sel = 0;
            break;
        } else if (b2 && (key == 'n' || key == 'N' || key == 0xCE)) {
            sel = 1;
            break;
        }
    }
    restore_rect(save, x, y, (unsigned char)(w + 1), (unsigned char)(h + 1));
    return sel;
}

void pw_msgbox(const char *title, const char *message)
{
    dialog(title, message, "OK", 0);
}

unsigned char pw_confirm(const char *title, const char *message)
{
    return (unsigned char)(dialog(title, message, "Yes", "No") == 0);
}

/* ------------------------------------------------------------------ events */

void pw_quit(void)
{
    quitflag = 1;
}

static void fire(pw_widget *w)
{
    if (w->on) {
        w->on();
    }
}

static void radio_select(pw_widget *w)
{
    unsigned char i;
    pw_win *win = w->win;
    for (i = 0; i < win->count; ++i) {
        pw_widget *o = &win->widgets[i];
        if (o->kind == PW_K_RADIO && o->b == w->b && (o->flags & PW_F_CHECKED) && o != w) {
            o->flags &= (unsigned char)~PW_F_CHECKED;
            pw_widget_draw(o);
        }
    }
    w->flags |= PW_F_CHECKED;
    pw_widget_draw(w);
}

static unsigned char is_text_key(unsigned char key)
{
    return (unsigned char)((key >= 32 && key < 127) || (key >= 0xC1 && key <= 0xDA));
}

/* returns 1 when the widget consumed the key */
static unsigned char widget_key(pw_widget *w, unsigned char key)
{
    unsigned char len;
    switch (w->kind) {
    case PW_K_BUTTON:
        if (key == PW_KEY_RETURN || key == ' ') {
            fire(w);
            return 1;
        }
        return 0;
    case PW_K_CHECK:
        if (key == PW_KEY_RETURN || key == ' ') {
            pw_set_checked(w, (unsigned char)!pw_is_checked(w));
            fire(w);
            return 1;
        }
        return 0;
    case PW_K_RADIO:
        if (key == PW_KEY_RETURN || key == ' ') {
            radio_select(w);
            fire(w);
            return 1;
        }
        return 0;
    case PW_K_INPUT:
        if (w->buf == 0) {
            return 0;
        }
        len = strlen8(w->buf);
        if (key == PW_KEY_LEFT) {
            if (w->a > 0) --w->a;
        } else if (key == PW_KEY_RIGHT) {
            if (w->a < len) ++w->a;
        } else if (key == PW_KEY_DEL) {
            if (w->a > 0) {
                memmove(w->buf + w->a - 1, w->buf + w->a, (unsigned)(len - w->a + 1));
                --w->a;
            }
        } else if (key == PW_KEY_RETURN) {
            fire(w);
            return 1;
        } else if (is_text_key(key)) {
            if (len < w->maxlen) {
                memmove(w->buf + w->a + 1, w->buf + w->a, (unsigned)(len - w->a + 1));
                w->buf[w->a++] = (char)key;
            }
        } else {
            return 0;
        }
        pw_widget_draw(w);
        return 1;
    case PW_K_SPIN:
        if (key == PW_KEY_RIGHT || key == PW_KEY_LEFT) {
            int step = w->a ? w->a : 1;
            int v = (key == PW_KEY_RIGHT) ? w->value + step : w->value - step;
            if (v > w->max) v = w->max;
            if (v < w->min) v = w->min;
            if (v != w->value) {
                w->value = v;
                pw_widget_draw(w);
                fire(w);
            }
            return 1;
        }
        return 0;
    case PW_K_LIST:
        if (key == PW_KEY_DOWN && w->sel + 1 < w->nitems) {
            ++w->sel;
        } else if (key == PW_KEY_UP && w->sel > 0) {
            --w->sel;
        } else if (key == PW_KEY_RETURN || key == ' ') {
            fire(w);
            return 1;
        } else {
            return 0;
        }
        scroll_to_sel(w);
        pw_widget_draw(w);
        return 1;
    case PW_K_DROPDOWN:
        if (key == PW_KEY_RETURN || key == ' ') {
            unsigned char r = popup_ex(w->x, (unsigned char)(w->y + 1), (unsigned char)(w->w > 2 ? w->w - 2 : 0), w->items, w->nitems, w->sel, 0);
            if (r != POP_CANCEL && r != w->sel) {
                w->sel = r;
                pw_widget_draw(w);
                fire(w);
            } else {
                pw_widget_draw(w);
            }
            return 1;
        }
        return 0;
    case PW_K_MENUBAR:
        if (key == PW_KEY_RETURN || key == ' ' || key == PW_KEY_DOWN) {
            run_menubar(w);
            return 1;
        }
        if (key == PW_KEY_LEFT && w->sel > 0) {
            --w->sel;
            pw_widget_draw(w);
            return 1;
        }
        if (key == PW_KEY_RIGHT && w->sel + 1 < w->nitems) {
            ++w->sel;
            pw_widget_draw(w);
            return 1;
        }
        return 0;
    case PW_K_SCROLLBAR: {
        unsigned char vert = (unsigned char)((w->flags & PW_F_VERT) != 0);
        unsigned char dec = (unsigned char)(vert ? PW_KEY_UP : PW_KEY_LEFT), inc = (unsigned char)(vert ? PW_KEY_DOWN : PW_KEY_RIGHT);
        if (key == dec && w->value > w->min) {
            --w->value;
        } else if (key == inc && w->value < w->max) {
            ++w->value;
        } else {
            return (unsigned char)(key == dec || key == inc);
        }
        pw_widget_draw(w);
        fire(w);
        return 1;
    }
    case PW_K_TABS:
        if (key == PW_KEY_LEFT && w->sel > 0) {
            --w->sel;
        } else if (key == PW_KEY_RIGHT && w->sel + 1 < w->nitems) {
            ++w->sel;
        } else {
            return (unsigned char)(key == PW_KEY_LEFT || key == PW_KEY_RIGHT);
        }
        pw_set_page(w->win, w->sel);
        fire(w);
        return 1;
    default:
        return 0;
    }
}

static void focus_move(pw_win *win, signed char dir)
{
    unsigned char n = win->count, i, idx = win->focus;
    if (n == 0 || idx >= n) {
        return;
    }
    for (i = 0; i < n; ++i) {
        idx = (unsigned char)(dir > 0 ? (idx + 1 >= n ? 0 : idx + 1) : (idx == 0 ? n - 1 : idx - 1));
        if (focusable(&win->widgets[idx])) {
            set_focus_index(win, idx);
            return;
        }
    }
}

void pw_dispatch_key(unsigned char key)
{
    pw_win *win = pw_top();
    unsigned char i, w;
    if (win == 0) {
        return;
    }
    if (key == PW_KEY_F1) {
        /* the menu bar of the top window, or of the nearest window below it (usually the desktop) */
        for (w = nstack; w > 0; --w) {
            pw_win *candidate = stack[w - 1];
            for (i = 0; i < candidate->count; ++i) {
                if (candidate->widgets[i].kind == PW_K_MENUBAR && !(candidate->widgets[i].flags & PW_F_DISABLED)) {
                    run_menubar(&candidate->widgets[i]);
                    return;
                }
            }
        }
    }
    if (win->focus < win->count && widget_key(&win->widgets[win->focus], key)) {
        return;
    }
    if (key == PW_KEY_DOWN || key == PW_KEY_RIGHT || key == PW_KEY_F3) {
        focus_move(win, 1);
    } else if (key == PW_KEY_UP || key == PW_KEY_LEFT || key == PW_KEY_F5) {
        focus_move(win, -1);
    }
}

void pw_run(void)
{
    quitflag = 0;
    while (!quitflag) {
        pw_dispatch_key(pw_getkey());
    }
}
