; splitscreen interrupt - see splitscreen.h.
; The KERNAL has already saved A, X and Y (and on the C128 the memory configuration) and jumped through $0314.

        .export _split_irq
        .import _split_top_regs, _split_bottom_regs, _split_line, _split_phase

.ifdef __C128__
        exit = $FF33            ; restores the memory configuration and the registers
.else
        exit = $EA81            ; restores the registers
.endif

        .segment "CODE"

_split_irq:
        lda $D019
        and #$01
        beq done                ; not the raster
        sta $D019
        lda _split_phase
        bne bottom

        ; the split: wait until the beam reaches the line above the first row of the lower part
        ldx _split_line
        inx
wait:   cpx $D012
        bcs hold                ; line not passed yet
        bcc late
hold:   bne wait
        ldx #7
delay:  dex                     ; into the right border of that line
        bne delay
late:
        lda _split_bottom_regs+1
        sta $D016
        lda _split_bottom_regs+2
        sta $D018
        lda _split_bottom_regs+0
        sta $D011
        lda _split_bottom_regs+4
        sta $D021
        lda _split_bottom_regs+3
        sta $D020
        lda #251
        sta $D012
        lda #1
        sta _split_phase
done:
        jmp exit

        ; below the picture: the top part's values for the next frame, then the keyboard and the clock
bottom:
        lda _split_top_regs+0
        sta $D011
        lda _split_top_regs+1
        sta $D016
        lda _split_top_regs+2
        sta $D018
        lda _split_top_regs+3
        sta $D020
        lda _split_top_regs+4
        sta $D021
        lda _split_line
        sta $D012
        lda #0
        sta _split_phase
        jsr $FF9F               ; SCNKEY
        jsr $FFEA               ; UDTIM
        jmp exit
