; BRK handling and EXEC/RESUME for the C64 RetroLink agent (cc65).
;
; The KERNAL pushes A, X and Y and jumps through ($0316) on BRK. The handler keeps the registers,
; saves the stack bytes above the agent's EXEC frame and returns from EXEC with 1, so the agent goes
; on talking to the host. RESUME puts those bytes back and returns with RTI.

        .export _brk_install, _rl_call, _rl_resume_stopped
        .export _nmi_install, _uart_get, _uart_byte
        .export _brk_a, _brk_x, _brk_y, _brk_p, _brk_sp, _brk_pc, _resume_pc

BRKVEC = $0316
NMIVEC = $0318
ACIA_DATA = $DE00
ACIA_STATUS = $DE01

        .bss
ring:           .res 256
ring_head:      .res 1
ring_tail:      .res 1
old_nmi:        .res 2
_uart_byte:     .res 1

        .bss
_brk_a:         .res 1
_brk_x:         .res 1
_brk_y:         .res 1
_brk_p:         .res 1
_brk_sp:        .res 1
_brk_pc:        .res 2
_resume_pc:     .res 2
entry_sp:       .res 1
target:         .res 2
armed:          .res 1
old_vector:     .res 2
saved_count:    .res 1
saved_stack:    .res 128

        .code

; Received bytes go into a ring buffer from the cartridge's NMI: polling loses bytes at 1 MHz.
_nmi_install:
        lda NMIVEC
        sta old_nmi
        lda NMIVEC+1
        sta old_nmi+1
        lda #<nmi
        sta NMIVEC
        lda #>nmi
        sta NMIVEC+1
        rts

nmi:
        pha
        txa
        pha
        lda ACIA_STATUS         ; also clears the interrupt
        and #$08
        beq other
        lda ACIA_DATA
        ldx ring_head
        sta ring,x
        inc ring_head
        pla
        tax
        pla
        rti
other:                          ; RESTORE key: leave it to the KERNAL
        pla
        tax
        pla
        jmp (old_nmi)

; unsigned char uart_get(void): 1 when a byte was taken into uart_byte.
_uart_get:
        ldx ring_tail
        cpx ring_head
        beq empty
        lda ring,x
        sta _uart_byte
        inc ring_tail
        lda #1
        ldx #0
        rts
empty:  lda #0
        tax
        rts

_brk_install:
        lda BRKVEC
        sta old_vector
        lda BRKVEC+1
        sta old_vector+1
        sei
        lda #<handler
        sta BRKVEC
        lda #>handler
        sta BRKVEC+1
        cli
        rts

; unsigned char __fastcall__ rl_call(unsigned address)
_rl_call:
        sta target
        stx target+1
        tsx
        stx entry_sp
        lda #1
        sta armed
        jsr trampoline
returned:
        lda #0
        sta armed
        ldx #0
        rts
trampoline:
        jmp (target)

; unsigned char rl_resume_stopped(void)
_rl_resume_stopped:
        tsx
        stx entry_sp
        lda #1
        sta armed
        ldx saved_count
        beq restored
push:   dex
        lda saved_stack,x
        pha
        txa
        bne push
restored:
        lda _resume_pc+1
        pha
        lda _resume_pc
        pha
        lda _brk_p
        and #$EF
        pha
        ldx _brk_x
        ldy _brk_y
        lda _brk_a
        rti

handler:
        lda armed
        bne ours
        jmp (old_vector)
ours:
        lda #0
        sta armed
        cld
        pla
        sta _brk_y
        pla
        sta _brk_x
        pla
        sta _brk_a
        pla
        sta _brk_p
        pla
        sta _brk_pc
        pla
        sta _brk_pc+1
        tsx
        stx _brk_sp
        ; bytes $0101+SP .. $0100+entry_sp belong to the code that was interrupted
        lda entry_sp
        sec
        sbc _brk_sp
        cmp #129
        bcc fits
        lda #128
fits:   sta saved_count
        tay
        beq done
        ldx _brk_sp
        ldy #0
copy:   lda $0101,x
        sta saved_stack,y
        inx
        iny
        cpy saved_count
        bne copy
done:
        ldx entry_sp
        txs
        cli
        lda #1
        ldx #0
        rts
