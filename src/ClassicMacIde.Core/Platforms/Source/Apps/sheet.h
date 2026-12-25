/*
 * sheet.h - the portable spreadsheet engine shared by every platform's spreadsheet example.
 *
 * One header and one source (sheet.c) compile unchanged with Retro68, Open Watcom, amiga-gcc, cc65, Z88DK
 * and a host gcc. Nothing here draws anything: each platform adds its own user interface on top.
 *
 * Size and precision are chosen at compile time, so a small machine never limits a big one:
 *   SS_COLS, SS_ROWS   grid size (columns A..Z at most)
 *   SS_POOL            bytes of storage for formulas and text labels
 *   SS_STACK           deepest dependency chain the recalculation can follow
 *   SS_FIXED           numbers are 32-bit fixed point with two decimals (8-bit machines) instead of double
 *
 * Cells hold a number, a text label or a formula. See docs/spreadsheet-formulas.md for the formula language
 * and the file format.
 */
#ifndef SHEET_H
#define SHEET_H

#include <stdio.h>

/*
 * Per-platform sizes. Each machine gets what it can hold: the 8-bit machines use fixed-point numbers and a smaller
 * grid, everything else uses double precision and the full 26 x 100 grid.
 */
#ifndef SS_COLS
#if defined(__C64__) && !defined(__C128__)
#define SS_FIXED
#define SS_COLS 8
#define SS_ROWS 30
#define SS_POOL 2048
#define SS_STACK 32
#define SS_DEFAULT_WIDTH 8
#elif defined(__C128__)
#define SS_FIXED
#ifdef DUAL_SCREEN
/* The dual screen and REU code takes about 4 KB of bank 0, so this edition has a smaller grid. */
#define SS_COLS 12
#define SS_ROWS 18
#define SS_POOL 1280
#else
#define SS_COLS 20
#define SS_ROWS 26
#define SS_POOL 2560 /* 3072 no longer fits bank 0 */
#endif
#define SS_STACK 48
#elif defined(__APPLE2__)
/* The program runs below HIMEM ($9600, BASIC.SYSTEM above it). The ProDOS open() of cc65 takes a 1 KB page-aligned
   buffer from the heap, so about 1.3 KB must stay free after the data and the 768 byte C stack, or Save and Open fail
   with ENOMEM: that is why the grid is 8 x 16 and the text pool 512 bytes. */
#define SS_FIXED
#define SS_COLS 8
#define SS_ROWS 16
#define SS_POOL 512
#define SS_STACK 24
#elif defined(__CPC__)
/* Amstrad CPC: the program, its data and the 2 KB AMSDOS buffer share about 38 KB below the firmware. */
#define SS_FIXED
#define SS_COLS 8
#define SS_ROWS 20
#define SS_POOL 512
#define SS_STACK 24
#elif defined(__SORCERER__)
/* Exidy Sorcerer with 48 KB: the program and its data share the memory below the monitor's work area; sheets go to tape. */
#define SS_FIXED
#define SS_COLS 8
#define SS_ROWS 20
#define SS_POOL 512
#define SS_STACK 24
#elif defined(__TRS80M4__)
/* TRS-80 Model 4: 48 KB from $3000 for the program, its data and the 4 KB file buffer of ss_trs80_file.c. */
#define SS_FIXED
#define SS_COLS 16
#define SS_ROWS 50
#define SS_POOL 3072
#define SS_STACK 48
#elif defined(__riscos__)
/* The ARM2 and ARM3 have no floating point unit and the runtime links no floating point library. */
#define SS_FIXED
#elif defined(__ATARIXL__)
/* 800XL and 130XE: 40 columns and the RAM under the OS. */
#define SS_FIXED
#define SS_COLS 12
#define SS_ROWS 40
#define SS_POOL 2048
#define SS_STACK 32
#define SS_DEFAULT_WIDTH 8
#elif defined(__ATARI__)
/* Atari 800 with 48 KB: a smaller grid, the program and its data end below the screen at $BC20. */
#define SS_FIXED
#define SS_COLS 10
#define SS_ROWS 30
#define SS_POOL 1536
#define SS_STACK 24
#define SS_DEFAULT_WIDTH 8
#elif defined(__SPECTRUM__)
/* The 48K build (also run on the 128K): the program starts at $6000 to leave room for the grid. */
#define SS_FIXED
#define SS_COLS 10
#define SS_ROWS 30
#define SS_POOL 1536
#define SS_STACK 24
#define SS_DEFAULT_WIDTH 7
#elif defined(__CPM__) || defined(__Z88DK) || defined(__Z80)
#define SS_FIXED
#define SS_COLS 16
#define SS_ROWS 50
#define SS_POOL 3072
#define SS_STACK 64
#elif defined(__CC65__)
/* The other cc65 machines (PET, Plus/4, Telestrat): 32 KB or more of RAM, shared with the program. */
#define SS_FIXED
#define SS_COLS 8
#define SS_ROWS 20
#define SS_POOL 512
#define SS_STACK 24
#endif
#endif

#ifndef SS_COLS
#define SS_COLS 26
#endif
#ifndef SS_ROWS
#define SS_ROWS 100
#endif
#ifndef SS_POOL
#define SS_POOL 8192
#endif
#ifndef SS_STACK
#define SS_STACK ((SS_COLS * SS_ROWS) > 1024 ? 1024 : (SS_COLS * SS_ROWS))
#endif
#ifndef SS_DEFAULT_WIDTH
#define SS_DEFAULT_WIDTH 9
#endif

#ifdef SS_FIXED
typedef long ss_num;
#define SS_SCALE 100L
#else
typedef double ss_num;
#endif

/* File handle: a stdio FILE pointer, or a plain file number where stdio costs too much memory (cc65).
   SS_FORCE_RAWIO selects the plain file calls on the host too, so the unit tests can run the cc65 file code. */
#if defined(__SPECTRUM__) || defined(__SORCERER__) || defined(__TRS80M4__)
#define SS_EXTERNAL_IO             /* tape files: ss_zx_file.c, ss_sorcerer_file.c; TRS-80 disk slots: ss_trs80_file.c */
typedef int ss_file;
#elif defined(__CC65__) || defined(__CPC__) || defined(SS_FORCE_RAWIO)
#define SS_RAWIO
typedef int ss_file;
#else
typedef FILE *ss_file;
#endif

/* Cell kinds. */
#define SS_EMPTY   0
#define SS_NUMBER  1
#define SS_TEXT    2
#define SS_FORMULA 3

/* Error values (a formula cell whose error is not SS_OK shows the text from ss_error_text). */
#define SS_OK      0
#define SS_E_DIV0  1   /* #DIV/0! */
#define SS_E_REF   2   /* #REF!   reference outside the grid */
#define SS_E_CIRC  3   /* #CIRC!  the cell depends on itself */
#define SS_E_NAME  4   /* #NAME?  unknown function or name */
#define SS_E_VALUE 5   /* #VALUE! wrong kind of argument (for example a range in a sum) */
#define SS_E_NUM   6   /* #NUM!   result out of range */
#define SS_E_ERR   7   /* #ERR!   the formula is not valid */
#define SS_E_DEPTH 8   /* #DEPTH! dependency chain longer than SS_STACK */

/* Number formats: 0..9 fixed decimals, SS_FMT_GENERAL shows as many decimals as fit. */
#define SS_FMT_GENERAL 15

/* Text sizes. */
#define SS_MAX_INPUT 80

/* Grid. */
void ss_init(void);                                  /* empty sheet, default widths */
/* The memory that makes up a sheet, for keeping a copy elsewhere (an expansion memory): block 0, 1, ... each with its
 * address and size; 0 when there is no such block. Copying every block back restores the sheet exactly. */
int  ss_state_block(int index, void **data, unsigned int *size);
int  ss_set(int col, int row, const char *input);    /* type into a cell: number, =formula or text; 0 ok, -1 bad cell, -2 out of memory */
int  ss_kind(int col, int row);
int  ss_error(int col, int row);                     /* SS_OK or an SS_E_ code (after ss_recalc) */
ss_num ss_value(int col, int row);                   /* numeric value (0 for text and empty cells) */
int  ss_source(int col, int row, char *buf, int size);   /* the text to show in the formula bar */
int  ss_display(int col, int row, char *buf, int width); /* the text for the cell; returns 1 when it is right aligned */
void ss_clear(int col, int row);
void ss_clear_all(void);
int  ss_copy(int scol, int srow, int dcol, int drow);    /* replicate: relative references move with the cell */
void ss_set_format(int col, int row, int format);
int  ss_get_format(int col, int row);

/* Columns. */
int  ss_col_width(int col);
void ss_set_col_width(int col, int width);

/* Calculation. */
void ss_recalc(void);                                /* recalculate every formula in dependency order */
const char *ss_error_text(int error);
int  ss_eval_count(void);                            /* formulas evaluated by the last ss_recalc (each exactly once) */
#ifdef SS_TRACE
extern int ss_trace[SS_COLS * SS_ROWS];              /* cell indexes in the order they were evaluated */
#endif

/* Numbers. */
int  ss_parse_number(const char *text, ss_num *value);        /* whole text must be a number: 1 ok, 0 not */
void ss_format_number(ss_num value, int decimals, char *buf); /* decimals 0..9 or SS_FMT_GENERAL */
ss_num ss_from_int(long value);
long ss_to_int(ss_num value);                        /* truncates toward zero */

/* Names: column 0..25 <-> 'A'..'Z'. */
void ss_cell_name(int col, int row, char *buf);      /* "B12" */
int  ss_parse_ref(const char *text, int *col, int *row);  /* "B12" -> 1, else 0 */

/* Files. The format is plain text, one cell per line (see docs/spreadsheet-formulas.md). */
ss_file ss_fopen(const char *name, int write);       /* open for reading or (replacing) writing */
int  ss_fvalid(ss_file file);                        /* 1 when ss_fopen worked */
int  ss_fclose(ss_file file);                        /* 0 ok */
int  ss_save(ss_file file);                          /* 0 ok */
int  ss_load(ss_file file);                          /* number of cells loaded, or -1 when the file is not a sheet */
#ifdef SS_EXTERNAL_IO
int  io_puts(ss_file file, const char *text);        /* supplied by the platform, with ss_fopen and ss_fclose */
int  io_getline(ss_file file, char *line, int size);
#endif

#endif
