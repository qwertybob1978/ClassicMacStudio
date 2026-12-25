/*
 * The few compiler helpers LVGL needs that the RISC OS build does not get from a library (no libgcc is linked):
 * 64-bit multiply, divide, remainder and shifts, count-leading-zeros and ffs. Written with 32-bit operations only, so
 * that the compiler cannot turn them into calls to themselves. Little-endian ARM.
 */
typedef unsigned long long u64;
typedef unsigned int u32;
typedef union { u64 value; struct { u32 low, high; } word; } Pair;

u64 __ashldi3(u64 v, int n)
{
    Pair in, out;
    in.value = v;
    if (n == 0) return v;
    if (n >= 32) { out.word.low = 0; out.word.high = in.word.low << (n - 32); }
    else { out.word.low = in.word.low << n; out.word.high = (in.word.high << n) | (in.word.low >> (32 - n)); }
    return out.value;
}

u64 __lshrdi3(u64 v, int n)
{
    Pair in, out;
    in.value = v;
    if (n == 0) return v;
    if (n >= 32) { out.word.high = 0; out.word.low = in.word.high >> (n - 32); }
    else { out.word.high = in.word.high >> n; out.word.low = (in.word.low >> n) | (in.word.high << (32 - n)); }
    return out.value;
}

/* 32 x 32 -> 64 from 16-bit halves */
static void multiply(u32 a, u32 b, Pair *out)
{
    u32 al = a & 0xFFFF, ah = a >> 16, bl = b & 0xFFFF, bh = b >> 16;
    u32 low = al * bl, mid1 = ah * bl, mid2 = al * bh, high = ah * bh;
    u32 mid = (low >> 16) + (mid1 & 0xFFFF) + (mid2 & 0xFFFF);
    out->word.low = (low & 0xFFFF) | (mid << 16);
    out->word.high = high + (mid1 >> 16) + (mid2 >> 16) + (mid >> 16);
}

long long __muldi3(long long a, long long b)
{
    Pair x, y, out;
    x.value = (u64)a;
    y.value = (u64)b;
    multiply(x.word.low, y.word.low, &out);
    out.word.high += x.word.low * y.word.high + x.word.high * y.word.low;
    return (long long)out.value;
}

/* Shift and subtract, one bit at a time. */
static u64 divide(u64 n, u64 d, u64 *remainder)
{
    Pair num, den, quot, rest;
    int bit;
    num.value = n;
    den.value = d;
    quot.value = 0;
    rest.value = 0;
    for (bit = 63; bit >= 0; --bit) {
        u32 next = bit >= 32 ? (num.word.high >> (bit - 32)) & 1 : (num.word.low >> bit) & 1;
        rest.word.high = (rest.word.high << 1) | (rest.word.low >> 31);
        rest.word.low = (rest.word.low << 1) | next;
        if (rest.word.high > den.word.high || (rest.word.high == den.word.high && rest.word.low >= den.word.low)) {
            u32 borrow = rest.word.low < den.word.low;
            rest.word.low -= den.word.low;
            rest.word.high -= den.word.high + borrow;
            if (bit >= 32) quot.word.high |= 1u << (bit - 32);
            else quot.word.low |= 1u << bit;
        }
    }
    if (remainder) *remainder = rest.value;
    return quot.value;
}

u64 __udivdi3(u64 n, u64 d) { return divide(n, d, 0); }
u64 __umoddi3(u64 n, u64 d) { u64 rest; divide(n, d, &rest); return rest; }

long long __divdi3(long long n, long long d)
{
    u64 q = divide(n < 0 ? 0ULL - (u64)n : (u64)n, d < 0 ? 0ULL - (u64)d : (u64)d, 0);
    return (n < 0) != (d < 0) ? (long long)(0ULL - q) : (long long)q;
}

long long __moddi3(long long n, long long d)
{
    u64 rest;
    divide(n < 0 ? 0ULL - (u64)n : (u64)n, d < 0 ? 0ULL - (u64)d : (u64)d, &rest);
    return n < 0 ? (long long)(0ULL - rest) : (long long)rest;
}

int __clzsi2(u32 value)
{
    int n = 0;
    if (!value) return 32;
    while (!(value & 0x80000000u)) { value <<= 1; ++n; }
    return n;
}

int ffs(int value)
{
    int n = 1;
    if (!value) return 0;
    while (!(value & 1)) { value = (int)((u32)value >> 1); ++n; }
    return n;
}
