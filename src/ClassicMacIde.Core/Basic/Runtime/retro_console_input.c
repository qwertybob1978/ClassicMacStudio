/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "retro_console_hw.h"

unsigned int rcon_polls;

int rcon_key(void)
{
    ++rcon_polls;
    return rcon_hw_key();
}

int rcon_wait_key(void)
{
    int key;
    do {
        key = rcon_key();
    } while (!key);
    return key;
}

int rcon_read_line(char *buffer, int size)
{
    static int length, key;
    static unsigned char column, row;
    length = 0;
    for (;;) {
        column = rcon_column();
        row = rcon_row();
        rcon_hw_cursor(column, row, 1);
        key = rcon_wait_key();
        rcon_hw_cursor(column, row, 0);
        if (key == RCON_KEY_ENTER) break;
        if (key == RCON_KEY_BACKSPACE) {
            if (length) {
                --length;
                if (column) {
                    --column;
                } else if (row) {
                    --row;
                    column = (unsigned char)(rcon_columns() - 1);
                }
                rcon_locate(column, row);
                rcon_put(' ');
                rcon_locate(column, row);
            }
        } else if (key >= 32 && key <= 126 && length < size - 1) {
            buffer[length++] = (char)key;
            rcon_put((char)key);
        }
    }
    buffer[length] = 0;
    rcon_put('\n');
    return length;
}
