/*
 * Display drivers of the DOS desktop, see dwm_video.h. Almost every PC card is one of two things for a 1-bit picture:
 *
 *   - lines interleaved over 1, 2 or 4 blocks of 8 KB (CGA, Hercules, the 400-line CGA relatives),
 *   - a linear planar frame buffer at A000 (EGA, VGA, SVGA 16-colour modes). With the map mask of a freshly set mode a
 *     byte written goes to all four planes, so 1 is white and 0 is black without touching a register.
 *
 * Genius and Wyse 700 have their own line addressing. Hercules keeps the assembler routines of hgc.asm with their two
 * pages.
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <string.h>

#define DWM_VIDEO_IMPLEMENTATION
#include "dwm_video.h"

enum { KIND_HERCULES, KIND_CGA, KIND_OLIVETTI, KIND_T3100, KIND_EGA, KIND_VGA, KIND_SVGA800, KIND_GENIUS, KIND_WYSE };

typedef struct VideoDriver {
    const char *name, *title;
    unsigned short width, height, stride, segment;
    unsigned char banks;        /* interleave: line y is in 8 KB block y % banks */
    unsigned char kind;
} VideoDriver;

static const VideoDriver drivers[] = {
    { "hercules", "Hercules 720x348", 720, 348, 90, 0xB000, 4, KIND_HERCULES },
    { "cga", "CGA 640x200", 640, 200, 80, 0xB800, 2, KIND_CGA },
    { "olivetti", "Olivetti 640x400", 640, 400, 80, 0xB800, 4, KIND_OLIVETTI },
    { "t3100", "Toshiba 640x400", 640, 400, 80, 0xB800, 4, KIND_T3100 },
    { "ega", "EGA 640x350", 640, 350, 80, 0xA000, 1, KIND_EGA },
    { "vga", "VGA 640x480", 640, 480, 80, 0xA000, 1, KIND_VGA },
    { "svga800", "SVGA 800x600", 800, 600, 100, 0xA000, 1, KIND_SVGA800 },
    { "genius", "Genius 728x1008", 728, 1008, 128, 0xA000, 1, KIND_GENIUS },
    { "wyse700", "Wyse 1280x800", 1280, 800, 160, 0xA000, 1, KIND_WYSE },
};
#define DRIVERS ((int)(sizeof drivers / sizeof drivers[0]))

static const VideoDriver *video = &drivers[0];
static unsigned char original_mode = 3;
unsigned short dwm_video_width = 720, dwm_video_height = 348;

const char *dwm_video_name(void) { return video->name; }
const char *dwm_video_title(void) { return video->title; }

static unsigned char bios_mode(void)
{
    union REGS regs;
    regs.h.ah = 0x0F;
    int86(0x10, &regs, &regs);
    return (unsigned char)(regs.h.al & 0x7F);
}

static void set_bios_mode(unsigned short mode)
{
    union REGS regs;
    regs.x.ax = mode;                    /* AH = 0: set mode */
    int86(0x10, &regs, &regs);
}

/* The driver of the card in the machine, or -1 (MDA: text only). */
static int detect(void)
{
    union REGS regs;
    unsigned char first, i;
    unsigned spin;

    regs.x.ax = 0x1A00;                  /* display combination code: answered by VGA BIOSes */
    int86(0x10, &regs, &regs);
    if (regs.h.al == 0x1A && (regs.h.bl == 7 || regs.h.bl == 8 || regs.h.bl >= 0x0A)) return KIND_VGA;
    if (regs.h.al == 0x1A && (regs.h.bl == 4 || regs.h.bl == 5)) return KIND_EGA;
    regs.h.ah = 0x12;                    /* EGA information: unchanged BL means there is no EGA */
    regs.h.bl = 0x10;
    int86(0x10, &regs, &regs);
    if (regs.h.bl != 0x10) return KIND_EGA;
    int86(0x11, &regs, &regs);           /* equipment: bits 4-5 = 3 is a monochrome adapter */
    if ((regs.x.ax & 0x30) != 0x30) return KIND_CGA;
    /* A Hercules card toggles bit 7 of the status port with the vertical retrace; an MDA does not. */
    first = (unsigned char)(inp(0x3BA) & 0x80);
    for (i = 0; i < 4; ++i)
        for (spin = 0; spin < 0x8000U; ++spin)
            if ((unsigned char)(inp(0x3BA) & 0x80) != first) return KIND_HERCULES;
    return -1;
}

int dwm_video_select(const char *name)
{
    int i, kind = -1;
    original_mode = bios_mode();
    if (name != 0 && name[0] != 0 && stricmp(name, "auto") != 0) {
        for (i = 0; i < DRIVERS; ++i)
            if (stricmp(name, drivers[i].name) == 0) kind = i;
    } else {
#if defined(FREERTOSX86_CGA640)
        kind = KIND_CGA;                 /* this build's programs are made for 200 lines */
#else
        kind = detect();
#endif
    }
    if (kind < 0) return 0;              /* the table is in the order of the KIND_ values */
    video = &drivers[kind];
    dwm_video_width = video->width;
    dwm_video_height = video->height;
    return 1;
}

/* ---- 800 x 600 --------------------------------------------------------------------------------------------- */

/* 800 x 600 planar is 100 columns: the BIOS data area tells whether a mode call took. */
static int is_800_wide(void)
{
    return *(unsigned short __far *)MK_FP(0x40, 0x4A) == 100;
}

static int bios_has(const char *word)
{
    const char __far *rom = (const char __far *)MK_FP(0xC000, 0);
    unsigned offset, length = (unsigned)strlen(word);
    for (offset = 0; offset < 0x7F00U; ++offset)
        if (rom[offset] == word[0] && _fmemcmp(rom + offset, (const void __far *)word, length) == 0) return 1;
    return 0;
}

static int set_800x600(void)
{
    static const struct { const char *signature; unsigned char mode; } chips[] = {
        { "Tseng", 0x29 }, { "TRIDENT", 0x5B }, { "ATI", 0x54 }, { "OAK", 0x52 }, { "Oak", 0x52 },
        { "Paradise", 0x58 }, { "PARADISE", 0x58 }, { "WESTERN", 0x58 }, { "Cirrus", 0x58 }, { "CIRRUS", 0x58 },
        { 0, 0x58 } };                  /* last: a Paradise BIOS that does not name itself */
    union REGS regs;
    int i;

    regs.x.ax = 0x4F02;                  /* VESA: set mode 102h */
    regs.x.bx = 0x0102;
    int86(0x10, &regs, &regs);
    if (regs.x.ax == 0x004F && is_800_wide()) return 1;
    set_bios_mode(0x6A);
    if (is_800_wide()) return 1;
    for (i = 0; i < (int)(sizeof chips / sizeof chips[0]); ++i) {
        if (chips[i].signature != 0 && !bios_has(chips[i].signature)) continue;
        set_bios_mode(chips[i].mode);
        if (is_800_wide()) return 1;
    }
    return 0;
}

/* ---- mode -------------------------------------------------------------------------------------------------- */

void dwm_video_set_mode(void)
{
    static const unsigned char t3100_crtc[12] =
        { 0x2D, 0x28, 0x22, 0x0A, 0x67, 0x00, 0x64, 0x67, 0x02, 0x03, 0x06, 0x07 };
    int i;
    switch (video->kind) {
    case KIND_HERCULES:
        hgc_asm_set_mode();
        break;
    case KIND_CGA:
        set_bios_mode(0x06);
        break;
    case KIND_OLIVETTI:
        set_bios_mode(0x06);
        outp(0x3DE, 0x01);               /* 400 separate lines */
        break;
    case KIND_T3100:
        set_bios_mode(0x06);
        for (i = 0; i < 12; ++i) {
            outp(0x3D4, i);
            outp(0x3D5, t3100_crtc[i]);
        }
        break;
    case KIND_EGA:
        set_bios_mode(0x10);
        break;
    case KIND_VGA:
        set_bios_mode(0x12);
        break;
    case KIND_SVGA800:
        if (!set_800x600()) {            /* no 800 x 600 mode: plain VGA */
            video = &drivers[KIND_VGA];
            dwm_video_width = video->width;
            dwm_video_height = video->height;
            set_bios_mode(0x12);
        }
        break;
    case KIND_GENIUS:
        outp(0x3B8, 0x00);               /* no text on top */
        outp(0x3B0, 0x01);               /* high resolution memory at A000 */
        outp(0x3D8, 0x08);               /* graphics on */
        break;
    case KIND_WYSE:
        set_bios_mode(0x06);
        outp(0x3DF, 0x01);               /* reset */
        outp(0x3DF, 0xC8);               /* 1280 x 800, 1 bit, on */
        break;
    }
}

void dwm_video_shutdown(void)
{
    if (video->kind == KIND_HERCULES) hgc_asm_shutdown();
    if (video->kind == KIND_GENIUS) {
        outp(0x3D8, 0x00);
        outp(0x3B0, 0x00);
    }
    set_bios_mode(original_mode);
}

void dwm_video_set_page(unsigned short page)
{
    if (video->kind == KIND_HERCULES) hgc_asm_set_page(page);
}

void dwm_video_wait_vsync(void)
{
    unsigned spin;
    if (video->kind == KIND_HERCULES) {
        hgc_asm_wait_vsync();
        return;
    }
    if (video->kind == KIND_GENIUS || video->kind == KIND_WYSE) return;
    for (spin = 0; spin < 0xFFFFU && (inp(0x3DA) & 8); ++spin) { }
    for (spin = 0; spin < 0xFFFFU && !(inp(0x3DA) & 8); ++spin) { }
}

/* ---- lines ------------------------------------------------------------------------------------------------- */

static unsigned char __far *row_of(unsigned short y, unsigned short page)
{
    switch (video->kind) {
    case KIND_HERCULES:
        return (unsigned char __far *)MK_FP(page ? 0xB800 : 0xB000, (y & 3) * 0x2000U + (y >> 2) * 90U);
    case KIND_GENIUS:                    /* 128 bytes a line: the first 512 at A000, the rest at B800 */
        return (unsigned char __far *)MK_FP(y < 512 ? 0xA000 + y * 8U : 0xB800 + (y - 512) * 8U, 0);
    case KIND_WYSE:                      /* even lines in one bank, odd lines in the other */
        outp(0x3DF, (y & 1) ? 0xCB : 0xC8);
        return (unsigned char __far *)MK_FP(0xA000, (y >> 1) * 160U);
    default:
        break;
    }
    if (video->banks == 1) return (unsigned char __far *)MK_FP(video->segment, y * video->stride);
    return (unsigned char __far *)MK_FP(video->segment,
                                        (y % video->banks) * 0x2000U + (y / video->banks) * video->stride);
}

unsigned char __far *dwm_video_row(unsigned short y) { return row_of(y, 0); }

void dwm_video_copy_row(unsigned short y, unsigned short first_byte, const unsigned char __far *source, unsigned bytes)
{
    _fmemcpy(row_of(y, 0) + first_byte, source, bytes);
    if (video->kind == KIND_HERCULES) _fmemcpy(row_of(y, 1) + first_byte, source, bytes);
}

void dwm_video_read_row(unsigned short y, unsigned short page, unsigned char *line)
{
    _fmemcpy((void __far *)line, row_of(y, page), video->width / 8U);
}

void dwm_video_clear(unsigned short page)
{
    unsigned short y;
    if (video->kind == KIND_HERCULES) {
        hgc_asm_clear(page);
        return;
    }
    for (y = 0; y < video->height; ++y) _fmemset(row_of(y, 0), 0, video->width / 8U);
}

void dwm_video_flush_row(unsigned short sourceSegment, unsigned short sourceOffset, unsigned short sourceWidth,
                         unsigned short sourceRow, unsigned short sourceColumn, unsigned short x1, unsigned short x2,
                         unsigned short y, unsigned short page)
{
    const unsigned char __far *source;
    volatile unsigned char __far *out;
    unsigned short x;
    unsigned char bits, mask;

    if (video->kind == KIND_HERCULES) {
        hgc_asm_flush_row(sourceSegment, sourceOffset, sourceWidth, sourceRow, sourceColumn, x1, x2, y, page);
        return;
    }
    if (y >= video->height) return;
    if (x2 >= video->width) x2 = (unsigned short)(video->width - 1);
    source = (const unsigned char __far *)MK_FP(sourceSegment,
                                                (unsigned short)(sourceOffset + sourceRow * sourceWidth + sourceColumn));
    out = row_of(y, 0) + (x1 >> 3);
    x = x1;
    while (x <= x2) {
        if ((x & 7) == 0 && x2 - x >= 7) {
            bits = 0;
            if (source[0]) bits |= 0x80;
            if (source[1]) bits |= 0x40;
            if (source[2]) bits |= 0x20;
            if (source[3]) bits |= 0x10;
            if (source[4]) bits |= 0x08;
            if (source[5]) bits |= 0x04;
            if (source[6]) bits |= 0x02;
            if (source[7]) bits |= 0x01;
            *out++ = bits;
            source += 8;
            x += 8;
        } else {
            /* A part of a byte: read it (which also loads the planar latches), change, write. */
            bits = *out;
            do {
                mask = (unsigned char)(0x80 >> (x & 7));
                if (*source++) bits |= mask;
                else bits &= (unsigned char)~mask;
                ++x;
            } while ((x & 7) != 0 && x <= x2);
            *out++ = bits;
        }
    }
}

void dwm_video_copy_rect(unsigned short sourcePage, unsigned short destinationPage, unsigned short x1,
                         unsigned short y1, unsigned short x2, unsigned short y2)
{
    if (video->kind == KIND_HERCULES) hgc_asm_copy_rect(sourcePage, destinationPage, x1, y1, x2, y2);
}
