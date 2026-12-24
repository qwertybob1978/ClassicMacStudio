/* DOS check of the extended PC library on a real or emulated PC: prints what it finds and, with an EMS driver,
 * allocates all free memory up to 4 MB and verifies it. Writes XPC.TXT in the current folder.
 *
 * Build (Open Watcom, from a folder holding this file and the library):
 *   wcl -za99 -bt=dos -0 -ml -os -fe=XPCCHK.EXE xpc_dos_check.c xpc_card.c xpc_ems.c xpc_hw.c
 */
#include <malloc.h>
#include <stdio.h>
#include <string.h>

#include "xpc.h"

static FILE *report;
static int failures;

static void check(int ok, const char *what)
{
    if (!ok) failures++;
    fprintf(report, "%s %s\n", ok ? "ok  " : "FAIL", what);
}

int main(void)
{
    xpc_ems_info info;
    xpc_joystick joystick;
    unsigned short handle, pages, i;
    unsigned char __huge *source, __huge *copy;
    unsigned long big = 100000UL, n;
    static unsigned char page[256];

    report = fopen("XPC.TXT", "w");
    if (report == NULL) return 2;

    fprintf(report, "card: %s\n", xpc_init() == XPC_OK ? "present" : "none");
    if (xpc_card()->present)
        fprintf(report, "port %X bios %u segment %X devices %X irq %u firmware %u\n", xpc_card()->port,
                xpc_card()->has_bios, xpc_card()->bios_segment, xpc_card()->devices, xpc_card()->irq,
                xpc_card()->firmware);
    else
        check(xpc_mouse_enable(1) == XPC_ERR_NO_CARD, "card call without card");
    xpc_joystick_read(&joystick);
    fprintf(report, "joystick: %u\n", joystick.present);

    if (!xpc_ems_available()) {
        fprintf(report, "ems: none\n");
        check(xpc_ems_alloc(1, &handle) == XPC_ERR_NO_EMS, "ems call without driver");
    } else {
        check(xpc_ems_get_info(&info) == XPC_OK, "ems info");
        fprintf(report, "ems: version %X frame %X total %u free %u\n", info.version, info.frame_segment,
                info.total_pages, info.free_pages);
        pages = info.free_pages > 256 ? 256 : info.free_pages;
        check(xpc_ems_alloc(pages, &handle) == XPC_OK, "allocate");
        fprintf(report, "allocated %u pages (%lu KB)\n", pages, (unsigned long)pages * 16);

        /* a different mark in every page, read back after all are written */
        for (i = 0; i < pages; i++) {
            memset(page, (unsigned char)(i * 3 + 1), sizeof(page));
            page[0] = (unsigned char)(i >> 8);
            if (xpc_ems_write(handle, (unsigned long)i * XPC_EMS_PAGE_SIZE + 100, page, sizeof(page)) != XPC_OK) break;
        }
        check(i == pages, "write every page");
        for (i = 0; i < pages; i++) {
            if (xpc_ems_read(handle, (unsigned long)i * XPC_EMS_PAGE_SIZE + 100, page, sizeof(page)) != XPC_OK) break;
            if (page[0] != (unsigned char)(i >> 8) || page[255] != (unsigned char)(i * 3 + 1)) break;
        }
        check(i == pages, "verify every page");

        /* a buffer larger than a 64 KB segment, across page boundaries */
        source = (unsigned char __huge *)halloc(big, 1);
        copy = (unsigned char __huge *)halloc(big, 1);
        if (source != NULL && copy != NULL) {
            for (n = 0; n < big; n++) source[n] = (unsigned char)(n * 11 + n / 997);
            check(xpc_ems_write(handle, 12345UL, (const void *)source, big) == XPC_OK, "write 100000 bytes");
            check(xpc_ems_read(handle, 12345UL, (void *)copy, big) == XPC_OK, "read 100000 bytes");
            for (n = 0; n < big && source[n] == copy[n]; n++) ;
            check(n == big, "large buffer round trip");
        } else {
            fprintf(report, "no conventional memory for the large buffer test\n");
        }
        check(xpc_ems_free(handle) == XPC_OK, "free");
    }
    fprintf(report, "failures: %d\n", failures);
    fclose(report);
    return failures != 0;
}
