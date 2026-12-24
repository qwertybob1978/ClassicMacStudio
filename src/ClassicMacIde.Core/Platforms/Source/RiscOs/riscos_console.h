/* A desktop window with an 80 x 25 character console: puts, printf and ANSI cursor sequences draw into it, and the key
 * functions wait cooperatively, so a terminal program runs as a multitasking Wimp application. */
#ifndef CMS_RISCOS_CONSOLE_H
#define CMS_RISCOS_CONSOLE_H

#define CONSOLE_COLS 80
#define CONSOLE_ROWS 25
/* Keys beyond ASCII returned by riscos_console_key(). */
enum { CONSOLE_UP = 256, CONSOLE_DOWN, CONSOLE_LEFT, CONSOLE_RIGHT, CONSOLE_HOME, CONSOLE_END, CONSOLE_PAGE_UP, CONSOLE_PAGE_DOWN };

void riscos_console_open(const char *title);
void riscos_console_close(void);
void riscos_console_clear(void);
void riscos_console_at(int x, int y, const char *text, int inverse);
int riscos_console_key(void);
#endif
