namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The "Apple IIe (enhanced), 128 KB" build: the 65C02 cc65 target (<c>apple2enh</c>) linked with a configuration that adds a
/// second program file for Language Card bank 2.
/// <para>
/// Memory map. $0800-$1FFF is the graphics backend's table area (LOWBSS), $2000-$3FFF Hi-Res page 1, the program runs from
/// $4000 up to HIMEM ($9600, where BASIC.SYSTEM sits). ProDOS 8 leaves Language Card bank 2 from $D400 to $DFFF alone, so the
/// segment <c>LCX</c> is linked to run there. It is written to its own file (<c>NAME.LCX</c>, copied to the disk as
/// <c>GAME.LCX</c>), which the program reads with ProDOS and copies into the card when it starts (see retro_gfx_apple2.c).
/// Unlike cc65's stock <c>LC</c> segment, whose image stays inside the program file, the <c>LCX</c> image costs no program
/// memory: the code and tables placed in it (<c>#pragma code-name ("LCX")</c>, <c>#pragma rodata-name ("LCX")</c>) are moved out
/// of the 21 KB the program may use.
/// </para>
/// <para>
/// Auxiliary memory (the 64 KB of the 80-column card) is reached through cc65's extended-memory API with the library driver
/// <c>a2e.auxmem.emd</c>; see <c>retro_aux.h</c>.
/// </para>
/// Sources: the cc65 documentation (apple2enh.html: Language Card, linker configurations, extended memory drivers) and the
/// stock configuration <c>cfg/apple2enh.cfg</c> that this one is derived from (zlib licence, see THIRD-PARTY-NOTICES.md).
/// </summary>
public static class Apple128k
{
    public const string ConfigFileName = "apple2enh-128k.cfg";

    /// <summary>The ProDOS file name of the Language Card image on the disk.</summary>
    public const string LanguageCardFile = "GAME.LCX";

    /// <summary>The cc65 linker configuration (derived from cc65's apple2enh.cfg).</summary>
    public const string LinkerConfig = """
        # Apple IIe (enhanced), 128 KB + Language Card: program from $4000, Language Card bank 2 image in its own file.
        # Derived from cc65's cfg/apple2enh.cfg.
        FEATURES {
            STARTADDRESS: default = $4000;
        }
        SYMBOLS {
            __EXEHDR__:    type = import;
            __FILETYPE__:  type = weak, value = $0006; # ProDOS file type
            __STACKSIZE__: type = weak, value = $0300; # 768 bytes: the graphical games are shallow
            __HIMEM__:     type = weak, value = $9600; # BASIC.SYSTEM starts here
            __LCADDR__:    type = weak, value = $D400; # behind the ProDOS quit code
            __LCSIZE__:    type = weak, value = $0C00; # rest of bank two
        }
        MEMORY {
            ZP:     file = "", define = yes, start = $0080,        size = $001A;
            HEADER: file = %O,               start = %S - $003A,   size = $003A;
            MAIN:   file = %O, define = yes, start = %S,           size = __HIMEM__ - %S;
            BSS:    file = "",               start = __ONCE_RUN__, size = __HIMEM__ - __STACKSIZE__ - __ONCE_RUN__;
            LC:     file = "", define = yes, start = __LCADDR__,   size = __LCSIZE__;
            LCX:    file = "%O.lcx",         start = __LCADDR__,   size = __LCSIZE__;
            LOW:    file = "", define = yes, start = $0800,        size = $1800;
        }
        SEGMENTS {
            ZEROPAGE: load = ZP,             type = zp;
            EXEHDR:   load = HEADER,         type = ro,  optional = yes;
            STARTUP:  load = MAIN,           type = ro;
            LOWCODE:  load = MAIN,           type = ro,  optional = yes;
            CODE:     load = MAIN,           type = ro;
            RODATA:   load = MAIN,           type = ro;
            DATA:     load = MAIN,           type = rw;
            INIT:     load = MAIN,           type = rw;  # uninitialized, but reserves output space
            ONCE:     load = MAIN,           type = ro,  define   = yes;
            LC:       load = MAIN, run = LC, type = ro,  optional = yes;
            LCX:      load = LCX,            type = ro,  optional = yes, define = yes;
            BSS:      load = BSS,            type = bss, define   = yes;
            LOWBSS:   load = LOW,            type = bss, optional = yes;
        }
        FEATURES {
            CONDES: type    = constructor,
                    label   = __CONSTRUCTOR_TABLE__,
                    count   = __CONSTRUCTOR_COUNT__,
                    segment = ONCE;
            CONDES: type    = destructor,
                    label   = __DESTRUCTOR_TABLE__,
                    count   = __DESTRUCTOR_COUNT__,
                    segment = RODATA;
            CONDES: type    = interruptor,
                    label   = __INTERRUPTOR_TABLE__,
                    count   = __INTERRUPTOR_COUNT__,
                    segment = RODATA,
                    import  = __CALLIRQ__;
        }
        """;
}
