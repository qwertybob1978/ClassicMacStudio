/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include <stdio.h>
#include "retro_file.h"

static struct {
    FILE *stream;
    unsigned char writing;
    int column, ahead;    /* ahead: one character read before it is used, or -2 */
} files[RFILE_MAX];

static int usable(int number, unsigned char writing)
{
    if (number < 1 || number > RFILE_MAX || !files[number - 1].stream) return RFILE_E_NUMBER;
    return files[number - 1].writing == writing ? 0 : RFILE_E_MODE;
}

int rfile_open(int number, const char *name, int mode)
{
    FILE *stream;
    if (number < 1 || number > RFILE_MAX) return RFILE_E_NUMBER;
    if (files[number - 1].stream) return RFILE_E_OPEN;
    stream = fopen(name, mode == RFILE_INPUT ? "r" : mode == RFILE_OUTPUT ? "w" : "a");
    if (!stream) return mode == RFILE_INPUT ? RFILE_E_MISSING : RFILE_E_IO;
    files[number - 1].stream = stream;
    files[number - 1].writing = (unsigned char)(mode != RFILE_INPUT);
    files[number - 1].column = 0;
    files[number - 1].ahead = -2;
    return 0;
}

void rfile_close(int number)
{
    if (number >= 1 && number <= RFILE_MAX && files[number - 1].stream) {
        fclose(files[number - 1].stream);
        files[number - 1].stream = 0;
    }
}

void rfile_close_all(void)
{
    int number;
    for (number = 1; number <= RFILE_MAX; ++number) rfile_close(number);
}

int rfile_write(int number, const char *text)
{
    int error = usable(number, 1);
    if (error) return error;
    for (; *text; ++text) {
        if (fputc(*text, files[number - 1].stream) == EOF) return RFILE_E_IO;
        files[number - 1].column = *text == '\n' ? 0 : files[number - 1].column + 1;
    }
    return 0;
}

int rfile_column(int number)
{
    return number >= 1 && number <= RFILE_MAX ? files[number - 1].column : 0;
}

static int peek(int number)
{
    if (files[number - 1].ahead == -2) {
        int c;
        do {
            c = fgetc(files[number - 1].stream);
        } while (c == '\r');
        files[number - 1].ahead = c;
    }
    return files[number - 1].ahead;
}

static int next(int number)
{
    int c = peek(number);
    files[number - 1].ahead = -2;
    return c;
}

int rfile_eof(int number)
{
    if (usable(number, 0)) return 1;
    return peek(number) == EOF;
}

int rfile_read_line(int number, char *buffer, int size)
{
    int c, length = 0, error = usable(number, 0);
    buffer[0] = 0;
    if (error) return error;
    if (peek(number) == EOF) return RFILE_E_PAST;
    while ((c = next(number)) != EOF && c != '\n')
        if (length < size - 1) buffer[length++] = (char)c;
    buffer[length] = 0;
    return 0;
}

int rfile_read_item(int number, char *buffer, int size)
{
    int c, length = 0, quoted = 0, error = usable(number, 0);
    buffer[0] = 0;
    if (error) return error;
    while (peek(number) == ' ' || peek(number) == '\t') next(number);
    if (peek(number) == EOF) return RFILE_E_PAST;
    if (peek(number) == '"') {
        quoted = 1;
        next(number);
    }
    while ((c = next(number)) != EOF && c != '\n') {
        if (quoted) {
            if (c == '"') {
                quoted = 0;
                /* The rest up to the separator is dropped. */
                while ((c = next(number)) != EOF && c != ',' && c != '\n') {}
                break;
            }
        } else if (c == ',') {
            break;
        }
        if (length < size - 1) buffer[length++] = (char)c;
    }
    buffer[length] = 0;
    return 0;
}

int rfile_exists(const char *name)
{
    FILE *stream = fopen(name, "r");
    if (!stream) return 0;
    fclose(stream);
    return 1;
}

int rfile_remove(const char *name)
{
    return remove(name) ? RFILE_E_MISSING : 0;
}
