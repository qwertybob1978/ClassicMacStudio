/* A small C library for RISC OS programs, built freestanding with GCCSDK: no SharedCLibrary or UnixLib is linked, so one
 * set of sources serves the 26-bit Archimedes and the 32-bit Risc PC. */
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include "riscos.h"

extern int main(void);

/* ---- system calls ---- */

void riscos_vdu(int byte)
{
    register int r0 asm("r0") = byte;
    asm volatile("swi 0x0" : "+r"(r0) : : "lr", "cc");
}

void riscos_write(const char *text, int length)
{
    register const char *r0 asm("r0") = text;
    register int r1 asm("r1") = length;
    if (length <= 0) return;
    asm volatile("swi 0x46" : "+r"(r0), "+r"(r1) : : "lr", "cc", "memory");
}

void riscos_cli(const char *command)
{
    register const char *r0 asm("r0") = command;
    asm volatile("swi 0x20005" : "+r"(r0) : : "r1", "r2", "r3", "lr", "cc", "memory");
}

int riscos_byte(int reason, int a, int b)
{
    register int r0 asm("r0") = reason;
    register int r1 asm("r1") = a;
    register int r2 asm("r2") = b;
    asm volatile("swi 0x06" : "+r"(r0), "+r"(r1), "+r"(r2) : : "lr", "cc", "memory");
    return (r1 & 255) | ((r2 & 255) << 8);
}

unsigned long riscos_time(void)
{
    register unsigned long r0 asm("r0");
    asm volatile("swi 0x42" : "=r"(r0) : : "lr", "cc");
    return r0;
}

int riscos_inkey(void)
{
    int result = riscos_byte(129, 0, 0);
    return (result >> 8) == 0 ? result & 255 : (result >> 8) == 27 ? 27 : -1;
}

/* Waits for the vertical blank by watching the counter that each VSync decrements (OS_Byte 176), for at most 4 cs.
 * OS_Byte 19 is not used: in RPCEmu it can fail to return just after a mode change. */
void riscos_wait_vsync(void)
{
    int count = riscos_byte(176, 0, 255) & 255;
    unsigned long start = riscos_time();
    while ((riscos_byte(176, 0, 255) & 255) == count && riscos_time() - start < 4) {}
}

void riscos_word(int reason, void *block)
{
    register int r0 asm("r0") = reason;
    register void *r1 asm("r1") = block;
    asm volatile("swi 0x07" : "+r"(r0), "+r"(r1) : : "lr", "cc", "memory");
}

void riscos_plot(int code, int x, int y)
{
    register int r0 asm("r0") = code;
    register int r1 asm("r1") = x;
    register int r2 asm("r2") = y;
    asm volatile("swi 0x45" : "+r"(r0), "+r"(r1), "+r"(r2) : : "lr", "cc", "memory");
}

void riscos_mouse(int *x, int *y, int *buttons)
{
    register int r0 asm("r0");
    register int r1 asm("r1");
    register int r2 asm("r2");
    register int r3 asm("r3");
    asm volatile("swi 0x1c" : "=r"(r0), "=r"(r1), "=r"(r2), "=r"(r3) : : "lr", "cc");
    *x = r0;
    *y = r1;
    *buttons = r2;
}

int riscos_mode_valid(int mode)
{
    register int r0 asm("r0") = mode;
    asm volatile("swi 0x2003f\n\tmovcs r0, #-1" : "+r"(r0) : : "r1", "r2", "lr", "cc");
    return r0 == mode;
}

void riscos_vdu_variables(const int *wanted, int *values)
{
    register const int *r0 asm("r0") = wanted;
    register int *r1 asm("r1") = values;
    asm volatile("swi 0x31" : "+r"(r0), "+r"(r1) : : "lr", "cc", "memory");
}

void riscos_exit(void)
{
    asm volatile("swi 0x11" : : : "lr", "cc");
}

static void find_close(int handle)
{
    register int r0 asm("r0") = 0;
    register int r1 asm("r1") = handle;
    asm volatile("swi 0x2000d" : "+r"(r0), "+r"(r1) : : "lr", "cc", "memory");
}

/* OS_Find: the handle, or 0 when the file cannot be opened. */
static int find_open(int how, const char *name)
{
    register int r0 asm("r0") = how;
    register const char *r1 asm("r1") = name;
    asm volatile("swi 0x2000d\n\tmovvs r0, #0" : "+r"(r0), "+r"(r1) : : "r2", "lr", "cc", "memory");
    return r0;
}

/* OS_Args: moves the file pointer to the end of the file (for appending). */
static void seek_end(int handle)
{
    register int r0 asm("r0") = 2;             /* read the extent into r2 */
    register int r1 asm("r1") = handle;
    register int r2 asm("r2");
    asm volatile("swi 0x20009" : "+r"(r0), "+r"(r1), "=r"(r2) : : "lr", "cc", "memory");
    r0 = 1;                                    /* write the pointer */
    asm volatile("swi 0x20009" : "+r"(r0), "+r"(r1), "+r"(r2) : : "lr", "cc", "memory");
}

/* OS_GBPB 4 (read) or 2 (write) at the file pointer; returns the bytes not transferred. */
static int gbpb(int reason, int handle, void *data, int length)
{
    register int r0 asm("r0") = reason;
    register int r1 asm("r1") = handle;
    register void *r2 asm("r2") = data;
    register int r3 asm("r3") = length;
    asm volatile("swi 0x2000c\n\tmovvs r3, #-1" : "+r"(r0), "+r"(r1), "+r"(r2), "+r"(r3) : : "r4", "lr", "cc", "memory");
    return r3 < 0 ? length : r3;
}

/* ---- integer division (the compiler calls these; written without / or %) ---- */

unsigned int __udivsi3(unsigned int n, unsigned int d)
{
    unsigned int quotient = 0, bit = 1;
    if (d == 0) return 0;
    while (d < n && !(d & 0x80000000u)) { d <<= 1; bit <<= 1; }
    while (bit) {
        if (n >= d) { n -= d; quotient |= bit; }
        d >>= 1;
        bit >>= 1;
    }
    return quotient;
}

unsigned int __umodsi3(unsigned int n, unsigned int d)
{
    unsigned int bit = 1;
    if (d == 0) return 0;
    while (d < n && !(d & 0x80000000u)) { d <<= 1; bit <<= 1; }
    while (bit) {
        if (n >= d) n -= d;
        d >>= 1;
        bit >>= 1;
    }
    return n;
}

int __divsi3(int n, int d)
{
    unsigned int q = __udivsi3(n < 0 ? 0u - (unsigned int)n : (unsigned int)n, d < 0 ? 0u - (unsigned int)d : (unsigned int)d);
    return (n < 0) != (d < 0) ? (int)(0u - q) : (int)q;
}

int __modsi3(int n, int d)
{
    unsigned int r = __umodsi3(n < 0 ? 0u - (unsigned int)n : (unsigned int)n, d < 0 ? 0u - (unsigned int)d : (unsigned int)d);
    return n < 0 ? (int)(0u - r) : (int)r;
}

/* ---- memory and strings ---- */

void *memcpy(void *to, const void *from, size_t n)
{
    unsigned char *d = to;
    const unsigned char *s = from;
    if ((((unsigned long)d | (unsigned long)s) & 3) == 0) {
        while (n >= 4) { *(unsigned long *)d = *(const unsigned long *)s; d += 4; s += 4; n -= 4; }
    }
    while (n--) *d++ = *s++;
    return to;
}

void *memmove(void *to, const void *from, size_t n)
{
    unsigned char *d = to;
    const unsigned char *s = from;
    if (d <= s) return memcpy(to, from, n);
    while (n--) d[n] = s[n];
    return to;
}

void *memset(void *to, int value, size_t n)
{
    unsigned char *d = to;
    unsigned long word = (unsigned char)value;
    word |= word << 8;
    word |= word << 16;
    while (n && ((unsigned long)d & 3)) { *d++ = (unsigned char)value; --n; }
    while (n >= 4) { *(unsigned long *)d = word; d += 4; n -= 4; }
    while (n--) *d++ = (unsigned char)value;
    return to;
}

int memcmp(const void *a, const void *b, size_t n)
{
    const unsigned char *x = a, *y = b;
    for (; n; --n, ++x, ++y) if (*x != *y) return *x - *y;
    return 0;
}

size_t strlen(const char *s)
{
    const char *p = s;
    while (*p) ++p;
    return (size_t)(p - s);
}

char *strcpy(char *to, const char *from)
{
    char *d = to;
    while ((*d++ = *from++) != 0) {}
    return to;
}

char *strncpy(char *to, const char *from, size_t n)
{
    size_t i;
    for (i = 0; i < n && from[i]; ++i) to[i] = from[i];
    for (; i < n; ++i) to[i] = 0;
    return to;
}

char *strcat(char *to, const char *from)
{
    strcpy(to + strlen(to), from);
    return to;
}

char *strncat(char *to, const char *from, size_t n)
{
    char *d = to + strlen(to);
    while (n-- && *from) *d++ = *from++;
    *d = 0;
    return to;
}

int strcmp(const char *a, const char *b)
{
    while (*a && *a == *b) { ++a; ++b; }
    return (unsigned char)*a - (unsigned char)*b;
}

int strncmp(const char *a, const char *b, size_t n)
{
    for (; n; --n, ++a, ++b) {
        if (*a != *b || !*a) return (unsigned char)*a - (unsigned char)*b;
    }
    return 0;
}

char *strchr(const char *s, int c)
{
    for (;; ++s) {
        if (*s == (char)c) return (char *)s;
        if (!*s) return 0;
    }
}

char *strrchr(const char *s, int c)
{
    const char *found = 0;
    for (;; ++s) {
        if (*s == (char)c) found = s;
        if (!*s) return (char *)found;
    }
}

char *strstr(const char *s, const char *needle)
{
    size_t n = strlen(needle);
    if (!n) return (char *)s;
    for (; *s; ++s) if (!strncmp(s, needle, n)) return (char *)s;
    return 0;
}

/* ---- stdlib and time ---- */

int abs(int value) { return value < 0 ? -value : value; }

long labs(long value) { return value < 0 ? -value : value; }

long atol(const char *text)
{
    long value = 0;
    int negative;
    while (*text == ' ') ++text;
    negative = *text == '-';
    if (*text == '-' || *text == '+') ++text;
    while (*text >= '0' && *text <= '9') value = value * 10 + (*text++ - '0');
    return negative ? -value : value;
}

int atoi(const char *text) { return (int)atol(text); }

static unsigned long random_state = 1;

void srand(unsigned int seed) { random_state = seed; }

int rand(void)
{
    random_state = random_state * 1103515245UL + 12345UL;
    return (int)((random_state >> 16) & RAND_MAX);
}

char *getenv(const char *name) { (void)name; return 0; }

void exit(int status)
{
    (void)status;
    riscos_exit();
    for (;;) {}
}

/* A bump allocator: the programs allocate at start-up and never release. */
extern char *const riscos_heap_start;              /* the end of the program, set by riscos_crt0.s */
static char *heap_next;

void *malloc(size_t size)
{
    char *memory;
    char mark;
    if (!heap_next) heap_next = riscos_heap_start;
    size = (size + 7) & ~(size_t)7;
    /* keep 16 KB for the stack above the heap */
    if (size > 0x1000000 || heap_next + size + 0x4000 > &mark) return 0;
    memory = heap_next;
    heap_next += size;
    return memory;
}

void *calloc(size_t count, size_t size)
{
    void *memory = malloc(count * size);
    if (memory) memset(memory, 0, count * size);
    return memory;
}

void free(void *memory) { (void)memory; }

time_t time(time_t *out)
{
    time_t now = riscos_time() / 100;
    if (out) *out = now;
    return now;
}

clock_t clock(void) { return riscos_time(); }

/* ---- files ---- */

#define MAX_FILES 4
static FILE files[MAX_FILES];
static FILE standard_output = { -1, 0 };
FILE *const stdout = &standard_output;

static void riscos_name(const char *name, char *out)
{
    int i, path = 0;
    for (i = 0; name[i]; ++i) if (name[i] == ':' || name[i] == '$' || name[i] == '<') path = 1;
    for (i = 0; name[i] && i < FILENAME_MAX - 1; ++i) out[i] = !path && name[i] == '.' ? '/' : name[i];
    out[i] = 0;
}

FILE *fopen(const char *name, const char *mode)
{
    char host[FILENAME_MAX];
    int i, handle;
    for (i = 0; i < MAX_FILES && files[i].handle; ++i) {}
    if (i == MAX_FILES) return 0;
    riscos_name(name, host);
    /* &40 read, &80 new file, &C0 update; &0F: no path search, errors for directories and missing files */
    handle = find_open(mode[0] == 'w' ? 0x8f : mode[0] == 'a' ? 0xcf : 0x4f, host);
    if (mode[0] == 'a') {
        if (handle) seek_end(handle);
        else handle = find_open(0x8f, host);
    }
    if (!handle) return 0;
    files[i].handle = handle;
    files[i].eof = 0;
    return &files[i];
}

int fclose(FILE *file)
{
    if (!file || file == &standard_output) return EOF;
    find_close(file->handle);
    file->handle = 0;
    return 0;
}

size_t fread(void *data, size_t size, size_t count, FILE *file)
{
    int wanted = (int)(size * count), left;
    if (!wanted) return 0;
    left = gbpb(4, file->handle, data, wanted);
    if (left) file->eof = 1;
    return (size_t)(wanted - left) / size;
}

size_t fwrite(const void *data, size_t size, size_t count, FILE *file)
{
    int wanted = (int)(size * count), left;
    if (!wanted) return 0;
    if (file == &standard_output) {
        int i;
        for (i = 0; i < wanted; ++i) putchar(((const char *)data)[i]);
        return count;
    }
    left = gbpb(2, file->handle, (void *)data, wanted);
    return (size_t)(wanted - left) / size;
}

int fgetc(FILE *file)
{
    unsigned char c;
    return fread(&c, 1, 1, file) == 1 ? c : EOF;
}

int fputc(int c, FILE *file)
{
    unsigned char byte = (unsigned char)c;
    return fwrite(&byte, 1, 1, file) == 1 ? byte : EOF;
}

int fputs(const char *text, FILE *file)
{
    size_t n = strlen(text);
    return fwrite(text, 1, n, file) == n ? 0 : EOF;
}

char *fgets(char *line, int size, FILE *file)
{
    int n = 0, c;
    while (n < size - 1) {
        c = fgetc(file);
        if (c == EOF) break;
        line[n++] = (char)c;
        if (c == '\n') break;
    }
    if (!n) return 0;
    line[n] = 0;
    return line;
}

int fflush(FILE *file) { (void)file; return 0; }

int remove(const char *name)
{
    char host[FILENAME_MAX];
    riscos_name(name, host);
    {
        register int r0 asm("r0") = 6;
        register const char *r1 asm("r1") = host;
        asm volatile("swi 0x20008" : "+r"(r0), "+r"(r1) : : "r2", "r3", "r4", "r5", "lr", "cc", "memory");
    }
    return 0;
}

/* ---- console and formatting ---- */

static void vdu_putc(int c)
{
    if (c == '\n') riscos_vdu('\r');
    riscos_vdu(c);
}

void (*riscos_putc_hook)(int c) = vdu_putc;

int putchar(int c)
{
    riscos_putc_hook(c);
    return c;
}

int puts(const char *text)
{
    while (*text) putchar((unsigned char)*text++);
    putchar('\n');
    return 0;
}

typedef struct { char *to; size_t left; int count; int console; } Sink;

static void sink_put(Sink *sink, char c)
{
    if (sink->console) putchar((unsigned char)c);
    else if (sink->left > 1) { *sink->to++ = c; --sink->left; }
    ++sink->count;
}

static void format_into(Sink *sink, const char *format, va_list args)
{
    for (; *format; ++format) {
        char digits[12];
        const char *text = digits;
        int width = 0, precision = -1, zero = 0, left = 0, length = 0, i, base = 10, negative = 0, upper = 0;
        unsigned long value = 0;
        if (*format != '%') { sink_put(sink, *format); continue; }
        ++format;
        for (;; ++format) {
            if (*format == '-') left = 1;
            else if (*format == '0') zero = 1;
            else break;
        }
        if (*format == '*') { width = va_arg(args, int); ++format; }
        else while (*format >= '0' && *format <= '9') width = width * 10 + (*format++ - '0');
        if (*format == '.') {
            ++format;
            precision = 0;
            if (*format == '*') { precision = va_arg(args, int); ++format; }
            else while (*format >= '0' && *format <= '9') precision = precision * 10 + (*format++ - '0');
        }
        while (*format == 'l' || *format == 'h') ++format;
        if (!*format) break;
        if (*format == 's') {
            text = va_arg(args, const char *);
            while ((precision < 0 || length < precision) && text[length]) ++length;
        } else if (*format == 'c') {
            digits[0] = (char)va_arg(args, int);
            length = 1;
        } else if (*format == 'd' || *format == 'i' || *format == 'u' || *format == 'x' || *format == 'X') {
            char *end = digits + sizeof digits;
            char *p = end;
            value = va_arg(args, unsigned long);
            if ((*format == 'd' || *format == 'i') && (long)value < 0) { negative = 1; value = 0ul - value; }
            if (*format == 'x' || *format == 'X') base = 16;
            upper = *format == 'X';
            do {
                unsigned long digit = value % (unsigned long)base;
                *--p = (char)(digit < 10 ? '0' + digit : (upper ? 'A' : 'a') + digit - 10);
                value /= (unsigned long)base;
            } while (value);
            text = p;
            length = (int)(end - p);
        } else {
            digits[0] = *format;
            length = 1;
        }
        if (negative && zero) sink_put(sink, '-');
        if (!left) for (i = length + negative; i < width; ++i) sink_put(sink, zero ? '0' : ' ');
        if (negative && !zero) sink_put(sink, '-');
        for (i = 0; i < length; ++i) sink_put(sink, text[i]);
        if (left) for (i = length + negative; i < width; ++i) sink_put(sink, ' ');
    }
}

int vsnprintf(char *to, size_t size, const char *format, va_list args)
{
    Sink sink;
    sink.to = to; sink.left = size; sink.count = 0; sink.console = 0;
    format_into(&sink, format, args);
    if (size) *sink.to = 0;
    return sink.count;
}

int vsprintf(char *to, const char *format, va_list args) { return vsnprintf(to, 0x7fffffffu, format, args); }

int sprintf(char *to, const char *format, ...)
{
    va_list args;
    int n;
    va_start(args, format);
    n = vsnprintf(to, 0x7fffffffu, format, args);
    va_end(args);
    return n;
}

int snprintf(char *to, size_t size, const char *format, ...)
{
    va_list args;
    int n;
    va_start(args, format);
    n = vsnprintf(to, size, format, args);
    va_end(args);
    return n;
}

int printf(const char *format, ...)
{
    va_list args;
    Sink sink;
    sink.to = 0; sink.left = 0; sink.count = 0; sink.console = 1;
    va_start(args, format);
    format_into(&sink, format, args);
    va_end(args);
    return sink.count;
}

void riscos_start(void)
{
    main();
    riscos_exit();
}
