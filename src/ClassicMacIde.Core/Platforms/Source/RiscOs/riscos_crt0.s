; ClassicStudio RISC OS start-up (AOF assembler). The program is a plain Absolute file (&FF8) loaded at &8000 with an AIF
; header of its own, so that RISC OS 5 sees which mode it was built for (word at offset &30: 26 or 32).

	AREA	|!!!header|, CODE, READONLY
	IMPORT	|riscos_start|
	IMPORT	|Image$$RO$$Limit|
	IMPORT	|Image$$ZI$$Base|
	IMPORT	|Image$$ZI$$Limit|
	ENTRY

	MOV	r0, r0			; decompress: none
	MOV	r0, r0			; self relocate: none
	MOV	r0, r0			; zero initialise: done below
	BL	cms_entry
	SWI	&11			; OS_Exit
	DCD	|Image$$RO$$Limit| - &8000
	DCD	0			; read-write size (inside the image)
	DCD	0			; debug size
	DCD	0			; zero-init size
	DCD	0			; debug type
	DCD	&8000			; image base
	DCD	0			; workspace
	DCD	CMS_MODE		; 26 or 32
	DCD	0			; data base
	DCD	0, 0
	MOV	r0, r0
	%	&80 - &44

cms_entry
	SWI	&10			; OS_GetEnv: r1 = top of the application slot
	BIC	sp, r1, #7
	LDR	r0, =|Image$$ZI$$Base|
	LDR	r1, =|Image$$ZI$$Limit|
	MOV	r2, #0
clear
	CMP	r0, r1
	STRCC	r2, [r0], #4
	BCC	clear
	MOV	fp, #0
	BL	|riscos_start|
	SWI	&11

	EXPORT	|riscos_heap_start|
riscos_heap_start
	DCD	|Image$$ZI$$Limit|

	END
