#ifndef CMS_RISCOS_STDIO_H
#define CMS_RISCOS_STDIO_H
#include <stddef.h>
#include <stdarg.h>
/* A small C library on RISC OS SWIs. File names written like name.ext become name/ext (RISC OS uses '.' between
 * directories); names holding a ':', '$' or '<' are taken as RISC OS paths. */
typedef struct cms_file { int handle; int eof; } FILE;
#define EOF (-1)
#define SEEK_SET 0
#define SEEK_CUR 1
#define SEEK_END 2
#define FILENAME_MAX 128
extern FILE *const stdout;
FILE *fopen(const char *name, const char *mode);
int fclose(FILE *file);
size_t fread(void *data, size_t size, size_t count, FILE *file);
size_t fwrite(const void *data, size_t size, size_t count, FILE *file);
int fgetc(FILE *file);
int fputc(int c, FILE *file);
int fputs(const char *text, FILE *file);
char *fgets(char *line, int size, FILE *file);
int fflush(FILE *file);
int remove(const char *name);
int putchar(int c);
int puts(const char *text);
int printf(const char *format, ...);
int fgetc_cons(void);      /* a key from the desktop console (riscos_console.c) */
int sprintf(char *to, const char *format, ...);
int snprintf(char *to, size_t size, const char *format, ...);
int vsprintf(char *to, const char *format, va_list args);
int vsnprintf(char *to, size_t size, const char *format, va_list args);
#endif
