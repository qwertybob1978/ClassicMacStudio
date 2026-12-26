#ifndef DWM_MEM_H
#define DWM_MEM_H
#include <stddef.h>
#if defined(__386__)
/* The 32-bit build is one flat address space: a real mode segment:offset is its linear address. */
#include <i86.h>
#undef MK_FP
#define MK_FP(segment, offset) ((void *)(((unsigned long)(segment) << 4) + (unsigned long)(offset)))
#endif
/* The C far heap behind LVGL, safe to call from any task. */
void *dwm_lv_alloc(size_t size);
void dwm_lv_free(void *block);
void *dwm_lv_realloc(void *block, size_t size);
#endif
