#ifndef CMS_RETRO_MSX_KEYS_H
#define CMS_RETRO_MSX_KEYS_H

/* Keyboard events from the MSX matrix. msx_read_event() returns one new key press at a time (with repeat while held):
 * the character (upper case letters come back in lower case unless SHIFT is held), 13 Return, 8 Backspace, 9 Tab,
 * 27 Esc, 127 Delete, MSX_KEY_STOP, MSX_KEY_UP..RIGHT (272..275), MSX_KEY_F1..F5 (276..280), or 0. */

#include "retro_msx.h"

#define MSX_KEY_UP    272
#define MSX_KEY_DOWN  273
#define MSX_KEY_LEFT  274
#define MSX_KEY_RIGHT 275
#define MSX_KEY_F1    276
#define MSX_KEY_STOP  300
#define MSX_KEY_HOME  301

static const char msx_plain[49] = "0123456789-=\\[];'`,./\0abcdefghijklmnopqrstuvwxyz";
static const char msx_shift[49] = ")!@#$%^&*(_+|{}:\"~<>?\0ABCDEFGHIJKLMNOPQRSTUVWXYZ";

static unsigned char msx_previous[9];
static unsigned int msx_held;
static unsigned int msx_held_at;
static unsigned int msx_scanned_at;
static unsigned int msx_pending;

static unsigned int msx_translate_plain(unsigned char row, unsigned char bit, unsigned char shift)
{
    unsigned char index;
    if (row < 6) {
        index = (unsigned char)(row * 8 + bit);
        return (unsigned char)(shift ? msx_shift[index] : msx_plain[index]);
    }
    if (row == 6) return bit >= 5 ? (unsigned int)(MSX_KEY_F1 + bit - 5) : 0;
    if (row == 7) {
        static const unsigned int row7[8] = { MSX_KEY_F1 + 3, MSX_KEY_F1 + 4, 27, 9, MSX_KEY_STOP, 8, 0, 13 };
        return row7[bit];
    }
    {
        static const unsigned int row8[8] = { ' ', MSX_KEY_HOME, 0, 127, MSX_KEY_LEFT, MSX_KEY_UP, MSX_KEY_DOWN, MSX_KEY_RIGHT };
        return row8[bit];
    }
}

/* With CTRL held a letter gives its control code (CTRL+A is 1). */
static unsigned int msx_translate(unsigned char row, unsigned char bit, unsigned char shift)
{
    unsigned int key = msx_translate_plain(row, bit, shift);
    if (msx_key_row(6) & 2) {
        if (key >= 'a' && key <= 'z') return key - 'a' + 1;
        if (key >= 'A' && key <= 'Z') return key - 'A' + 1;
    }
    return key;
}

/* Reads the matrix once per frame and remembers the newest key event. */
static void msx_scan_keys(void)
{
    unsigned char row, bit, now, fresh, shift;
    unsigned int key;
    if (msx_scanned_at == MSX_JIFFY) return;
    msx_scanned_at = MSX_JIFFY;
    shift = (unsigned char)(msx_key_row(6) & 1);
    for (row = 0; row < 9; ++row) {
        now = msx_key_row(row);
        fresh = (unsigned char)(now & ~msx_previous[row]);
        msx_previous[row] = now;
        if (!fresh) continue;
        for (bit = 0; bit < 8; ++bit) {
            if (!(fresh & (1 << bit))) continue;
            key = msx_translate(row, bit, shift);
            if (!key) continue;
            msx_pending = key;
            msx_held = (unsigned int)row << 8 | (1 << bit);
            msx_held_at = MSX_JIFFY;
        }
    }
    if (msx_held) {
        row = (unsigned char)(msx_held >> 8);
        bit = (unsigned char)msx_held;
        if (!(msx_previous[row] & bit)) msx_held = 0;
        else if ((unsigned int)(MSX_JIFFY - msx_held_at) >= 24) {
            unsigned char index = 0;
            while (!(bit & (1 << index))) ++index;
            msx_pending = msx_translate(row, index, shift);
            msx_held_at = MSX_JIFFY - 20;
        }
    }
}

static unsigned int msx_read_event(void)
{
    unsigned int key;
    msx_scan_keys();
    key = msx_pending;
    msx_pending = 0;
    return key;
}

#endif
