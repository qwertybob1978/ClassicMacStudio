#ifndef CMS_MD_STDLIB_H
#define CMS_MD_STDLIB_H
#include <stddef.h>
int abs(int value);
int atoi(const char *text);
int rand(void);
void srand(unsigned int seed);
void *malloc(size_t size);
void free(void *block);
#define RAND_MAX 0x7FFF
#endif
