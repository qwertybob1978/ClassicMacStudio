using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The boot loader of a Commodore 128 cartridge (Magic Desk 128, 16 KB banks) that fills the REU and starts a cc65 program:
/// it copies the data (the manual) into the REU by DMA straight from the cartridge ROM, copies the program to $1C01 and
/// calls it. Without an REU it writes a message on both screens and stops.
/// </summary>
public static class ReuCartridge
{
    public const int BankSize = 0x4000;

    /// <summary>The REU address the data is put at (dualscreen.h).</summary>
    public const int ReuDataAddress = 0x010000;

    /// <summary>The REU address of the bitmap manual pages (dualscreen.c).</summary>
    public const int BitmapManualAddress = 0x040000;

    /// <summary>
    /// The ca65 source of the cartridge image: bank 0 holds the loader, the data starts at bank 1 and the program follows it at
    /// the next bank boundary. <paramref name="programPath"/> is the .prg cl65 writes (its two byte load address is skipped).
    /// </summary>
    public static string C128Loader(string programPath, byte[] data, byte[]? second = null, int secondAddress = 0)
    {
        ArgumentNullException.ThrowIfNull(data);
        // Each data bank is one DMA to its own REU address: the second block (bitmap manual pages) lies elsewhere.
        var addresses = new List<int>();
        var blocks = new List<(byte[] Bytes, int Banks)>();
        void Add(byte[] bytes, int address)
        {
            var count = Math.Max(1, (bytes.Length + BankSize - 1) / BankSize);
            blocks.Add((bytes, count));
            addresses.AddRange(Enumerable.Range(0, count).Select(bank => address + (bank * BankSize)));
        }

        Add(data, ReuDataAddress);
        if (second is not null) Add(second, secondAddress);
        var dataBanks = addresses.Count;
        var programBank = 1 + dataBanks;
        var middle = string.Join(',', addresses.Select(address => (address >> 8) & 0xFF));
        var high = string.Join(',', addresses.Select(address => address >> 16));
        var text = new StringBuilder($$"""
            ; Generated cartridge loader: fills the REU, copies the program to RAM and starts it.
            .setcpu "6502"
            source = $FB
            destination = $FD
            MMU = $FF00
            BANKREG = $DE00
            .segment "CODE"
            image:
                jmp cold
                jmp cold
                .byte $FF, $43, $42, $4D      ; id, "CBM"
            cold:
                sei
                ldx #0
            :   lda stage_load,x             ; two pages: the tape buffer and the RS-232 input buffer
                sta $0B00,x
                lda stage_load + $100,x
                sta $0C00,x
                inx
                bne :-
                jmp $0B00
            stage_load:
            .org $0B00
            stage:
                sei
                cld
                lda #$0A                       ; external function ROM at $8000, KERNAL and I/O
                sta MMU
                lda #$55
                sta $DF04
                lda #$AA
                sta $DF05
                lda $DF04
                cmp #$55
                beq :+
                jmp noreu
            :
                lda $DF05
                cmp #$AA
                beq :+
                jmp noreu
            :
                ; data: one DMA per 16 KB bank, straight from the cartridge
                ldx #0
            dataloop:
                stx BANKREG
                inx
                stx BANKREG
                dex
                lda #$00
                sta $DF02
                sta $DF04
                sta $DF07
                sta $DF09
                sta $DF0A
                lda #$80
                sta $DF03
                lda reumiddle,x
                sta $DF05
                lda reuhigh,x
                sta $DF06
                lda #$40
                sta $DF08
                lda #$90                       ; execute at once: C128 to REU
                sta $DF01
                inx
                cpx #{{dataBanks}}
                beq datadone
                jmp dataloop
            datadone:
                ; program: byte copy from the banks that follow to $1C01
                lda #{{programBank}}
                sta bank
                sta BANKREG
                lda #$00
                sta source
                lda #$80
                sta source + 1
                lda #$01
                sta destination
                lda #$1C
                sta destination + 1
                ldy #0
            copy:
                lda (source),y
                sta (destination),y
                inc destination
                bne :+
                inc destination + 1
            :   inc source
                bne :+
                inc source + 1
                lda source + 1
                cmp #$C0
                bne :+
                inc bank
                lda bank
                sta BANKREG
                lda #$80
                sta source + 1
            :   lda remaining
                bne :+
                dec remaining + 1
            :   dec remaining
                lda remaining
                ora remaining + 1
                beq copied
                jmp copy
            copied:
                lda #0
                sta BANKREG
                sta MMU                        ; the standard configuration BASIC runs in
                cli
                jsr $1C0D                      ; the cc65 entry point
                jmp ($0A00)                    ; BASIC warm start
            noreu:
                lda #0
                sta MMU
                cli
                jsr message
                jsr $FF5F                      ; SWAPPER: the same text on the other screen
                jsr message
            forever:
                jmp forever
            message:
                ldx #0
            :   lda text,x
                beq :+
                jsr $FFD2
                inx
                bne :-
            :   rts
            text:
                .byte 147, 13, "REU REQUIRED - ATTACH A 16 MB REU", 13, 0
            reumiddle:
                .byte {{middle}}
            reuhigh:
                .byte {{high}}
            bank:
                .byte 0
            remaining:
                .word program_end - program
            stage_end:
            .reloc
                .assert stage_end - stage <= 512, error, "loader stage too large"
                .res {{BankSize}} - (* - image), $FF

            """);
        for (var block = 0; block < blocks.Count; block++)
        {
            var (bytes, count) = blocks[block];
            text.Append(CultureInfo.InvariantCulture, $"data{block}:\n");
            for (var at = 0; at < bytes.Length; at += 32)
            {
                text.Append("    .byte ").AppendJoin(',', bytes.Skip(at).Take(32).Select(b => b.ToString(CultureInfo.InvariantCulture))).Append('\n');
            }

            text.Append(CultureInfo.InvariantCulture, $"    .res {count * BankSize} - (* - data{block}), $FF\n");
        }
        text.Append(CultureInfo.InvariantCulture, $"program:\n    .incbin \"{programPath.Replace('\\', '/')}\", 2\nprogram_end:\n");
        return text.ToString();
    }

    /// <summary>The image of the assembled loader as a .crt file (padded to whole banks).</summary>
    public static byte[] C128Crt(string name, byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var count = Math.Max(1, (image.Length + BankSize - 1) / BankSize);
        var banks = Enumerable.Range(0, count).Select(bank =>
        {
            var part = new byte[BankSize];
            Array.Fill(part, (byte)0xFF);
            var at = bank * BankSize;
            Array.Copy(image, at, part, 0, Math.Min(BankSize, image.Length - at));
            return part;
        }).ToArray();
        return CrtWriter.C128MagicDesk(name, banks);
    }
}
