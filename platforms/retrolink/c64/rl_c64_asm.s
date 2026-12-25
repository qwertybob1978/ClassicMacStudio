; BRK handling and EXEC/RESUME for the C64 RetroLink agent (cc65).
;
; The KERNAL pushes A, X and Y and jumps through ($0316) on BRK. The handler keeps the registers,
; saves the stack bytes above the agent's EXEC frame and returns from EXEC with 1, so the agent goes
; on talking to the host. RESUME puts those bytes back and returns with RTI.

        .export _brk_install, _rl_call, _rl_resume_stopped
        .export _brk_a, _brk_x, _brk_y, _brk_p, _brk_sp, _brk_pc, _resume_pc

BRKVEC = $0316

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
