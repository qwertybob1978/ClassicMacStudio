/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_CORE_H
#define CMS_RB_CORE_H

/* The part of the runtime that exists because of the BASIC language: errors, 16 bit arithmetic, array checks. */

#include "retro_console.h"

typedef signed short rb_i16;
typedef unsigned short rb_u16;
typedef unsigned char rb_u8;

/* Error numbers, as in GW-BASIC. */
#define RB_E_RETURN    3
#define RB_E_DATA      4
#define RB_E_ILLEGAL   5
#define RB_E_OVERFLOW  6
#define RB_E_MEMORY    7
#define RB_E_SUBSCRIPT 9
#define RB_E_DIVIDE    11
#define RB_E_TYPE      13
#define RB_E_LENGTH    15

#if defined(__CC65__) || defined(__Z88DK) || defined(__SCCZ80) || defined(__SDCC)
#define RB_MAX_DEPTH 32
#else
#define RB_MAX_DEPTH 200
#endif

/* Every result is cast to 16 bit through unsigned, so arithmetic wraps the same on every compiler. */
#define RB_ADD(a, b) ((rb_i16)((unsigned)(a) + (unsigned)(b)))
#define RB_SUB(a, b) ((rb_i16)((unsigned)(a) - (unsigned)(b)))
#define RB_MUL(a, b) ((rb_i16)((unsigned)(a) * (unsigned)(b)))
#define RB_NEG(a)    ((rb_i16)(0u - (unsigned)(a)))
#define RB_NOT(a)    ((rb_i16)~(a))
#define RB_AND(a, b) ((rb_i16)((a) & (b)))
#define RB_OR(a, b)  ((rb_i16)((a) | (b)))
#define RB_XOR(a, b) ((rb_i16)((a) ^ (b)))
#define RB_SHL(a, b) ((rb_i16)((unsigned)(a) << (b)))
#define RB_SHR(a, b) ((rb_i16)((rb_u16)(a) >> (b)))
#define RB_DIVC(a, b) ((rb_i16)((a) / (b)))
#define RB_MODC(a, b) ((rb_i16)((a) % (b)))

/* Defined by the program: the BASIC file names, for error messages. */
extern const char *const rb_file_names[];

/* Set by retro_window programs: gives the screen back before the program ends. */
extern void (*rb_exit_hook)(void);
/* Set by graphics programs: gives the text screen back before a message is written or the program ends. */
extern void (*rb_screen_hook)(void);
/* Shows a run time error instead of writing it to the console; null writes it. */
extern void (*rb_error_hook)(const char *what, int line, const char *file);

void rb_start(void);
void rb_end(void);
void rb_stop(int line, unsigned char file);
void rb_error(unsigned char code, int line, unsigned char file);
void rb_write_number(int value);

rb_i16 rb_div(rb_i16 a, rb_i16 b, int line, unsigned char file);
rb_i16 rb_mod(rb_i16 a, rb_i16 b, int line, unsigned char file);
rb_u16 rb_index(rb_i16 value, rb_i16 lower, rb_u16 count, int line, unsigned char file);
rb_i16 rb_shl(rb_i16 a, rb_i16 b);
rb_i16 rb_shr(rb_i16 a, rb_i16 b);
rb_i16 rb_abs(rb_i16 value);
rb_i16 rb_sgn(rb_i16 value);
rb_i16 rb_min(rb_i16 a, rb_i16 b);
rb_i16 rb_max(rb_i16 a, rb_i16 b);
/* BASIC's true is -1: the value of a comparison. */
rb_i16 rb_truth(int value);
/* LOCATE row, column (from 1); 0 keeps the current one. */
void rb_locate(rb_i16 row, rb_i16 column);

#endif
