/*
 * gfxwin hardware layer: the pixel primitives of gfxwin.c on the two Commodore displays.
 *
 * GW_VDC = 0 : VIC-II hires bitmap, 320 x 200, VIC bank 2: bitmap $A000, screen RAM (colours) $8C00, sprite data
 *              $8800. The programme and its data must end below $8800 (gwb_open checks it). On the C128 the same
 *              layout is used (programme at $1C01).
 * GW_VDC = 1 : C128 VDC 640 x 200 monochrome bitmap, linear 80 bytes per line, 16000 bytes of the 16 KB VDC RAM.
 *              The bitmap replaces the VDC character set; gwb_close restarts the machine (as it does for the VIC-II on a C128).
 */
#include <string.h>
#include "gfxwin.h"

#if !GW_VDC

#define BITMAP ((unsigned char *)0xA000)
#define SCREEN ((unsigned char *)0x8C00)
#define SPRDATA ((unsigned char *)0x8800)
#define VIC(r) (*(volatile unsigned char *)(0xD000 + (r)))
#define CIA2PRA (*(volatile unsigned char *)0xDD00)

extern unsigned char _BSS_RUN__;
extern unsigned char _BSS_SIZE__;

static unsigned rowbase[25];
static unsigned char saved_d018, saved_d011, saved_d016, saved_dd00, saved_d015, saved_d020, saved_d021;
static unsigned char opened;
#ifdef __C128__
/* The C128 KERNAL interrupt rewrites the VIC-II registers from its own shadows unless it believes the BASIC graphics
   mode is on: GRAPHM ($D8) = $20 (bitmap) makes it keep $D011 in bitmap mode and take $D018 from VM2 ($0A2D). */
#define GRAPHM (*(volatile unsigned char *)0x00D8)
#define VM2 (*(volatile unsigned char *)0x0A2D)
static unsigned char saved_graphm, saved_vm2;
#endif

/* Pointer arrow, one byte per row, leftmost pixel = bit 7. */
static const unsigned char arrow[11] = {0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xFC, 0xFE, 0xF8, 0xD8, 0x8C, 0x0C};

static void make_sprites(void)
{
    unsigned char r, k;
    unsigned v[13], d[13], o;
    memset(SPRDATA, 0, 128);
    for (r = 0; r < 13; ++r) v[r] = 0;
    for (r = 0; r < 11; ++r) v[r + 1] = (unsigned)arrow[r] << 7;    /* arrow at column 1, row 1 */
    for (r = 0; r < 13; ++r) d[r] = v[r] | (v[r] << 1) | (v[r] >> 1);
    for (r = 0; r < 13; ++r)
    {
        o = d[r] | (r ? d[r - 1] : 0) | (r < 12 ? d[r + 1] : 0);
        k = r * 3;
        SPRDATA[64 + k] = (unsigned char)(o >> 8);                   /* sprite 1: white outline */
        SPRDATA[64 + k + 1] = (unsigned char)o;
        SPRDATA[k] = (unsigned char)(v[r] >> 8);                     /* sprite 0: black arrow */
        SPRDATA[k + 1] = (unsigned char)v[r];
    }
}

int gwb_open(void)
{
    unsigned char r;
    if ((unsigned)&_BSS_RUN__ + (unsigned)&_BSS_SIZE__ > 0x8800u) return -1;
    for (r = 0; r < 25; ++r) rowbase[r] = r * 320u;
    saved_d018 = VIC(0x18);
    saved_d011 = VIC(0x11);
    saved_d016 = VIC(0x16);
    saved_d015 = VIC(0x15);
    saved_d020 = VIC(0x20);
    saved_d021 = VIC(0x21);
    saved_dd00 = CIA2PRA;
    VIC(0x15) = 0;
#ifdef __C128__
    saved_graphm = GRAPHM;
    saved_vm2 = VM2;
    VM2 = 0x38;
    GRAPHM = 0x20;
#endif
    CIA2PRA = (CIA2PRA & 0xFC) | 1;     /* VIC bank 2: $8000-$BFFF */
    VIC(0x18) = 0x38;                    /* screen RAM $8C00, bitmap $A000 */
    VIC(0x20) = 0;
    VIC(0x21) = 0;
    VIC(0x11) = 0x3B;                    /* bitmap mode, 25 rows, display on */
    VIC(0x16) = 0xC8;                    /* hires, 40 columns */
    make_sprites();
    SCREEN[0x3F8] = 32;                  /* sprite pointers: $8800 / $8840 */
    SCREEN[0x3F9] = 33;
    VIC(0x27) = GW_BLACK;
    VIC(0x28) = GW_WHITE;
    VIC(0x1C) = 0;
    VIC(0x17) = 0;
    VIC(0x1D) = 0;
    VIC(0x1B) = 0;
    opened = 1;
    return 0;
}

void gwb_close(void)
{
    if (!opened) return;
#ifdef __C128__
    GRAPHM = saved_graphm;
    VM2 = saved_vm2;
#endif
    VIC(0x15) = saved_d015 & ~3;
    VIC(0x11) = saved_d011;
    VIC(0x16) = saved_d016;
    VIC(0x18) = saved_d018;
    VIC(0x20) = saved_d020;
    VIC(0x21) = saved_d021;
    CIA2PRA = saved_dd00;
    opened = 0;
#ifdef __C128__
    __asm__("jmp ($fffc)");                /* the C128 screen editor cannot be revived cleanly: warm restart */
#endif
}

void gwb_span(unsigned x, unsigned y, unsigned w, unsigned char pat, unsigned char xr)
{
    unsigned x1 = x + w - 1;
    unsigned char first = (unsigned char)(x >> 3), last = (unsigned char)(x1 >> 3), b, m;
    unsigned char *p = BITMAP + rowbase[y >> 3] + (first << 3) + (y & 7);
    for (b = first;; ++b, p += 8)
    {
        m = 0xFF;
        if (b == first) m = (unsigned char)(m >> (x & 7));
        if (b == last) m &= (unsigned char)(0xFF << (7 - (x1 & 7)));
        if (xr) *p ^= (unsigned char)(m & pat);
        else *p = (unsigned char)((*p & ~m) | (pat & m));
        if (b == last) break;
    }
}

void gwb_bits(unsigned x, unsigned y, unsigned char bits, unsigned char n, unsigned char inv)
{
    unsigned char sh = (unsigned char)(x & 7), m = (unsigned char)(0xFF << (8 - n)), v, mh, ml;
    unsigned char *p = BITMAP + rowbase[y >> 3] + ((x >> 3) << 3) + (y & 7);
    if (inv) bits = (unsigned char)~bits;
    v = bits & m;
    mh = (unsigned char)(m >> sh);
    *p = (unsigned char)((*p & ~mh) | (v >> sh));
    if (sh)
    {
        ml = (unsigned char)(m << (8 - sh));
        if (ml)
        {
            p += 8;
            *p = (unsigned char)((*p & ~ml) | (unsigned char)(v << (8 - sh)));
        }
    }
}

void gwb_attr(unsigned x, unsigned y, unsigned w, unsigned h, unsigned char attr)
{
    unsigned char cx = (unsigned char)(x >> 3), cy = (unsigned char)(y >> 3);
    unsigned char cw = (unsigned char)(((x + w + 7) >> 3) - cx), ch = (unsigned char)(((y + h + 7) >> 3) - cy);
    for (; ch; --ch, ++cy) memset(SCREEN + cy * 40u + cx, attr, cw);
}

void gwb_pointer(unsigned x, unsigned y, unsigned char show)
{
    unsigned sx = 24 + x - 1 + 0, sy = 50 + y - 1;
    VIC(0x00) = VIC(0x02) = (unsigned char)sx;
    VIC(0x01) = VIC(0x03) = (unsigned char)sy;
    VIC(0x10) = (unsigned char)(sx > 255 ? 3 : 0);
    VIC(0x15) = show ? 3 : 0;
}

#else /* GW_VDC */

#define VDCA (*(volatile unsigned char *)0xD600)
#define VDCD (*(volatile unsigned char *)0xD601)
#define BYTES_PER_LINE 80u

static unsigned char saved_r25;
static unsigned char px_shown;
static unsigned px_x, px_y;
static const unsigned char arrow[11] = {0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xFC, 0xFE, 0xF8, 0xD8, 0x8C, 0x0C};

static void vw(unsigned char r, unsigned char v)
{
    VDCA = r;
    while (!(VDCA & 0x80)) {}
    VDCD = v;
}

static unsigned char vr(unsigned char r)
{
    VDCA = r;
    while (!(VDCA & 0x80)) {}
    return VDCD;
}

static void seek(unsigned a)
{
    vw(18, (unsigned char)(a >> 8));
    vw(19, (unsigned char)a);
}

/* Data register access with the register already selected. */
static void put_next(unsigned char v)
{
    while (!(VDCA & 0x80)) {}
    VDCD = v;
}

static unsigned char get_next(void)
{
    while (!(VDCA & 0x80)) {}
    return VDCD;
}

int gwb_open(void)
{
    unsigned i;
    saved_r25 = vr(25);
    vw(25, (unsigned char)((saved_r25 | 0x80) & ~0x40));   /* bitmap mode, attributes off */
    vw(26, 0x0F);                                           /* ink black, paper white */
    vw(12, 0);
    vw(13, 0);
    seek(0);
    VDCA = 31;
    for (i = 0; i < 16000u; ++i) put_next(0);
    return 0;
}

void gwb_close(void)
{
    vw(25, saved_r25);
    __asm__("jmp ($fffc)");                                 /* the bitmap replaced the character set: restart the machine */
}

static void rmw1(unsigned a, unsigned char m, unsigned char pat, unsigned char xr)
{
    unsigned char v;
    seek(a);
    VDCA = 31;
    v = get_next();
    seek(a);
    VDCA = 31;
    put_next(xr ? (unsigned char)(v ^ (m & pat)) : (unsigned char)((v & ~m) | (pat & m)));
}

void gwb_span(unsigned x, unsigned y, unsigned w, unsigned char pat, unsigned char xr)
{
    unsigned x1 = x + w - 1;
    unsigned first = x >> 3, last = x1 >> 3, b, row = y * BYTES_PER_LINE;
    unsigned char mf = (unsigned char)(0xFF >> (x & 7)), ml = (unsigned char)(0xFF << (7 - (x1 & 7)));
    if (first == last)
    {
        rmw1(row + first, (unsigned char)(mf & ml), pat, xr);
        return;
    }
    rmw1(row + first, mf, pat, xr);
    if (last > first + 1)
    {
        if (xr)
        {
            for (b = first + 1; b < last; ++b) rmw1(row + b, 0xFF, pat, 1);
        }
        else
        {
            seek(row + first + 1);
            VDCA = 31;
            for (b = first + 1; b < last; ++b) put_next(pat);
        }
    }
    rmw1(row + last, ml, pat, xr);
}

static void rmw2(unsigned a, unsigned char mh, unsigned char vh, unsigned char ml, unsigned char vl, unsigned char xr)
{
    unsigned char b0, b1 = 0;
    seek(a);
    VDCA = 31;
    b0 = get_next();
    if (ml) b1 = get_next();
    seek(a);
    VDCA = 31;
    put_next(xr ? (unsigned char)(b0 ^ vh) : (unsigned char)((b0 & ~mh) | vh));
    if (ml) put_next(xr ? (unsigned char)(b1 ^ vl) : (unsigned char)((b1 & ~ml) | vl));
}

static void bits_op(unsigned x, unsigned y, unsigned char bits, unsigned char n, unsigned char inv, unsigned char xr)
{
    unsigned char sh = (unsigned char)(x & 7), m = (unsigned char)(0xFF << (8 - n)), v, ml;
    if (inv) bits = (unsigned char)~bits;
    v = bits & m;
    ml = sh ? (unsigned char)(m << (8 - sh)) : 0;
    rmw2(y * BYTES_PER_LINE + (x >> 3), (unsigned char)(m >> sh), (unsigned char)(v >> sh), ml, (unsigned char)(v << (8 - sh)), xr);
}

void gwb_bits(unsigned x, unsigned y, unsigned char bits, unsigned char n, unsigned char inv)
{
    bits_op(x, y, bits, n, inv, 0);
}

void gwb_attr(unsigned x, unsigned y, unsigned w, unsigned h, unsigned char attr)
{
    (void)x; (void)y; (void)w; (void)h; (void)attr;     /* the VDC bitmap has one ink and one paper colour */
}

static void arrow_xor(void)
{
    unsigned char r;
    for (r = 0; r < 11; ++r)
    {
        if (px_y + r < 200 && px_x + 8 <= 640) bits_op(px_x, px_y + r, arrow[r], 8, 0, 1);
    }
}

void gwb_pointer(unsigned x, unsigned y, unsigned char show)
{
    if (px_shown) arrow_xor();
    px_shown = 0;
    if (show)
    {
        px_x = x;
        px_y = y;
        arrow_xor();
        px_shown = 1;
    }
}

#endif
