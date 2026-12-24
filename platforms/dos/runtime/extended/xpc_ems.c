/* LIM expanded memory (INT 67h). Original code written from the LIM EMS function set; see xpc.h. */
#include <string.h>

#include "xpc.h"
#include "xpc_hw.h"

extern void xpc_set_last_error(unsigned char value);

static int detected = -1;
static unsigned short frame;

static int ems_call(unsigned short ax, xpc_regs *regs)
{
    regs->ax = ax;
    xpc_hw_int(0x67, regs);
    if ((regs->ax >> 8) != 0) {
        xpc_set_last_error((unsigned char)(regs->ax >> 8));
        return XPC_ERR_EMS;
    }
    return XPC_OK;
}

/* The driver is a character device called EMMXXXX0: its name sits at offset 10 of the INT 67h segment. */
static int detect(void)
{
    static const char name[] = "EMMXXXX0";
    unsigned char *device;
    xpc_regs regs;
    int i;

    memset(&regs, 0, sizeof(regs));
    regs.ax = 0x3567;   /* DOS: get interrupt vector 67h in ES:BX */
    xpc_hw_int(0x21, &regs);
    if (regs.es == 0) return 0;
    device = xpc_hw_pointer(regs.es, 0x0A);
    for (i = 0; i < 8; i++)
        if (device[i] != (unsigned char)name[i]) return 0;

    memset(&regs, 0, sizeof(regs));
    if (ems_call(0x4000, &regs) != XPC_OK) return 0;
    memset(&regs, 0, sizeof(regs));
    if (ems_call(0x4100, &regs) != XPC_OK) return 0;
    frame = regs.bx;
    return 1;
}

int xpc_ems_available(void)
{
    if (detected < 0) detected = detect();
    return detected;
}

int xpc_ems_get_info(xpc_ems_info *out)
{
    xpc_regs regs;
    int code;

    if (out == 0) return XPC_ERR_ARG;
    memset(out, 0, sizeof(*out));
    if (!xpc_ems_available()) return XPC_ERR_NO_EMS;
    out->frame_segment = frame;

    memset(&regs, 0, sizeof(regs));
    code = ems_call(0x4600, &regs);
    if (code != XPC_OK) return code;
    out->version = (unsigned char)regs.ax;

    memset(&regs, 0, sizeof(regs));
    code = ems_call(0x4200, &regs);
    if (code != XPC_OK) return code;
    out->free_pages = regs.bx;
    out->total_pages = regs.dx;

    /* The PicoMEM BIOS reports where its EMS registers and page frame are (function 1). */
    if (xpc_card()->present && xpc_card()->has_bios) {
        memset(&regs, 0, sizeof(regs));
        regs.ax = 0x6001;
        regs.dx = 0x1234;
        xpc_hw_int(0x13, &regs);
        out->card_port = regs.cx;
        out->card_segment = regs.cx != 0 ? regs.dx : 0;
    }
    return XPC_OK;
}

int xpc_ems_alloc(unsigned short pages, unsigned short *handle)
{
    xpc_regs regs;
    int code;

    if (handle == 0 || pages == 0) return XPC_ERR_ARG;
    *handle = 0;
    if (!xpc_ems_available()) return XPC_ERR_NO_EMS;
    memset(&regs, 0, sizeof(regs));
    regs.bx = pages;
    code = ems_call(0x4300, &regs);
    if (code == XPC_OK) *handle = regs.dx;
    return code;
}

static int handle_call(unsigned short ax, unsigned short handle, unsigned short bx)
{
    xpc_regs regs;

    if (!xpc_ems_available()) return XPC_ERR_NO_EMS;
    memset(&regs, 0, sizeof(regs));
    regs.bx = bx;
    regs.dx = handle;
    return ems_call(ax, &regs);
}

int xpc_ems_resize(unsigned short handle, unsigned short pages)
{
    return handle_call(0x5100, handle, pages);
}

int xpc_ems_free(unsigned short handle)
{
    return handle_call(0x4500, handle, 0);
}

int xpc_ems_map(unsigned short handle, int physical, unsigned short logical)
{
    if (physical < 0 || physical > 3) return XPC_ERR_ARG;
    return handle_call((unsigned short)(0x4400 | physical), handle, logical);
}

void *xpc_ems_page(int physical)
{
    if (physical < 0 || physical > 3 || !xpc_ems_available()) return 0;
    return xpc_hw_pointer((unsigned short)(frame + physical * 0x400), 0);
}

int xpc_ems_save(unsigned short handle)
{
    return handle_call(0x4700, handle, 0);
}

int xpc_ems_restore(unsigned short handle)
{
    return handle_call(0x4800, handle, 0);
}

static int transfer(unsigned short handle, unsigned long offset, unsigned char *memory, unsigned long length, int write)
{
    unsigned char *window;
    unsigned short within, chunk;
    int code, restore;

    if (length == 0) return XPC_OK;
    if (memory == 0) return XPC_ERR_ARG;
    if (!xpc_ems_available()) return XPC_ERR_NO_EMS;
    /* The largest page number is 16 bits. */
    if (offset + length < offset || (offset + length - 1) / XPC_EMS_PAGE_SIZE > 0xFFFFUL) return XPC_ERR_ARG;
    memory = xpc_hw_advance(memory, 0);
    code = xpc_ems_save(handle);
    if (code != XPC_OK) return code;
    while (length != 0) {
        within = (unsigned short)(offset % XPC_EMS_PAGE_SIZE);
        chunk = (unsigned short)(XPC_EMS_PAGE_SIZE - within);
        if ((unsigned long)chunk > length) chunk = (unsigned short)length;
        code = xpc_ems_map(handle, 0, (unsigned short)(offset / XPC_EMS_PAGE_SIZE));
        if (code != XPC_OK) break;
        window = (unsigned char *)xpc_ems_page(0) + within;
        if (write) memcpy(window, memory, chunk);
        else memcpy(memory, window, chunk);
        offset += chunk;
        length -= chunk;
        memory = xpc_hw_advance(memory, chunk);
    }
    restore = xpc_ems_restore(handle);
    return code != XPC_OK ? code : restore;
}

int xpc_ems_write(unsigned short handle, unsigned long offset, const void *source, unsigned long length)
{
    return transfer(handle, offset, (unsigned char *)source, length, 1);
}

int xpc_ems_read(unsigned short handle, unsigned long offset, void *destination, unsigned long length)
{
    return transfer(handle, offset, (unsigned char *)destination, length, 0);
}
