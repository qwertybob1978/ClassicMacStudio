/* PicoMEM detection, command channel and device services. Original code; see xpc.h. */
#include <string.h>

#include "xpc.h"
#include "xpc_hw.h"

#define DEFAULT_PORT 0x2A0
#define PORT_STATUS  0   /* write: command, read: status */
#define PORT_DATAL   1
#define PORT_DATAH   2
#define PORT_TEST    3   /* every read returns the previous value plus one */

#define STATUS_READY 0
#define STATUS_BUSY  1
#define STATUS_NONE  0xFF

#define SHARED_BASE  0x4000U  /* BIOS shared memory offset in the BIOS segment */
#define RTC_OFFSET   (SHARED_BASE + 0x1F00U)

/* Poll counts. One port read is at least a microsecond on a real ISA bus. */
#define READY_POLLS  200000UL
#define NORMAL_POLLS 2000000UL
#define SLOW_POLLS   20000000UL   /* microSD access */

static xpc_card_info card;
static unsigned char initialised;
static unsigned char last_error;

unsigned char xpc_last_error(void)
{
    return last_error;
}

void xpc_set_last_error(unsigned char value) /* used by xpc_ems.c */
{
    last_error = value;
}

const char *xpc_error_text(int result)
{
    switch (result) {
    case XPC_OK:              return "ok";
    case XPC_ERR_NO_CARD:     return "no PicoMEM card";
    case XPC_ERR_NO_BIOS:     return "PicoMEM BIOS not available";
    case XPC_ERR_BUSY:        return "card busy";
    case XPC_ERR_TIMEOUT:     return "card command timed out";
    case XPC_ERR_CARD:        return "card reported an error";
    case XPC_ERR_UNSUPPORTED: return "not supported by this card";
    case XPC_ERR_ARG:         return "bad argument";
    case XPC_ERR_NO_EMS:      return "no expanded memory manager";
    case XPC_ERR_EMS:         return "expanded memory error";
    default:                  return "unknown error";
    }
}

static int test_port_answers(unsigned short port)
{
    unsigned char previous, value;
    int i;

    previous = xpc_hw_in(port + PORT_TEST);
    for (i = 0; i < 8; i++) {
        value = xpc_hw_in(port + PORT_TEST);
        if (value != (unsigned char)(previous + 1)) return 0;
        previous = value;
    }
    return 1;
}

/* The card BIOS hooks INT 13h: AH=60h with DX=1234h returns DX=AA55h. Other BIOSes reject the function. */
static void bios_call(unsigned char function, xpc_regs *regs)
{
    regs->ax = (unsigned short)(0x6000U | function);
    regs->dx = 0x1234;
    xpc_hw_int(0x13, regs);
}

int xpc_init(void)
{
    xpc_regs regs;

    memset(&card, 0, sizeof(card));
    initialised = 1;

    memset(&regs, 0, sizeof(regs));
    bios_call(0, &regs);
    if (regs.dx == 0xAA55U) {
        card.present = 1;
        card.has_bios = 1;
        card.port = regs.ax;
        card.bios_segment = regs.bx;
        card.devices = (unsigned char)(regs.cx & 0x0F);
        card.irq = (unsigned char)(regs.cx >> 8);

        /* Function 3 (newer firmware): board and Pico ID, firmware revision, parameter block offset. */
        memset(&regs, 0, sizeof(regs));
        regs.bx = 0xFFFF;
        bios_call(3, &regs);
        if (regs.bx != 0xFFFF) {
            card.board_id = (unsigned char)regs.ax;
            card.pico_id = (unsigned char)(regs.ax >> 8);
            card.firmware = regs.bx;
            card.param_offset = regs.cx;
        }
        return XPC_OK;
    }

    if (test_port_answers(DEFAULT_PORT)) {
        card.present = 1;
        card.port = DEFAULT_PORT;
        return XPC_OK;
    }
    return XPC_ERR_NO_CARD;
}

const xpc_card_info *xpc_card(void)
{
    if (!initialised) xpc_init();
    return &card;
}

unsigned char xpc_status(void)
{
    if (!xpc_card()->present) return STATUS_NONE;
    return xpc_hw_in(card.port + PORT_STATUS);
}

static int wait_status(unsigned long polls)
{
    unsigned char status;

    while (polls-- != 0) {
        status = xpc_hw_in(card.port + PORT_STATUS);
        if (status == STATUS_READY) return XPC_OK;
        /* 0xFF can be read while the card accesses the microSD card. */
        if (status != STATUS_BUSY && status != STATUS_NONE) {
            last_error = status;
            return XPC_ERR_CARD;
        }
    }
    return XPC_ERR_TIMEOUT;
}

int xpc_command_reset(void)
{
    unsigned long polls = READY_POLLS;

    if (!xpc_card()->present) return XPC_ERR_NO_CARD;
    if (xpc_hw_in(card.port + PORT_STATUS) == STATUS_READY) return XPC_OK;
    xpc_hw_out(card.port + PORT_STATUS, XPC_CMD_RESET);
    while (polls-- != 0)
        if (xpc_hw_in(card.port + PORT_STATUS) == STATUS_READY) return XPC_OK;
    return XPC_ERR_TIMEOUT;
}

static int run_command(unsigned char command, unsigned short arg, unsigned short *result, unsigned long polls)
{
    unsigned long ready = READY_POLLS;
    unsigned char status;
    int code;

    if (!xpc_card()->present) return XPC_ERR_NO_CARD;
    for (;;) {
        status = xpc_hw_in(card.port + PORT_STATUS);
        if (status == STATUS_READY) break;
        if (status != STATUS_BUSY && status != STATUS_NONE) {
            /* A previous command left an error behind: clear it once. */
            code = xpc_command_reset();
            if (code != XPC_OK) return code;
            break;
        }
        if (ready-- == 0) return XPC_ERR_BUSY;
    }
    xpc_hw_out(card.port + PORT_DATAL, (unsigned char)arg);
    xpc_hw_out(card.port + PORT_DATAH, (unsigned char)(arg >> 8));
    xpc_hw_out(card.port + PORT_STATUS, command);
    code = wait_status(polls);
    if (code == XPC_OK && result != 0) {
        *result = (unsigned short)(xpc_hw_in(card.port + PORT_DATAL) |
                                   ((unsigned short)xpc_hw_in(card.port + PORT_DATAH) << 8));
    } else if (code == XPC_ERR_CARD) {
        xpc_command_reset();
    }
    return code;
}

/* Commands that read the microSD card run with interrupts off, as the card BIOS does (the card shares one bus
 * between the microSD card and its PSRAM). */
static int run_disk_command(unsigned char command, unsigned short arg, unsigned short *result)
{
    unsigned short flags;
    int code;

    flags = xpc_hw_irq_save();
    code = run_command(command, arg, result, SLOW_POLLS);
    xpc_hw_irq_restore(flags);
    return code;
}

int xpc_command(unsigned char command, unsigned short arg, unsigned short *result)
{
    return run_command(command, arg, result, NORMAL_POLLS);
}

/* ---- shared memory ------------------------------------------------------------------------------------- */

static int shared_check(unsigned short offset, unsigned short length)
{
    if (!xpc_card()->present) return XPC_ERR_NO_CARD;
    if (!card.has_bios || card.bios_segment == 0) return XPC_ERR_NO_BIOS;
    if (offset < SHARED_BASE || (unsigned long)offset + length > 0x8000UL) return XPC_ERR_ARG;
    return XPC_OK;
}

int xpc_shared_read(unsigned short offset, void *destination, unsigned short length)
{
    unsigned char *from, *to = (unsigned char *)destination;
    int code = shared_check(offset, length);

    if (code != XPC_OK) return code;
    from = xpc_hw_pointer(card.bios_segment, offset);
    while (length-- != 0) *to++ = *from++;
    return XPC_OK;
}

int xpc_shared_write(unsigned short offset, const void *source, unsigned short length)
{
    const unsigned char *from = (const unsigned char *)source;
    unsigned char *to;
    int code = shared_check(offset, length);

    if (code != XPC_OK) return code;
    to = xpc_hw_pointer(card.bios_segment, offset);
    while (length-- != 0) *to++ = *from++;
    return XPC_OK;
}

/* The parameter block commands answer in: needs the BIOS function that reports where it is. */
static int param_check(void)
{
    if (!xpc_card()->present) return XPC_ERR_NO_CARD;
    if (!card.has_bios) return XPC_ERR_NO_BIOS;
    if (card.param_offset == 0) return XPC_ERR_UNSUPPORTED;
    return XPC_OK;
}

/* Status answers are a line count followed by that many zero terminated strings. */
static int status_text(unsigned char command, char *text, unsigned short size)
{
    unsigned char *block;
    unsigned char lines, c;
    unsigned short in = 1, out = 0, column;
    int code;

    if (text == 0 || size == 0) return XPC_ERR_ARG;
    text[0] = '\0';
    code = param_check();
    if (code != XPC_OK) return code;
    code = run_command(command, 0, 0, SLOW_POLLS);
    if (code != XPC_OK) return code;

    block = xpc_hw_pointer(card.bios_segment, card.param_offset);
    lines = block[0];
    if (lines > 16) lines = 16;
    while (lines-- != 0) {
        for (column = 0; in < 2048 && (c = block[in]) != 0; in++, column++) {
            if (c == 0xFE) c = ' ';   /* the BIOS menu uses 0xFE as a marker */
            if (out + 1 < size) text[out++] = (char)c;
        }
        in++;
        if (lines != 0 && out + 1 < size) text[out++] = '\n';
    }
    text[out] = '\0';
    return XPC_OK;
}

int xpc_usb_status(char *text, unsigned short size)
{
    return status_text(XPC_CMD_USB_STATUS, text, size);
}

int xpc_disk_status(char *text, unsigned short size)
{
    return status_text(XPC_CMD_DISK_STATUS, text, size);
}

/* ---- devices ------------------------------------------------------------------------------------------- */

int xpc_usb_enable(int on)
{
    return xpc_command(on ? XPC_CMD_USB_ENABLE : XPC_CMD_USB_DISABLE, 0, 0);
}

int xpc_mouse_enable(int on)
{
    return xpc_command(on ? XPC_CMD_MOUSE_ENABLE : XPC_CMD_MOUSE_DISABLE, 0, 0);
}

int xpc_keyboard_enable(int on)
{
    return xpc_command(XPC_CMD_KEYB_ONOFF, on ? 1 : 0, 0);
}

int xpc_joystick_enable(int on)
{
    unsigned short result = 0;
    int code = xpc_command(XPC_CMD_JOY_ONOFF, on ? 1 : 0, &result);

    if (code != XPC_OK) return code;
    return (result & 0xFF) == 1 ? XPC_OK : XPC_ERR_UNSUPPORTED;
}

int xpc_joystick_read(xpc_joystick *out)
{
    unsigned short count, flags, axis[4];
    unsigned char value = 0, pending = 0x0F;
    int i;

    if (out == 0) return XPC_ERR_ARG;
    memset(out, 0, sizeof(*out));
    for (i = 0; i < 4; i++) axis[i] = 0;

    flags = xpc_hw_irq_save();
    xpc_hw_out(0x201, 0xFF);
    for (count = 1; count < 4000 && pending != 0; count++) {
        value = xpc_hw_in(0x201);
        for (i = 0; i < 4; i++) {
            if ((pending & (1 << i)) != 0 && (value & (1 << i)) == 0) {
                axis[i] = count;
                pending &= (unsigned char)~(1 << i);
            }
        }
    }
    xpc_hw_irq_restore(flags);

    if (pending == 0x0F) return XPC_OK;   /* nothing timed out: no gameport */
    out->present = 1;
    out->buttons = (unsigned char)((~value >> 4) & 0x0F);
    out->x1 = axis[0];
    out->y1 = axis[1];
    out->x2 = axis[2];
    out->y2 = axis[3];
    return XPC_OK;
}

/* ---- network ------------------------------------------------------------------------------------------- */

int xpc_wifi(xpc_wifi_info *out)
{
    /* Layout of the firmware's answer: MAC 0, SSID 6, key 39, status text 102, status 134, RSSI 136. */
    unsigned char *block;
    int code, i;

    if (out == 0) return XPC_ERR_ARG;
    memset(out, 0, sizeof(*out));
    code = param_check();
    if (code != XPC_OK) return code;
    if ((card.devices & XPC_DEV_WIFI) == 0) return XPC_ERR_UNSUPPORTED;
    code = run_command(XPC_CMD_WIFI_INFOS, 0, 0, SLOW_POLLS);
    if (code != XPC_OK) return code;

    block = xpc_hw_pointer(card.bios_segment, card.param_offset);
    for (i = 0; i < 6; i++) out->mac[i] = block[i];
    for (i = 0; i < 32; i++) out->ssid[i] = (char)block[6 + i];
    for (i = 0; i < 31; i++) out->status_text[i] = (char)block[102 + i];
    out->status = (short)(block[134] | ((unsigned short)block[135] << 8));
    out->rssi = (long)((unsigned long)block[136] | ((unsigned long)block[137] << 8) |
                       ((unsigned long)block[138] << 16) | ((unsigned long)block[139] << 24));
    for (i = 39; i < 102; i++) block[i] = 0;   /* do not leave the password in memory */
    return XPC_OK;
}

/* ---- clock --------------------------------------------------------------------------------------------- */

static unsigned char from_bcd(unsigned char value)
{
    return (unsigned char)((value >> 4) * 10 + (value & 0x0F));
}

static unsigned char to_bcd(unsigned char value)
{
    return (unsigned char)(((value / 10) << 4) | (value % 10));
}

int xpc_rtc_get(xpc_datetime *out)
{
    unsigned char raw[7];
    int code;

    if (out == 0) return XPC_ERR_ARG;
    memset(out, 0, sizeof(*out));
    if (!xpc_card()->present) return XPC_ERR_NO_CARD;
    if (!card.has_bios) return XPC_ERR_NO_BIOS;
    code = xpc_command(XPC_CMD_RTC_GET, 0, 0);
    if (code != XPC_OK) return code;
    code = xpc_shared_read(RTC_OFFSET, raw, sizeof(raw));
    if (code != XPC_OK) return code;
    out->second = from_bcd((unsigned char)(raw[0] & 0x7F));
    out->minute = from_bcd((unsigned char)(raw[1] & 0x7F));
    out->hour = from_bcd((unsigned char)(raw[2] & 0x3F));
    out->day = from_bcd((unsigned char)(raw[3] & 0x3F));
    out->weekday = raw[4];
    out->month = from_bcd((unsigned char)(raw[5] & 0x1F));
    out->year = (unsigned short)(1980 + raw[6]);
    return XPC_OK;
}

int xpc_rtc_set(const xpc_datetime *value)
{
    unsigned char raw[7];
    int code;

    if (value == 0 || value->year < 1980 || value->year > 2235 || value->month < 1 || value->month > 12 ||
        value->day < 1 || value->day > 31 || value->weekday > 6 || value->hour > 23 || value->minute > 59 ||
        value->second > 59)
        return XPC_ERR_ARG;
    if (!xpc_card()->present) return XPC_ERR_NO_CARD;
    raw[0] = to_bcd(value->second);
    raw[1] = to_bcd(value->minute);
    raw[2] = to_bcd(value->hour);
    raw[3] = to_bcd(value->day);
    raw[4] = value->weekday;
    raw[5] = to_bcd(value->month);
    raw[6] = (unsigned char)(value->year - 1980);
    code = xpc_shared_write(RTC_OFFSET, raw, sizeof(raw));
    if (code != XPC_OK) return code;
    return xpc_command(XPC_CMD_RTC_SET, 0, 0);
}

/* ---- memory map ---------------------------------------------------------------------------------------- */

int xpc_memory_type(unsigned short segment, unsigned char *type)
{
    unsigned short result = 0;
    int code;

    if (type == 0) return XPC_ERR_ARG;
    *type = XPC_MEM_NONE;
    /* 16 KB blocks: segment 0x0400 per block, 64 blocks in 1 MB. */
    code = xpc_command(XPC_CMD_GET_MEM_TYPE, (unsigned short)(segment >> 10), &result);
    if (code == XPC_OK) *type = (unsigned char)(result >> 8);
    return code;
}

/* ---- floppy images ------------------------------------------------------------------------------------- */

#define IMAGE_ENTRY 16
#define IMAGE_MAXIMUM 128

static int image_count;

int xpc_floppy_list(xpc_image *images, int maximum, int *count)
{
    unsigned short result = 0;
    unsigned char *block;
    int code, i, j, total;

    if (count == 0 || maximum < 0 || (images == 0 && maximum != 0)) return XPC_ERR_ARG;
    *count = 0;
    image_count = 0;
    code = param_check();
    if (code != XPC_OK) return code;
    code = run_disk_command(XPC_CMD_FDD_GETLIST, 0, &result);
    if (code != XPC_OK) return code;

    total = result & 0xFF;
    if (total > IMAGE_MAXIMUM) total = IMAGE_MAXIMUM;
    image_count = total;
    block = xpc_hw_pointer(card.bios_segment, card.param_offset);
    for (i = 0; i < total && i < maximum; i++, block += IMAGE_ENTRY) {
        images[i].size = (unsigned short)(block[0] | ((unsigned short)block[1] << 8));
        for (j = 0; j < 13; j++) images[i].name[j] = (char)block[2 + j];
        images[i].name[13] = '\0';
    }
    *count = i;
    return XPC_OK;
}

int xpc_floppy_select(int drive, int index)
{
    if (drive < 0 || drive > 1 || index < -1 || index >= image_count) return XPC_ERR_ARG;
    /* The card numbers list entries from 1; 0 means "none". */
    return run_disk_command(XPC_CMD_IMAGE_SELECT, (unsigned short)((drive << 8) | (index + 1)), 0);
}

int xpc_floppy_mount(void)
{
    return run_disk_command(XPC_CMD_FDD_MOUNT, 0, 0);
}

void xpc_post_code(unsigned char code)
{
    xpc_hw_out(0x80, code);
}
