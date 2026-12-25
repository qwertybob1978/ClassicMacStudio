/*
 * sheet.c - the portable spreadsheet engine (see sheet.h).
 *
 * Written in plain C89 so that cc65, Z88DK (sccz80), Open Watcom, Retro68 and amiga-gcc all accept it.
 * No floating point library and no printf of numbers are used: with SS_FIXED the numbers are 32-bit fixed
 * point, otherwise they are double, and either way the conversion to text is done here.
 *
 * Recalculation is dependency ordered and does not recurse: an explicit stack walks the references of every
 * formula, a formula is evaluated only after everything it refers to, and a reference back into the chain
 * that is being walked marks a circular reference.
 */
#include <string.h>
#include "sheet.h"


typedef struct {
    unsigned char kind;     /* SS_EMPTY, SS_NUMBER, SS_TEXT, SS_FORMULA */
    unsigned char state;    /* recalculation: 0 pending, 1 on the stack, 2 done */
    unsigned char err;      /* SS_OK or SS_E_* (formulas only) */
    unsigned char fmt;      /* 0..9 decimals or SS_FMT_GENERAL */
    unsigned short off;     /* pool offset of the text or formula */
    ss_num val;
} ss_cell;

typedef struct {
    unsigned short idx;     /* the formula being walked */
    unsigned short pos;     /* pool offset where the scan of its text goes on */
    unsigned char rc0, rr0, rc1, rr1;   /* active range, rc0 == 255 when none */
    unsigned char rc, rr;               /* next cell of the range */
} ss_frame;

#if defined(__CPC__)
/* The Z88DK AMSDOS library reports a missing file as open and never reports the end of a file, so the CPC terminal
   layer (ss_term_cpc.c) calls the firmware itself. */
extern int ss_cpc_open(const char *name, int write);
extern int ss_cpc_read(char *data, int size);
extern int ss_cpc_write(const char *data, int size);
extern int ss_cpc_close(int write);
#define read(file, data, size) ss_cpc_read((data), (int)(size))
#define write(file, data, size) ss_cpc_write((data), (int)(size))
#define close(file) ss_cpc_close(file)
#elif defined(SS_RAWIO)
#include <fcntl.h>
#include <unistd.h>
#endif

static ss_cell cells[SS_COLS * SS_ROWS];
static unsigned char colw[SS_COLS];
static char pool[SS_POOL];
static unsigned short pool_used;
static ss_frame walk[SS_STACK];
static int eval_count;

#ifdef SS_TRACE
int ss_trace[SS_COLS * SS_ROWS];
#endif

/* ------------------------------------------------------------------ numbers */

ss_num ss_from_int(long value)
{
#ifdef SS_FIXED
    return value * SS_SCALE;
#else
    return (ss_num)value;
#endif
}

long ss_to_int(ss_num value)
{
#ifdef SS_FIXED
    return value / SS_SCALE;
#else
    return (long)value;
#endif
}

static int is_digit(char c) { return c >= '0' && c <= '9'; }
static int is_alpha(char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'); }
static int is_alnum(char c) { return is_digit(c) || is_alpha(c); }
/* Character literals are used throughout (never numeric ASCII codes): cc65 maps them to PETSCII, and so stays consistent. */
static char upper(char c) { return (c >= 'a' && c <= 'z') ? (char)(c + ('A' - 'a')) : c; }

/* Parses an unsigned number at *text. Returns 1 and advances *text, or 0. */
static int number_prefix(const char **text, ss_num *value)
{
    const char *p = *text;
    ss_num v = 0;
#ifdef SS_FIXED
    long ip = 0, fp = 0;
    int digits = 0, fd = 0, round_up = 0;
    while (is_digit(*p)) {
        if (ip > 21474835L) { return 0; }
        ip = ip * 10 + (*p - '0');
        digits++;
        p++;
    }
    if (*p == '.') {
        p++;
        while (is_digit(*p)) {
            if (fd < 2) { fp = fp * 10 + (*p - '0'); fd++; }
            else if (fd == 2) { round_up = (*p >= '5'); fd = 3; }
            digits++;
            p++;
        }
    }
    if (digits == 0) { return 0; }
    while (fd < 2) { fp = fp * 10; fd++; }
    v = ip * 100L + fp + round_up;
#else
    ss_num scale = 1;
    int digits = 0, i;
    while (is_digit(*p)) { v = v * 10 + (*p - '0'); digits++; p++; }
    if (*p == '.') {
        p++;
        while (is_digit(*p)) {
            if (scale < 1e15) { v = v * 10 + (*p - '0'); scale *= 10; }
            digits++;
            p++;
        }
    }
    if (digits == 0) { return 0; }
    v = v / scale;
    if ((*p == 'e' || *p == 'E') &&
        (is_digit(p[1]) || ((p[1] == '+' || p[1] == '-') && is_digit(p[2])))) {
        int neg = 0, e = 0;
        p++;
        if (*p == '+') { p++; } else if (*p == '-') { neg = 1; p++; }
        while (is_digit(*p)) { if (e < 400) { e = e * 10 + (*p - '0'); } p++; }
        if (e > 308) { e = 308; }
        for (i = 0; i < e; i++) { if (neg) { v = v / 10; } else { v = v * 10; } }
    }
#endif
    *text = p;
    *value = v;
    return 1;
}

int ss_parse_number(const char *text, ss_num *value)
{
    ss_num v;
    int neg = 0;
    while (*text == ' ') { text++; }
    if (*text == '-') { neg = 1; text++; } else if (*text == '+') { text++; }
    if (!number_prefix(&text, &v)) { return 0; }
    while (*text == ' ') { text++; }
    if (*text != 0) { return 0; }
    *value = neg ? -v : v;
    return 1;
}

/* Appends the decimal digits of an unsigned number to out; returns the new end (no terminator). */
static char *put_ulong(char *out, unsigned long v)
{
    char tmp[12];
    int n = 0;
    do { tmp[n++] = (char)('0' + (int)(v % 10UL)); v /= 10UL; } while (v != 0);
    while (n > 0) { *out++ = tmp[--n]; }
    return out;
}

/* Builds "[-]digits[.fraction]" from the digit string of N = value * 10^dec. */
static void place_point(const char *digs, int dec, int neg, int trim, char *buf)
{
    char work[48];
    int len, i, k = 0, zero = 1;
    for (i = 0; digs[i]; i++) { if (digs[i] != '0') { zero = 0; } }
    len = (int)strlen(digs);
    while (len + k <= dec) { work[k++] = '0'; }
    strcpy(work + k, digs);
    len += k;
    k = 0;
    if (neg && !zero) { buf[k++] = '-'; }
    for (i = 0; i < len - dec; i++) { buf[k++] = work[i]; }
    if (dec > 0) {
        int end = len;
        if (trim) { while (end > len - dec && work[end - 1] == '0') { end--; } }
        if (end > len - dec) {
            buf[k++] = '.';
            for (i = len - dec; i < end; i++) { buf[k++] = work[i]; }
        }
    }
    buf[k] = 0;
}

#ifdef SS_FIXED

static void format_fixed(ss_num v, int dec, int trim, char *buf)
{
    unsigned long n = v < 0 ? (unsigned long)(-v) : (unsigned long)v;
    char digs[24];
    char *end;
    if (dec > 9) { dec = 9; }
    if (dec < 2) {
        unsigned long q = dec == 1 ? 10UL : 100UL;
        n = (n + q / 2) / q;
    }
    end = put_ulong(digs, n);
    if (dec > 2) {
        int i;
        for (i = 2; i < dec; i++) { *end++ = '0'; }
    }
    *end = 0;
    place_point(digs, dec, v < 0, trim, buf);
}

void ss_format_number(ss_num v, int dec, char *buf)
{
    if (dec == SS_FMT_GENERAL || dec > 9) { format_fixed(v, 2, 1, buf); }
    else { format_fixed(v, dec, 0, buf); }
}

#else

static ss_num pow10i(int n)
{
    ss_num p = 1;
    while (n-- > 0) { p *= 10; }
    return p;
}

/* Digits of round(av * 10^dec) for av >= 0; returns 0 when too large. */
static int digits_of(ss_num av, int dec, char *digs)
{
    ss_num n = av * pow10i(dec) + 0.5;
    long hi, lo;
    char *out = digs;
    if (n >= 9.0e15) { return 0; }
    hi = (long)(n / 1e9);
    lo = (long)(n - (ss_num)hi * 1e9);
    if (lo < 0) { lo += 1000000000L; hi--; }
    if (lo >= 1000000000L) { lo -= 1000000000L; hi++; }
    if (hi > 0) {
        char tmp[12];
        char *e;
        int i, l;
        out = put_ulong(out, (unsigned long)hi);
        e = put_ulong(tmp, (unsigned long)lo);
        *e = 0;
        l = (int)strlen(tmp);
        for (i = l; i < 9; i++) { *out++ = '0'; }
        strcpy(out, tmp);
    } else {
        out = put_ulong(out, (unsigned long)lo);
        *out = 0;
    }
    return 1;
}

static void format_double(ss_num v, int dec, int trim, char *buf)
{
    char digs[32];
    ss_num av = v < 0 ? -v : v;
    int neg = v < 0;
    if (dec == SS_FMT_GENERAL) {
        dec = 9;
        trim = 1;
        if (av >= 1e15 || (av > 0 && av < 1e-9)) {
            int e = 0;
            char mant[32], *out = buf;
            while (av >= 10) { av /= 10; e++; }
            while (av < 1 && av > 0) { av *= 10; e--; }
            format_double(neg ? -av : av, 6, 1, mant);
            strcpy(out, mant);
            out += strlen(out);
            *out++ = 'E';
            if (e < 0) { *out++ = '-'; e = -e; } else { *out++ = '+'; }
            if (e < 10) { *out++ = '0'; }
            out = put_ulong(out, (unsigned long)e);
            *out = 0;
            return;
        }
    }
    if (dec > 9) { dec = 9; }
    while (dec > 0 && av * pow10i(dec) >= 9.0e15) { dec--; }
    if (!digits_of(av, dec, digs)) { strcpy(buf, "#NUM!"); return; }
    place_point(digs, dec, neg, trim, buf);
}

void ss_format_number(ss_num v, int dec, char *buf)
{
    format_double(v, dec, 0, buf);
}

#endif

#ifndef SS_FIXED
/* Scientific notation with md mantissa decimals, e.g. -1.23E+06 (double builds only). */
static void format_sci(ss_num v, int md, char *buf)
{
    ss_num av = v < 0 ? -v : v;
    int e = 0;
    char mant[32], *out = buf;
    if (av > 0) {
        while (av >= 10) { av /= 10; e++; }
        while (av < 1) { av *= 10; e--; }
    }
    format_double(v < 0 ? -av : av, md, 1, mant);
    if (mant[0] == '1' && mant[1] == '0' && (mant[2] == 0 || mant[2] == '.')) {   /* rounded up to 10 */
        format_double(v < 0 ? -1.0 : 1.0, md, 1, mant);
        e++;
    }
    strcpy(out, mant);
    out += strlen(out);
    *out++ = 'E';
    if (e < 0) { *out++ = '-'; e = -e; } else { *out++ = '+'; }
    if (e < 10) { *out++ = '0'; }
    out = put_ulong(out, (unsigned long)e);
    *out = 0;
}
#endif

/* Formats v into at most width characters: the requested decimals first, then fewer decimals, then (double builds)
   scientific notation. Returns the length, or -1 when the number cannot be shown (the cell then shows #####). */
static int fit_number(ss_num v, int fmt, int width, char *buf)
{
    int d;
    if (fmt == SS_FMT_GENERAL) {
        ss_format_number(v, SS_FMT_GENERAL, buf);
        if ((int)strlen(buf) <= width) { return (int)strlen(buf); }
#ifdef SS_FIXED
        d = 1;
#else
        d = 8;
#endif
    } else {
        ss_format_number(v, fmt, buf);
        if ((int)strlen(buf) <= width) { return (int)strlen(buf); }
        d = fmt - 1;
    }
    for (; d >= 0; d--) {
#ifdef SS_FIXED
        format_fixed(v, d, 1, buf);
#else
        format_double(v, d, 1, buf);
#endif
        if ((int)strlen(buf) <= width) { return (int)strlen(buf); }
    }
#ifndef SS_FIXED
    for (d = 5; d >= 0; d--) {
        format_sci(v, d, buf);
        if ((int)strlen(buf) <= width) { return (int)strlen(buf); }
    }
#endif
    return -1;
}

/* ------------------------------------------------------------------ names */

void ss_cell_name(int col, int row, char *buf)
{
    char *out = buf;
    *out++ = (char)('A' + col);
    out = put_ulong(out, (unsigned long)(row + 1));
    *out = 0;
}

/* Reads a reference at p: [$]LETTER[$]DIGITS not followed by a letter, digit or '('.
   Returns 1 (valid), -1 (looks like a reference, outside the grid), 0 (not a reference).
   fixc/fixr tell whether the column/row carried a '$'. */
static int ref_at(const char *p, int *col, int *row, const char **end, int *fixc, int *fixr)
{
    int c, r = 0, digits = 0;
    *fixc = 0;
    *fixr = 0;
    if (*p == '$') { *fixc = 1; p++; }
    if (!is_alpha(*p)) { return 0; }
    c = upper(*p) - 'A';
    p++;
    if (*p == '$') { *fixr = 1; p++; }
    while (is_digit(*p)) {
        if (digits < 4) { r = r * 10 + (*p - '0'); }
        digits++;
        p++;
    }
    if (digits == 0 || is_alnum(*p) || *p == '(' || *p == '_') { return 0; }
    *end = p;
    if (c >= SS_COLS || r < 1 || r > SS_ROWS || digits > 4) { return -1; }
    *col = c;
    *row = r - 1;
    return 1;
}

int ss_parse_ref(const char *text, int *col, int *row)
{
    const char *end;
    int fc, fr;
    while (*text == ' ') { text++; }
    return ref_at(text, col, row, &end, &fc, &fr) == 1 && *end == 0;
}

/* ------------------------------------------------------------------ state blocks */

int ss_state_block(int index, void **data, unsigned int *size)
{
    switch (index) {
    case 0: *data = cells; *size = sizeof(cells); return 1;
    case 1: *data = colw; *size = sizeof(colw); return 1;
    case 2: *data = pool; *size = sizeof(pool); return 1;
    case 3: *data = &pool_used; *size = sizeof(pool_used); return 1;
    default: return 0;
    }
}

/* ------------------------------------------------------------------ pool */

static void pool_compact(void)
{
    unsigned short src = 0, dst = 0;
    while (src < pool_used) {
        unsigned short len = (unsigned char)pool[src + 2];
        unsigned short owner = (unsigned short)((unsigned char)pool[src] | ((unsigned short)(unsigned char)pool[src + 1] << 8));
        unsigned short size = (unsigned short)(len + 4);
        if (owner < SS_COLS * SS_ROWS && cells[owner].kind >= SS_TEXT && cells[owner].off == (unsigned short)(src + 3)) {
            if (dst != src) { memmove(pool + dst, pool + src, size); }
            cells[owner].off = (unsigned short)(dst + 3);
            dst = (unsigned short)(dst + size);
        }
        src = (unsigned short)(src + size);
    }
    pool_used = dst;
}

/* Stores text for a cell; returns the offset of the characters or 0xFFFF when the pool is full. */
static unsigned short pool_store(unsigned short owner, const char *text, int len)
{
    unsigned short at;
    if ((unsigned long)pool_used + (unsigned long)len + 4UL > (unsigned long)SS_POOL) {
        pool_compact();
        if ((unsigned long)pool_used + (unsigned long)len + 4UL > (unsigned long)SS_POOL) { return 0xFFFF; }
    }
    at = pool_used;
    pool[at] = (char)(owner & 255);
    pool[at + 1] = (char)(owner >> 8);
    pool[at + 2] = (char)len;
    memcpy(pool + at + 3, text, (size_t)len);
    pool[at + 3 + len] = 0;
    pool_used = (unsigned short)(at + len + 4);
    return (unsigned short)(at + 3);
}

/* ------------------------------------------------------------------ evaluation */


static const char *ep;     /* parse cursor */
static int eerr;           /* first error */
static int eskip;          /* > 0: parse without calculating (the branch of IF that is not taken) */

static void fail(int code)
{
    if (!eskip && eerr == SS_OK) { eerr = code; }
}

static void synerr(void)
{
    if (eerr == SS_OK) { eerr = SS_E_ERR; }
}

static void skipws(void)
{
    while (*ep == ' ') { ep++; }
}

static ss_num n_add(ss_num a, ss_num b) { return a + b; }
static ss_num n_sub(ss_num a, ss_num b) { return a - b; }

static ss_num n_mul(ss_num a, ss_num b)
{
#ifdef SS_FIXED
    long ah = a / 100, al = a % 100, r;
    r = ah * b;
    if (ah != 0 && (r / ah != b)) { fail(SS_E_NUM); return 0; }
    return r + (al * b) / 100;
#else
    return a * b;
#endif
}

static ss_num n_div(ss_num a, ss_num b)
{
    if (b == 0) { fail(SS_E_DIV0); return 0; }
#ifdef SS_FIXED
    return (a / b) * 100 + ((a % b) * 100) / b;
#else
    return a / b;
#endif
}

static ss_num n_floor(ss_num x)
{
#ifdef SS_FIXED
    if (x >= 0) { return (x / 100) * 100; }
    return -((((-x) + 99) / 100) * 100);
#else
    ss_num t;
    if (x > 2.0e9 || x < -2.0e9) { return x; }
    t = (ss_num)(long)x;
    if (t > x) { t -= 1; }
    return t;
#endif
}

static ss_num n_sqrt(ss_num x)
{
#ifdef SS_FIXED
    unsigned long v, r, bit;
    if (x < 0 || x > 21474836L) { fail(SS_E_NUM); return 0; }
    v = (unsigned long)x * 100UL;
    r = 0;
    bit = 1UL << 30;
    while (bit > v) { bit >>= 2; }
    while (bit != 0) {
        if (v >= r + bit) { v -= r + bit; r = (r >> 1) + bit; } else { r >>= 1; }
        bit >>= 2;
    }
    return (ss_num)r;
#else
    ss_num g;
    int i;
    if (x < 0) { fail(SS_E_NUM); return 0; }
    if (x == 0) { return 0; }
    g = x > 1 ? x / 2 : 1;
    for (i = 0; i < 80; i++) { g = (g + x / g) / 2; }
    return g;
#endif
}

#ifndef SS_FIXED
#define SS_LN2 0.6931471805599453
static ss_num n_ln(ss_num x)
{
    int k = 0, i;
    ss_num t, t2, sum, term;
    while (x >= 2) { x /= 2; k++; }
    while (x < 1) { x *= 2; k--; }
    t = (x - 1) / (x + 1);
    t2 = t * t;
    sum = 0;
    term = t;
    for (i = 1; i < 60; i += 2) { sum += term / i; term *= t2; }
    return 2 * sum + k * SS_LN2;
}

static ss_num n_exp(ss_num z)
{
    long k;
    ss_num r, term, sum;
    int i;
    k = (long)(z / SS_LN2 + (z >= 0 ? 0.5 : -0.5));
    r = z - k * SS_LN2;
    sum = 1;
    term = 1;
    for (i = 1; i < 30; i++) { term = term * r / i; sum += term; }
    while (k > 0) { sum *= 2; k--; }
    while (k < 0) { sum /= 2; k++; }
    return sum;
}
#endif

static ss_num n_pow(ss_num x, ss_num y)
{
    ss_num r = ss_from_int(1), base = x;
    long n;
    int neg;
#ifdef SS_FIXED
    if (y % 100 != 0) {
        if (y == 50) { return n_sqrt(x); }
        fail(SS_E_NUM);
        return 0;
    }
    n = y / 100;
#else
    if (y > 1.0e9 || y < -1.0e9) { fail(SS_E_NUM); return 0; }
    n = (long)y;
    if ((ss_num)n != y) {
        if (x < 0) { fail(SS_E_NUM); return 0; }
        if (x == 0) { return 0; }
        return n_exp(y * n_ln(x));
    }
#endif
    neg = n < 0;
    if (neg) { n = -n; }
    if (n > 4000) { fail(SS_E_NUM); return 0; }
    while (n > 0) {
        if (n & 1) { r = n_mul(r, base); }
        n >>= 1;
        if (n > 0) { base = n_mul(base, base); }
    }
    if (neg) { return n_div(ss_from_int(1), r); }
    return r;
}

static ss_num n_round(ss_num x, long digits)
{
#ifdef SS_FIXED
    long q = 1, i, n;
    int neg = x < 0;
    if (digits >= 2) { return x; }
    if (digits < -7) { return 0; }
    for (i = 0; i < 2 - digits; i++) { q *= 10; }
    n = neg ? -x : x;
    n = ((n + q / 2) / q) * q;
    return neg ? -n : n;
#else
    ss_num p = 1, t;
    long i, l;
    if (digits > 15) { return x; }
    if (digits < -15) { return 0; }
    for (i = 0; i < (digits < 0 ? -digits : digits); i++) { p *= 10; }
    t = digits >= 0 ? x * p : x / p;
    if (t > 2.0e9 || t < -2.0e9) { return x; }
    l = (long)(t + (t >= 0 ? 0.5 : -0.5));
    t = (ss_num)l;
    return digits >= 0 ? t / p : t * p;
#endif
}

static ss_num cell_value(int col, int row)
{
    ss_cell *c = &cells[row * SS_COLS + col];
    if (eskip) { return 0; }
    if (c->kind == SS_NUMBER) { return c->val; }
    if (c->kind == SS_FORMULA) {
        if (c->state != 2) { fail(SS_E_CIRC); return 0; }
        if (c->err != SS_OK) { fail(c->err); return 0; }
        return c->val;
    }
    return 0;
}

static ss_num parse_cmp(void);

static void arg_sep(void)
{
    skipws();
    if (*ep == ',' || *ep == ';') { ep++; } else { synerr(); }
}

static void close_paren(void)
{
    skipws();
    if (*ep == ')') { ep++; } else { synerr(); }
}

/* Running totals of SUM, AVERAGE, MIN, MAX and COUNT. */
typedef struct { ss_num sum, lo, hi; long count; } ss_acc;

static void acc_add(ss_acc *a, ss_num v)
{
    if (a->count == 0) { a->lo = v; a->hi = v; } else {
        if (v < a->lo) { a->lo = v; }
        if (v > a->hi) { a->hi = v; }
    }
    a->sum = n_add(a->sum, v);
    a->count++;
}

static void acc_cell(ss_acc *a, int col, int row)
{
    ss_cell *c = &cells[row * SS_COLS + col];
    if (c->kind == SS_NUMBER) { acc_add(a, c->val); }
    else if (c->kind == SS_FORMULA) {
        if (c->state != 2) { fail(SS_E_CIRC); return; }
        if (c->err != SS_OK) { fail(c->err); return; }
        acc_add(a, c->val);
    }
}

static void parse_aggregate(ss_acc *a)
{
    a->sum = 0; a->lo = 0; a->hi = 0; a->count = 0;
    skipws();
    if (*ep == ')') { return; }
    for (;;) {
        int c0 = 0, r0 = 0, c1 = 0, r1 = 0, fc, fr, kind, k2 = 0, handled = 0;
        const char *end = ep, *end2 = ep;
        skipws();
        kind = ref_at(ep, &c0, &r0, &end, &fc, &fr);
        if (kind != 0 && *end == ':') {
            k2 = ref_at(end + 1, &c1, &r1, &end2, &fc, &fr);
            if (k2 != 0) {
                ep = end2;
                handled = 1;
                if (kind < 0 || k2 < 0) { fail(SS_E_REF); }
                else if (!eskip) {
                    int c, r, t;
                    if (c1 < c0) { t = c0; c0 = c1; c1 = t; }
                    if (r1 < r0) { t = r0; r0 = r1; r1 = t; }
                    for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) { acc_cell(a, c, r); } }
                }
            }
        }
        if (!handled && kind != 0) {
            const char *after = end;
            while (*after == ' ') { after++; }
            if (*after == ',' || *after == ';' || *after == ')') {
                ep = end;
                handled = 1;
                if (kind < 0) { fail(SS_E_REF); } else if (!eskip) { acc_cell(a, c0, r0); }
            }
        }
        if (!handled) {
            ss_num v = parse_cmp();
            if (!eskip && eerr == SS_OK) { acc_add(a, v); }
        }
        skipws();
        if (*ep == ',' || *ep == ';') { ep++; continue; }
        break;
    }
}

static ss_num parse_function(const char *name, int len)
{
    char word[10];
    ss_num a, b, c;
    int i;
    if (len > 8) { fail(SS_E_NAME); len = 8; }
    for (i = 0; i < len; i++) { word[i] = upper(name[i]); }
    word[i] = 0;
    skipws();
    ep++; /* '(' */
    if (strcmp(word, "SUM") == 0 || strcmp(word, "AVERAGE") == 0 || strcmp(word, "AVG") == 0 ||
        strcmp(word, "MIN") == 0 || strcmp(word, "MAX") == 0 || strcmp(word, "COUNT") == 0) {
        ss_acc acc;
        parse_aggregate(&acc);
        close_paren();
        if (word[1] == 'U') { return acc.sum; }                     /* SUM */
        if (word[1] == 'V') {                                       /* AVERAGE, AVG */
            if (acc.count == 0) { fail(SS_E_DIV0); return 0; }
            return n_div(acc.sum, ss_from_int(acc.count));
        }
        if (word[1] == 'I') { return acc.count == 0 ? 0 : acc.lo; } /* MIN */
        if (word[1] == 'A') { return acc.count == 0 ? 0 : acc.hi; } /* MAX */
        return ss_from_int(acc.count);                              /* COUNT */
    }
    if (strcmp(word, "IF") == 0) {
        ss_num r;
        a = parse_cmp();
        arg_sep();
        if (eerr == SS_OK && !eskip && a != 0) {
            r = parse_cmp();
            arg_sep();
            eskip++; parse_cmp(); eskip--;
        } else if (eerr == SS_OK && !eskip) {
            eskip++; parse_cmp(); eskip--;
            arg_sep();
            r = parse_cmp();
        } else {
            parse_cmp(); arg_sep(); r = parse_cmp();
        }
        close_paren();
        return r;
    }
    if (strcmp(word, "ABS") == 0) { a = parse_cmp(); close_paren(); return a < 0 ? -a : a; }
    if (strcmp(word, "SQRT") == 0) { a = parse_cmp(); close_paren(); return eskip ? 0 : n_sqrt(a); }
    if (strcmp(word, "INT") == 0) { a = parse_cmp(); close_paren(); return n_floor(a); }
    if (strcmp(word, "ROUND") == 0) {
        a = parse_cmp();
        arg_sep();
        b = parse_cmp();
        close_paren();
        return n_round(a, ss_to_int(b));
    }
    if (strcmp(word, "MOD") == 0) {
        a = parse_cmp();
        arg_sep();
        b = parse_cmp();
        close_paren();
        if (b == 0) { fail(SS_E_DIV0); return 0; }
        c = n_floor(n_div(a, b));
        return n_sub(a, n_mul(b, c));
    }
    fail(SS_E_NAME);
    skipws();
    if (*ep != ')') {
        for (;;) {
            eskip++; parse_cmp(); eskip--;
            skipws();
            if (*ep == ',' || *ep == ';') { ep++; } else { break; }
        }
    }
    close_paren();
    return 0;
}

static ss_num parse_primary(void)
{
    ss_num v = 0;
    skipws();
    if (*ep == '(') {
        ep++;
        v = parse_cmp();
        close_paren();
        return v;
    }
    if (is_digit(*ep) || *ep == '.') {
        if (!number_prefix(&ep, &v)) { synerr(); return 0; }
        return v;
    }
    if (*ep == '#') {
        fail(SS_E_REF);
        ep++;
        while (is_alpha(*ep) || *ep == '!' || *ep == '?' || *ep == '/' || is_digit(*ep)) { ep++; }
        return 0;
    }
    if (is_alpha(*ep) || *ep == '$') {
        int col = 0, row = 0, fc, fr, kind, c1, r1;
        const char *end = ep, *end2 = ep, *word = ep;
        kind = ref_at(ep, &col, &row, &end, &fc, &fr);
        if (kind != 0) {
            if (*end == ':' && ref_at(end + 1, &c1, &r1, &end2, &fc, &fr) != 0) {
                ep = end2;
                fail(SS_E_VALUE);
                return 0;
            }
            ep = end;
            if (kind < 0) { fail(SS_E_REF); return 0; }
            return cell_value(col, row);
        }
        while (is_alnum(*ep) || *ep == '_' || *ep == '$') { ep++; }
        if (*ep == '(' && ep > word) { return parse_function(word, (int)(ep - word)); }
        fail(SS_E_NAME);
        return 0;
    }
    synerr();
    return 0;
}

static ss_num parse_unary(void);

static ss_num parse_power(void)
{
    ss_num base = parse_primary(), e;
    skipws();
    if (*ep == '^') {
        ep++;
        e = parse_unary();
        if (eerr != SS_OK || eskip) { return 0; }
        return n_pow(base, e);
    }
    return base;
}

static ss_num parse_unary(void)
{
    skipws();
    if (*ep == '-') { ep++; return -parse_unary(); }
    if (*ep == '+') { ep++; return parse_unary(); }
    return parse_power();
}

static ss_num parse_term(void)
{
    ss_num v = parse_unary(), w;
    for (;;) {
        skipws();
        if (*ep == '*') { ep++; w = parse_unary(); v = n_mul(v, w); }
        else if (*ep == '/') { ep++; w = parse_unary(); v = n_div(v, w); }
        else { return v; }
    }
}

static ss_num parse_sum(void)
{
    ss_num v = parse_term(), w;
    for (;;) {
        skipws();
        if (*ep == '+') { ep++; w = parse_term(); v = n_add(v, w); }
        else if (*ep == '-') { ep++; w = parse_term(); v = n_sub(v, w); }
        else { return v; }
    }
}

static ss_num parse_cmp(void)
{
    ss_num a = parse_sum(), b;
    int op = 0;
    skipws();
    if (*ep == '=') { op = 1; ep++; }
    else if (*ep == '<' && ep[1] == '>') { op = 2; ep += 2; }
    else if (*ep == '<' && ep[1] == '=') { op = 5; ep += 2; }
    else if (*ep == '>' && ep[1] == '=') { op = 6; ep += 2; }
    else if (*ep == '<') { op = 3; ep++; }
    else if (*ep == '>') { op = 4; ep++; }
    if (op == 0) { return a; }
    b = parse_sum();
    switch (op) {
    case 1: return ss_from_int(a == b);
    case 2: return ss_from_int(a != b);
    case 3: return ss_from_int(a < b);
    case 4: return ss_from_int(a > b);
    case 5: return ss_from_int(a <= b);
    default: return ss_from_int(a >= b);
    }
}

/* True when text is a valid formula (used to tell "-A1+2" from the label "-- total --"). */
static int syntax_ok(const char *text)
{
    int saved_err = eerr, saved_skip = eskip, ok;
    const char *saved_ep = ep;
    eerr = SS_OK;
    eskip = 1;
    ep = text;
    parse_cmp();
    skipws();
    ok = eerr == SS_OK && *ep == 0;
    eerr = saved_err;
    eskip = saved_skip;
    ep = saved_ep;
    return ok;
}


/* ------------------------------------------------------------------ recalculation */

static void eval_cell(int idx)
{
    ss_cell *c = &cells[idx];
    if (c->err == SS_E_CIRC || c->err == SS_E_DEPTH) { c->val = 0; }
    else {
        ep = pool + c->off;
        eerr = SS_OK;
        eskip = 0;
        c->val = parse_cmp();
        skipws();
        if (*ep != 0) { synerr(); }
        c->err = (unsigned char)eerr;
        if (eerr != SS_OK) { c->val = 0; }
    }
#ifdef SS_TRACE
    ss_trace[eval_count] = idx;
#endif
    eval_count++;
}

/* The next formula the cell of frame f still waits for, or -1 when its references are all done. */
static int next_dep(ss_frame *f)
{
    const char *p;
    int found;
    for (;;) {
        if (f->rc0 != 255) {
            while (f->rr <= f->rr1) {
                while (f->rc <= f->rc1) {
                    int i = f->rr * SS_COLS + f->rc;
                    f->rc++;
                    if (cells[i].kind == SS_FORMULA && cells[i].state != 2) { return i; }
                }
                f->rc = f->rc0;
                f->rr++;
            }
            f->rc0 = 255;
        }
        p = pool + f->pos;
        found = 0;
        while (*p && !found) {
            char ch = *p;
            if (is_digit(ch) || ch == '.') {
                ss_num dummy;
                if (!number_prefix(&p, &dummy)) { p++; }
            } else if (is_alpha(ch) || ch == '$') {
                int c0 = 0, r0 = 0, c1 = 0, r1 = 0, fc, fr, kind, k2;
                const char *end = p, *end2 = p;
                kind = ref_at(p, &c0, &r0, &end, &fc, &fr);
                if (kind == 0) {
                    p++;
                    while (is_alnum(*p) || *p == '_') { p++; }
                    continue;
                }
                k2 = 0;
                if (*end == ':') { k2 = ref_at(end + 1, &c1, &r1, &end2, &fc, &fr); }
                if (k2 != 0) {
                    p = end2;
                    if (kind > 0 && k2 > 0) {
                        int t;
                        if (c1 < c0) { t = c0; c0 = c1; c1 = t; }
                        if (r1 < r0) { t = r0; r0 = r1; r1 = t; }
                        f->rc0 = (unsigned char)c0; f->rr0 = (unsigned char)r0;
                        f->rc1 = (unsigned char)c1; f->rr1 = (unsigned char)r1;
                        f->rc = (unsigned char)c0; f->rr = (unsigned char)r0;
                        found = 1;
                    }
                } else {
                    p = end;
                    if (kind > 0) {
                        int i = r0 * SS_COLS + c0;
                        if (cells[i].kind == SS_FORMULA && cells[i].state != 2) {
                            f->pos = (unsigned short)(p - pool);
                            return i;
                        }
                    }
                }
            } else {
                p++;
            }
        }
        f->pos = (unsigned short)(p - pool);
        if (!found) { return -1; }
    }
}

static void push_frame(int sp, int idx)
{
    ss_frame *f = &walk[sp];
    f->idx = (unsigned short)idx;
    f->pos = cells[idx].off;
    f->rc0 = 255;
    f->rr0 = 0; f->rc1 = 0; f->rr1 = 0; f->rc = 0; f->rr = 0;
    cells[idx].state = 1;
}

void ss_recalc(void)
{
    int i, sp, d;
    eval_count = 0;
    for (i = 0; i < SS_COLS * SS_ROWS; i++) {
        if (cells[i].kind == SS_FORMULA) { cells[i].state = 0; cells[i].err = SS_OK; }
    }
    for (i = 0; i < SS_COLS * SS_ROWS; i++) {
        if (cells[i].kind != SS_FORMULA || cells[i].state != 0) { continue; }
        sp = 0;
        push_frame(sp, i);
        sp++;
        while (sp > 0) {
            ss_frame *f = &walk[sp - 1];
            d = next_dep(f);
            if (d >= 0) {
                if (cells[d].state == 1) { cells[f->idx].err = SS_E_CIRC; }
                else if (sp >= SS_STACK) { cells[f->idx].err = SS_E_DEPTH; }
                else { push_frame(sp, d); sp++; }
            } else {
                eval_cell(f->idx);
                cells[f->idx].state = 2;
                sp--;
            }
        }
    }
}

int ss_eval_count(void) { return eval_count; }

const char *ss_error_text(int error)
{
    switch (error) {
    case SS_E_DIV0: return "#DIV/0!";
    case SS_E_REF: return "#REF!";
    case SS_E_CIRC: return "#CIRC!";
    case SS_E_NAME: return "#NAME?";
    case SS_E_VALUE: return "#VALUE!";
    case SS_E_NUM: return "#NUM!";
    case SS_E_ERR: return "#ERR!";
    case SS_E_DEPTH: return "#DEPTH!";
    default: return "";
    }
}

/* ------------------------------------------------------------------ grid */

static int valid(int col, int row)
{
    return col >= 0 && col < SS_COLS && row >= 0 && row < SS_ROWS;
}

void ss_init(void)
{
    int i;
    memset(cells, 0, sizeof(cells));
    for (i = 0; i < SS_COLS * SS_ROWS; i++) { cells[i].fmt = SS_FMT_GENERAL; }
    for (i = 0; i < SS_COLS; i++) { colw[i] = SS_DEFAULT_WIDTH; }
    pool_used = 0;
    eval_count = 0;
}

void ss_clear(int col, int row)
{
    if (valid(col, row)) {
        ss_cell *c = &cells[row * SS_COLS + col];
        c->kind = SS_EMPTY;
        c->err = SS_OK;
        c->val = 0;
        c->off = 0;
    }
}

void ss_clear_all(void)
{
    unsigned char keep[SS_COLS];
    int i;
    for (i = 0; i < SS_COLS; i++) { keep[i] = colw[i]; }
    ss_init();
    for (i = 0; i < SS_COLS; i++) { colw[i] = keep[i]; }
}

int ss_set(int col, int row, const char *input)
{
    static char text[SS_MAX_INPUT + 1];
    static char body[SS_MAX_INPUT + 1];
    const char *s;
    int len, idx, kind = SS_TEXT;
    ss_num v = 0;
    unsigned short off = 0;
    ss_cell *c;
    if (!valid(col, row)) { return -1; }
    idx = row * SS_COLS + col;
    c = &cells[idx];
    while (*input == ' ') { input++; }
    len = (int)strlen(input);
    if (len > SS_MAX_INPUT) { len = SS_MAX_INPUT; }
    memcpy(text, input, (size_t)len);
    text[len] = 0;
    while (len > 0 && text[len - 1] == ' ') { text[--len] = 0; }
    s = text;
    if (len == 0) { ss_clear(col, row); return 0; }
    if (*s == '\'' || *s == '"') {
        int quoted = *s == '"';
        s++;
        len--;
        if (quoted && len > 0 && s[len - 1] == '"') { len--; }
    } else if (*s == '=') {
        s++;
        len--;
        while (*s == ' ') { s++; len--; }
        kind = SS_FORMULA;
    } else if (ss_parse_number(s, &v)) {
        kind = SS_NUMBER;
    } else if ((*s == '+' || *s == '-' || *s == '(') && syntax_ok(s)) {
        kind = SS_FORMULA;
    }
    if (kind == SS_TEXT || kind == SS_FORMULA) {
        memcpy(body, s, (size_t)len);
        body[len] = 0;
        off = pool_store((unsigned short)idx, body, len);
        if (off == 0xFFFF) { return -2; }
    }
    c->kind = (unsigned char)kind;
    c->off = off;
    c->val = kind == SS_NUMBER ? v : 0;
    c->err = SS_OK;
    c->state = 0;
    return 0;
}

int ss_kind(int col, int row) { return valid(col, row) ? cells[row * SS_COLS + col].kind : SS_EMPTY; }

int ss_error(int col, int row)
{
    ss_cell *c;
    if (!valid(col, row)) { return SS_E_REF; }
    c = &cells[row * SS_COLS + col];
    return c->kind == SS_FORMULA ? c->err : SS_OK;
}

ss_num ss_value(int col, int row)
{
    ss_cell *c;
    if (!valid(col, row)) { return 0; }
    c = &cells[row * SS_COLS + col];
    if (c->kind == SS_NUMBER) { return c->val; }
    if (c->kind == SS_FORMULA && c->err == SS_OK) { return c->val; }
    return 0;
}

void ss_set_format(int col, int row, int format)
{
    if (valid(col, row)) { cells[row * SS_COLS + col].fmt = (unsigned char)(format > 9 ? SS_FMT_GENERAL : format); }
}

int ss_get_format(int col, int row) { return valid(col, row) ? cells[row * SS_COLS + col].fmt : SS_FMT_GENERAL; }

int ss_col_width(int col) { return col >= 0 && col < SS_COLS ? colw[col] : SS_DEFAULT_WIDTH; }

void ss_set_col_width(int col, int width)
{
    if (col >= 0 && col < SS_COLS) { colw[col] = (unsigned char)(width < 3 ? 3 : width > 40 ? 40 : width); }
}

int ss_source(int col, int row, char *buf, int size)
{
    ss_cell *c;
    static char tmp[SS_MAX_INPUT + 8];
    if (size < 2) { return 0; }
    buf[0] = 0;
    if (!valid(col, row)) { return 0; }
    c = &cells[row * SS_COLS + col];
    tmp[0] = 0;
    if (c->kind == SS_NUMBER) { ss_format_number(c->val, SS_FMT_GENERAL, tmp); }
    else if (c->kind == SS_FORMULA) { tmp[0] = '='; strcpy(tmp + 1, pool + c->off); }
    else if (c->kind == SS_TEXT) {
        ss_num v;
        const char *t = pool + c->off;
        if (*t == '\'' || *t == '"' || *t == '=' || ss_parse_number(t, &v) ||
            ((*t == '+' || *t == '-' || *t == '(') && syntax_ok(t))) {
            tmp[0] = '\'';
            strcpy(tmp + 1, t);
        } else {
            strcpy(tmp, t);
        }
    }
    strncpy(buf, tmp, (size_t)(size - 1));
    buf[size - 1] = 0;
    return (int)strlen(buf);
}

int ss_display(int col, int row, char *buf, int width)
{
    ss_cell *c;
    static char tmp[SS_MAX_INPUT + 8];
    int right = 0, fit;
    buf[0] = 0;
    if (!valid(col, row) || width < 1) { return 0; }
    c = &cells[row * SS_COLS + col];
    tmp[0] = 0;
    if (c->kind == SS_TEXT) { strncpy(tmp, pool + c->off, sizeof(tmp) - 1); tmp[sizeof(tmp) - 1] = 0; }
    else if (c->kind == SS_NUMBER || (c->kind == SS_FORMULA && c->err == SS_OK)) {
        right = 1;
        fit = fit_number(c->val, c->fmt, width, tmp);
        if (fit < 0) { memset(tmp, '#', (size_t)width); tmp[width] = 0; }
    } else if (c->kind == SS_FORMULA) {
        right = 1;
        strcpy(tmp, ss_error_text(c->err));
        if ((int)strlen(tmp) > width) {
            if (width >= 4) { strcpy(tmp, "#ERR"); } else { memset(tmp, '#', (size_t)width); tmp[width] = 0; }
        }
    }
    strncpy(buf, tmp, (size_t)width);
    buf[width] = 0;
    return right;
}

/* ------------------------------------------------------------------ replicate */

int ss_copy(int scol, int srow, int dcol, int drow)
{
    ss_cell *s;
    static char src[SS_MAX_INPUT + 8], out[SS_MAX_INPUT * 2 + 8];
    const char *p;
    char *o;
    int dc = dcol - scol, dr = drow - srow, fmt, rc;
    if (!valid(scol, srow) || !valid(dcol, drow)) { return -1; }
    s = &cells[srow * SS_COLS + scol];
    fmt = s->fmt;
    if (s->kind == SS_EMPTY) { ss_clear(dcol, drow); ss_set_format(dcol, drow, fmt); return 0; }
    if (s->kind != SS_FORMULA) {
        ss_source(scol, srow, src, sizeof(src));
        rc = ss_set(dcol, drow, src);
        ss_set_format(dcol, drow, fmt);
        return rc;
    }
    p = pool + s->off;
    o = out;
    *o++ = '=';
    while (*p && o < out + sizeof(out) - 12) {
        int c0 = 0, r0 = 0, fc, fr, kind;
        const char *end = p;
        if (is_alpha(*p) || *p == '$') {
            kind = ref_at(p, &c0, &r0, &end, &fc, &fr);
            if (kind != 0) {
                int nc = fc ? c0 : c0 + dc, nr = fr ? r0 : r0 + dr;
                if (kind < 0 || nc < 0 || nc >= SS_COLS || nr < 0 || nr >= SS_ROWS) {
                    strcpy(o, "#REF!");
                    o += 5;
                } else {
                    if (fc) { *o++ = '$'; }
                    *o++ = (char)('A' + nc);
                    if (fr) { *o++ = '$'; }
                    o = put_ulong(o, (unsigned long)(nr + 1));
                }
                p = end;
                continue;
            }
            *o++ = *p++;
            while (is_alnum(*p) || *p == '_') { *o++ = *p++; }
            continue;
        }
        if (is_digit(*p) || *p == '.') {
            while (is_alnum(*p) || *p == '.') { *o++ = *p++; }
            continue;
        }
        *o++ = *p++;
    }
    *o = 0;
    rc = ss_set(dcol, drow, out);
    ss_set_format(dcol, drow, fmt);
    return rc;
}


/* ------------------------------------------------------------------ file access */

#if defined(SS_EXTERNAL_IO)
/* ss_fopen, ss_fvalid, ss_fclose, io_puts and io_getline come from the platform (ss_zx_file.c). */
#elif defined(SS_RAWIO)
/* cc65 uses the low-level file calls: the stdio layer costs more memory than a small machine can spare. */
static char io_buf[64];
static int io_len, io_pos;

ss_file ss_fopen(const char *name, int write)
{
    io_len = 0;     /* the buffer is shared: bytes left over from reading a file must not be written into the next one */
    io_pos = 0;
#ifdef __CPC__
    return ss_cpc_open(name, write);    /* AMSDOS keeps the previous file as .BAK */
#else
    if (write) {
        remove(name);
#ifdef SS_FORCE_RAWIO
        return open(name, O_WRONLY | O_CREAT | O_TRUNC, 0644);   /* the host's open() needs the permission bits */
#else
        /* The old file is already gone (remove above); the cc65 ProDOS open() refuses O_TRUNC. */
        return open(name, O_WRONLY | O_CREAT);
#endif
    }
    return open(name, O_RDONLY);
#endif
}

int ss_fvalid(ss_file file) { return file >= 0; }

int ss_fclose(ss_file file)
{
    int rc = 0;
    if (io_len > 0 && io_pos == -1) {
        if (write(file, io_buf, (unsigned)io_len) != io_len) { rc = -1; }
        io_len = 0;
    }
    if (close(file) != 0) { rc = -1; }
    return rc;
}

static int io_puts(ss_file file, const char *text)
{
    io_pos = -1;
    while (*text) {
        if (io_len == (int)sizeof(io_buf)) {
            if (write(file, io_buf, (unsigned)io_len) != io_len) { return -1; }
            io_len = 0;
        }
        io_buf[io_len++] = *text++;
    }
    return 0;
}

/* Reads one line (without its end of line); returns 0 at the end of the file. */
static int io_getline(ss_file file, char *line, int size)
{
    int n = 0, got = 0;
    for (;;) {
        char c;
        if (io_pos >= io_len) {
            int r = read(file, io_buf, sizeof(io_buf));
            if (r <= 0) { break; }
            io_len = r;
            io_pos = 0;
        }
        c = io_buf[io_pos++];
        got = 1;
        if (c == '\n' || c == '\r') { if (n > 0 || c == '\n') { break; } continue; }
        if (n < size - 1) { line[n++] = c; }
    }
    line[n] = 0;
    return got;
}
#else
ss_file ss_fopen(const char *name, int write) { return fopen(name, write ? "w" : "r"); }
int ss_fvalid(ss_file file) { return file != NULL; }
int ss_fclose(ss_file file) { return fclose(file) == 0 ? 0 : -1; }
static int io_puts(ss_file file, const char *text) { return fputs(text, file) == EOF ? -1 : 0; }
static int io_getline(ss_file file, char *line, int size)
{
    int n;
    if (fgets(line, size, file) == NULL) { return 0; }
    n = (int)strlen(line);
    while (n > 0 && (line[n - 1] == '\n' || line[n - 1] == '\r')) { line[--n] = 0; }
    return 1;
}
#endif

/* ------------------------------------------------------------------ files */

int ss_save(ss_file file)
{
    int c, r;
    char name[8], head[4];
    static char text[SS_MAX_INPUT + 8];
    if (io_puts(file, "SHEET 1\n") != 0) { return -1; }
    for (c = 0; c < SS_COLS; c++) {
        if (colw[c] != SS_DEFAULT_WIDTH) {
            char *o = text;
            *o++ = 'W'; *o++ = ' '; *o++ = (char)('A' + c); *o++ = ' ';
            o = put_ulong(o, (unsigned long)colw[c]);
            *o++ = '\n'; *o = 0;
            if (io_puts(file, text) != 0) { return -1; }
        }
    }
    for (r = 0; r < SS_ROWS; r++) {
        for (c = 0; c < SS_COLS; c++) {
            ss_cell *cell = &cells[r * SS_COLS + c];
            if (cell->kind == SS_EMPTY && cell->fmt == SS_FMT_GENERAL) { continue; }
            head[0] = cell->kind == SS_NUMBER ? 'N' : cell->kind == SS_TEXT ? 'T' : cell->kind == SS_FORMULA ? 'F' : 'E';
            head[1] = ' ';
            head[2] = cell->fmt == SS_FMT_GENERAL ? 'g' : (char)('0' + cell->fmt);
            head[3] = 0;
            ss_cell_name(c, r, name);
            if (cell->kind == SS_NUMBER) { ss_format_number(cell->val, SS_FMT_GENERAL, text); }
            else if (cell->kind == SS_FORMULA) { text[0] = '='; strcpy(text + 1, pool + cell->off); }
            else if (cell->kind == SS_TEXT) { strcpy(text, pool + cell->off); }
            else { text[0] = 0; }
            if (io_puts(file, name) != 0 || io_puts(file, " ") != 0 || io_puts(file, head) != 0 ||
                io_puts(file, " ") != 0 || io_puts(file, text) != 0 || io_puts(file, "\n") != 0) { return -1; }
        }
    }
    return 0;
}

int ss_load(ss_file file)
{
    static char line[SS_MAX_INPUT + 24], input[SS_MAX_INPUT + 4];
    char name[12];
    int loaded = 0, col, row, nl;
    if (!io_getline(file, line, sizeof(line)) || strncmp(line, "SHEET", 5) != 0) { return -1; }
    ss_init();
    while (io_getline(file, line, sizeof(line))) {
        char *space, *p, kind, fmt;
        if (line[0] == 'W' && line[1] == ' ' && line[2] >= 'A' && line[2] < 'A' + SS_COLS) {
            int w = 0;
            p = line + 3;
            while (*p == ' ') { p++; }
            while (is_digit(*p)) { w = w * 10 + (*p - '0'); p++; }
            ss_set_col_width(line[2] - 'A', w);
            continue;
        }
        space = strchr(line, ' ');
        if (space == NULL) { continue; }
        nl = (int)(space - line);
        if (nl < 2 || nl > 5) { continue; }
        memcpy(name, line, (size_t)nl);
        name[nl] = 0;
        if (!ss_parse_ref(name, &col, &row)) { continue; }
        if (space[1] == 0 || space[2] != ' ' || space[3] == 0) { continue; }
        kind = space[1];
        fmt = space[3];
        p = space[4] == ' ' ? space + 5 : space + 4;
        if (kind == 'T') { input[0] = '\''; strncpy(input + 1, p, SS_MAX_INPUT); input[SS_MAX_INPUT + 1] = 0; }
        else { strncpy(input, p, SS_MAX_INPUT); input[SS_MAX_INPUT] = 0; }
        if (kind != 'E' && ss_set(col, row, input) != 0) { continue; }
        ss_set_format(col, row, fmt >= '0' && fmt <= '9' ? fmt - '0' : SS_FMT_GENERAL);
        if (kind != 'E') { loaded++; }
    }
    ss_recalc();
    return loaded;
}
