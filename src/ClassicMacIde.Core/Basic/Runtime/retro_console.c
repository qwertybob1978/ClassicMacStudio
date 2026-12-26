/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "retro_console_hw.h"

static unsigned char columns, rows, column, row;

void rcon_open(void)
{
    rcon_hw_open();
    columns = rcon_hw_columns();
    rows = rcon_hw_rows();
    column = 0;
    row = 0;
}

void rcon_close(void)
{
    rcon_hw_close(column < columns ? column : (unsigned char)(columns - 1), row);
}

void rcon_clear(void)
{
    rcon_hw_clear();
    column = 0;
    row = 0;
}

void rcon_resize(void)
{
    columns = rcon_hw_columns();
    rows = rcon_hw_rows();
    column = 0;
    row = 0;
    rcon_hw_locate(0, 0);
}

static void newline(void)
{
    rcon_hw_newline(row);
    if (row + 1 < rows) ++row;
    column = 0;
}

/* column == columns means the line is full: the wrap happens before the next character, so a text that exactly fills
 * a line is not followed by an empty one. */
void rcon_put(char c)
{
    if (c == '\n') {
        newline();
        return;
    }
    if ((unsigned char)c < 32 || (unsigned char)c > 126) {
        if (c == '\r') return;
        c = ' ';
    }
    if (column >= columns) newline();
    rcon_hw_put(column, row, c);
    ++column;
}

void rcon_write(const char *text)
{
    while (*text) rcon_put(*text++);
}

void rcon_locate(unsigned char to_column, unsigned char to_row)
{
    column = to_column < columns ? to_column : (unsigned char)(columns - 1);
    row = to_row < rows ? to_row : (unsigned char)(rows - 1);
    rcon_hw_locate(column, row);
}

unsigned char rcon_column(void)
{
    return column < columns ? column : (unsigned char)(columns - 1);
}

unsigned char rcon_row(void)
{
    return row;
}

unsigned char rcon_columns(void)
{
    return columns;
}

unsigned char rcon_rows(void)
{
    return rows;
}

void rcon_color(unsigned char foreground, unsigned char background)
{
    rcon_hw_color(foreground, background);
}

void rcon_beep(void)
{
    rcon_hw_beep();
}
