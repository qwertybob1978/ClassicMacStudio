#ifndef CMS_RETRO_GFX_H
#define CMS_RETRO_GFX_H

/* Graphics level of the portable game layer (retro_game.h is the character-cell level).
 *
 * Logical screen: 256 x 192 pixels = 32 x 24 tiles of 8 x 8. It fits every target: Apple II Hi-Res (280 x 192),
 * C64 (320 x 200), DOS CGA/EGA/VGA/Hercules, Amiga (320 x 256 and up), Macintosh (512 x 342 and up). Backends
 * centre it and scale it by an integer factor when the hardware screen is much larger; they never stretch it.
 *
 * Colours are 16 logical indices (the order below). Each backend maps them to the nearest hardware colour and
 * dithers or hatches on monochrome and few-colour screens, so engines write the same code everywhere.
 *
 * Tiles are 8 x 8, one byte per pixel (logical colour index 0..15; 255 = transparent for sprites). Backends
 * convert them to their native layout once, in retro_gfx_define_tile(). Sprites are 8 x 8 tiles drawn at any
 * pixel position, 1..4 tiles wide/high via retro_gfx_sprite_ex(). Sprites may be hardware sprites or software
 * blits; engines must not depend on which.
 *
 * Text uses the built-in 8 x 8 font (ASCII 32..126) at tile coordinates.
 *
 * Every drawing call may be buffered. retro_gfx_present() shows the frame (and waits for the vertical blank or the
 * scheduler tick when the platform has one).
 */

enum
{
    RETRO_BLACK = 0, RETRO_WHITE, RETRO_RED, RETRO_CYAN, RETRO_PURPLE, RETRO_GREEN, RETRO_BLUE, RETRO_YELLOW,
    RETRO_ORANGE, RETRO_BROWN, RETRO_PINK, RETRO_DARK_GREY, RETRO_GREY, RETRO_LIGHT_GREEN, RETRO_LIGHT_BLUE,
    RETRO_LIGHT_GREY,
    RETRO_TRANSPARENT = 255
};

#define RETRO_GFX_WIDTH  256
#define RETRO_GFX_HEIGHT 192
#define RETRO_GFX_COLS   32
#define RETRO_GFX_ROWS   24
#define RETRO_GFX_MAX_TILES 256
#define RETRO_GFX_MAX_SPRITES 16

typedef struct RetroGfxInfo
{
    unsigned short native_width;     /* hardware pixels used */
    unsigned short native_height;
    unsigned char colors;            /* simultaneous colours: 2, 4, 16, 256 ... (255 = more) */
    unsigned char scale;             /* integer scale from logical to native */
    unsigned char hardware_sprites;  /* 1 when sprites are real hardware sprites */
    unsigned char dithered;          /* 1 when logical colours are dithered/hatched */
    unsigned char pixel_aspect_x100; /* pixel width / height * 100 on the display (100 = square) */
} RetroGfxInfo;

/* Returns 0 on success. Enters the graphics mode / opens the window. */
int retro_gfx_open(const char *title);
void retro_gfx_close(void);
void retro_gfx_get_info(RetroGfxInfo *info);

/* Tile set: pixels is 64 bytes, row-major, values 0..15 or RETRO_TRANSPARENT. */
void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64]);

void retro_gfx_clear(unsigned char color);
void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id);
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color);
void retro_gfx_frame(short x, short y, short w, short h, unsigned char color);
void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color);
/* Text replaces whole 8x8 cells: the glyph in `color` on black (colour 0). Pad lines with spaces to clear old text. */
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text);

/* 1-bit screens (Hercules, compact Macintosh). A game that brings art drawn for them registers a native bitmap for a
 * block of tile ids: cells_wide x cells_high cells of RETRO_MONO_CW x RETRO_MONO_CH pixels, row_bytes bytes per pixel
 * row, bit 7 leftmost, 1 = lit; ids run row by row from `id`. Call it after retro_gfx_open() and before drawing. The
 * first call switches to the whole native screen (on a colour Macintosh it does nothing). The bitmap must stay valid. */
#if defined(GFX_HERC) || defined(macintosh) || defined(RETRO_HOST_MONO)
#define RETRO_GFX_MONO_ART 1
#if defined(GFX_HERC) || (defined(RETRO_HOST_MONO) && RETRO_HOST_MONO == 2)
#define RETRO_MONO_CW 22
#else
#define RETRO_MONO_CW 16
#endif
#define RETRO_MONO_CH 14
/* mask marks the opaque pixels of a sprite picture (same layout as bits), 0 for a picture without holes. */
void retro_gfx_mono_picture(unsigned char id, const unsigned char *bits, const unsigned char *mask,
                            unsigned char row_bytes, unsigned char cells_wide, unsigned char cells_high);
/* Switches to the native screen without pictures, for games drawn with text, fills, frames and lines only. */
void retro_gfx_mono_begin(void);
/* 1 once the native 1-bit screen is in use (0 on a colour Macintosh), for games that pick other colours for it. */
int retro_gfx_mono_active(void);
#endif

/* The Atari ST's monochrome monitor (640 x 400): the full-screen backend with its own 16 x 14 1-bit art. */
#if defined(__atarist__) && defined(RETRO_ST_MONO) && defined(__has_include)
#if __has_include("retro_gfx_atarist.c")
#define RETRO_GFX_MONO_ART 1
#define RETRO_MONO_CW 16
#define RETRO_MONO_CH 14
void retro_gfx_mono_picture(unsigned char id, const unsigned char *bits, const unsigned char *mask,
                            unsigned char row_bytes, unsigned char cells_wide, unsigned char cells_high);
void retro_gfx_mono_begin(void);
int retro_gfx_mono_active(void);
#endif
#endif

/* High-resolution editions (RETRO_HIRES, set on top of this header by the project: the Amiga interlaced Workbench window),
 * 16 x 16 screen pixels per cell: a game that brings colour art drawn
 * for them (hires_art.h, one byte per pixel, 0..15 or RETRO_TRANSPARENT) registers it for a block of tile ids in the same
 * way; retro_gfx_define_tile() then leaves those ids alone. Lines and text are drawn at the screen's own pixels. */
#ifdef RETRO_HIRES
#define RETRO_GFX_MONO_ART 1
#define retro_gfx_mono_begin() ((void)0)
#define retro_gfx_mono_active() 0
void retro_gfx_native_picture(unsigned char id, const unsigned char *pixels, unsigned char cells_wide, unsigned char cells_high);
#endif

/* Sprites: slot 0..RETRO_GFX_MAX_SPRITES-1, pixel position (may be partly off screen), tile id of the top-left
 * tile; w_tiles x h_tiles tiles are taken from consecutive ids in row-major order. id = 255 hides the slot. */
void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id);
void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id,
                         unsigned char w_tiles, unsigned char h_tiles);

/* Show the frame; waits for the next refresh/tick where one exists. */
void retro_gfx_present(void);
void retro_gfx_beep(void);
#if defined(__GAMEGEAR__)
/* Word-wrapped text on the Game Gear's 20 tiles: exactly `rows` rows from (col, row), each blank to the right edge. */
void retro_sega_wrap(unsigned char col, unsigned char row, unsigned char color, const char *text, unsigned char rows);
#endif

/* Background sound, used by retro_sound.h. Starts (or retriggers) a tone on a voice, or silences the voice with note 0.
 * voice 0 carries the tune, voice 1 the effects; backends with a single voice (RETRO_GFX_VOICES 1) sound both on it.
 * note is a MIDI note (1..127), noise asks for a noise-like sound where the chip has one. Backends that cannot sound in
 * the background (RETRO_GFX_VOICES 0, the Apple II speaker) hold the program for about one frame per call instead. */
#ifndef RETRO_GFX_VOICES
#if defined(RETRO_SOUND_MULTI) && defined(__AMIGA__)
/* Full music edition (RETRO_SOUND_MULTI, set by the build from game_sound.h): every hardware voice is used. The last
 * RETRO_GFX_FX_VOICES voices are reserved for effects; RETRO_GFX_SHARED_VOICES voices just before them carry the least
 * important tune track until an effect steals them (retro_sound.h). Amiga: Paula channels 1..3 tune, channel 4 effects. */
#define RETRO_GFX_VOICES 4
#define RETRO_GFX_FX_VOICES 1
#define RETRO_GFX_SHARED_VOICES 0
#elif defined(RETRO_SOUND_MULTI) && defined(__C64__)
/* Commodore 64: one SID (3 voices: two tune voices and a stealable third) or, on the Commodore 64 Ultimate, RETRO_C64_SIDS
 * SIDs (1, 2, 4 or 8; the sound layer reserves the last SIDs for effects, see the budget table in the developer manual). */
#ifndef RETRO_C64_SIDS
#define RETRO_C64_SIDS 1
#endif
#define RETRO_GFX_VOICES (3 * RETRO_C64_SIDS)
#if RETRO_C64_SIDS == 1
#define RETRO_GFX_FX_VOICES 0
#define RETRO_GFX_SHARED_VOICES 1
#elif RETRO_C64_SIDS == 2
#define RETRO_GFX_FX_VOICES 1
#define RETRO_GFX_SHARED_VOICES 1
#elif RETRO_C64_SIDS == 4
#define RETRO_GFX_FX_VOICES 3
#define RETRO_GFX_SHARED_VOICES 0
#else
#define RETRO_GFX_FX_VOICES 6
#define RETRO_GFX_SHARED_VOICES 0
#endif
#elif defined(RETRO_SOUND_MULTI) && defined(__atarist__)
/* Atari ST: the three YM2149 channels, two tune voices and one reserved for effects. */
#define RETRO_GFX_VOICES 3
#define RETRO_GFX_FX_VOICES 1
#define RETRO_GFX_SHARED_VOICES 0
#elif defined(__AMIGA__) || defined(__atarist__) || defined(__ATARI__) || defined(__NES__) || defined(__SMS__) || defined(__LYNX__) || defined(RETRO_SPEC_128)
#define RETRO_GFX_VOICES 2
#elif defined(__MSX__)
#define RETRO_GFX_VOICES 2
#elif defined(__APPLE2__) || defined(__APPLE2ENH__) || defined(__SPECTRUM__) || defined(SPECTRUM)
#define RETRO_GFX_VOICES 0
#else
#define RETRO_GFX_VOICES 1
#endif
#endif
/* In the full music edition an effect plays on a voice with this flag added to the voice number, so a backend can use an
 * effect timbre (noise, fast decay) on any voice. */
#define RETRO_GFX_VOICE_FX 0x80
void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise);

/* Same events as retro_game.h: a character, RETRO_REDRAW, RETRO_QUIT, or 0. Cursor keys return 'w','a','s','d';
 * joystick/mouse buttons map to ' ' (fire) and 'e'; see the DOS mouse notes below. */
int retro_gfx_poll_key(void);
/* Physical keyboard events for the configurable input layer; arrows are 272..275, F1..F10 276..285. */
#define RETRO_GFX_PHYSICAL_KEYS 1
int retro_gfx_input_key(void);

#if defined(__DOS__)
/* Mouse (DOS, INT 33h through dos_mouse.h). Without a driver nothing changes: the calls report "no mouse" and the
 * keyboard keeps working. A pointer arrow is drawn into the frame while a mouse is present.
 *
 * retro_gfx_poll_key() turns a left click into ' ', a right click into 'e', or - when click hotspots are set - into
 * the key of the hotspot under the pointer, so keyboard driven games become clickable without further code.
 * Games with a pointer interface read the pointer with retro_gfx_mouse() instead: x and y are logical pixels of the
 * 256 x 192 frame, buttons are the held DOSMOUSE_* bits, pressed holds the buttons clicked since the last call. */
typedef struct RetroGfxMouse
{
    short x, y;
    unsigned char buttons, pressed, present, inside;
} RetroGfxMouse;

/* A rectangle of 8 x 8 cells (same grid as retro_gfx_text) that stands for a key. The list must stay valid. */
typedef struct RetroGfxHotspot
{
    unsigned char col, row, w, h;
    int key;
} RetroGfxHotspot;

#define RETRO_GFX_HOT(col, row, w, key) { (col), (row), (w), 1, (key) }

#if defined(GFX_HERC)
/* Hercules, emulators only (DOS variable CSEMU=1 or a MOUSE.CAL file): two-click corner calibration of the pointer
 * position (also on F9 in retro_gfx_poll_key(), which then returns RETRO_REDRAW). Kept in MOUSE.CAL. Returns 1 when
 * stored; 0 on real hardware, where the driver's coordinates are trusted. */
extern int retro_gfx_mouse_calibrate(void);
#endif
extern int retro_gfx_mouse(RetroGfxMouse *mouse);                 /* returns 1 when a mouse is present */
extern void retro_gfx_mouse_show(int visible);                    /* the pointer arrow; shown by default */
extern void retro_gfx_mouse_hotspots(const RetroGfxHotspot *list, unsigned char count);
#endif

#endif
