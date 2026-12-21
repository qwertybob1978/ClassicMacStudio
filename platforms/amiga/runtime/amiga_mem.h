#ifndef AMIGA_MEM_H
#define AMIGA_MEM_H
#include <stddef.h>
/* LVGL heap on exec AllocMem: a size header precedes every block so realloc and free work. */
void *amiga_mem_alloc(size_t size);
void amiga_mem_free(void *block);
void *amiga_mem_realloc(void *block, size_t size);
#endif
