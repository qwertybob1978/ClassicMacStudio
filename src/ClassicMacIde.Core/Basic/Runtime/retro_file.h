/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_FILE_H
#define CMS_RETRO_FILE_H

/* Text files by number, for C programs (and RetroBASIC's OPEN, PRINT # and INPUT #), on the C library's streams.
 * Add retro_file.c. Numbers are 1 to RFILE_MAX. Lines end with the machine's own line end. */

#define RFILE_MAX 4

#define RFILE_INPUT  0
#define RFILE_OUTPUT 1
#define RFILE_APPEND 2

/* Results: 0, or one of these (GW-BASIC's error numbers). */
#define RFILE_E_NUMBER  52   /* a file number out of range or not open */
#define RFILE_E_MISSING 53
#define RFILE_E_MODE    54   /* reading a file opened for writing, or the reverse */
#define RFILE_E_OPEN    55   /* the number is already in use */
#define RFILE_E_IO      57
#define RFILE_E_PAST    62   /* reading past the end */

int rfile_open(int number, const char *name, int mode);
void rfile_close(int number);
void rfile_close_all(void);
int rfile_write(int number, const char *text);
/* The text written on the current line so far (for column alignment). */
int rfile_column(int number);
/* Reads the rest of a line without its end; at most size - 1 characters are kept. */
int rfile_read_line(int number, char *buffer, int size);
/* Reads a value: up to a comma or the line end; quotes around it are removed. */
int rfile_read_item(int number, char *buffer, int size);
/* 1 when nothing is left to read. */
int rfile_eof(int number);
/* 1 when the file can be opened for reading. */
int rfile_exists(const char *name);
int rfile_remove(const char *name);

#endif
