/*
 * zx_tape.h - saving and loading a block of bytes on the ZX Spectrum tape with the routines of the ROM, in the
 * format SAVE "name" CODE writes (a 19 byte header block and a data block), so the files work with BASIC too.
 */
#ifndef ZX_TAPE_H
#define ZX_TAPE_H

/* Writes the bytes under a name of up to 10 characters. The ROM asks for nothing: start the recorder first. */
int zx_tape_save(const char *name, const void *data, unsigned int length);   /* 0 ok */

/* Waits for a header with that name (any name when it is empty) and reads its block. BREAK cancels. */
int zx_tape_load(const char *name, void *data, unsigned int capacity);       /* bytes read, or -1 */

#endif
