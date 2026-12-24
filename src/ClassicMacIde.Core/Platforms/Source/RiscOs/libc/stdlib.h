#ifndef CMS_RISCOS_STDLIB_H
#define CMS_RISCOS_STDLIB_H
#include <stddef.h>
#define RAND_MAX 32767
#define EXIT_SUCCESS 0
#define EXIT_FAILURE 1
int abs(int value);
long labs(long value);
int atoi(const char *text);
long atol(const char *text);
int rand(void);
void srand(unsigned int seed);
char *getenv(const char *name);
void exit(int status);
void *malloc(size_t size);
void *calloc(size_t count, size_t size);
void free(void *memory);
#endif
