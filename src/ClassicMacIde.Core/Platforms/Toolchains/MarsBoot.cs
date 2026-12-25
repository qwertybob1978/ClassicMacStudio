namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>Bootstraps for the Mars editions that run from a system disk or a banked cartridge.</summary>
internal static class MarsBoot
{
    internal static string AppleLinker => Apple128k.LinkerConfig.Replace("$9600", "$BC00", StringComparison.Ordinal);

    internal static ToolCommand Assemble(Cc65Toolchain cc65, string directory, string source, string output, string address) =>
        new(Path.Combine(cc65.Home, "bin", OperatingSystem.IsWindows() ? "cl65.exe" : "cl65"),
            ["-t", "none", "--start-addr", address,
                // none.cfg sizes its memory from the stack start: the cartridge image is a file of several banks, not an
                // address range, so it gets room for any size.
                "-Wl", address == "0x2000" ? "-D,__STACKSTART__=0xBC00" : "-D,__STACKSTART__=0x100000",
                "-o", output, source], directory,
            new Dictionary<string, string> { ["CC65_HOME"] = cc65.Home });

    // ProDOS loads the .SYSTEM file at $2000. Move the AppleSingle payload out of Hi-Res
    // memory high byte first, including the case where the source and destination overlap.
    internal static string Apple(string payload) => $$"""
        .setcpu "65C02"
        source = $06
        destination = $08
        remaining = $0A
        .segment "CODE"
            lda #<(end - 1)
            sta source
            lda #>(end - 1)
            sta source + 1
            lda #<($4000 + end - payload - 1)
            sta destination
            lda #>($4000 + end - payload - 1)
            sta destination + 1
            lda #<(end - payload)
            sta remaining
            lda #>(end - payload)
            sta remaining + 1
            ldy #0
        copy:
            lda (source),y
            sta (destination),y
            lda source
            bne :+
            dec source + 1
        :   dec source
            lda destination
            bne :+
            dec destination + 1
        :   dec destination
            lda remaining
            bne :+
            dec remaining + 1
        :   dec remaining
            lda remaining
            ora remaining + 1
            bne copy
            jsr $4000
            jsr $BF00
            .byte $65
            .word quit
        quit:
            .byte 4, 0, 0, 0, 0, 0, 0
        payload:
            .incbin "{{AssemblerPath(payload)}}", 58
        end:

        """;

    // Install a RAM-side copy routine before switching away from the boot ROM bank.
    // With art (the large tile edition) the data first goes from the bank after the program into REU bank 3.
    internal static string Ultimate(string payload, string? art = null)
    {
        var fill = art is null ? "" : """

                lda #<((art - image) / $2000)  ; the art starts on a bank boundary
                sta $DE00
                lda #$00
                sta $DF02
                sta $DF04
                sta $DF05
                sta $DF09
                sta $DF0A
                lda #$80
                sta $DF03
                lda #$03
                sta $DF06
                lda #<(art_end - art)
                sta $DF07
                lda #>(art_end - art)
                sta $DF08
                lda #$90                       ; execute at once: C64 to REU
                sta $DF01
            """;
        var data = art is null ? "" : $"""

                .res (((* - image) + $1FFF) / $2000) * $2000 - (* - image), $FF
            art:
                .include "{AssemblerPath(art)}"
            art_end:
                .assert art_end - art <= $2000, error, "the large tile art must fit one 8 KB bank"
            """;
        return $$"""
        .setcpu "6502"
        source = $FB
        destination = $FD
        remaining = $F7
        bank = $F9
        .segment "CODE"
            image:
            .word boot, boot
            .byte $C3, $C2, $CD, $38, $30
        boot:
            sei
            cld
            ldx #$FF
            txs
            jsr $FF84
            jsr $FF87
            jsr $FF8A
            jsr $FF81
            ldx #<(code_end - code)
        :   lda code - 1,x
            sta $0333,x
            dex
            bne :-
            jmp $0334
        code:{{fill}}
            lda #1
            sta bank
            sta $DE00
            sta destination
            lda #$08
            sta destination + 1
            lda #$00
            sta source
            lda #$80
            sta source + 1
            lda #<(payload_end - payload)
            sta remaining
            lda #>(payload_end - payload)
            sta remaining + 1
            ldy #0
        copy:
            lda (source),y
            sta (destination),y
            inc destination
            bne :+
            inc destination + 1
        :   lda remaining
            bne :+
            dec remaining + 1
        :   dec remaining
            lda remaining
            ora remaining + 1
            beq done
            inc source
            bne copy
            inc source + 1
            lda source + 1
            cmp #$A0
            bne copy
            inc bank
            lda bank
            sta $DE00
            lda #$80
            sta source + 1
            bne copy
        done:
            lda #$80
            sta $DE00
            cli
            jmp $080D
        code_end:
            .res $2000 - (* - boot) - 9, $FF
        payload:
            .incbin "{{AssemblerPath(payload)}}", 2
        payload_end:{{data}}

        """;
    }

    private static string AssemblerPath(string path) => path.Replace('\\', '/');
}
