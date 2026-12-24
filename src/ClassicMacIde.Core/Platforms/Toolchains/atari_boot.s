; atari_boot.s - ClassicStudio's boot loader for Atari 8-bit program disks. No DOS is needed.
;
; The disk holds this loader in sectors 1-3 and the program's XEX file from sector 4 on, sector after sector.
; The OS loads the three boot sectors to $0700; the loader then reads the XEX segments, calls each INITAD routine and
; jumps to RUNAD, as a DOS would.
;
; Assembled bytes are embedded in AtariDisk.cs. To rebuild:  ca65 atari_boot.s && ld65 -t none -o atari_boot.bin atari_boot.o
; The XEX length at offset 6+... is patched in by AtariDisk.cs (label "left").

DOSVEC  = $0A
DOSINI  = $0C
DUNIT   = $0301
DCOMND  = $0302
DBUFLO  = $0304
DBUFHI  = $0305
DAUX1   = $030A
DAUX2   = $030B
RUNAD   = $02E0
INITAD  = $02E2
DSKINV  = $E453

ptr     = $43           ; two bytes; $43-$49 belong to the DOS file manager, which is not loaded
end     = $45
buffer  = $0900         ; one 128-byte sector

        .org $0700

        .byte 0, 3              ; flags, number of boot sectors
        .word $0700             ; load address
        .word stub              ; init address

; The OS calls here (load address + 6) after loading the boot sectors. Return to it with carry clear; it finishes its
; start-up (screen, keyboard) and then jumps through DOSVEC to the loader.
        lda #<run
        sta DOSVEC
        lda #>run
        sta DOSVEC+1
        lda #<stub
        sta DOSINI
        lda #>stub
        sta DOSINI+1
        clc
stub:   rts

left:   .word 0                 ; bytes of the XEX file not yet read (patched)

run:    lda #4
        sta sector
        lda #0
        sta sector+1
        lda #128
        sta position            ; the buffer is empty
        lda #0
        sta RUNAD
        sta RUNAD+1

segment:
        lda left
        ora left+1
        beq start
        jsr word                ; segment start, possibly after an $FFFF marker
        lda ptr
        and ptr+1
        cmp #$FF
        beq segment
        lda ptr
        pha
        lda ptr+1
        pha
        jsr word                ; segment end
        lda ptr
        sta end
        lda ptr+1
        sta end+1
        pla
        sta ptr+1
        pla
        sta ptr
        lda #<stub
        sta INITAD
        lda #>stub
        sta INITAD+1

copy:   jsr byte
        ldy #0
        sta (ptr),y
        lda ptr
        cmp end
        bne next
        lda ptr+1
        cmp end+1
        beq loaded
next:   inc ptr
        bne copy
        inc ptr+1
        jmp copy

loaded: jsr init
        jmp segment

init:   jmp (INITAD)
start:  jmp (RUNAD)

; Reads a little-endian word into ptr.
word:   jsr byte
        pha
        jsr byte
        sta ptr+1
        pla
        sta ptr
        rts

; The next byte of the file in A.
byte:   lda left
        bne :+
        dec left+1
:       dec left
        ldx position
        cpx #128
        bne have
read:   lda #1
        sta DUNIT
        lda #$52                ; read sector
        sta DCOMND
        lda #<buffer
        sta DBUFLO
        lda #>buffer
        sta DBUFHI
        lda sector
        sta DAUX1
        lda sector+1
        sta DAUX2
        jsr DSKINV
        bmi read                ; try again until the sector reads
        inc sector
        bne :+
        inc sector+1
:       ldx #0
have:   lda buffer,x
        inx
        stx position
        rts

sector:   .word 0
position: .byte 0
