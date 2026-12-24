/* RISC OS system calls used by the ClassicStudio programs (26-bit RISC OS 3.1 and 32-bit RISC OS 5). */
#ifndef CMS_RISCOS_H
#define CMS_RISCOS_H

void riscos_vdu(int byte);                          /* OS_WriteC */
void riscos_write(const char *text, int length);    /* OS_WriteN */
void riscos_cli(const char *command);               /* OS_CLI, errors ignored */
int  riscos_byte(int reason, int r1, int r2);       /* OS_Byte; returns r1 | r2 << 8 */
unsigned long riscos_time(void);                    /* centiseconds since start-up */
int  riscos_inkey(void);                            /* a key code, or -1 when none is waiting */
void riscos_wait_vsync(void);
void riscos_word(int reason, void *block);          /* OS_Word */
void riscos_plot(int code, int x, int y);           /* OS_Plot */
void riscos_mouse(int *x, int *y, int *buttons);
int  riscos_mode_valid(int mode);
void riscos_vdu_variables(const int *wanted, int *values);
void riscos_exit(void);

/* The console behind printf, puts and putchar: programs with a window replace it. */
extern void (*riscos_putc_hook)(int c);
#endif
