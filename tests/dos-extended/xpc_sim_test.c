/* Host test of the DOS extended PC library (platforms/dos/runtime/extended) against a simulated PicoMEM and a
 * simulated LIM EMS driver. The simulation follows the firmware's port protocol and BIOS functions as the
 * library reads them; it checks the library's logic, not real hardware. Built with Open Watcom by
 * DosExtendedPackageTests and run on the development machine. */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "xpc.h"
#include "xpc_hw.h"

static int failures;
#define CHECK(condition) do { if (!(condition)) { failures++; printf("FAIL line %d: %s\n", __LINE__, #condition); } } while (0)

/* ---- simulated machine --------------------------------------------------------------------------------- */

#define BIOS_SEGMENT 0xCA00
#define PARAM_OFFSET 0x4800

static int sim_card, sim_bios, sim_ems, sim_stuck, sim_joystick;
static unsigned char sim_status, sim_datal, sim_datah, sim_test;
static unsigned char bios[0x8000];
static unsigned char last_command;
static unsigned short last_argument;
static unsigned char post_code;
static int irq_depth, disk_command_with_irqs_on;
static unsigned joy_reads;

#define EMS_PAGES 256
static unsigned char *ems_memory;
static unsigned char ems_window[4][16384];
static int ems_mapped[4];
static int ems_saved[4];
static int ems_has_save;
static unsigned short ems_free = EMS_PAGES, ems_owned;
static unsigned char device_header[32];

static void reset_machine(int card, int with_bios, int ems)
{
    sim_card = card;
    sim_bios = with_bios;
    sim_ems = ems;
    sim_stuck = sim_joystick = 0;
    sim_status = 0;
    memset(bios, 0, sizeof(bios));
}

static void window_store(int window)
{
    if (ems_mapped[window] >= 0) memcpy(ems_memory + (size_t)ems_mapped[window] * 16384, ems_window[window], 16384);
}

static void window_map(int window, int page)
{
    window_store(window);
    ems_mapped[window] = page;
    memcpy(ems_window[window], ems_memory + (size_t)page * 16384, 16384);
}

static void run_card_command(unsigned char command)
{
    unsigned char *block = bios + PARAM_OFFSET;

    last_command = command;
    last_argument = (unsigned short)(sim_datal | (sim_datah << 8));
    sim_status = 0;
    switch (command) {
    case XPC_CMD_RESET:
        sim_stuck = 0;
        break;
    case XPC_CMD_GET_MEM_TYPE:
        sim_datah = sim_datal == 0xD000 >> 10 ? XPC_MEM_EMS : XPC_MEM_NONE;
        break;
    case XPC_CMD_MOUSE_ENABLE:
    case XPC_CMD_KEYB_ONOFF:
        break;
    case XPC_CMD_JOY_ONOFF:
        sim_datal = 1;
        break;
    case XPC_CMD_USB_STATUS:
        block[0] = 2;
        memcpy(block + 1, " \xFEUSB : 1 device \0    Mouse", sizeof(" \xFEUSB : 1 device \0    Mouse"));
        break;
    case XPC_CMD_WIFI_INFOS:
        memcpy(block, "\x01\x02\x03\x04\x05\x06", 6);
        strcpy((char *)block + 6, "homenet");
        strcpy((char *)block + 39, "secret-password");
        strcpy((char *)block + 102, "Link up");
        block[134] = 3;
        block[136] = 0xC4;   /* -60 */
        block[137] = block[138] = block[139] = 0xFF;
        break;
    case XPC_CMD_RTC_GET: {
        static const unsigned char raw[7] = { 0x59, 0x30, 0x23, 0x24, 4, 0x12, 46 };
        memcpy(bios + 0x5F00, raw, 7);
        break;
    }
    case XPC_CMD_RTC_SET:
        break;
    case XPC_CMD_FDD_GETLIST:
        if (irq_depth == 0) disk_command_with_irqs_on = 1;
        memset(block, 0, 64);
        block[0] = 0xFE; block[1] = 0xFF; strcpy((char *)block + 2, "GAMES");
        block[16] = 0x68; block[17] = 0x01; strcpy((char *)block + 18, "DISK2");
        sim_datal = 2;
        break;
    case XPC_CMD_IMAGE_SELECT:
    case XPC_CMD_FDD_MOUNT:
        break;
    case 0xEE:               /* a command that fails */
        sim_status = 2;
        break;
    default:
        sim_status = 3;
        break;
    }
}

unsigned char xpc_hw_in(unsigned short port)
{
    if (port == 0x201) {
        if (!sim_joystick) return 0xFF;
        joy_reads++;
        /* button 1 pressed; the four timers end after different counts */
        return (unsigned char)(0xE0 | (joy_reads < 10 ? 1 : 0) | (joy_reads < 20 ? 2 : 0) |
                               (joy_reads < 30 ? 4 : 0) | (joy_reads < 40 ? 8 : 0));
    }
    if (!sim_card) return 0xFF;
    switch (port - 0x2A0) {
    case 0: return sim_stuck ? 1 : sim_status;
    case 1: return sim_datal;
    case 2: return sim_datah;
    case 3: return sim_test++;
    }
    return 0xFF;
}

void xpc_hw_out(unsigned short port, unsigned char value)
{
    if (port == 0x80) post_code = value;
    if (port == 0x201) joy_reads = 0;
    if (!sim_card) return;
    if (port == 0x2A1) sim_datal = value;
    if (port == 0x2A2) sim_datah = value;
    if (port == 0x2A0) {
        if (sim_stuck && value != 0) return;
        run_card_command(value);
    }
}

void xpc_hw_int(unsigned char number, xpc_regs *regs)
{
    unsigned char ah = (unsigned char)(regs->ax >> 8);

    if (number == 0x21 && regs->ax == 0x3567) {
        regs->es = sim_ems ? 0x1234 : 0x0070;
        return;
    }
    if (number == 0x13) {
        if (!sim_card || !sim_bios || ah != 0x60 || regs->dx != 0x1234) {
            regs->ax = 0x0100;   /* invalid function */
            return;
        }
        switch (regs->ax & 0xFF) {
        case 0: regs->ax = 0x2A0; regs->bx = BIOS_SEGMENT; regs->cx = 0x0500 | XPC_DEV_PSRAM | XPC_DEV_SD | XPC_DEV_WIFI; regs->dx = 0xAA55; break;
        case 1: regs->cx = 0x268; regs->dx = 0xD000; break;
        case 3: regs->ax = 0x0102; regs->bx = 1121; regs->cx = PARAM_OFFSET; regs->dx = 0xFFFF; break;
        }
        return;
    }
    if (number != 0x67 || !sim_ems) {
        regs->ax = 0x8000;
        return;
    }
    regs->ax &= 0x00FF;
    switch (ah) {
    case 0x40: break;
    case 0x41: regs->bx = 0xD000; break;
    case 0x42: regs->bx = ems_free; regs->dx = EMS_PAGES; break;
    case 0x43:
        if (regs->bx > ems_free) { regs->ax = 0x8800; break; }
        ems_owned = regs->bx;
        ems_free = (unsigned short)(ems_free - regs->bx);
        regs->dx = 7;
        break;
    case 0x44: {
        int window = regs->ax & 0xFF;
        if (regs->dx != 7 || window > 3) { regs->ax = 0x8300; break; }
        if (regs->bx >= ems_owned) { regs->ax = 0x8A00; break; }
        window_map(window, regs->bx);
        regs->ax = 0;
        break;
    }
    case 0x45: ems_free = (unsigned short)(ems_free + ems_owned); ems_owned = 0; break;
    case 0x46: regs->ax = 0x0040; break;
    case 0x47:
        if (ems_has_save) { regs->ax = 0x8D00; break; }
        ems_has_save = 1;
        memcpy(ems_saved, ems_mapped, sizeof(ems_saved));
        break;
    case 0x48: {
        int i;
        for (i = 0; i < 4; i++) {
            window_store(i);
            ems_mapped[i] = ems_saved[i];
            if (ems_saved[i] >= 0) memcpy(ems_window[i], ems_memory + (size_t)ems_saved[i] * 16384, 16384);
        }
        ems_has_save = 0;
        break;
    }
    case 0x51:
        if (regs->bx > ems_free + ems_owned) { regs->ax = 0x8800; break; }
        ems_free = (unsigned short)(ems_free + ems_owned - regs->bx);
        ems_owned = regs->bx;
        break;
    default: regs->ax = 0x8400; break;
    }
}

unsigned char *xpc_hw_pointer(unsigned short segment, unsigned short offset)
{
    if (segment == BIOS_SEGMENT) return bios + offset;
    if (segment == 0x1234) return device_header + offset;
    if (segment >= 0xD000 && segment < 0xE000 && offset == 0) return ems_window[(segment - 0xD000) / 0x400];
    return device_header;   /* any other vector segment: not an EMS driver */
}

unsigned char *xpc_hw_advance(unsigned char *pointer, unsigned short count)
{
    return pointer + count;
}

unsigned short xpc_hw_irq_save(void)
{
    irq_depth++;
    return 0;
}

void xpc_hw_irq_restore(unsigned short flags)
{
    (void)flags;
    irq_depth--;
}

/* ---- tests --------------------------------------------------------------------------------------------- */

static void test_nothing_there(void)
{
    char text[32];
    unsigned char type;
    unsigned short handle;
    xpc_wifi_info wifi;
    xpc_datetime now;
    xpc_image images[4];
    int count;
    xpc_joystick joystick;

    reset_machine(0, 0, 0);
    CHECK(xpc_init() == XPC_ERR_NO_CARD);
    CHECK(!xpc_card()->present);
    CHECK(xpc_status() == 0xFF);
    CHECK(xpc_command(XPC_CMD_MOUSE_ENABLE, 0, 0) == XPC_ERR_NO_CARD);
    CHECK(xpc_usb_status(text, sizeof(text)) == XPC_ERR_NO_CARD);
    CHECK(xpc_wifi(&wifi) == XPC_ERR_NO_CARD);
    CHECK(xpc_rtc_get(&now) == XPC_ERR_NO_CARD);
    CHECK(xpc_memory_type(0xD000, &type) == XPC_ERR_NO_CARD);
    CHECK(xpc_floppy_list(images, 4, &count) == XPC_ERR_NO_CARD && count == 0);
    CHECK(!xpc_ems_available());
    CHECK(xpc_ems_alloc(1, &handle) == XPC_ERR_NO_EMS);
    CHECK(xpc_ems_page(0) == 0);
    CHECK(xpc_joystick_read(&joystick) == XPC_OK && !joystick.present);
    CHECK(strcmp(xpc_error_text(XPC_ERR_NO_CARD), "no PicoMEM card") == 0);
}

static void test_card(void)
{
    char text[64], small[6];
    unsigned char type;
    unsigned short result;
    xpc_wifi_info wifi;
    xpc_datetime now;
    xpc_image images[4];
    int count;
    xpc_joystick joystick;

    reset_machine(1, 1, 0);
    CHECK(xpc_init() == XPC_OK);
    CHECK(xpc_card()->present && xpc_card()->has_bios);
    CHECK(xpc_card()->port == 0x2A0 && xpc_card()->bios_segment == BIOS_SEGMENT && xpc_card()->irq == 5);
    CHECK(xpc_card()->devices == (XPC_DEV_PSRAM | XPC_DEV_SD | XPC_DEV_WIFI));
    CHECK(xpc_card()->firmware == 1121 && xpc_card()->board_id == 2 && xpc_card()->pico_id == 1);

    CHECK(xpc_mouse_enable(1) == XPC_OK && last_command == XPC_CMD_MOUSE_ENABLE);
    CHECK(xpc_keyboard_enable(1) == XPC_OK && last_command == XPC_CMD_KEYB_ONOFF && last_argument == 1);
    CHECK(xpc_joystick_enable(1) == XPC_OK);
    CHECK(xpc_command(0xEE, 0, &result) == XPC_ERR_CARD && xpc_last_error() == 2);
    CHECK(xpc_command(0x7E, 0, 0) == XPC_ERR_CARD && xpc_last_error() == 3);
    CHECK(xpc_command(XPC_CMD_GET_MEM_TYPE, 0xD000 >> 10, &result) == XPC_OK && (result >> 8) == XPC_MEM_EMS);
    CHECK(xpc_memory_type(0xD000, &type) == XPC_OK && type == XPC_MEM_EMS);

    CHECK(xpc_usb_status(text, sizeof(text)) == XPC_OK);
    CHECK(strcmp(text, "  USB : 1 device \n    Mouse") == 0);
    CHECK(xpc_usb_status(small, sizeof(small)) == XPC_OK && strlen(small) == 5);

    CHECK(xpc_wifi(&wifi) == XPC_OK);
    CHECK(strcmp(wifi.ssid, "homenet") == 0 && strcmp(wifi.status_text, "Link up") == 0);
    CHECK(wifi.status == 3 && wifi.rssi == -60 && wifi.mac[5] == 6);
    CHECK(bios[PARAM_OFFSET + 39] == 0);   /* the password is wiped */

    CHECK(xpc_rtc_get(&now) == XPC_OK);
    CHECK(now.year == 2026 && now.month == 12 && now.day == 24 && now.hour == 23 && now.minute == 30 && now.second == 59);
    now.minute = 45;
    CHECK(xpc_rtc_set(&now) == XPC_OK && bios[0x5F01] == 0x45 && bios[0x5F06] == 46);
    now.month = 13;
    CHECK(xpc_rtc_set(&now) == XPC_ERR_ARG);

    disk_command_with_irqs_on = 0;
    CHECK(xpc_floppy_list(images, 4, &count) == XPC_OK && count == 2);
    CHECK(images[0].size == 0xFFFE && strcmp(images[1].name, "DISK2") == 0 && images[1].size == 360);
    CHECK(!disk_command_with_irqs_on && irq_depth == 0);
    CHECK(xpc_floppy_select(0, 1) == XPC_OK && last_argument == 2);
    CHECK(xpc_floppy_select(1, -1) == XPC_OK && last_argument == 0x100);
    CHECK(xpc_floppy_select(0, 2) == XPC_ERR_ARG && xpc_floppy_select(2, 0) == XPC_ERR_ARG);
    CHECK(xpc_floppy_mount() == XPC_OK && last_command == XPC_CMD_FDD_MOUNT);

    CHECK(xpc_shared_read(0x3FFF, text, 1) == XPC_ERR_ARG);
    CHECK(xpc_shared_read(0x7FFF, text, 2) == XPC_ERR_ARG);

    sim_stuck = 1;
    CHECK(xpc_mouse_enable(0) == XPC_ERR_BUSY);
    CHECK(xpc_command_reset() == XPC_OK && !sim_stuck);

    sim_joystick = 1;
    CHECK(xpc_joystick_read(&joystick) == XPC_OK && joystick.present);
    CHECK(joystick.buttons == 1 && joystick.x1 == 10 && joystick.y1 == 20 && joystick.x2 == 30 && joystick.y2 == 40);

    xpc_post_code(0x42);
    CHECK(post_code == 0x42);

    /* Card without its BIOS: found by the test port; the port commands work, shared memory does not. */
    reset_machine(1, 0, 0);
    CHECK(xpc_init() == XPC_OK && !xpc_card()->has_bios);
    CHECK(xpc_mouse_enable(1) == XPC_OK);
    CHECK(xpc_usb_status(text, sizeof(text)) == XPC_ERR_NO_BIOS);
    CHECK(xpc_rtc_get(&now) == XPC_ERR_NO_BIOS);
}

static void test_ems(void)
{
    static unsigned char out[40000], in[40000];
    xpc_ems_info info;
    unsigned short handle = 0;
    unsigned long i;

    reset_machine(1, 1, 1);
    xpc_init();
    memcpy(device_header + 0x0A, "EMMXXXX0", 8);
    for (i = 0; i < 4; i++) ems_mapped[i] = -1;
    ems_memory = (unsigned char *)calloc(EMS_PAGES, 16384);

    /* detection is cached from the earlier, driverless run: the library asks once per program */
    if (!xpc_ems_available()) {
        printf("skipping EMS tests: run them first\n");
        failures++;
        return;
    }
    CHECK(xpc_ems_get_info(&info) == XPC_OK);
    CHECK(info.version == 0x40 && info.frame_segment == 0xD000 && info.total_pages == 256);   /* 4 MB */
    CHECK(info.free_pages == 256 && info.card_port == 0x268 && info.card_segment == 0xD000);
    CHECK(xpc_ems_alloc(257, &handle) == XPC_ERR_EMS && xpc_last_error() == 0x88);
    CHECK(xpc_ems_alloc(0, &handle) == XPC_ERR_ARG);
    CHECK(xpc_ems_alloc(256, &handle) == XPC_OK && handle == 7);

    CHECK(xpc_ems_map(handle, 1, 5) == XPC_OK);
    ((unsigned char *)xpc_ems_page(1))[0] = 0x5A;
    CHECK(xpc_ems_map(handle, 4, 0) == XPC_ERR_ARG);
    CHECK(xpc_ems_map(handle, 0, 256) == XPC_ERR_EMS);
    CHECK(xpc_ems_map(handle, 0, 9) == XPC_OK);

    for (i = 0; i < sizeof(out); i++) out[i] = (unsigned char)(i * 7 + i / 251);
    /* crosses three page boundaries and ends on the last byte of the 4 MB */
    CHECK(xpc_ems_write(handle, 16000UL, out, sizeof(out)) == XPC_OK);
    CHECK(xpc_ems_read(handle, 16000UL, in, sizeof(in)) == XPC_OK && memcmp(in, out, sizeof(in)) == 0);
    CHECK(xpc_ems_write(handle, 256UL * 16384UL - 4, out, 4) == XPC_OK);
    CHECK(xpc_ems_write(handle, 256UL * 16384UL - 4, out, 5) == XPC_ERR_EMS);
    CHECK(ems_mapped[0] == 9 && ems_mapped[1] == 5 && !ems_has_save);   /* the mapping is restored */
    CHECK(((unsigned char *)xpc_ems_page(1))[0] == 0x5A);
    CHECK(xpc_ems_read(handle, 0, in, 0) == XPC_OK);

    CHECK(xpc_ems_resize(handle, 16) == XPC_OK);
    CHECK(xpc_ems_free(handle) == XPC_OK);
    CHECK(xpc_ems_get_info(&info) == XPC_OK && info.free_pages == 256);
}

int main(int argc, char **argv)
{
    /* The library detects the card again on xpc_init but the EMS driver only once, so each part is a run. */
    const char *part = argc > 1 ? argv[1] : "card";

    if (strcmp(part, "none") == 0) test_nothing_there();
    else if (strcmp(part, "ems") == 0) test_ems();
    else test_card();
    printf("%s: %d failures\n", part, failures);
    return failures != 0;
}
