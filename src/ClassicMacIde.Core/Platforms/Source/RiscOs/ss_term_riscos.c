/* ss_term_riscos.c - the terminal layer of the text-mode spreadsheet (ss_text.c) in a RISC OS desktop window. */
#include "ss_term.h"
#include "riscos_console.h"

void term_init(void) { riscos_console_open("Spreadsheet"); }
void term_done(void) { riscos_console_close(); }
int term_width(void) { return CONSOLE_COLS; }
int term_height(void) { return CONSOLE_ROWS; }
void term_clear(void) { riscos_console_clear(); }
void term_at(int x, int y, const char *text, int inverse) { riscos_console_at(x, y, text, inverse); }
const char *term_name(void) { return "RISC OS"; }

int term_key(void)
{
    int key = riscos_console_key();
    switch (key) {
    case CONSOLE_UP: return K_UP;
    case CONSOLE_DOWN: return K_DOWN;
    case CONSOLE_LEFT: return K_LEFT;
    case CONSOLE_RIGHT: return K_RIGHT;
    case CONSOLE_HOME: return K_HOME;
    case 8: case 127: return K_BS;
    case 27: return K_ESC;
    case 13: return K_ENTER;
    }
    return key < 128 ? key : 0;
}
