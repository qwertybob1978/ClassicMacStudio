/* The part of the C library a ClassicStudio Mega Drive program has: memory and string functions, sprintf, a random
 * number generator and a simple allocator (free() does nothing). */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

void *memset(void *to, int value, size_t count)
{
    unsigned char *at = to;
    while (count--) *at++ = (unsigned char)value;
    return to;
}

void *memcpy(void *to, const void *from, size_t count)
{
    unsigned char *at = to;
    const unsigned char *source = from;
    while (count--) *at++ = *source++;
    return to;
}

void *memmove(void *to, const void *from, size_t count)
{
    unsigned char *at = to;
    const unsigned char *source = from;
    if (at <= source) return memcpy(to, from, count);
    at += count;
    source += count;
    while (count--) *--at = *--source;
    return to;
}

int memcmp(const void *a, const void *b, size_t count)
{
    const unsigned char *x = a, *y = b;
    for (; count; --count, ++x, ++y) if (*x != *y) return *x - *y;
    return 0;
}

size_t strlen(const char *text)
{
    const char *at = text;
    while (*at) ++at;
    return (size_t)(at - text);
}

char *strcpy(char *to, const char *from)
{
    char *at = to;
    while ((*at++ = *from++) != 0) {}
    return to;
}

char *strncpy(char *to, const char *from, size_t count)
{
    size_t i;
    for (i = 0; i < count && from[i]; ++i) to[i] = from[i];
    for (; i < count; ++i) to[i] = 0;
    return to;
}

char *strcat(char *to, const char *from)
{
    strcpy(to + strlen(to), from);
    return to;
}

int strncmp(const char *a, const char *b, size_t count)
{
    for (; count; --count, ++a, ++b) if (*a != *b || !*a) return (unsigned char)*a - (unsigned char)*b;
    return 0;
}

int strcmp(const char *a, const char *b) { return strncmp(a, b, (size_t)-1); }

char *strchr(const char *text, int c)
{
    for (;; ++text) {
        if (*text == (char)c) return (char *)text;
        if (!*text) return 0;
    }
}

char *strstr(const char *text, const char *part)
{
    size_t length = strlen(part);
    for (; *text; ++text)
        if (!strncmp(text, part, length)) return (char *)text;
    return length ? 0 : (char *)text;
}

int abs(int value) { return value < 0 ? -value : value; }

int atoi(const char *text)
{
    int value = 0, sign = 1;
    while (*text == ' ') ++text;
    if (*text == '-') { sign = -1; ++text; }
    while (*text >= '0' && *text <= '9') value = value * 10 + (*text++ - '0');
    return value * sign;
}

static unsigned long random_state = 1;
int rand(void)
{
    random_state = random_state * 1103515245UL + 12345UL;
    return (int)((random_state >> 16) & RAND_MAX);
}
void srand(unsigned int seed) { random_state = seed; }

extern char __heap_start[];
void *malloc(size_t size)
{
    static char *next;
    char *block;
    if (!next) next = __heap_start;
    size = (size + 1) & ~(size_t)1;
    /* The top 2 KB of RAM belong to the stack. */
    if (size > (size_t)((char *)0x00FFF600 - next)) return 0;
    block = next;
    next += size;
    return block;
}
void free(void *block) { (void)block; }

typedef struct { char *at; size_t room, length; } Output;

static void emit(Output *out, char c)
{
    if (out->length + 1 < out->room) out->at[out->length] = c;
    ++out->length;
}

int vsnprintf(char *to, size_t size, const char *format, va_list arguments)
{
    Output out = {to, size, 0};
    while (*format) {
        char digits[12], pad = ' ', c = *format++;
        const char *text = digits;
        int left = 0, width = 0, length = 0, negative = 0;
        unsigned long value;
        if (c != '%') { emit(&out, c); continue; }
        for (;; ++format) {
            if (*format == '-') left = 1;
            else if (*format == '0') pad = '0';
            else break;
        }
        if (*format == '*') { width = va_arg(arguments, int); ++format; }
        while (*format >= '0' && *format <= '9') width = width * 10 + (*format++ - '0');
        while (*format == 'l' || *format == 'h') ++format;
        c = *format++;
        if (c == 's') { text = va_arg(arguments, const char *); length = (int)strlen(text); }
        else if (c == 'c') { digits[0] = (char)va_arg(arguments, int); length = 1; }
        else if (c == 'd' || c == 'i' || c == 'u' || c == 'x' || c == 'X') {
            unsigned base = (c == 'x' || c == 'X') ? 16 : 10;
            char reversed[12];
            int n = 0, i;
            value = va_arg(arguments, unsigned long); /* int and long are both 32 bits here */
            if ((c == 'd' || c == 'i') && (long)value < 0) { negative = 1; value = 0 - value; }
            do { reversed[n++] = (c == 'X' ? "0123456789ABCDEF" : "0123456789abcdef")[value % base]; value /= base; } while (value);
            for (i = 0; i < n; ++i) digits[i] = reversed[n - 1 - i];
            length = n;
        }
        else { digits[0] = c; length = 1; }
        width -= length + negative;
        if (negative && pad == '0') emit(&out, '-');
        if (!left) while (width-- > 0) emit(&out, pad);
        if (negative && pad != '0') emit(&out, '-');
        while (length--) emit(&out, *text++);
        while (width-- > 0) emit(&out, ' ');
    }
    if (size) to[out.length < size ? out.length : size - 1] = 0;
    return (int)out.length;
}

int snprintf(char *to, size_t size, const char *format, ...)
{
    va_list arguments;
    int length;
    va_start(arguments, format);
    length = vsnprintf(to, size, format, arguments);
    va_end(arguments);
    return length;
}

int sprintf(char *to, const char *format, ...)
{
    va_list arguments;
    int length;
    va_start(arguments, format);
    length = vsnprintf(to, 0x7FFF, format, arguments);
    va_end(arguments);
    return length;
}
