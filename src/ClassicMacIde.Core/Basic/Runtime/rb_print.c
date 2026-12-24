/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "rb_print.h"

/* As in GW-BASIC: a space or a minus sign, the digits and a space. A number that does not fit the line starts a new one. */
void rb_print_number(rb_i16 value)
{
    unsigned int left = value < 0 ? 0u - (unsigned int)value : (unsigned int)value;
    unsigned char length = 3;
    while (left >= 10u) {
        left /= 10u;
        ++length;
    }
    if (rcon_column() && (unsigned)rcon_column() + length - 1 > rcon_columns()) rcon_put('\n');
    if (value >= 0) rcon_put(' ');
    rb_write_number(value);
    rcon_put(' ');
}

/* ',' moves to the next zone of 14 columns (half the screen when it is narrower than 28). */
void rb_print_zone(void)
{
    unsigned char width = rcon_columns() >= 28 ? 14 : (unsigned char)(rcon_columns() / 2);
    unsigned int next = ((unsigned)rcon_column() / width + 1) * width;
    if (next + width > rcon_columns()) {
        rcon_put('\n');
        return;
    }
    while (rcon_column() < next) rcon_put(' ');
}

void rb_print_tab(rb_i16 column)
{
    unsigned char target = 0;
    if (column > rcon_columns()) target = (unsigned char)(rcon_columns() - 1);
    else if (column > 1) target = (unsigned char)(column - 1);
    if (rcon_column() > target) rcon_put('\n');
    while (rcon_column() < target) rcon_put(' ');
}

void rb_print_spc(rb_i16 count)
{
    while (count-- > 0) rcon_put(' ');
}
