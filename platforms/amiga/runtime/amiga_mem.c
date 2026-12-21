#include <exec/types.h>
#include <exec/memory.h>
#include <proto/exec.h>
#include <string.h>
#include "amiga_mem.h"

/* 8 byte header keeps the block size (and 8-byte alignment of the payload). */
void *amiga_mem_alloc(size_t size)
{
    ULONG total = (ULONG)size + 8;
    ULONG *block = (ULONG *)AllocMem(total, MEMF_PUBLIC);
    if (!block) return NULL;
    block[0] = total;
    return (void *)(block + 2);
}

void amiga_mem_free(void *payload)
{
    ULONG *block;
    if (!payload) return;
    block = (ULONG *)payload - 2;
    FreeMem(block, block[0]);
}

void *amiga_mem_realloc(void *payload, size_t size)
{
    void *fresh;
    ULONG old;
    if (!payload) return amiga_mem_alloc(size);
    old = ((ULONG *)payload)[-2] - 8;
    if (size <= old) return payload;
    fresh = amiga_mem_alloc(size);
    if (!fresh) return NULL;
    memcpy(fresh, payload, old);
    amiga_mem_free(payload);
    return fresh;
}
