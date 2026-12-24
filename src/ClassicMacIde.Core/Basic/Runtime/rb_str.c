/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include <string.h>
#include "rb_str.h"

void rb_str_set(char *to, rb_u8 capacity, const char *from, int line, unsigned char file)
{
    unsigned int length = strlen(from);
    if (length > capacity) rb_error(RB_E_LENGTH, line, file);
    memmove(to, from, length + 1);
}

void rb_str_append(char *to, rb_u8 capacity, const char *from, int line, unsigned char file)
{
    unsigned int used = strlen(to);
    unsigned int length = strlen(from);
    if (used + length > capacity) rb_error(RB_E_LENGTH, line, file);
    memmove(to + used, from, length);
    to[used + length] = 0;
}

/* count characters of from, starting at position start (from 0), into to. */
static void take(char *to, rb_u8 capacity, const char *from, unsigned int start, unsigned int count, int line, unsigned char file)
{
    unsigned int length = strlen(from);
    if (start > length) start = length;
    if (count > length - start) count = length - start;
    if (count > capacity) rb_error(RB_E_LENGTH, line, file);
    memmove(to, from + start, count);
    to[count] = 0;
}

void rb_left(char *to, rb_u8 capacity, const char *from, rb_i16 count, int line, unsigned char file)
{
    if (count < 0) rb_error(RB_E_ILLEGAL, line, file);
    take(to, capacity, from, 0, (unsigned int)count, line, file);
}

void rb_right(char *to, rb_u8 capacity, const char *from, rb_i16 count, int line, unsigned char file)
{
    unsigned int length = strlen(from);
    if (count < 0) rb_error(RB_E_ILLEGAL, line, file);
    take(to, capacity, from, (unsigned int)count < length ? length - (unsigned int)count : 0, (unsigned int)count, line, file);
}

void rb_mid(char *to, rb_u8 capacity, const char *from, rb_i16 start, rb_i16 count, int line, unsigned char file)
{
    if (start < 1 || count < 0) rb_error(RB_E_ILLEGAL, line, file);
    take(to, capacity, from, (unsigned int)start - 1, (unsigned int)count, line, file);
}

void rb_mid_set(char *to, rb_i16 start, rb_i16 count, const char *from, int line, unsigned char file)
{
    unsigned int length = strlen(to);
    unsigned int at = (unsigned int)start - 1;
    if (start < 1 || (unsigned int)start > length || count < 0) rb_error(RB_E_ILLEGAL, line, file);
    while (count && at < length && *from) {
        to[at++] = *from++;
        --count;
    }
}

void rb_chr(char *to, rb_i16 code, int line, unsigned char file)
{
    if (code < 1 || code > 255) rb_error(RB_E_ILLEGAL, line, file);
    to[0] = (char)code;
    to[1] = 0;
}

static void digits(char *to, unsigned int value, unsigned int base)
{
    static char reversed[6];
    unsigned char length = 0;
    do {
        reversed[length++] = "0123456789ABCDEF"[value % base];
        value /= base;
    } while (value);
    while (length) *to++ = reversed[--length];
    *to = 0;
}

void rb_str_number(char *to, rb_i16 value)
{
    *to = value < 0 ? '-' : ' ';
    digits(to + 1, value < 0 ? 0u - (unsigned int)value : (unsigned int)value, 10);
}

void rb_hex(char *to, rb_i16 value)
{
    digits(to, (rb_u16)value, 16);
}

void rb_ucase(char *to, const char *from)
{
    char c;
    do {
        c = *from++;
        if (c >= 'a' && c <= 'z') c = (char)(c - 'a' + 'A');
        *to++ = c;
    } while (c);
}

void rb_lcase(char *to, const char *from)
{
    char c;
    do {
        c = *from++;
        if (c >= 'A' && c <= 'Z') c = (char)(c - 'A' + 'a');
        *to++ = c;
    } while (c);
}

void rb_ltrim(char *to, const char *from)
{
    while (*from == ' ') ++from;
    memmove(to, from, strlen(from) + 1);
}

void rb_rtrim(char *to, const char *from)
{
    unsigned int length = strlen(from);
    while (length && from[length - 1] == ' ') --length;
    memmove(to, from, length);
    to[length] = 0;
}

void rb_repeat(char *to, rb_u8 capacity, rb_i16 count, rb_i16 code, int line, unsigned char file)
{
    if (count < 0 || code < 1 || code > 255) rb_error(RB_E_ILLEGAL, line, file);
    if ((unsigned int)count > capacity) rb_error(RB_E_LENGTH, line, file);
    memset(to, code, (unsigned int)count);
    to[count] = 0;
}

rb_i16 rb_asc(const char *text, int line, unsigned char file)
{
    if (!*text) rb_error(RB_E_ILLEGAL, line, file);
    return (rb_i16)(unsigned char)*text;
}

rb_i16 rb_instr(rb_i16 start, const char *text, const char *find, int line, unsigned char file)
{
    const char *found;
    if (start < 1) rb_error(RB_E_ILLEGAL, line, file);
    if ((unsigned int)start > strlen(text)) return 0;
    if (!*find) return start;
    found = strstr(text + start - 1, find);
    return found ? (rb_i16)(found - text + 1) : 0;
}

int rb_parse(const char *text, rb_i16 *value)
{
    const char *at = text;
    unsigned int number = 0, base = 10, digit, limit;
    unsigned char negative = 0, any = 0;
    while (*at == ' ') ++at;
    if (*at == '-' || *at == '+') negative = (unsigned char)(*at++ == '-');
    if (at[0] == '&' && (at[1] == 'H' || at[1] == 'h')) {
        base = 16;
        at += 2;
    }
    limit = base == 16 ? 0xFFFFu : negative ? 32768u : 32767u;
    for (;; ++at) {
        if (*at >= '0' && *at <= '9') digit = (unsigned int)(*at - '0');
        else if (base == 16 && *at >= 'A' && *at <= 'F') digit = (unsigned int)(*at - 'A' + 10);
        else if (base == 16 && *at >= 'a' && *at <= 'f') digit = (unsigned int)(*at - 'a' + 10);
        else break;
        if (number > (limit - digit) / base) return 0;
        number = number * base + digit;
        any = 1;
    }
    if (!any) return 0;
    *value = (rb_i16)(negative ? 0u - number : number);
    return (int)(at - text);
}

rb_i16 rb_val(const char *text)
{
    rb_i16 value = 0;
    rb_parse(text, &value);
    return value;
}
