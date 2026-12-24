namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// cc65 ships no BBC Micro library, so the build writes its own start-up code and linker configuration to
/// <c>build/</c> and links the program against cc65's <c>none</c> library. The program loads at $1900 (PAGE with a
/// disc filing system) and keeps its C stack below the MODE 7 screen at $7C00.
/// </summary>
internal static class BbcRuntime
{
    public const int LoadAddress = 0x1900;

    public static string StartupSource { get; } = """
        ; ClassicStudio BBC Micro start-up code for cc65 (linked with none.lib).
        .export   __STARTUP__ : absolute = 1
        .export   _exit
        .import   _main, zerobss, initlib, donelib
        .import   __STACKSTART__
        .include  "zeropage.inc"

        .segment  "STARTUP"

                lda     #<__STACKSTART__
                sta     c_sp
                lda     #>__STACKSTART__
                sta     c_sp+1
                jsr     zerobss
                jsr     initlib
                jsr     _main
        _exit:  jsr     donelib
                rts

        """.ReplaceLineEndings("\n");

    public static string LinkerConfig { get; } = """
        SYMBOLS {
            __STACKSIZE__:  type = weak,   value = $0400;
            __STACKSTART__: type = weak,   value = $7C00;
        }
        MEMORY {
            ZP:   file = "", define = yes, start = $0070, size = $0020;
            MAIN: file = %O,               start = $1900, size = $6300 - __STACKSIZE__;
        }
        SEGMENTS {
            ZEROPAGE: load = ZP,   type = zp;
            STARTUP:  load = MAIN, type = ro;
            LOWCODE:  load = MAIN, type = ro,  optional = yes;
            ONCE:     load = MAIN, type = ro,  optional = yes;
            CODE:     load = MAIN, type = ro;
            RODATA:   load = MAIN, type = ro;
            DATA:     load = MAIN, type = rw;
            BSS:      load = MAIN, type = bss, define   = yes;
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

        """.ReplaceLineEndings("\n");

    /// <summary>The starter program: MODE 7 text through OSWRCH, a key through OSRDCH.</summary>
    public static string MainSource(string title) =>
        $$"""
        /* {{title}} - a MODE 7 text program for the BBC Micro (cc65). */
        static void vdu(unsigned char value)
        {
            __A__ = value;
            __asm__("jsr $FFEE"); /* OSWRCH */
        }

        static void print(const char *text)
        {
            while (*text) vdu((unsigned char)*text++);
            vdu(13);
            vdu(10);
        }

        int main(void)
        {
            vdu(22); /* MODE 7 */
            vdu(7);
            print("HELLO FROM");
            print("{{title}}");
            print("");
            print("PRESS A KEY");
            __asm__("jsr $FFE0"); /* OSRDCH */
            return 0;
        }
        """;
}
