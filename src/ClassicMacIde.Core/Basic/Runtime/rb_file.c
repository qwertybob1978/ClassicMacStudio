/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "rb_file.h"

static void check(int result, int line, unsigned char file)
{
    if (result) rb_error((unsigned char)result, line, file);
}

void rb_file_open(rb_i16 number, const char *name, unsigned char mode, int line, unsigned char file)
{
    check(rfile_open(number, name, mode), line, file);
}

void rb_file_kill(const char *name, int line, unsigned char file)
{
    check(rfile_remove(name), line, file);
}

void rb_file_text(rb_i16 number, const char *text, int line, unsigned char file)
{
    check(rfile_write(number, text), line, file);
}

void rb_file_quoted(rb_i16 number, const char *text, int line, unsigned char file)
{
    check(rfile_write(number, "\""), line, file);
    check(rfile_write(number, text), line, file);
    check(rfile_write(number, "\""), line, file);
}

void rb_file_number(rb_i16 number, rb_i16 value, int line, unsigned char file)
{
    static char digits[8];
    char *end = digits + sizeof digits - 1;
    unsigned int left = value < 0 ? 0u - (unsigned int)value : (unsigned int)value;
    *end = 0;
    do {
        *--end = (char)('0' + left % 10u);
        left /= 10u;
    } while (left);
    if (value < 0) *--end = '-';
    check(rfile_write(number, end), line, file);
}

void rb_file_zone(rb_i16 number, int line, unsigned char file)
{
    do {
        check(rfile_write(number, " "), line, file);
    } while (rfile_column(number) % 14);
}

void rb_file_newline(rb_i16 number, int line, unsigned char file)
{
    check(rfile_write(number, "\n"), line, file);
}

void rb_file_line(rb_i16 number, char *buffer, unsigned char capacity, int line, unsigned char file)
{
    check(rfile_read_line(number, buffer, capacity + 1), line, file);
}

void rb_file_item(rb_i16 number, char *buffer, unsigned char capacity, int line, unsigned char file)
{
    check(rfile_read_item(number, buffer, capacity + 1), line, file);
}

rb_i16 rb_file_read_number(rb_i16 number, int line, unsigned char file)
{
    static char text[16];
    const char *at = text;
    unsigned int value = 0;
    unsigned char negative;
    check(rfile_read_item(number, text, (int)sizeof text), line, file);
    negative = (unsigned char)(*at == '-');
    if (*at == '-' || *at == '+') ++at;
    while (*at >= '0' && *at <= '9') value = value * 10u + (unsigned int)(*at++ - '0');
    return (rb_i16)(negative ? 0u - value : value);
}

rb_i16 rb_file_eof(rb_i16 number, int line, unsigned char file)
{
    if (number < 1 || number > RFILE_MAX) rb_error(RFILE_E_NUMBER, line, file);
    if (rfile_eof(number)) return -1;
    return 0;
}
