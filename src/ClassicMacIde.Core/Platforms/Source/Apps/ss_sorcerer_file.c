/*
 * ss_sorcerer_file.c - the sheet files of the spreadsheet on the Exidy Sorcerer: the text of the file format is built
 * in (or read into) one buffer and saved to or loaded from cassette with the monitor's SA and LO commands. A tape name
 * has at most five characters. sheet.c calls these through SS_EXTERNAL_IO.
 */
#include <string.h>
#include <arch/sorcerer.h>
#include "sheet.h"

#define BUFFER_SIZE 2048

static char buffer[BUFFER_SIZE + 1];
static unsigned int length, position;
static unsigned char writing, failed;
static char file_name[6];

static char *put_hex(char *out, unsigned int value)
{
    int shift;
    for (shift = 12; shift >= 0; shift -= 4) *out++ = "0123456789ABCDEF"[(value >> shift) & 15];
    return out;
}

/* Runs "SA name first last" or "LO name 1 first" in the monitor. */
static int tape(const char *command, unsigned int first, unsigned int last)
{
    char line[24];
    char *out;
    strcpy(line, command);
    strcat(line, file_name);
    out = line + strlen(line);
    *out++ = ' ';
    if (command[0] == 'L') {
        *out++ = '1';
        *out++ = ' ';
    }
    out = put_hex(out, first);
    if (command[0] == 'S') {
        *out++ = ' ';
        out = put_hex(out, last);
    }
    *out = 0;
    return monitor(line);
}

ss_file ss_fopen(const char *name, int write)
{
    strncpy(file_name, name, 5);
    file_name[5] = 0;
    writing = (unsigned char)write;
    failed = 0;
    position = 0;
    length = 0;
    if (write) { return 1; }
    /* The block ends with a zero byte, which gives its length. */
    memset(buffer, 0, sizeof buffer);
    if (!tape("LO ", (unsigned int)buffer, 0)) { return -1; }
    buffer[BUFFER_SIZE] = 0;
    length = (unsigned int)strlen(buffer);
    return 1;
}

int ss_fvalid(ss_file file) { return file >= 0; }

int ss_fclose(ss_file file)
{
    (void)file;
    if (!writing) { return 0; }
    writing = 0;
    if (failed) { return -1; }
    buffer[length] = 0;
    return tape("SA ", (unsigned int)buffer, (unsigned int)buffer + length) ? 0 : -1;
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
