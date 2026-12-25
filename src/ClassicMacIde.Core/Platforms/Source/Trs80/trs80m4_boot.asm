; trs80m4_boot.asm - the boot sector of a ClassicStudio TRS-80 Model 4 / 4P disk.
;
; The boot ROM loads a sector of track 0 (double density) to $4300 and jumps to it: the Model 4 reads sector 1,
; the 4P sector 0, so the build writes this code into both. It reads the program from track 0 sector 2 onwards to
; $3000 and starts it. No DOS is on the disk. The build patches the sector count at $4305. Sectors are numbered
; 0 to 17. The 4P ROM treats a boot sector holding the bytes CD xx 00 as a Model III package: none may appear.

        defc    RELOCATED = $2E00

        org     $4300
header:

        defb    $00, $FE, $13       ; NOP, then the "directory track" byte pair that disk tools expect
        jr      start
count:  defw    1                   ; offset 5: number of program sectors (patched by the build)

start:
        di
        ld      a, $86              ; memory map 2: RAM from $0000 to $F3FF, so the program can load at $3000
        out     ($84), a
        ld      hl, $4300           ; the program covers this sector: continue from a copy below it
        ld      de, RELOCATED
        ld      bc, 256
        ldir
        jp      main

moved:
        PHASE   RELOCATED + (moved - header)
main:
        ld      sp, RELOCATED
        ld      a, $50              ; 4 MHz and external I/O
        out     ($EC), a
        xor     a
        out     ($E4), a            ; the floppy controller raises no NMI
        ld      a, $D0
        out     ($F0), a            ; force interrupt: controller idle
        ld      hl, $3000
        ld      de, $0002           ; D = track, E = sector
next:
        ld      b, 10               ; retries
retry:
        push    bc
        push    hl
        call    read
        pop     bc                  ; BC = old HL
        jr      z, done
        ld      h, b
        ld      l, c
        pop     bc
        djnz    retry
        ld      hl, failed
        ld      de, $F800
        ld      bc, 10
        ldir
halt:   jr      halt
done:
        pop     bc
        inc     e
        ld      a, e
        cp      18
        jr      c, same
        ld      e, 0
        inc     d
same:
        ld      bc, (RELOCATED + 5)
        dec     bc
        ld      (RELOCATED + 5), bc
        ld      a, b
        or      c
        jp      nz, next            ; not "jr": the 4P ROM must not see the bytes CD xx 00 in this sector
        jp      $3000

; Reads track D sector E to HL. Z is set when it worked.
read:
        ld      a, $81              ; drive 0, double density; keeps the motor running
        out     ($F4), a
        call    idle
        ld      a, d
        out     ($F3), a
        ld      a, $18              ; seek
        out     ($F0), a
        call    idle
        ld      a, e
        out     ($F2), a
        ld      a, $80              ; read one sector
        out     ($F0), a
        call    pause
        ld      c, $F3
        ld      b, 0
wait:
        in      a, ($F0)
        bit     1, a                ; data request
        jr      z, busy
        ini
        jp      wait
busy:
        bit     0, a
        jr      nz, wait
        and     $1C                 ; lost data, CRC, record not found
        ret

idle:
        call    pause
idling: in      a, ($F0)
        bit     0, a
        jr      nz, idling
        ret

pause:  ld      b, 20
delay:  djnz    delay
        ret

failed: defm    "DISK ERROR"

        DEPHASE
