| Start-up code of a ClassicStudio Mega Drive / Genesis cartridge: the 68000 vectors, the SEGA header (the build fills in
| the title, the ROM size, the checksum and the region), the trademark security write, RAM set-up and main().
        .section .text.keepboot, "ax"
        .globl  _start
_start:
        .long   0x00FFFE00, entry
        .rept   62
        .long   hang
        .endr

        .ascii  "SEGA MEGA DRIVE "          | 0x100 system
        .ascii  "(C)CMS 2026     "          | 0x110 copyright
        .ascii  "                                                "  | 0x120 domestic title
        .ascii  "                                                "  | 0x150 overseas title
        .ascii  "GM 00000000-00"            | 0x180 serial
        .word   0                           | 0x18E checksum
        .ascii  "J               "          | 0x190 devices: three-button pad
        .long   0x00000000, 0x0001FFFF      | 0x1A0 ROM
        .long   0x00FF0000, 0x00FFFFFF      | 0x1A8 RAM
        .ascii  "            "              | 0x1B0 no save memory
        .ascii  "            "              | 0x1BC no modem
        .ascii  "                                        "          | 0x1C8 notes
        .ascii  "JUE             "          | 0x1F0 regions

entry:
        move    #0x2700, %sr
        move.b  0xA10001, %d0               | consoles with the security chip want "SEGA" first
        andi.b  #0x0F, %d0
        beq     1f
        move.l  #0x53454741, 0xA14000
1:      move.w  #0x0100, 0xA11100           | stop the Z80: it is not used
        move.w  #0x0100, 0xA11200
        move.w  0xC00004, %d0               | reading the status resets the VDP's command latch
        lea     0x00FF0000, %a0
        move.w  #0x3FFF, %d0
2:      clr.l   (%a0)+
        dbra    %d0, 2b
        lea     0x00FFFE00, %sp
        lea     __data_load, %a0
        lea     __data_start, %a1
        move.l  #__data_size, %d0
        beq     4f
3:      move.b  (%a0)+, (%a1)+
        subq.l  #1, %d0
        bne     3b
4:      jsr     main
        bra     entry                       | a game that ends starts again
hang:   stop    #0x2700
        bra     hang
