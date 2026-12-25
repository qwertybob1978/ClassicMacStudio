/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "rb_data.h"
#include "rb_str.h"

static const char *const *data;
static unsigned int total, position;

void rb_data_start(const char *const *items, unsigned int count)
{
    data = items;
    total = count;
    position = 0;
}

void rb_restore(unsigned int index)
{
    position = index;
}

static const char *next(int line, unsigned char file)
{
    if (position >= total) rb_error(RB_E_DATA, line, file);
    return data[position++];
}

rb_i16 rb_read_number(int line, unsigned char file)
{
    const char *text = next(line, file);
    rb_i16 value = 0;
    int used;
    if (!*text) return 0;
    used = rb_parse(text, &value);
    if (!used || text[used]) rb_error(RB_E_TYPE, line, file);
    return value;
}

rb_u8 rb_read_byte(int line, unsigned char file)
{
    rb_i16 value = rb_read_number(line, file);
    if (value < 0 || value > 255) rb_error(RB_E_OVERFLOW, line, file);
    return (rb_u8)value;
}

void rb_read_text(char *to, rb_u8 capacity, int line, unsigned char file)
{
    rb_str_set(to, capacity, next(line, file), line, file);
}
