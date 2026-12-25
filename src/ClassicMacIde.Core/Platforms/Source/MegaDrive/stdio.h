#ifndef CMS_MD_STDIO_H
#define CMS_MD_STDIO_H
/* Formatting into strings only: a cartridge has no files and no console (%d %i %u %x %X %c %s %%, l, width, 0, -). */
#include <stddef.h>
#include <stdarg.h>
int sprintf(char *to, const char *format, ...);
int snprintf(char *to, size_t size, const char *format, ...);
int vsnprintf(char *to, size_t size, const char *format, va_list arguments);
#endif
