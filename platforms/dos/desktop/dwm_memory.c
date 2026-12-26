/*
 * Memory of the programs. Without expanded memory every block comes from the far heap. With a LIM EMS 3.2+ manager each
 * program gets its own four 16 KB pages: the kernel maps them into the 64 KB page frame whenever it switches that
 * program's task in (traceTASK_SWITCHED_IN), so up to 64 KB of each program's data costs no conventional memory. Task
 * stacks, code and static data stay in conventional memory. Blocks that do not fit the frame come from the far heap.
 */
#include <dos.h>
#include <i86.h>
#include <malloc.h>
#include <string.h>

#include "dwm_internal.h"

#define EMS_PAGES_PER_PROGRAM 4
#define EMS_FRAME_BYTES 0xFFF0UL

static int ems_present;
static unsigned ems_frame;
static volatile int ems_mapped = -1;       /* the handle whose pages are in the frame */

static unsigned char ems_call(union REGS *regs)
{
    int86(0x67, regs, regs);
    return regs->h.ah;
}

int dwm_ems_present(void) { return ems_present; }

void dwm_ems_status(unsigned *total_pages, unsigned *free_pages, unsigned *frame)
{
    union REGS regs;
    *total_pages = *free_pages = *frame = 0;
    if (!ems_present) return;
    regs.h.ah = 0x42;
    if (ems_call(&regs)) return;
    *free_pages = regs.w.bx;
    *total_pages = regs.w.dx;
    *frame = ems_frame;
}

#if defined(__386__)
/* A flat program has all of memory in its heap: no expanded memory. */
void dwm_memory_initialize(void)
{
    int i;
    for (i = 0; i < DWM_MAX_TASKS; ++i) dwm_slots[i].ems_handle = -1;
    ems_present = 0;
}
#else
void dwm_memory_initialize(void)
{
    union REGS regs;
    char __far *device;
    void __far *vector = (void __far *)_dos_getvect(0x67);
    int i;

    for (i = 0; i < DWM_MAX_TASKS; ++i) dwm_slots[i].ems_handle = -1;
    ems_present = 0;
    if (FP_SEG(vector) == 0) return;
    device = (char __far *)MK_FP(FP_SEG(vector), 10);
    if (_fmemcmp(device, "EMMXXXX0", 8) != 0) return;
    regs.h.ah = 0x40;                  /* status */
    if (ems_call(&regs)) return;
    regs.h.ah = 0x41;                  /* page frame */
    if (ems_call(&regs)) return;
    ems_frame = regs.w.bx;
    ems_present = 1;
}
#endif

void dwm_memory_shutdown(void)
{
    union REGS regs;
    int i;
    if (!ems_present) return;
    for (i = 0; i < DWM_MAX_TASKS; ++i)
        if (dwm_slots[i].ems_handle >= 0) {
            regs.h.ah = 0x45;
            regs.w.dx = (unsigned)dwm_slots[i].ems_handle;
            (void)ems_call(&regs);
            dwm_slots[i].ems_handle = -1;
        }
}

/* Maps the program's pages into the frame. Also called from the context switch, so: registers only, no C library. */
#if defined(__386__)
#define ems_map(handle) ((void)(handle))
#else
static void ems_map(int handle);
#pragma aux ems_map =           \
    "mov    cx, 4"              \
    "xor    bx, bx"             \
    "next:"                     \
    "mov    al, bl"             \
    "mov    ah, 0x44"           \
    "push   bx"                 \
    "push   cx"                 \
    "push   dx"                 \
    "int    0x67"               \
    "pop    dx"                 \
    "pop    cx"                 \
    "pop    bx"                 \
    "inc    bx"                 \
    "loop   next"               \
    parm [dx] modify [ax bx cx si di];
#endif

void dwm_memory_map(const DwmSlot *slot)
{
    if (slot == NULL || slot->ems_handle < 0 || slot->ems_handle == ems_mapped) return;
    _asm pushf
    _asm cli
    ems_map(slot->ems_handle);
    ems_mapped = slot->ems_handle;
    _asm popf
}

void dwm_task_switched_in(void *tag)
{
    const DwmSlot *slot = (const DwmSlot *)tag;
    if (slot != NULL && slot->ems_handle >= 0 && slot->ems_handle != ems_mapped) {
        ems_map(slot->ems_handle);
        ems_mapped = slot->ems_handle;
    }
}

void dwm_memory_open(DwmSlot *slot)
{
    union REGS regs;
    memset(slot->blocks, 0, sizeof slot->blocks);
    slot->heap_bytes = 0;
    slot->ems_used = 0;
    slot->ems_handle = -1;
    if (!ems_present) return;
    vTaskSuspendAll();                 /* the EMM is not re-entrant */
    regs.h.ah = 0x43;
    regs.w.bx = EMS_PAGES_PER_PROGRAM;
    if (ems_call(&regs) == 0) slot->ems_handle = (int)regs.w.dx;
    (void)xTaskResumeAll();
    dwm_memory_map(slot);
}

void dwm_memory_close(DwmSlot *slot)
{
    union REGS regs;
    int i;
    for (i = 0; i < DWM_SLOT_BLOCKS; ++i)
        if (slot->blocks[i] != NULL) {
            vPortFree(slot->blocks[i]);
            slot->blocks[i] = NULL;
        }
    slot->heap_bytes = 0;
    if (slot->ems_handle < 0) return;
    vTaskSuspendAll();
    if (ems_mapped == slot->ems_handle) ems_mapped = -1;
    regs.h.ah = 0x45;
    regs.w.dx = (unsigned)slot->ems_handle;
    (void)ems_call(&regs);
    slot->ems_handle = -1;
    slot->ems_used = 0;
    (void)xTaskResumeAll();
}

void __far *dwm_memory_alloc(DwmSlot *slot, unsigned size)
{
    int i;
    void __far *block;
    unsigned long rounded = (size + 15UL) & ~15UL;
    if (slot->ems_handle >= 0 && slot->ems_used + rounded <= EMS_FRAME_BYTES) {
        block = MK_FP(ems_frame, (unsigned)slot->ems_used);
        slot->ems_used += rounded;
        dwm_memory_map(slot);
        return block;
    }
    for (i = 0; i < DWM_SLOT_BLOCKS; ++i)
        if (slot->blocks[i] == NULL) {
            slot->blocks[i] = pvPortMalloc(size);
            if (slot->blocks[i] != NULL) slot->heap_bytes += size;
            return slot->blocks[i];
        }
    return NULL;
}
