#ifndef DWM_MEM_H
#define DWM_MEM_H
#include <stddef.h>
/* The C far heap behind LVGL, safe to call from any task. */
void *dwm_lv_alloc(size_t size);
void dwm_lv_free(void *block);
void *dwm_lv_realloc(void *block, size_t size);
#endif
