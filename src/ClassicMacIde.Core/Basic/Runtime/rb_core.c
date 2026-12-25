/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include <stdlib.h>
#include "rb_core.h"

void (*rb_exit_hook)(void);
void (*rb_error_hook)(const char *message);

void rb_start(void)
{
    rcon_open();
}

void rb_end(void)
{
    if (rb_exit_hook) rb_exit_hook();
    rcon_close();
    exit(0);
}

void rb_write_number(int value)
{
    static char digits[7];
    unsigned char length = 0;
    unsigned int left = value < 0 ? 0u - (unsigned int)value : (unsigned int)value;
    if (value < 0) rcon_put('-');
    do {
        digits[length++] = (char)('0' + left % 10u);
        left /= 10u;
    } while (left);
    while (length) rcon_put(digits[--length]);
}

/* "Stopped in line 10 (main.bas)": on the console, or given to the error hook. */
static char report[80];
static unsigned char report_length;

static void add(const char *text)
{
    while (*text && report_length < sizeof report - 1) report[report_length++] = *text++;
    report[report_length] = 0;
}

static void place(const char *what, int line, unsigned char file)
{
    static char digits[7];
    char *end = digits + sizeof digits - 1;
    unsigned int left = (unsigned int)line;
    *end = 0;
    do {
        *--end = (char)('0' + left % 10u);
        left /= 10u;
    } while (left);
    report_length = 0;
    add(what);
    add(" in line ");
    add(end);
    add(" (");
    add(rb_file_names[file]);
    add(")");
}

static void show(void)
{
    if (rb_error_hook) {
        rb_error_hook(report);
        return;
    }
    if (rb_exit_hook) rb_exit_hook();
    if (rcon_column()) rcon_put('\n');
    rcon_write(report);
    rcon_put('\n');
}

void rb_stop(int line, unsigned char file)
{
    place("Stopped", line, file);
    show();
    rb_end();
}

void rb_error(unsigned char code, int line, unsigned char file)
{
    static char name[10] = "Error ";
    unsigned char at = 6;
    if (code >= 10) name[at++] = (char)('0' + code / 10);
    name[at++] = (char)('0' + code % 10);
    name[at] = 0;
    place(name, line, file);
    show();
    rcon_close();
    exit(1);
}

rb_i16 rb_div(rb_i16 a, rb_i16 b, int line, unsigned char file)
{
    if (!b) rb_error(RB_E_DIVIDE, line, file);
    if (b == -1) return RB_NEG(a);
    return (rb_i16)(a / b);
}

rb_i16 rb_mod(rb_i16 a, rb_i16 b, int line, unsigned char file)
{
    if (!b) rb_error(RB_E_DIVIDE, line, file);
    if (b == -1) return 0;
    return (rb_i16)(a % b);
}

rb_u16 rb_index(rb_i16 value, rb_i16 lower, rb_u16 count, int line, unsigned char file)
{
    rb_u16 offset = (rb_u16)((unsigned)value - (unsigned)lower);
    if (value < lower || offset >= count) rb_error(RB_E_SUBSCRIPT, line, file);
    return offset;
}

rb_i16 rb_shl(rb_i16 a, rb_i16 b)
{
    return (rb_u16)b < 16 ? RB_SHL(a, b) : 0;
}

rb_i16 rb_shr(rb_i16 a, rb_i16 b)
{
    return (rb_u16)b < 16 ? RB_SHR(a, b) : 0;
}

rb_i16 rb_abs(rb_i16 value)
{
    return value < 0 ? RB_NEG(value) : value;
}

rb_i16 rb_sgn(rb_i16 value)
{
    if (value > 0) return 1;
    if (value < 0) return -1;
    return 0;
}

rb_i16 rb_min(rb_i16 a, rb_i16 b)
{
    return a < b ? a : b;
}

rb_i16 rb_max(rb_i16 a, rb_i16 b)
{
    return a > b ? a : b;
}

rb_i16 rb_truth(int value)
{
    if (value) return -1;
    return 0;
}

void rb_locate(rb_i16 row, rb_i16 column)
{
    rcon_locate((unsigned char)(column > 0 ? column - 1 : rcon_column()),
                (unsigned char)(row > 0 ? row - 1 : rcon_row()));
}
