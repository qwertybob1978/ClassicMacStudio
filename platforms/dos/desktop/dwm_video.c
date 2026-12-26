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
#include "dwm_color.h"
#include "dwm_mem.h"
#include "dwm_s3.h"
#if defined(__386__)
#include "port32/flat.h"
#endif

enum { KIND_HERCULES, KIND_CGA, KIND_OLIVETTI, KIND_T3100, KIND_EGA, KIND_VGA, KIND_SVGA800, KIND_GENIUS, KIND_WYSE,
       KIND_SVGA256, KIND_SVGA256_800 };

typedef struct VideoDriver {
    const char *name, *title;
    unsigned short width, height, stride, segment;
    unsigned char banks;        /* interleave: line y is in 8 KB block y % banks */
    unsigned char kind;
    unsigned char depth;        /* bits per pixel: 1, 4 (planar) or 8 (banked) */
} VideoDriver;

static const VideoDriver drivers[] = {
    { "hercules", "Hercules 720x348", 720, 348, 90, 0xB000, 4, KIND_HERCULES, 1 },
    { "cga", "CGA 640x200", 640, 200, 80, 0xB800, 2, KIND_CGA, 1 },
    { "olivetti", "Olivetti 640x400", 640, 400, 80, 0xB800, 4, KIND_OLIVETTI, 1 },
    { "t3100", "Toshiba 640x400", 640, 400, 80, 0xB800, 4, KIND_T3100, 1 },
    { "ega", "EGA 640x350", 640, 350, 80, 0xA000, 1, KIND_EGA, 4 },
    { "vga", "VGA 640x480", 640, 480, 80, 0xA000, 1, KIND_VGA, 4 },
    { "svga800", "SVGA 800x600", 800, 600, 100, 0xA000, 1, KIND_SVGA800, 4 },
    { "genius", "Genius 728x1008", 728, 1008, 128, 0xA000, 1, KIND_GENIUS, 1 },
    { "wyse700", "Wyse 1280x800", 1280, 800, 160, 0xA000, 1, KIND_WYSE, 1 },
    { "svga256", "SVGA 640x480, 256 colours", 640, 480, 640, 0xA000, 1, KIND_SVGA256, 8 },
    { "svga256-800", "SVGA 800x600, 256 colours", 800, 600, 800, 0xA000, 1, KIND_SVGA256_800, 8 },
};
#define DRIVERS ((int)(sizeof drivers / sizeof drivers[0]))

static const VideoDriver *video = &drivers[0];
static unsigned char original_mode = 3;
unsigned short dwm_video_width = 720, dwm_video_height = 348;

const char *dwm_video_name(void) { return video->name; }
const char *dwm_video_title(void) { return video->title; }
int dwm_video_depth(void) { return video->depth; }

/* ---- 256 colours: a 64 KB window at A000 moved over the picture -------------------------------------------- */

static unsigned long pitch;               /* bytes a line */
static unsigned short bank_step = 1;      /* bank numbers for 64 KB: 64 / the card's granularity in KB */
static unsigned char tseng;               /* no VBE: the ET4000's segment register */
static int current_bank = -1;
unsigned char dwm_video_no_acceleration;
static unsigned char accelerated;         /* an S3 engine answers in this mode */

int dwm_video_accelerated(void) { return accelerated; }

int dwm_video_move(int x, int y, int width, int height, int to_x, int to_y)
{
    return accelerated ? dwm_s3_copy(x, y, width, height, to_x, to_y) : 0;
}

/* Asks the VESA BIOS about a mode. Returns 0 when it does not have it. */
static int vbe_mode_info(unsigned short mode, unsigned short *granularity, unsigned short *bytes_a_line)
{
    static unsigned char info[256];
#if defined(__386__)
    info[0] = 0;
    if (flat_vbe_mode_info(mode, info) != 0x004F || !(info[0] & 1)) return 0;
#else
    union REGS regs;
    struct SREGS segments;
    void __far *buffer = info;
    segread(&segments);
    info[0] = 0;
    regs.w.ax = 0x4F01;
    regs.w.cx = mode;
    regs.w.di = FP_OFF(buffer);
    segments.es = FP_SEG(buffer);
    int86x(0x10, &regs, &regs, &segments);
    if (regs.w.ax != 0x004F || !(info[0] & 1)) return 0;
#endif
    if (granularity) *granularity = *(unsigned short *)(info + 4);
    if (bytes_a_line) *bytes_a_line = *(unsigned short *)(info + 16);
    return 1;
}

static void select_bank(unsigned bank)
{
    union REGS regs;
    if ((int)bank == current_bank) return;
    current_bank = (int)bank;
    if (tseng) {
        outp(0x3CD, (bank & 0x0F) | ((bank & 0x0F) << 4));
        return;
    }
    regs.w.ax = 0x4F05;
    regs.w.bx = 0;                        /* window A */
    regs.w.dx = bank * bank_step;
    int86(0x10, &regs, &regs);
}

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
    regs.w.ax = mode;                    /* AH = 0: set mode */
    int86(0x10, &regs, &regs);
}

static int bios_has(const char *word)
{
    const char __far *rom = (const char __far *)MK_FP(0xC000, 0);
    unsigned offset, length = (unsigned)strlen(word);
    for (offset = 0; offset < 0x7F00U; ++offset)
        if (rom[offset] == word[0] && _fmemcmp(rom + offset, (const void __far *)word, length) == 0) return 1;
    return 0;
}

/* A Hercules card has memory at B800 once it is switched on; an MDA has none there. DOSBox-X in text mode does not
 * toggle the retrace bit, so this is asked when that test says no. */
static int has_second_page(void)
{
    volatile unsigned char __far *at = (volatile unsigned char __far *)MK_FP(0xB800, 0);
    unsigned char old, found;
    outp(0x3BF, 0x03);
    old = *at;
    *at = 0x5A;
    found = (unsigned char)(*at == 0x5A);
    *at = 0xA5;
    found = (unsigned char)(found && *at == 0xA5);
    *at = old;
    if (!found) outp(0x3BF, 0x00);
    return found;
}

/* The driver of the card in the machine, or -1 (MDA: text only). */
static int detect(void)
{
    union REGS regs;
    unsigned char first, i;
    unsigned spin;

    regs.w.ax = 0x1A00;                  /* display combination code: answered by VGA BIOSes */
    int86(0x10, &regs, &regs);
    if (regs.h.al == 0x1A && (regs.h.bl == 7 || regs.h.bl == 8 || regs.h.bl >= 0x0A))
        return vbe_mode_info(0x101, 0, 0) || bios_has("Tseng") ? KIND_SVGA256 : KIND_VGA;
    if (regs.h.al == 0x1A && (regs.h.bl == 4 || regs.h.bl == 5)) return KIND_EGA;
    regs.h.ah = 0x12;                    /* EGA information: unchanged BL means there is no EGA */
    regs.h.bl = 0x10;
    int86(0x10, &regs, &regs);
    if (regs.h.bl != 0x10) return KIND_EGA;
    int86(0x11, &regs, &regs);           /* equipment: bits 4-5 = 3 is a monochrome adapter */
    if ((regs.w.ax & 0x30) != 0x30) return KIND_CGA;
    /* A Hercules card toggles bit 7 of the status port with the vertical retrace; an MDA does not. */
    first = (unsigned char)(inp(0x3BA) & 0x80);
    for (i = 0; i < 4; ++i)
        for (spin = 0; spin < 0x8000U; ++spin)
            if ((unsigned char)(inp(0x3BA) & 0x80) != first) return KIND_HERCULES;
    return has_second_page() ? KIND_HERCULES : -1;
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
#if defined(__386__)
    if (kind == KIND_HERCULES || kind == KIND_EGA) return 0;   /* 16-bit routines and BIOS tables */
#endif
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

static int set_800x600(void)
{
    static const struct { const char *signature; unsigned char mode; } chips[] = {
        { "Tseng", 0x29 }, { "TRIDENT", 0x5B }, { "ATI", 0x54 }, { "OAK", 0x52 }, { "Oak", 0x52 },
        { "Paradise", 0x58 }, { "PARADISE", 0x58 }, { "WESTERN", 0x58 }, { "Cirrus", 0x58 }, { "CIRRUS", 0x58 },
        { 0, 0x58 } };                  /* last: a Paradise BIOS that does not name itself */
    union REGS regs;
    int i;

    regs.w.ax = 0x4F02;                  /* VESA: set mode 102h */
    regs.w.bx = 0x0102;
    int86(0x10, &regs, &regs);
    if (regs.w.ax == 0x004F && is_800_wide()) return 1;
    set_bios_mode(0x6A);
    if (is_800_wide()) return 1;
    for (i = 0; i < (int)(sizeof chips / sizeof chips[0]); ++i) {
        if (chips[i].signature != 0 && !bios_has(chips[i].signature)) continue;
        set_bios_mode(chips[i].mode);
        if (is_800_wide()) return 1;
    }
    return 0;
}

/* Sets a 256-colour mode through the VESA BIOS, or an ET4000's own mode. */
static int set_256(unsigned short vbe, unsigned short own, unsigned short width)
{
    union REGS regs;
    unsigned short granularity = 64, line = width;
    tseng = 0;
    current_bank = -1;
    pitch = width;
    if (vbe_mode_info(vbe, &granularity, &line)) {
        regs.w.ax = 0x4F02;
        regs.w.bx = vbe;
        int86(0x10, &regs, &regs);
        if (regs.w.ax == 0x004F) {
            bank_step = (unsigned short)(granularity ? 64 / granularity : 1);
            pitch = line;
            return 1;
        }
    }
    if (!bios_has("Tseng")) return 0;
    set_bios_mode(own);
    if (*(unsigned short __far *)MK_FP(0x40, 0x4A) != width / 8) return 0;
    tseng = 1;
    return 1;
}

static void use_driver(int kind)
{
    video = &drivers[kind];
    dwm_video_width = video->width;
    dwm_video_height = video->height;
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
            use_driver(KIND_VGA);
            set_bios_mode(0x12);
        }
        break;
    case KIND_SVGA256:
        if (!set_256(0x101, 0x2E, 640)) {
            use_driver(KIND_VGA);
            set_bios_mode(0x12);
        }
        break;
    case KIND_SVGA256_800:
        if (!set_256(0x103, 0x30, 800)) {
            use_driver(KIND_VGA);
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
    /* The engine needs lines as long as the screen is wide. */
    accelerated = (unsigned char)(video->depth == 8 && !dwm_video_no_acceleration && !tseng && pitch == video->width
                                  && bios_has("S3") && dwm_s3_start(video->width));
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

/* ---- colours ----------------------------------------------------------------------------------------------- */

static unsigned char colour_map[256];     /* palette index -> brightness (1-bit) or one of 16 (planar) */

void dwm_video_palette(void)
{
    static unsigned char sixteen[17];
    union REGS regs;
    struct SREGS segments;
    unsigned char __far *table;
    int i, j;

    for (i = 0; i < 256; ++i) {
        if (video->depth == 1) colour_map[i] = dwm_luminance((unsigned char)i);
        else {
            long best = 0x7FFFFFFFL;
            const unsigned char *a = dwm_palette + i * 3;
            for (j = 0; j < 16; ++j) {
                const unsigned char *b = dwm_palette + j * 3;
                long dr = a[0] - b[0], dg = a[1] - b[1], db = a[2] - b[2];
                long distance = 2 * dr * dr + 4 * dg * dg + 3 * db * db;
                if (distance < best) { best = distance; colour_map[i] = (unsigned char)j; }
            }
        }
    }
    if (video->depth == 1) return;
#if defined(__386__)
    /* The BIOS palette calls take real mode pointers; the DAC and attribute ports do the same. */
    if (video->kind != KIND_EGA) {
        (void)table;
        (void)sixteen;
        (void)regs;
        flat_palette(dwm_palette, video->depth == 4 ? 16 : 256, video->depth == 4);
        return;
    }
#endif
    segread(&segments);
    if (video->kind == KIND_EGA) {
        /* Six bits rgbRGB a colour: two bits of each gun. */
        for (i = 0; i < 16; ++i) {
            unsigned char value = 0;
            for (j = 0; j < 3; ++j) {
                unsigned char gun = (unsigned char)((dwm_palette[i * 3 + j] + 10) / 21);    /* 0..3 */
                if (gun & 2) value |= (unsigned char)(4 >> j);
                if (gun & 1) value |= (unsigned char)(32 >> j);
            }
            sixteen[i] = value;
        }
        table = sixteen;
        regs.w.ax = 0x1002;
        regs.w.dx = FP_OFF(table);
        segments.es = FP_SEG(table);
        int86x(0x10, &regs, &regs, &segments);
        return;
    }
    if (video->depth == 4) {
        /* The 16 attribute registers point at DAC entries 0..15. */
        for (i = 0; i < 16; ++i) sixteen[i] = (unsigned char)i;
        table = sixteen;
        regs.w.ax = 0x1002;
        regs.w.dx = FP_OFF(table);
        segments.es = FP_SEG(table);
        int86x(0x10, &regs, &regs, &segments);
    }
    table = dwm_palette;
    regs.w.ax = 0x1012;
    regs.w.bx = 0;
    regs.w.cx = video->depth == 4 ? 16 : 256;
    regs.w.dx = FP_OFF(table);
    segments.es = FP_SEG(table);
    int86x(0x10, &regs, &regs, &segments);
}

/* ---- pixels ------------------------------------------------------------------------------------------------ */

static unsigned char line_out[DWM_VIDEO_MAX_WIDTH];   /* one line of the flush, converted */

/* 1-bit: brightness with a 4 x 4 ordered dither; near black and near white stay solid so text stays clear. */
static void dither(const unsigned char __far *source, unsigned char *out, unsigned short x, unsigned short y,
                   unsigned short count)
{
    static const unsigned char bayer[4][4] = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
    const unsigned char *row = bayer[y & 3];
    unsigned short i;
    for (i = 0; i < count; ++i) {
        unsigned char level = colour_map[source[i]];
        if (level >= 176) out[i] = 1;
        else if (level <= 56) out[i] = 0;
        else out[i] = (unsigned char)((unsigned)(level - 56) > (unsigned)row[(x + i) & 3] * 8U);
    }
}

/* Packs count values of 0 or 1 into the line at x, keeping the other bits of the first and last byte. */
static void pack(volatile unsigned char __far *out, const unsigned char *source, unsigned short x, unsigned short count)
{
    unsigned char bits, mask;
    out += x >> 3;
    while (count > 0) {
        if ((x & 7) == 0 && count >= 8) {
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
            count -= 8;
        } else {
            /* A part of a byte: read it (which also loads the planar latches), change, write. */
            bits = *out;
            do {
                mask = (unsigned char)(0x80 >> (x & 7));
                if (*source++) bits |= mask;
                else bits &= (unsigned char)~mask;
                ++x;
                --count;
            } while ((x & 7) != 0 && count > 0);
            *out++ = bits;
        }
    }
}

/* 16 colours: the four planes one after the other. */
static void planar_line(const unsigned char __far *source, unsigned short x, unsigned short y, unsigned short count)
{
    static unsigned char bit[DWM_VIDEO_MAX_WIDTH];
    unsigned short i;
    unsigned char plane;
    unsigned char __far *out = row_of(y, 0);
    for (plane = 0; plane < 4; ++plane) {
        for (i = 0; i < count; ++i) bit[i] = (unsigned char)(colour_map[source[i]] & (1 << plane));
        outp(0x3C4, 2);
        outp(0x3C5, 1 << plane);
        outp(0x3CE, 4);
        outp(0x3CF, plane);
        pack(out, bit, x, count);
    }
    outp(0x3C4, 2);
    outp(0x3C5, 0x0F);
    outp(0x3CE, 4);
    outp(0x3CF, 0);
}

/* 256 colours: bytes, across the bank boundary when the line has one. */
static void banked_move(unsigned short x, unsigned short y, unsigned char __far *memory, unsigned short count, int read)
{
    unsigned long offset = (unsigned long)y * pitch + x;
    while (count > 0) {
        unsigned short start = (unsigned short)offset;
        unsigned long room = 0x10000UL - start;
        unsigned short part = count < room ? count : (unsigned short)room;
        select_bank((unsigned)(offset >> 16));
        if (read) _fmemcpy(memory, MK_FP(0xA000, start), part);
        else _fmemcpy(MK_FP(0xA000, start), memory, part);
        memory += part;
        offset += part;
        count -= part;
    }
}

void dwm_video_clear(unsigned short page)
{
    unsigned short y;
    if (video->kind == KIND_HERCULES) {
        hgc_asm_clear(page);
        return;
    }
    if (video->depth == 8) {
        _fmemset(line_out, 0, video->width);
        for (y = 0; y < video->height; ++y) banked_move(0, y, line_out, video->width, 0);
        return;
    }
    for (y = 0; y < video->height; ++y) _fmemset(row_of(y, 0), 0, video->width / 8U);
}

void dwm_video_copy_row(unsigned short y, unsigned short first_byte, const unsigned char __far *source, unsigned bytes)
{
    unsigned i, j;
    if (video->depth == 8) {
        for (i = 0; i < bytes; ++i)
            for (j = 0; j < 8; ++j) line_out[i * 8 + j] = (source[i] & (0x80 >> j)) ? 255 : 0;
        banked_move((unsigned short)(first_byte * 8), y, line_out, (unsigned short)(bytes * 8), 0);
        return;
    }
    _fmemcpy(row_of(y, 0) + first_byte, source, bytes);
    if (video->kind == KIND_HERCULES) _fmemcpy(row_of(y, 1) + first_byte, source, bytes);
}

void dwm_video_read_indices(unsigned short y, unsigned short page, unsigned char *line)
{
    unsigned short x;
    unsigned char plane;
    if (video->depth == 8) {
        banked_move(0, y, line, video->width, 1);
        return;
    }
    _fmemset(line, 0, video->width);
    for (plane = 0; plane < (video->depth == 4 ? 4 : 1); ++plane) {
        const unsigned char __far *row = row_of(y, page);
        if (video->depth == 4) {
            outp(0x3CE, 4);
            outp(0x3CF, plane);
        }
        for (x = 0; x < video->width; ++x)
            if (row[x >> 3] & (0x80 >> (x & 7))) line[x] |= (unsigned char)(video->depth == 4 ? 1 << plane : 15);
    }
    if (video->depth == 4) {
        outp(0x3CE, 4);
        outp(0x3CF, 0);
    }
}

/* Palette indices of one line, from anywhere in memory, on the screen. */
void dwm_video_flush_row(unsigned short sourceSegment, unsigned short sourceOffset, unsigned short sourceWidth,
                         unsigned short sourceRow, unsigned short sourceColumn, unsigned short x1, unsigned short x2,
                         unsigned short y, unsigned short page)
{
    const unsigned char __far *source;
    unsigned short count;

    if (y >= video->height) return;
    if (x2 >= video->width) x2 = (unsigned short)(video->width - 1);
    source = (const unsigned char __far *)MK_FP(sourceSegment,
                                                (unsigned short)(sourceOffset + sourceRow * sourceWidth + sourceColumn));
    count = (unsigned short)(x2 - x1 + 1);
    dwm_video_put_pixels(source, x1, y, count, page);
}

void dwm_video_put_pixels(const unsigned char __far *source, unsigned short x1, unsigned short y, unsigned short count,
                          unsigned short page)
{
    unsigned short x2 = (unsigned short)(x1 + count - 1);
    if (video->depth == 8) {
        banked_move(x1, y, (unsigned char __far *)source, count, 0);
    } else if (video->depth == 4) {
        planar_line(source, x1, y, count);
    } else {
        dither(source, line_out, x1, y, count);
        if (video->kind == KIND_HERCULES) {
            void __far *bytes = line_out;
            hgc_asm_flush_row(FP_SEG(bytes), FP_OFF(bytes), count, 0, 0, x1, x2, y, page);
        } else {
            pack(row_of(y, 0), line_out, x1, count);
        }
    }
}

void dwm_video_copy_rect(unsigned short sourcePage, unsigned short destinationPage, unsigned short x1,
                         unsigned short y1, unsigned short x2, unsigned short y2)
{
    if (video->kind == KIND_HERCULES) hgc_asm_copy_rect(sourcePage, destinationPage, x1, y1, x2, y2);
}
