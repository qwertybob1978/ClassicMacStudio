#ifdef RETRO_A2_LCX
extern unsigned char _LCX_LOAD__[], _LCX_SIZE__[];
/* Language Card image. The segment LCX (code and tables marked above) is linked to run at $D400-$DFFF, the part of Language
 * Card bank 2 that ProDOS 8 leaves alone, and is stored in its own disk file GAME.LCX instead of in the program file, so it
 * costs no program memory at all. It is read with three ProDOS 8 MLI calls (OPEN, READ, CLOSE: far smaller than the C
 * library's file functions) and copied into the card: reading $C083 twice write-enables RAM bank 2, reading $C080
 * afterwards selects it for reading again with writes protected (the state the cc65 start-up leaves for main). Hi-Res page 1
 * is not shown yet and serves as the MLI I/O buffer ($2000, 1 KB, page aligned) and the transfer buffer ($2400). The MLI is
 * called through a 7-byte stub at $0300 (JSR $BF00, call code, parameter list address), as the ProDOS 8 manual describes. */
static unsigned char mli_stub(unsigned char op, const unsigned char *params)
{
    unsigned char *c = (unsigned char *)0x0300;
    c[0] = 0x20;
    c[1] = 0x00;
    c[2] = 0xbf;
    c[3] = op;
    c[4] = (unsigned char)(unsigned)params;
    c[5] = (unsigned char)((unsigned)params >> 8);
    c[6] = 0x60;
    return ((unsigned char (*)(void))0x0300)();
}

/* A partial pathname needs a ProDOS prefix. When none is set (error $40) take the volume of the last device used ($BF30):
 * ON_LINE ($C5) returns its name, SET_PREFIX ($C6) makes "/NAME" the prefix. $2600 holds the pathname being built. */
static void lcx_prefix(void)
{
    static unsigned char get_pb[3] = {1, 0x00, 0x26};
    static unsigned char line_pb[4] = {2, 0, 0x00, 0x27};
    static unsigned char set_pb[3] = {1, 0x00, 0x26};
    unsigned char *buf = (unsigned char *)0x2600, *rec = (unsigned char *)0x2700;
    unsigned char len, i;
    if (mli_stub(0xc7, get_pb) || buf[0]) return;
    line_pb[1] = *(unsigned char *)0xbf30;
    if (mli_stub(0xc5, line_pb)) return;
    len = rec[0] & 0x0f;
    if (!len) return;
    buf[0] = len + 1;
    buf[1] = '/';
    for (i = 0; i < len; ++i) buf[2 + i] = rec[1 + i];
    mli_stub(0xc6, set_pb);
}

static int lcx_load(void)
{
    static const unsigned char name[] = "\x08GAME.LCX";
    static unsigned char open_pb[6] = {3, 0, 0, 0x00, 0x20, 0};
    static unsigned char read_pb[8] = {4, 0, 0x00, 0x24, 0, 2, 0, 0};
    static unsigned char close_pb[2] = {1, 0};
    unsigned left = (unsigned)_LCX_SIZE__, n;
    unsigned char *dst = _LCX_LOAD__;
    open_pb[1] = (unsigned char)(unsigned)name;
    open_pb[2] = (unsigned char)((unsigned)name >> 8);
    lcx_prefix();
    if (mli_stub(0xc8, open_pb)) return -1;
    read_pb[1] = close_pb[1] = open_pb[5];
    while (left)
    {
        n = left > 512 ? 512 : left;
        read_pb[4] = (unsigned char)n;
        read_pb[5] = (unsigned char)(n >> 8);
        if (mli_stub(0xca, read_pb)) break;
        n = read_pb[6] | ((unsigned)read_pb[7] << 8);
        if (!n) break;
        __asm__("lda $C083");
        __asm__("lda $C083");
        memcpy(dst, (const void *)0x2400, n);
        __asm__("lda $C080");
        dst += n;
        left -= n;
    }
    mli_stub(0xcc, close_pb);
    return left ? -1 : 0;
}
#endif

