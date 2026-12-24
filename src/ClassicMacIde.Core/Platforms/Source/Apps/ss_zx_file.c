/*
 * ss_zx_file.c - the sheet files of the spreadsheet on the ZX Spectrum: the text of the file format is built in (or
 * read into) one buffer and saved to or loaded from tape as one block. sheet.c calls these through SS_EXTERNAL_IO.
 */
#include <string.h>
#include "sheet.h"
#include "zx_tape.h"

#define BUFFER_SIZE 3072

static char buffer[BUFFER_SIZE];
static unsigned int length, position;
static unsigned char writing, failed;
static char file_name[12];

ss_file ss_fopen(const char *name, int write)
{
    int n;
    strncpy(file_name, name, 10);
    file_name[10] = 0;
    writing = (unsigned char)write;
    failed = 0;
    position = 0;
    length = 0;
    if (write) { return 1; }
    n = zx_tape_load(file_name, buffer, BUFFER_SIZE);
    if (n < 0) { return -1; }
    length = (unsigned int)n;
    return 1;
}

int ss_fvalid(ss_file file) { return file >= 0; }

int ss_fclose(ss_file file)
{
    (void)file;
    if (!writing) { return 0; }
    writing = 0;
    if (failed) { return -1; }
    return zx_tape_save(file_name, buffer, length);
}

int io_puts(ss_file file, const char *text)
{
    (void)file;
    while (*text) {
        if (length >= BUFFER_SIZE) { failed = 1; return -1; }
        buffer[length++] = *text++;
    }
    return 0;
}

int io_getline(ss_file file, char *line, int size)
{
    int n = 0;
    (void)file;
    if (position >= length) { return 0; }
    while (position < length) {
        char c = buffer[position++];
        if (c == '\n') { break; }
        if (c != '\r' && n < size - 1) { line[n++] = c; }
    }
    line[n] = 0;
    return 1;
}
