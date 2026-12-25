/* ClassicStudio Mega Drive cartridge: code and constants from address 0, variables in the 64 KB of work RAM. */
OUTPUT_ARCH(m68k)
ENTRY(_start)
MEMORY
{
    rom (rx)  : ORIGIN = 0x00000000, LENGTH = 4M
    ram (rwx) : ORIGIN = 0x00FF0000, LENGTH = 0xF800
}
SECTIONS
{
    .text : { KEEP(*(.text.keepboot)) *(.text .text.*) *(.rodata .rodata.*) . = ALIGN(2); } > rom
    .data : { __data_start = .; *(.data .data.*) . = ALIGN(2); } > ram AT > rom
    __data_load = LOADADDR(.data);
    __data_size = SIZEOF(.data);
    .bss (NOLOAD) : { *(.bss .bss.*) *(COMMON) . = ALIGN(2); __heap_start = .; } > ram
    /DISCARD/ : { *(.eh_frame) *(.comment) }
}
