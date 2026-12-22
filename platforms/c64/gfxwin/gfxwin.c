/* gfxwin runtime: drawing, widgets, windows and the event loop. See gfxwin.h. Original work for ClassicStudio (MIT). */
#include <conio.h>
#include <string.h>
#include <time.h>
#include "gfxwin.h"
#include "gfxwin_font.h"
#include "gfxwin_icons.h"

#define STACK_MAX 8
#define TITLE_H 16
#define PK_CANCEL 255
#define PK_CLICKOUT 252
#define PK_RIGHT 253
#define PK_LEFT 254

unsigned gw_screen_w = GW_SCREEN_W, gw_screen_h = GW_SCREEN_H;
unsigned char gw_theme[GW_R_COUNT];
void (*gw_idle)(void);
unsigned char gw_menu_index, gw_item_index;
unsigned gw_click_x, gw_click_y;

static unsigned cx0, cy0, cx1, cy1;                 /* clip rectangle (right/bottom exclusive) */
static unsigned char gfirst[95], gwidth[95];        /* trimmed glyph columns */
static gw_win *stack[STACK_MAX];
static unsigned char nstack, quit_flag;
static unsigned px, py;                             /* pointer position */
static unsigned char open_menu = 255;               /* menu title shown active in a menu bar */

/* ------------------------------------------------------------------ clipped primitives */
void gw_clip(unsigned x, unsigned y, unsigned w, unsigned h)
{
    cx0 = x;
    cy0 = y;
    cx1 = x + w > gw_screen_w ? gw_screen_w : x + w;
    cy1 = y + h > gw_screen_h ? gw_screen_h : y + h;
}

void gw_unclip(void)
{
    cx0 = 0;
    cy0 = 0;
    cx1 = gw_screen_w;
    cy1 = gw_screen_h;
}

static void span(unsigned x, unsigned y, unsigned w, unsigned char pat, unsigned char xr)
{
    unsigned x1 = x + w;
    if (y < cy0 || y >= cy1 || w == 0) return;
    if (x < cx0) x = cx0;
    if (x1 > cx1) x1 = cx1;
    if (x >= x1) return;
    gwb_span(x, y, x1 - x, pat, xr);
}

static void fill(unsigned x, unsigned y, unsigned w, unsigned h, unsigned char even, unsigned char odd)
{
    unsigned r;
    for (r = 0; r < h; ++r) span(x, y + r, w, (r & 1) ? odd : even, 0);
}

static void paper(unsigned x, unsigned y, unsigned w, unsigned h) { fill(x, y, w, h, 0, 0); }
static void ink(unsigned x, unsigned y, unsigned w, unsigned h) { fill(x, y, w, h, 0xFF, 0xFF); }

static void invert(unsigned x, unsigned y, unsigned w, unsigned h)
{
    unsigned r;
    for (r = 0; r < h; ++r) span(x, y + r, w, 0xFF, 1);
}

static void rect(unsigned x, unsigned y, unsigned w, unsigned h)
{
    span(x, y, w, 0xFF, 0);
    span(x, y + h - 1, w, 0xFF, 0);
    ink(x, y, 1, h);
    ink(x + w - 1, y, 1, h);
}

static void rrect(unsigned x, unsigned y, unsigned w, unsigned h)     /* rounded corners */
{
    span(x + 1, y, w - 2, 0xFF, 0);
    span(x + 1, y + h - 1, w - 2, 0xFF, 0);
    ink(x, y + 1, 1, h - 2);
    ink(x + w - 1, y + 1, 1, h - 2);
}

static void bits(unsigned x, unsigned y, unsigned char b, unsigned char n, unsigned char inv)
{
    unsigned char d;
    if (y < cy0 || y >= cy1 || x >= cx1 || x + n <= cx0) return;
    if (x < cx0)
    {
        d = (unsigned char)(cx0 - x);
        b = (unsigned char)(b << d);
        n -= d;
        x = cx0;
    }
    if (x + n > cx1) n = (unsigned char)(cx1 - x);
    if (n) gwb_bits(x, y, b, n, inv);
}

static void bits9(unsigned x, unsigned y, unsigned row9)      /* 9 pixels, leftmost = bit 8 */
{
    bits(x, y, (unsigned char)(row9 >> 1), 8, 0);
    bits(x + 8, y, (unsigned char)((row9 & 1) << 7), 1, 0);
}

static void role(unsigned x, unsigned y, unsigned w, unsigned h, unsigned char r)
{
    unsigned x1 = x + w, y1 = y + h;
    if (x < cx0) x = cx0 & ~7u;
    if (y < cy0) y = cy0 & ~7u;
    if (x1 > cx1) x1 = cx1;
    if (y1 > cy1) y1 = cy1;
    if (x < x1 && y < y1) gwb_attr(x, y, x1 - x, y1 - y, gw_theme[r]);
}

/* ------------------------------------------------------------------ text */
static void build_font(void)
{
    unsigned char g, c, first, last;
    for (g = 0; g < 95; ++g)
    {
        first = 5;
        last = 0;
        for (c = 0; c < 5; ++c)
        {
            if (gw_font[g][c])
            {
                if (first == 5) first = c;
                last = c;
            }
        }
        if (first == 5)
        {
            gfirst[g] = 0;
            gwidth[g] = 3;      /* space */
        }
        else
        {
            gfirst[g] = first;
            gwidth[g] = (unsigned char)(last - first + 1);
        }
    }
}

/* cc65 stores string literals as PETSCII (unshifted letters 65..90 are lower case, 193..218 upper case); the keyboard
   delivers the same codes, so every string in the toolkit is in that encoding and is mapped to the ASCII font here. */
static unsigned char glyph_of(unsigned char ch)
{
    if (ch >= 65 && ch <= 90) ch += 32;
    else if (ch >= 193 && ch <= 218) ch -= 128;
    return (ch < GW_FONT_FIRST || ch > GW_FONT_LAST) ? '?' - GW_FONT_FIRST : ch - GW_FONT_FIRST;
}

unsigned gw_text_width(const char *s)
{
    unsigned w = 0;
    if (!*s) return 0;
    for (; *s; ++s) w += gwidth[glyph_of((unsigned char)*s)] + 1;
    return w - 1;
}

/* Draws text opaque at (x, y) (7 rows high); characters that would pass maxw are dropped. inv = paper on ink. */
static void text(unsigned x, unsigned y, const char *s, unsigned maxw, unsigned char inv, unsigned char dim)
{
    unsigned x0 = x;
    unsigned char g, w, f, r, c, b, m;
    for (; *s; ++s)
    {
        g = glyph_of((unsigned char)*s);
        w = gwidth[g];
        if (x - x0 + w > maxw) break;
        f = gfirst[g];
        for (r = 0; r < GW_FONT_ROWS; ++r)
        {
            b = 0;
            for (c = 0; c < w; ++c)
            {
                if ((gw_font[g][f + c] >> r) & 1) b |= (unsigned char)(0x80 >> c);
            }
            if (dim)
            {
                m = (r & 1) ? 0x55 : 0xAA;
                b &= m;
            }
            bits(x, y + r, b, (unsigned char)(w + 1), inv);
        }
        x += w + 1;
    }
}

static void text_centered(unsigned x, unsigned y, unsigned w, const char *s, unsigned char inv, unsigned char dim)
{
    unsigned tw = gw_text_width(s);
    text(tw >= w ? x : x + ((w - tw) >> 1), y, s, w, inv, dim);
}

/* ------------------------------------------------------------------ widgets */
static unsigned char focusable(const gw_widget *w)
{
    switch (w->kind)
    {
    case GW_K_BUTTON: case GW_K_CHECK: case GW_K_RADIO: case GW_K_INPUT:
    case GW_K_LIST: case GW_K_DROPDOWN: case GW_K_SLIDER: case GW_K_ICON:
        return !(w->flags & (GW_F_DISABLED | GW_F_HIDDEN));
    }
    return 0;
}

static unsigned char list_rows(const gw_widget *w) { return (unsigned char)((w->h - 4) >> 3); }

static void check_mark(unsigned x, unsigned y, unsigned char on, unsigned char round)
{
    static const unsigned ring[9] = {0x07C, 0x082, 0x101, 0x101, 0x101, 0x101, 0x101, 0x082, 0x07C};
    unsigned char r;
    unsigned v;
    for (r = 0; r < 9; ++r)
    {
        if (round) v = ring[r];
        else v = (r == 0 || r == 8) ? 0x1FF : 0x101;
        if (on)
        {
            if (round) { if (r >= 3 && r <= 5) v |= 0x038; }
            else if (r >= 2 && r <= 6) v |= (1u << (8 - r)) | (1u << r);
        }
        bits9(x, y + r, v);
    }
}

static void scroll_thumb(const gw_widget *w, unsigned char rows)
{
    unsigned th = w->h - 8, tp, tl;
    if (w->nitems <= rows) return;
    ink(w->x + w->w - 6, w->y + 2, 1, w->h - 4);
    tl = (unsigned)((unsigned long)th * rows / w->nitems);
    if (tl < 4) tl = 4;
    tp = (unsigned)((unsigned long)(th - tl) * w->top / (w->nitems - rows));
    ink(w->x + w->w - 5, w->y + 4 + tp, 3, tl);
}

static void widget_draw(gw_widget *w, unsigned char focused)
{
    unsigned x = w->x, y = w->y, ww = w->w, hh = w->h, ty = y + ((hh - 7) >> 1), tw, k;
    unsigned char dim = (w->flags & GW_F_DISABLED) != 0, i, rows;
    unsigned long span_value;
    const char *s;
    if (w->flags & GW_F_HIDDEN) return;
    switch (w->kind)
    {
    case GW_K_LABEL:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        text(x, ty, w->text, ww, 0, dim);
        break;
    case GW_K_BUTTON:
        role(x, y, ww, hh, GW_R_BUTTON);
        paper(x, y, ww, hh);
        rrect(x, y, ww, hh);
        if (focused) rrect(x + 1, y + 1, ww - 2, hh - 2);
        text_centered(x + 3, ty, ww - 6, w->text, 0, dim);
        break;
    case GW_K_CHECK:
    case GW_K_RADIO:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        check_mark(x, y + ((hh - 9) >> 1), (w->flags & GW_F_CHECKED) != 0, w->kind == GW_K_RADIO);
        tw = gw_text_width(w->text);
        if (focused)
        {
            ink(x + 12, ty - 1, tw + 4, 9);
            text(x + 14, ty, w->text, ww - 14, 1, 0);
        }
        else text(x + 14, ty, w->text, ww - 14, 0, dim);
        break;
    case GW_K_INPUT:
        role(x, y, ww, hh, GW_R_INPUT);
        paper(x, y, ww, hh);
        rect(x, y, ww, hh);
        if (focused) rect(x + 1, y + 1, ww - 2, hh - 2);
        s = w->buf;
        while (*s && gw_text_width(s) > ww - 12) ++s;     /* show the tail when the text is longer than the field */
        text(x + 4, ty, s, ww - 8, 0, dim);
        if (focused) ink(x + 5 + gw_text_width(s), ty, 1, 7);
        break;
    case GW_K_LIST:
        role(x, y, ww, hh, GW_R_INPUT);
        paper(x, y, ww, hh);
        rect(x, y, ww, hh);
        if (focused) rect(x + 1, y + 1, ww - 2, hh - 2);
        rows = list_rows(w);
        for (i = 0; i < rows && (unsigned char)(w->top + i) < w->nitems; ++i)
        {
            k = y + 2 + (unsigned)i * 8;
            if ((unsigned char)(w->top + i) == w->sel)
            {
                ink(x + 2, k, ww - 4 - (w->nitems > rows ? 6 : 0), 8);
                text(x + 4, k, w->items[w->top + i], ww - 10 - (w->nitems > rows ? 6 : 0), 1, 0);
            }
            else text(x + 4, k, w->items[w->top + i], ww - 10 - (w->nitems > rows ? 6 : 0), 0, dim);
        }
        scroll_thumb(w, rows);
        break;
    case GW_K_DROPDOWN:
        role(x, y, ww, hh, GW_R_INPUT);
        paper(x, y, ww, hh);
        rect(x, y, ww, hh);
        if (focused) rect(x + 1, y + 1, ww - 2, hh - 2);
        ink(x + ww - 14, y, 1, hh);
        for (i = 0; i < 4; ++i) span(x + ww - 11 + i, y + (hh >> 1) - 1 + i, 7 - 2 * i, 0xFF, 0);
        if (w->nitems) text(x + 4, ty, w->items[w->sel], ww - 20, 0, dim);
        break;
    case GW_K_SLIDER:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        ink(x + 4, y + (hh >> 1) - 1, ww - 8, 2);
        span_value = (unsigned long)(unsigned)(w->value - w->min) * (ww - 8 - 7);
        k = w->max > w->min ? (unsigned)(span_value / (unsigned)(w->max - w->min)) : 0;
        paper(x + 4 + k, y + 2, 7, hh - 4);
        rect(x + 4 + k, y + 2, 7, hh - 4);
        if (focused) ink(x + 5 + k, y + 3, 5, hh - 6);
        break;
    case GW_K_PROGRESS:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        rect(x, y, ww, hh);
        if (w->max > 0 && w->value > 0)
        {
            span_value = (unsigned long)(ww - 4) * (unsigned)w->value / (unsigned)w->max;
            ink(x + 2, y + 2, (unsigned)span_value, hh - 4);
        }
        break;
    case GW_K_MENUBAR:
    {
        const char *const *t = w->items;
        role(x, y, ww, hh, GW_R_MENU);
        paper(x, y, ww, hh);
        span(x, y + hh - 1, ww, 0xFF, 0);
        k = x + 4;
        for (i = 0; i < w->nitems; ++i)
        {
            tw = gw_text_width(t[i]);
            if (i == open_menu)
            {
                ink(k, y, tw + 12, hh - 1);
                text(k + 6, ty, t[i], tw, 1, 0);
            }
            else text(k + 6, ty, t[i], tw, 0, 0);
            k += tw + 12;
        }
        break;
    }
    case GW_K_STATUS:
        role(x, y, ww, hh, GW_R_STATUS);
        paper(x, y, ww, hh);
        span(x, y, ww, 0xFF, 0);
        text(x + 4, y + ((hh - 7) >> 1) + 1, w->text, ww - 8, 0, 0);
        break;
    case GW_K_HRULE:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        span(x, y + (hh >> 1), ww, 0xFF, 0);
        break;
    case GW_K_PANEL:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        rect(x, y + 3, ww, hh - 3);
        tw = gw_text_width(w->text);
        if (tw)
        {
            paper(x + 6, y, tw + 6, 8);
            text(x + 9, y, w->text, ww - 12, 0, 0);
        }
        break;
    case GW_K_ICON:
        role(x, y, ww, hh, GW_R_WINDOW);
        paper(x, y, ww, hh);
        k = x + ((ww - 16) >> 1);
        for (i = 0; i < 16; ++i)
        {
            unsigned v = 0, c;
            s = gw_icon_art[w->a < GW_ICON_COUNT ? w->a : 0][i];
            for (c = 0; c < 16; ++c) if (s[c] == 'X') v |= 0x8000u >> c;
            bits(k, y + 2 + i, (unsigned char)(v >> 8), 8, 0);
            bits(k + 8, y + 2 + i, (unsigned char)v, 8, 0);
        }
        tw = gw_text_width(w->text);
        if (focused)
        {
            ink(x + ((ww - tw) >> 1) - 2, y + hh - 9, tw + 4, 9);
            text_centered(x, y + hh - 8, ww, w->text, 1, 0);
        }
        else text_centered(x, y + hh - 8, ww, w->text, 0, dim);
        break;
    }
}

/* ------------------------------------------------------------------ windows */
static unsigned char intersects(unsigned x, unsigned y, unsigned w, unsigned h)
{
    return x < cx1 && x + w > cx0 && y < cy1 && y + h > cy0;
}

static void win_draw(gw_win *win)
{
    unsigned char i, istop = nstack && stack[nstack - 1] == win;
    gw_widget *w;
    if (win->flags & GW_WF_BASE)
    {
        role(0, 0, gw_screen_w, gw_screen_h, GW_R_DESKTOP);
        fill(0, 0, gw_screen_w, gw_screen_h, 0xAA, 0x55);
    }
    else
    {
        role(win->x, win->y, win->w, win->h, GW_R_WINDOW);
        paper(win->x, win->y, win->w, win->h);
        role(win->x, win->y, win->w, TITLE_H, GW_R_TITLE);
        ink(win->x, win->y, win->w, TITLE_H);
        rect(win->x, win->y, win->w, win->h);
        if (win->flags & GW_WF_SHADOW)
        {
            ink(win->x + win->w - 2, win->y, 1, win->h);
            span(win->x, win->y + win->h - 2, win->w, 0xFF, 0);
        }
        text_centered(win->x + 2, win->y + 4, win->w - 4, win->title ? win->title : "", 1, 0);
    }
    for (i = 0; i < win->count; ++i)
    {
        w = &win->widgets[i];
        if (intersects(w->x, w->y, w->w, w->h)) widget_draw(w, istop && win->focus == i);
    }
}

void gw_repaint(unsigned x, unsigned y, unsigned w, unsigned h)
{
    unsigned char i;
    gw_clip(x, y, w, h);
    for (i = 0; i < nstack; ++i)
    {
        if ((stack[i]->flags & GW_WF_BASE) || intersects(stack[i]->x, stack[i]->y, stack[i]->w, stack[i]->h)) win_draw(stack[i]);
    }
    gw_unclip();
}

gw_win *gw_top(void) { return nstack ? stack[nstack - 1] : 0; }

static void normalise_focus(gw_win *win)
{
    unsigned char i;
    if (win->focus < win->count && focusable(&win->widgets[win->focus])) return;
    for (i = 0; i < win->count; ++i)
    {
        if (focusable(&win->widgets[i]))
        {
            win->focus = i;
            return;
        }
    }
}

static void redraw(gw_widget *w);

void gw_win_show(gw_win *win)
{
    unsigned char i;
    gw_win *prev;
    for (i = 0; i < win->count; ++i) win->widgets[i].win = win;
    if (win->shown)
    {
        gw_win_raise(win);
        return;
    }
    if (nstack >= STACK_MAX) return;
    normalise_focus(win);
    prev = nstack ? stack[nstack - 1] : 0;
    stack[nstack++] = win;
    win->shown = 1;
    gw_repaint(win->x, win->y, win->w, win->h);
    if (prev && prev->focus < prev->count) redraw(&prev->widgets[prev->focus]);     /* it lost the keyboard focus */
}

void gw_win_hide(gw_win *win)
{
    unsigned char i, j;
    for (i = 0; i < nstack; ++i)
    {
        if (stack[i] == win)
        {
            for (j = i; j + 1 < nstack; ++j) stack[j] = stack[j + 1];
            --nstack;
            win->shown = 0;
            gw_repaint(win->x, win->y, win->w, win->h);
            if (nstack && stack[nstack - 1]->focus < stack[nstack - 1]->count)
                redraw(&stack[nstack - 1]->widgets[stack[nstack - 1]->focus]);     /* the keyboard focus returns */
            return;
        }
    }
}

void gw_win_raise(gw_win *win)
{
    unsigned char i, j;
    if (win->flags & GW_WF_BASE) return;
    for (i = 0; i < nstack; ++i)
    {
        if (stack[i] == win)
        {
            if (i == nstack - 1) return;
            for (j = i; j + 1 < nstack; ++j) stack[j] = stack[j + 1];
            stack[nstack - 1] = win;
            gw_repaint(win->x, win->y, win->w, win->h);
            return;
        }
    }
}

static void redraw(gw_widget *w) { gw_repaint(w->x, w->y, w->w, w->h); }

/* ------------------------------------------------------------------ widget access */
void gw_widget_draw(gw_widget *w) { redraw(w); }

void gw_set_text(gw_widget *w, const char *t)
{
    w->text = t;
    redraw(w);
}

void gw_set_value(gw_widget *w, int v)
{
    if (w->kind == GW_K_SLIDER || w->kind == GW_K_PROGRESS)
    {
        if (v < w->min) v = w->min;
        if (v > w->max) v = w->max;
        w->value = v;
    }
    else if (w->kind == GW_K_LIST || w->kind == GW_K_DROPDOWN)
    {
        gw_set_sel(w, (unsigned char)v);
        return;
    }
    redraw(w);
}

int gw_get_value(const gw_widget *w)
{
    return (w->kind == GW_K_LIST || w->kind == GW_K_DROPDOWN) ? w->sel : w->value;
}

void gw_set_checked(gw_widget *w, unsigned char c)
{
    if (c) w->flags |= GW_F_CHECKED;
    else w->flags &= (unsigned char)~GW_F_CHECKED;
    redraw(w);
}

unsigned char gw_is_checked(const gw_widget *w) { return (w->flags & GW_F_CHECKED) != 0; }

void gw_set_enabled(gw_widget *w, unsigned char e)
{
    if (e) w->flags &= (unsigned char)~GW_F_DISABLED;
    else w->flags |= GW_F_DISABLED;
    redraw(w);
}

void gw_set_sel(gw_widget *w, unsigned char s)
{
    unsigned char rows = w->kind == GW_K_LIST ? list_rows(w) : 1;
    if (w->nitems == 0) return;
    if (s >= w->nitems) s = (unsigned char)(w->nitems - 1);
    w->sel = s;
    if (s < w->top) w->top = s;
    if (s >= w->top + rows) w->top = (unsigned char)(s - rows + 1);
    redraw(w);
}

void gw_focus(gw_widget *w)
{
    gw_win *win = w->win;
    unsigned char i = (unsigned char)(w - win->widgets), old = win->focus;
    if (!focusable(w) || i == old) return;
    win->focus = i;
    redraw(&win->widgets[old]);
    redraw(w);
}

/* ------------------------------------------------------------------ pointer devices and events */
static unsigned char mouse_seen;
static unsigned char last_potx, last_poty, fire_down;
static unsigned last_tick;
static unsigned char held;

#define CIA1PRA (*(volatile unsigned char *)0xDC00)
#define CIA1PRB (*(volatile unsigned char *)0xDC01)
#define POTX (*(volatile unsigned char *)0xD419)
#define POTY (*(volatile unsigned char *)0xD41A)

static void move_pointer(int dx, int dy)
{
    int nx = (int)px + dx, ny = (int)py + dy;
    if (nx < 0) nx = 0;
    if (ny < 0) ny = 0;
    if (nx > (int)gw_screen_w - 1) nx = (int)gw_screen_w - 1;
    if (ny > (int)gw_screen_h - 1) ny = (int)gw_screen_h - 1;
    if ((unsigned)nx != px || (unsigned)ny != py)
    {
        px = (unsigned)nx;
        py = (unsigned)ny;
        gwb_pointer(px, py, 1);
    }
}

static signed char pot_delta(unsigned char now, unsigned char *last)
{
    signed char d = (signed char)(((now >> 1) - (*last >> 1)) & 0x7F);
    *last = now;
    if (d & 0x40) d |= (signed char)0x80;
    return d;
}

/* Returns 1 when the pointer button went down. */
static unsigned char poll_pointer(void)
{
    unsigned char j, a, b, save, down;
    unsigned t = (unsigned)clock();
    int dx = 0, dy = 0, step;
    j = (unsigned char)~CIA1PRA;                     /* joystick in port 2 */
    if (t != last_tick)
    {
        last_tick = t;
        if (j & 15)
        {
            if (held < 40) ++held;
            step = 1 + (held >> 3);
            if (j & 1) dy = -step;
            if (j & 2) dy = step;
            if (j & 4) dx = -step;
            if (j & 8) dx = step;
        }
        else held = 0;
        __asm__("sei");
        save = CIA1PRA;
        CIA1PRA = (unsigned char)((save & 0x3F) | 0x40);        /* 1351 mouse in port 1 */
        a = POTX;
        b = POTY;
        CIA1PRA = save;
        __asm__("cli");
        if (mouse_seen)
        {
            dx += pot_delta(a, &last_potx);
            dy -= pot_delta(b, &last_poty);
        }
        else
        {
            last_potx = a;
            last_poty = b;
            mouse_seen = 1;
        }
        if (dx || dy) move_pointer(dx, dy);
    }
    down = (unsigned char)((j & 16) || !(CIA1PRB & 16));
    if (down && !fire_down)
    {
        fire_down = 1;
        return 1;
    }
    if (!down) fire_down = 0;
    return 0;
}

static unsigned char *cur_stop;                     /* the stop flag of the innermost event loop */

static unsigned char next_event(void)
{
    for (;;)
    {
        if (gw_idle) gw_idle();
        if (cur_stop && *cur_stop) return GW_KEY_NONE;     /* gw_quit() was called from the idle hook */
        if (kbhit()) return (unsigned char)cgetc();
        if (poll_pointer())
        {
            gw_click_x = px;
            gw_click_y = py;
            return GW_KEY_CLICK;
        }
    }
}

/* ------------------------------------------------------------------ popups (menus, drop-down lists) */
static unsigned char popup_pick(unsigned x, unsigned y, unsigned w, const char *const *items, unsigned char count,
                                unsigned char sel, unsigned char menu)
{
    unsigned char vis = count > 12 ? 12 : count, top = 0, i, key, redraw_all = 1, old;
    unsigned h = ((unsigned)vis * 8 + 8 + 7) & ~7u;
    if (y + h > gw_screen_h) y = gw_screen_h - h;
    if (x + w > gw_screen_w) x = (gw_screen_w - w) & ~7u;
    for (;;)
    {
        if (sel < top) top = sel;
        if (sel >= top + vis) top = (unsigned char)(sel - vis + 1);
        if (redraw_all)
        {
            gw_unclip();
            role(x, y, w, h, GW_R_MENU);
            paper(x, y, w, h);
            rect(x, y, w, h);
            span(x + 2, y + h - 2, w - 2, 0xFF, 0);
            ink(x + w - 2, y + 2, 1, h - 2);
            for (i = 0; i < vis; ++i)
            {
                if ((unsigned char)(top + i) == sel)
                {
                    ink(x + 2, y + 4 + i * 8, w - 5, 8);
                    text(x + 6, y + 4 + i * 8, items[top + i], w - 12, 1, 0);
                }
                else text(x + 6, y + 4 + i * 8, items[top + i], w - 12, 0, 0);
            }
            redraw_all = 0;
        }
        gwb_pointer(px, py, 1);
        key = next_event();
        gwb_pointer(px, py, 0);
        old = sel;
        if (key == GW_KEY_NONE)
        {
            gw_repaint(x, y, w, h);
            return PK_CANCEL;
        }
        if (key == GW_KEY_CLICK)
        {
            if (gw_click_x >= x && gw_click_x < x + w && gw_click_y >= y + 4 && gw_click_y < y + 4 + (unsigned)vis * 8)
            {
                sel = (unsigned char)(top + ((gw_click_y - y - 4) >> 3));
                gw_repaint(x, y, w, h);
                return sel;
            }
            gw_repaint(x, y, w, h);
            return PK_CLICKOUT;
        }
        if (key == GW_KEY_RETURN || key == ' ')
        {
            gw_repaint(x, y, w, h);
            return sel;
        }
        if (key == GW_KEY_STOP || key == GW_KEY_F1)
        {
            gw_repaint(x, y, w, h);
            return PK_CANCEL;
        }
        if (menu && key == GW_KEY_LEFT)
        {
            gw_repaint(x, y, w, h);
            return PK_LEFT;
        }
        if (menu && key == GW_KEY_RIGHT)
        {
            gw_repaint(x, y, w, h);
            return PK_RIGHT;
        }
        if (key == GW_KEY_DOWN && sel + 1 < count) ++sel;
        if (key == GW_KEY_UP && sel > 0) --sel;
        if (sel != old) redraw_all = 1;
    }
}

static unsigned menu_title_x(const gw_widget *bar, unsigned char index)
{
    unsigned x = bar->x + 4;
    unsigned char i;
    for (i = 0; i < index; ++i) x += gw_text_width(bar->items[i]) + 12;
    return x;
}

static void menu_run(gw_widget *bar, unsigned char index)
{
    const gw_menu *menus = (const gw_menu *)bar->menus;
    unsigned char r;
    unsigned wmax, tw, x;
    unsigned char i;
    gw_unclip();
    for (;;)
    {
        open_menu = index;
        gw_repaint(bar->x, bar->y, bar->w, bar->h);
        wmax = 0;
        for (i = 0; i < menus[index].count; ++i)
        {
            tw = gw_text_width(menus[index].items[i]);
            if (tw > wmax) wmax = tw;
        }
        x = menu_title_x(bar, index);
        r = popup_pick(x, bar->y + bar->h, (wmax + 16 + 7) & ~7u, menus[index].items, menus[index].count, 0, 1);
        if (r == PK_LEFT) index = index ? (unsigned char)(index - 1) : (unsigned char)(bar->nitems - 1);
        else if (r == PK_RIGHT) index = (unsigned char)(index + 1 < bar->nitems ? index + 1 : 0);
        else if (r == PK_CLICKOUT && gw_click_y >= bar->y && gw_click_y < bar->y + bar->h && gw_click_x >= bar->x &&
                 gw_click_x < bar->x + bar->w)
        {
            x = bar->x + 4;
            for (i = 0; i < bar->nitems; ++i)
            {
                tw = gw_text_width(bar->items[i]) + 12;
                if (gw_click_x >= x && gw_click_x < x + tw) break;
                x += tw;
            }
            if (i < bar->nitems) index = i;
            else break;
        }
        else
        {
            open_menu = 255;
            gw_repaint(bar->x, bar->y, bar->w, bar->h);
            if (r < 128)
            {
                gw_menu_index = index;
                gw_item_index = r;
                if (bar->on) bar->on();
            }
            return;
        }
    }
    open_menu = 255;
    gw_repaint(bar->x, bar->y, bar->w, bar->h);
}

static gw_widget *find_menubar(void)
{
    signed char i;
    unsigned char j;
    for (i = (signed char)nstack - 1; i >= 0; --i)
    {
        for (j = 0; j < stack[i]->count; ++j)
        {
            if (stack[i]->widgets[j].kind == GW_K_MENUBAR && !(stack[i]->widgets[j].flags & GW_F_HIDDEN)) return &stack[i]->widgets[j];
        }
    }
    return 0;
}

static void dropdown_run(gw_widget *w)
{
    unsigned char r = popup_pick(w->x, w->y + w->h, w->w, w->items, w->nitems, w->sel, 0);
    if (r < 128)
    {
        w->sel = r;
        redraw(w);
        if (w->on) w->on();
    }
    else redraw(w);
}

/* ------------------------------------------------------------------ interaction */
static void flash(gw_widget *w)
{
    unsigned t = (unsigned)clock();
    invert(w->x + 1, w->y + 1, w->w - 2, w->h - 2);
    while ((unsigned)clock() - t < 6) {}
    redraw(w);
}

static void select_radio(gw_widget *w)
{
    gw_win *win = w->win;
    unsigned char i;
    for (i = 0; i < win->count; ++i)
    {
        gw_widget *o = &win->widgets[i];
        if (o->kind == GW_K_RADIO && o->b == w->b && o != w && (o->flags & GW_F_CHECKED))
        {
            o->flags &= (unsigned char)~GW_F_CHECKED;
            redraw(o);
        }
    }
    w->flags |= GW_F_CHECKED;
    redraw(w);
}

static void activate(gw_widget *w)
{
    switch (w->kind)
    {
    case GW_K_BUTTON:
        flash(w);
        break;
    case GW_K_CHECK:
        w->flags ^= GW_F_CHECKED;
        redraw(w);
        break;
    case GW_K_RADIO:
        if (w->flags & GW_F_CHECKED) return;
        select_radio(w);
        break;
    case GW_K_DROPDOWN:
        dropdown_run(w);
        return;
    case GW_K_LIST:
    case GW_K_ICON:
        break;
    default:
        return;
    }
    if (w->on) w->on();
}

static void focus_step(gw_win *win, signed char dir)
{
    unsigned char i = win->focus, n;
    for (n = 0; n < win->count; ++n)
    {
        i = dir > 0 ? (unsigned char)(i + 1 < win->count ? i + 1 : 0) : (unsigned char)(i ? i - 1 : win->count - 1);
        if (focusable(&win->widgets[i]))
        {
            gw_focus(&win->widgets[i]);
            return;
        }
    }
}

static void slide(gw_widget *w, int dv)
{
    int v = w->value + dv;
    if (v < w->min) v = w->min;
    if (v > w->max) v = w->max;
    if (v != w->value)
    {
        w->value = v;
        redraw(w);
        if (w->on) w->on();
    }
}

static void dispatch_key(gw_win *win, unsigned char key)
{
    gw_widget *w, *bar;
    unsigned len;
    if (key == GW_KEY_F1)
    {
        bar = find_menubar();
        if (bar) menu_run(bar, 0);
        return;
    }
    if (win->focus >= win->count) return;
    w = &win->widgets[win->focus];
    if (!focusable(w)) return;
    switch (w->kind)
    {
    case GW_K_INPUT:
        len = strlen(w->buf);
        if (((key >= 32 && key <= 90) || key == 91 || key == 93 || (key >= 193 && key <= 218)) && len < w->maxlen)
        {
            w->buf[len] = (char)key;
            w->buf[len + 1] = 0;
            redraw(w);
            if (w->on) w->on();
            return;
        }
        if (key == GW_KEY_DEL && len)
        {
            w->buf[len - 1] = 0;
            redraw(w);
            if (w->on) w->on();
            return;
        }
        break;
    case GW_K_LIST:
        if (key == GW_KEY_DOWN && w->sel + 1 < w->nitems)
        {
            gw_set_sel(w, (unsigned char)(w->sel + 1));
            if (w->on) w->on();
            return;
        }
        if (key == GW_KEY_UP && w->sel > 0)
        {
            gw_set_sel(w, (unsigned char)(w->sel - 1));
            if (w->on) w->on();
            return;
        }
        if (key == GW_KEY_DOWN || key == GW_KEY_UP) return;
        break;
    case GW_K_SLIDER:
        if (key == GW_KEY_LEFT) { slide(w, -(w->a ? w->a : 1)); return; }
        if (key == GW_KEY_RIGHT) { slide(w, w->a ? w->a : 1); return; }
        break;
    }
    if (key == GW_KEY_RETURN || key == ' ')
    {
        if (w->kind == GW_K_INPUT) focus_step(win, 1);
        else activate(w);
    }
    else if (key == GW_KEY_DOWN || key == GW_KEY_RIGHT) focus_step(win, 1);
    else if (key == GW_KEY_UP || key == GW_KEY_LEFT) focus_step(win, -1);
}

static void click_widget(gw_win *win, gw_widget *w)
{
    unsigned char i, rows;
    if (w->kind == GW_K_MENUBAR)
    {
        unsigned x = w->x + 4, tw;
        for (i = 0; i < w->nitems; ++i)
        {
            tw = gw_text_width(w->items[i]) + 12;
            if (gw_click_x >= x && gw_click_x < x + tw)
            {
                menu_run(w, i);
                return;
            }
            x += tw;
        }
        return;
    }
    if (!focusable(w)) return;
    if (win == gw_top()) gw_focus(w);
    switch (w->kind)
    {
    case GW_K_LIST:
        rows = list_rows(w);
        if (gw_click_y >= w->y + 2)
        {
            i = (unsigned char)(w->top + ((gw_click_y - w->y - 2) >> 3));
            if (i < w->nitems && (unsigned char)((gw_click_y - w->y - 2) >> 3) < rows)
            {
                gw_set_sel(w, i);
                if (w->on) w->on();
            }
        }
        break;
    case GW_K_SLIDER:
    {
        unsigned long v;
        unsigned off = gw_click_x < w->x + 7 ? 0 : gw_click_x - w->x - 7;
        if (off > w->w - 14) off = w->w - 14;
        v = (unsigned long)off * (unsigned)(w->max - w->min) / (w->w - 14);
        slide(w, (int)(w->min + (int)v) - w->value);
        break;
    }
    case GW_K_INPUT:
        break;
    default:
        activate(w);
    }
}

static void dispatch_click(void)
{
    signed char i;
    unsigned char j;
    gw_win *win;
    gw_widget *w;
    for (i = (signed char)nstack - 1; i >= 0; --i)
    {
        win = stack[i];
        if (!(win->flags & GW_WF_BASE) &&
            !(gw_click_x >= win->x && gw_click_x < win->x + win->w && gw_click_y >= win->y && gw_click_y < win->y + win->h)) continue;
        if (!(win->flags & GW_WF_BASE) && win != gw_top())
        {
            gw_win_raise(win);
            return;
        }
        for (j = win->count; j > 0; --j)
        {
            w = &win->widgets[j - 1];
            if (!(w->flags & GW_F_HIDDEN) && gw_click_x >= w->x && gw_click_x < w->x + w->w && gw_click_y >= w->y &&
                gw_click_y < w->y + w->h)
            {
                click_widget(win, w);
                return;
            }
        }
        return;
    }
}

static void loop_until(unsigned char *stop)
{
    unsigned char key;
    unsigned char *outer = cur_stop;
    cur_stop = stop;
    while (!*stop)
    {
        gwb_pointer(px, py, 1);
        key = next_event();
        gwb_pointer(px, py, 0);
        if (key == GW_KEY_CLICK) dispatch_click();
        else if (gw_top()) dispatch_key(gw_top(), key);
        if (!*stop) gwb_pointer(px, py, 1);
    }
    cur_stop = outer;
}

void gw_run(void)
{
    quit_flag = 0;
    loop_until(&quit_flag);
}

void gw_quit(void) { quit_flag = 1; }

/* ------------------------------------------------------------------ dialogs */
static unsigned char dlg_done, dlg_result;
static char dlg_text[160];
static const char *dlg_lines[6];
static unsigned char dlg_lines_n;
static gw_widget ws[8];
static gw_win win;

static void dlg_yes(void) { dlg_result = 1; dlg_done = 1; }
static void dlg_no(void) { dlg_result = 0; dlg_done = 1; }

static void dialog(const char *title, const char *message, unsigned char confirm)
{
    unsigned wmax = 0, tw, w, h, x, y, i;
    char *p;
    strncpy(dlg_text, message, sizeof dlg_text - 1);
    dlg_text[sizeof dlg_text - 1] = 0;
    dlg_lines_n = 0;
    for (p = dlg_text; dlg_lines_n < 6;)
    {
        dlg_lines[dlg_lines_n++] = p;
        while (*p && *p != 10 && *p != 13) ++p;
        if (!*p) break;
        *p++ = 0;
    }
    for (i = 0; i < dlg_lines_n; ++i)
    {
        tw = gw_text_width(dlg_lines[i]);
        if (tw > wmax) wmax = tw;
    }
    w = (wmax + 32 + 7) & ~7u;
    if (w < 96) w = 96;
    if (confirm && w < 112) w = 112;
    h = 16 + 8 + dlg_lines_n * 8 + 8 + 16 + 8;
    x = ((gw_screen_w - w) >> 1) & ~7u;
    y = ((gw_screen_h - h) >> 1) & ~7u;
    memset(ws, 0, sizeof ws);
    for (i = 0; i < dlg_lines_n; ++i)
    {
        ws[i].kind = GW_K_LABEL;
        ws[i].x = x + 16;
        ws[i].y = y + 24 + i * 8;
        ws[i].w = w - 32;
        ws[i].h = 8;
        ws[i].text = dlg_lines[i];
    }
    ws[dlg_lines_n].kind = GW_K_BUTTON;
    ws[dlg_lines_n].w = 40;
    ws[dlg_lines_n].h = 16;
    ws[dlg_lines_n].y = y + h - 24;
    ws[dlg_lines_n].text = confirm ? "Yes" : "OK";
    ws[dlg_lines_n].on = dlg_yes;
    ws[dlg_lines_n].x = confirm ? x + (w >> 1) - 48 : x + ((w - 40) >> 1);
    if (confirm)
    {
        ws[dlg_lines_n + 1] = ws[dlg_lines_n];
        ws[dlg_lines_n + 1].text = "No";
        ws[dlg_lines_n + 1].on = dlg_no;
        ws[dlg_lines_n + 1].x = x + (w >> 1) + 8;
    }
    memset(&win, 0, sizeof win);
    win.x = x;
    win.y = y;
    win.w = w;
    win.h = h;
    win.flags = GW_WF_SHADOW;
    win.title = title;
    win.widgets = ws;
    win.count = (unsigned char)(dlg_lines_n + 1 + (confirm ? 1 : 0));
    win.focus = dlg_lines_n;
    dlg_done = 0;
    dlg_result = 0;
    gw_win_show(&win);
    loop_until(&dlg_done);
    gw_win_hide(&win);
}

void gw_msgbox(const char *title, const char *message) { dialog(title, message, 0); }

unsigned char gw_confirm(const char *title, const char *message)
{
    dialog(title, message, 1);
    return dlg_result;
}

/* ------------------------------------------------------------------ lifetime */
int gw_init(void)
{
    gw_theme[GW_R_DESKTOP] = GW_ATTR(GW_LBLUE, GW_BLUE);
    gw_theme[GW_R_WINDOW] = GW_ATTR(GW_BLACK, GW_WHITE);
    gw_theme[GW_R_TITLE] = GW_ATTR(GW_BLUE, GW_WHITE);
    gw_theme[GW_R_BUTTON] = GW_ATTR(GW_BLACK, GW_LGREY);
    gw_theme[GW_R_INPUT] = GW_ATTR(GW_BLACK, GW_WHITE);
    gw_theme[GW_R_MENU] = GW_ATTR(GW_BLACK, GW_LGREY);
    gw_theme[GW_R_STATUS] = GW_ATTR(GW_BLACK, GW_LGREY);
    build_font();
    if (gwb_open() != 0) return -1;
    gw_unclip();
    nstack = 0;
    px = gw_screen_w >> 1;
    py = gw_screen_h >> 1;
    return 0;
}

void gw_done(void)
{
    gwb_pointer(px, py, 0);
    gwb_close();
    clrscr();
}
