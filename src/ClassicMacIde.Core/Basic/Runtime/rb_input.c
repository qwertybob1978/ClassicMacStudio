/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include <string.h>
#include "rb_input.h"
#include "rb_str.h"

#if defined(__CC65__) || defined(__Z88DK) || defined(__SCCZ80) || defined(__SDCC)
#define LINE_SIZE 128
#else
#define LINE_SIZE 256
#endif

static char typed[LINE_SIZE];
static char field[LINE_SIZE];
static const char *rest;
static unsigned char bad;

void rb_input_line(const char *prompt, unsigned char question)
{
    rcon_write(prompt);
    if (question) rcon_write("? ");
    rcon_read_line(typed, LINE_SIZE);
    rest = typed;
    bad = 0;
}

/* The next value of the typed line, without surrounding spaces or quotes. */
static void next_field(void)
{
    unsigned int length = 0;
    field[0] = 0;
    if (!rest) {
        bad = 1;
        return;
    }
    while (*rest == ' ') ++rest;
    if (*rest == '"') {
        for (++rest; *rest && *rest != '"'; ++rest) field[length++] = *rest;
        if (*rest) ++rest;
        while (*rest == ' ') ++rest;
    } else {
        while (*rest && *rest != ',') field[length++] = *rest++;
        while (length && field[length - 1] == ' ') --length;
    }
    field[length] = 0;
    if (*rest == ',') {
        ++rest;
    } else {
        if (*rest) bad = 1;
        rest = 0;
    }
}

static rb_i16 number_field(void)
{
    rb_i16 value = 0;
    int used;
    next_field();
    if (!field[0]) return 0; /* Enter alone gives 0 */
    used = rb_parse(field, &value);
    if (!used || field[used]) bad = 1;
    return value;
}

void rb_input_number(rb_i16 *value)
{
    *value = number_field();
}

void rb_input_byte(rb_u8 *value)
{
    rb_i16 number = number_field();
    if (number < 0 || number > 255) bad = 1;
    *value = (rb_u8)number;
}

void rb_input_text(char *to, rb_u8 capacity)
{
    next_field();
    if (strlen(field) > capacity) {
        bad = 1;
        return;
    }
    strcpy(to, field);
}

unsigned char rb_input_done(void)
{
    if (!bad && !rest) return 1;
    rcon_write("?Redo from start\n");
    return 0;
}

void rb_line_input(const char *prompt, char *to, rb_u8 capacity)
{
    unsigned int size = (unsigned int)capacity + 1;
    rcon_write(prompt);
    rcon_read_line(typed, size < LINE_SIZE ? (int)size : LINE_SIZE);
    strcpy(to, typed);
}

void rb_inkey(char *to)
{
    to[0] = (char)rcon_key();
    to[1] = 0;
}

void rb_keys(char *to, rb_u8 capacity, rb_i16 count, int line, unsigned char file)
{
    unsigned int at;
    if (count < 0 || (unsigned int)count > capacity) rb_error(RB_E_ILLEGAL, line, file);
    for (at = 0; at < (unsigned int)count; ++at) to[at] = (char)rcon_wait_key();
    to[at] = 0;
}
