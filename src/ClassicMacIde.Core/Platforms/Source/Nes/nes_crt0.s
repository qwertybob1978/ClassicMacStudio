; ClassicStudio NES start-up code and vertical blank handler for cc65 (linked with nes.lib and nes.cfg).
; Cartridge: iNES mapper 1 (MMC1, SNROM board): 32 KB PRG-ROM, 8 KB CHR-RAM, 8 KB PRG-RAM at $6000.

        .export   __STARTUP__ : absolute = 1
        .export   _exit
        .exportzp _nes_frames, _nes_ready, _nes_mask, _nes_queued, _nes_palette_dirty
        .export   _nes_queue_high, _nes_queue_low, _nes_queue_value, _nes_palette, _nes_oam
        .import   _main, zerobss, copydata, initlib
        .import   __CSTACK_START__, __CSTACK_SIZE__
        .include  "zeropage.inc"

PPUCTRL   = $2000
PPUMASK   = $2001
PPUSTATUS = $2002
OAMADDR   = $2003
PPUSCROLL = $2005
PPUADDR   = $2006
PPUDATA   = $2007
OAMDMA    = $4014

        .segment  "HEADER"
        ; NES 2.0 header.
        .byte   "NES", $1A
        .byte   2                       ; 2 x 16 KB PRG-ROM
        .byte   0                       ; no CHR-ROM
        .byte   $11                     ; mapper 1, vertical mirroring
        .byte   $08                     ; NES 2.0
        .byte   0, 0
        .byte   $07                     ; 8 KB PRG-RAM
        .byte   $07                     ; 8 KB CHR-RAM
        .byte   NES_TIMING              ; 0 NTSC, 1 PAL
        .byte   0, 0, 0

        .segment  "ZEROPAGE"
_nes_frames:        .res 1
_nes_ready:         .res 1
_nes_mask:          .res 1
_nes_queued:        .res 1
_nes_palette_dirty: .res 1

        .segment  "OAM"
_nes_oam:           .res 256

        .segment  "LOWBSS"
_nes_queue_high:    .res 48
_nes_queue_low:     .res 48
_nes_queue_value:   .res 48
_nes_palette:       .res 32

        .segment  "STARTUP"

reset:  sei
        cld
        ldx     #$40
        stx     $4017                   ; no APU frame IRQ
        ldx     #$FF
        txs
        inx
        stx     PPUCTRL
        stx     PPUMASK
        stx     $4010
        bit     PPUSTATUS
@wait1: bit     PPUSTATUS
        bpl     @wait1

        ; clear the internal RAM and the cartridge RAM
        lda     #0
        tax
@ram:   sta     $00,x
        sta     $0100,x
        sta     $0300,x
        sta     $0400,x
        sta     $0500,x
        sta     $0600,x
        sta     $0700,x
        inx
        bne     @ram
        lda     #$FF
@oam:   sta     $0200,x                 ; all sprites below the screen
        inx
        bne     @oam

        ; MMC1: reset, vertical mirroring, 32 KB PRG, 8 KB CHR; PRG-RAM enabled
        lda     #$80
        sta     $8000
        lda     #%00010
        ldx     #$80
        jsr     mmc1
        lda     #0
        ldx     #$A0
        jsr     mmc1
        lda     #0
        ldx     #$C0
        jsr     mmc1
        lda     #0
        ldx     #$E0
        jsr     mmc1

        lda     #$00
        sta     ptr1
        lda     #$60
        sta     ptr1+1
        lda     #0
        tay
        ldx     #$20
@wram:  sta     (ptr1),y
        iny
        bne     @wram
        inc     ptr1+1
        dex
        bne     @wram

@wait2: bit     PPUSTATUS
        bpl     @wait2

        lda     #<(__CSTACK_START__ + __CSTACK_SIZE__)
        sta     c_sp
        lda     #>(__CSTACK_START__ + __CSTACK_SIZE__)
        sta     c_sp+1
        jsr     zerobss
        jsr     copydata
        jsr     initlib
        lda     #$80                    ; vertical blank interrupt on, background and sprites from pattern table 0
        sta     PPUCTRL
        jsr     _main
_exit:  jmp     _exit

; Writes A to the MMC1 register selected by the address high byte in X ($80, $A0, $C0, $E0).
mmc1:   stx     ptr1+1
        ldy     #0
        sty     ptr1
        ldx     #5
@bit:   sta     (ptr1),y
        lsr     a
        dex
        bne     @bit
        rts

        .segment  "CODE"

nmi:    pha
        txa
        pha
        tya
        pha
        lda     _nes_mask
        beq     @count                  ; rendering is off: the program owns the PPU
        lda     _nes_ready
        beq     @scroll
        lda     #0
        sta     OAMADDR
        lda     #>_nes_oam
        sta     OAMDMA
        lda     _nes_palette_dirty
        beq     @queue
        bit     PPUSTATUS
        lda     #$3F
        sta     PPUADDR
        ldx     #0
        stx     PPUADDR
@pal:   lda     _nes_palette,x
        sta     PPUDATA
        inx
        cpx     #32
        bne     @pal
        lda     #0
        sta     _nes_palette_dirty
@queue: ldx     #0
        cpx     _nes_queued
        beq     @done
        bit     PPUSTATUS
@next:  lda     _nes_queue_high,x
        sta     PPUADDR
        lda     _nes_queue_low,x
        sta     PPUADDR
        lda     _nes_queue_value,x
        sta     PPUDATA
        inx
        cpx     _nes_queued
        bne     @next
@done:  lda     #0
        sta     _nes_queued
        sta     _nes_ready
@scroll:
        bit     PPUSTATUS
        lda     #$80
        sta     PPUCTRL
        lda     #0
        sta     PPUSCROLL
        sta     PPUSCROLL
        lda     _nes_mask
        sta     PPUMASK
@count: inc     _nes_frames
        pla
        tay
        pla
        tax
        pla
irq:    rti

        .segment  "VECTORS"
        .word   nmi
        .word   reset
        .word   irq
