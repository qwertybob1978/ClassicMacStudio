#ifndef XPC_H
#define XPC_H

/* Extended PC support (PicoMEM card and LIM expanded memory) for DOS programs built with Open Watcom.
 *
 * Original code. The card's port and command interface was derived from the published PicoMEM firmware
 * (https://github.com/FreddyVRetro/ISA-PicoMEM, GPL-2.0-or-later); no firmware code is included here.
 *
 * Use it from your own code (user_events.c, main.c or any extra source):
 *
 *     #include "xpc.h"
 *     xpc_init();                         (optional: every call initialises itself on first use)
 *     if (xpc_card()->present) ...        (PicoMEM features)
 *     if (xpc_ems_available()) ...        (expanded memory from any LIM EMS driver, card or not)
 *
 * Nothing needs the hardware. Without a PicoMEM every card call returns XPC_ERR_NO_CARD; without an EMS
 * driver every EMS call returns XPC_ERR_NO_EMS. The joystick and POST code calls use standard PC ports.
 *
 * Not reentrant. The card has one command port and EMS has one page frame: use these calls from one task only
 * (or guard them yourself), and not from an interrupt handler. A call into the card BIOS or the EMS driver
 * runs on the calling task's stack, so give that task at least 2048 words of stack (the GUI task has that).
 * Do not call the card while another task is doing disk file I/O.
 *
 * The build defines XPC_ENABLED when this folder is part of the project.
 */

/* Result codes. Every int function returns XPC_OK (0) or one of these. */
#define XPC_OK               0
#define XPC_ERR_NO_CARD    (-1)   /* no PicoMEM found */
#define XPC_ERR_NO_BIOS    (-2)   /* needs the PicoMEM BIOS (shared memory) and it did not answer */
#define XPC_ERR_BUSY       (-3)   /* the card was not ready for a new command */
#define XPC_ERR_TIMEOUT    (-4)   /* the command did not finish */
#define XPC_ERR_CARD       (-5)   /* the card reported an error (see xpc_last_error) */
#define XPC_ERR_UNSUPPORTED (-6)  /* this board or firmware does not have the feature */
#define XPC_ERR_ARG        (-7)   /* bad argument */
#define XPC_ERR_NO_EMS     (-8)   /* no expanded memory manager (INT 67h) */
#define XPC_ERR_EMS        (-9)   /* the memory manager returned an error (see xpc_last_error) */

const char *xpc_error_text(int result);
/* The raw card status or EMS status byte behind the last XPC_ERR_CARD or XPC_ERR_EMS. */
unsigned char xpc_last_error(void);

/* ---- detection ----------------------------------------------------------------------------------------- */

#define XPC_DEV_PSRAM 0x01   /* 8 MB PSRAM present (needed for EMS) */
#define XPC_DEV_SD    0x02   /* microSD card ready */
#define XPC_DEV_USB   0x04   /* USB host enabled */
#define XPC_DEV_WIFI  0x08   /* Wi-Fi available */

typedef struct {
    unsigned char present;       /* 1 when a PicoMEM answered */
    unsigned char has_bios;      /* 1 when the card BIOS answered; 0: only the port interface was found */
    unsigned char irq;           /* hardware IRQ of the card (BIOS only) */
    unsigned char devices;       /* XPC_DEV_* (BIOS only) */
    unsigned char board_id;      /* PicoMEM board type (BIOS only, newer firmware) */
    unsigned char pico_id;       /* Pico / chip type */
    unsigned short firmware;     /* firmware revision */
    unsigned short port;         /* base I/O port, normally 0x2A0 */
    unsigned short bios_segment; /* segment of the card BIOS; shared memory is at offset 0x4000 */
    unsigned short param_offset; /* offset of the command parameter block in the BIOS segment, 0 if unknown */
} xpc_card_info;

/* Look for the card. Returns XPC_OK or XPC_ERR_NO_CARD. Safe to call again (it rescans). */
int xpc_init(void);
const xpc_card_info *xpc_card(void);

/* ---- the programmable command interface --------------------------------------------------------------- */

/* Card commands (the numbers come from the firmware). Sound commands are deliberately not listed. */
#define XPC_CMD_RESET          0x00
#define XPC_CMD_GET_MEM_TYPE   0x05
#define XPC_CMD_USB_ENABLE     0x50
#define XPC_CMD_USB_DISABLE    0x51
#define XPC_CMD_MOUSE_ENABLE   0x52
#define XPC_CMD_MOUSE_DISABLE  0x53
#define XPC_CMD_JOY_ONOFF      0x54
#define XPC_CMD_KEYB_ONOFF     0x55
#define XPC_CMD_WIFI_INFOS     0x60
#define XPC_CMD_USB_STATUS     0x61
#define XPC_CMD_DISK_STATUS    0x62
#define XPC_CMD_FDD_GETLIST    0x83
#define XPC_CMD_FDD_MOUNT      0x85
#define XPC_CMD_IMAGE_SELECT   0x87
#define XPC_CMD_RTC_GET        0xA0
#define XPC_CMD_RTC_SET        0xA1

/* Raw access for commands this library has no wrapper for. arg is written to the two data ports before the
 * command; result (may be NULL) receives them after it. Commands that write to the card's configuration or
 * microSD card can change the card for every program: know what a command does before you send it. */
int xpc_command(unsigned char command, unsigned short arg, unsigned short *result);
/* The status port: 0 ready, 1 busy, 2 error, 3 unknown command; 0xFF when nothing answers. */
unsigned char xpc_status(void);
/* Put a failed or stuck command state back to ready. */
int xpc_command_reset(void);
/* Read or write the BIOS shared memory (offset in the BIOS segment, 0x4000..0x7FFF). Needs the BIOS. */
int xpc_shared_read(unsigned short offset, void *destination, unsigned short length);
int xpc_shared_write(unsigned short offset, const void *source, unsigned short length);

/* ---- status, devices, network, clock ------------------------------------------------------------------ */

/* The card's own status lines, one per line, separated by '\n'. */
int xpc_usb_status(char *text, unsigned short size);
int xpc_disk_status(char *text, unsigned short size);

/* Turn the card's USB host devices on or off. Mouse movement then arrives through the INT 33h driver
 * (see dos_mouse.h), USB keyboard keys as ordinary keys and USB game pads on the gameport (xpc_joystick_read). */
int xpc_usb_enable(int on);
int xpc_mouse_enable(int on);
int xpc_keyboard_enable(int on);
int xpc_joystick_enable(int on);

typedef struct {
    unsigned char present;   /* 0 when no gameport answered */
    unsigned char buttons;   /* bit 0..3 = buttons 1..4 pressed */
    unsigned short x1, y1, x2, y2; /* axis timer counts; they grow to the right and down and depend on CPU speed */
} xpc_joystick;
/* Read the standard gameport (port 0x201): works with a PicoMEM game pad or a real joystick. */
int xpc_joystick_read(xpc_joystick *out);

typedef struct {
    unsigned char mac[6];
    char ssid[33];
    char status_text[32];
    short status;            /* 0 down, 1 joined, 2 no address yet, 3 up, negative: failed */
    long rssi;
} xpc_wifi_info;
/* Wi-Fi state of a Wi-Fi board. The card's network card is an NE2000: use it through a packet driver
 * (PM2000.COM or NE2000.COM) and your own TCP/IP library. The Wi-Fi password is never returned. */
int xpc_wifi(xpc_wifi_info *out);

typedef struct {
    unsigned short year;
    unsigned char month, day, weekday; /* weekday 0 = Sunday */
    unsigned char hour, minute, second;
} xpc_datetime;
/* The card's battery clock (boards that have one, otherwise XPC_ERR_CARD or XPC_ERR_UNSUPPORTED). */
int xpc_rtc_get(xpc_datetime *out);
int xpc_rtc_set(const xpc_datetime *value);

/* ---- memory map ----------------------------------------------------------------------------------------- */

#define XPC_MEM_NONE   0    /* the card does not emulate this block */
#define XPC_MEM_RAM    1    /* card SRAM (no wait states) */
#define XPC_MEM_DISK   2    /* BIOS shared memory */
#define XPC_MEM_BIOS   8    /* card BIOS */
#define XPC_MEM_PSRAM  16   /* card PSRAM: conventional or upper memory */
#define XPC_MEM_EMS    17   /* EMS page frame */
/* What the card puts at a segment (16 KB blocks): use it to see which upper memory the card provides. */
int xpc_memory_type(unsigned short segment, unsigned char *type);

/* ---- floppy images ------------------------------------------------------------------------------------- */

typedef struct {
    unsigned short size;   /* KB; 0xFFFE: a folder; 0xFExx: a physical drive */
    char name[14];
} xpc_image;
/* The floppy images in the card's FLOPPY folder. */
int xpc_floppy_list(xpc_image *images, int maximum, int *count);
/* Choose list entry index (0..count-1), or -1 to empty the drive, for drive 0 (A:) or 1 (B:), then mount.
 * Nothing is saved to the card's configuration. Only works for drives the card's BIOS handles. */
int xpc_floppy_select(int drive, int index);
int xpc_floppy_mount(void);

/* Write a progress code to port 0x80 (shown on the card's display, harmless on any PC). */
void xpc_post_code(unsigned char code);

/* ---- expanded memory (LIM EMS, INT 67h) ---------------------------------------------------------------- */

/* Works with any EMS driver: PicoMEM's PMEMM.EXE (up to 4 MB = 256 pages of 16 KB), another board's driver,
 * EMM386 or an emulator. On a PicoMEM load DEVICE=PMEMM.EXE /n in CONFIG.SYS and enable EMS in its setup. */
#define XPC_EMS_PAGE_SIZE 16384U

typedef struct {
    unsigned char version;        /* BCD: 0x40 = LIM 4.0 */
    unsigned short frame_segment; /* segment of the 64 KB page frame */
    unsigned short total_pages;   /* 16 KB pages */
    unsigned short free_pages;
    unsigned short card_port;     /* PicoMEM EMS registers, 0 when not a PicoMEM or EMS is off on the card */
    unsigned short card_segment;
} xpc_ems_info;

int xpc_ems_available(void);
int xpc_ems_get_info(xpc_ems_info *out);
/* Allocate and free pages; a handle must be freed before your program ends or the memory stays taken. */
int xpc_ems_alloc(unsigned short pages, unsigned short *handle);
int xpc_ems_resize(unsigned short handle, unsigned short pages);
int xpc_ems_free(unsigned short handle);
/* Show logical page of a handle in physical window 0..3; then xpc_ems_page returns its address. */
int xpc_ems_map(unsigned short handle, int physical, unsigned short logical);
void *xpc_ems_page(int physical);
/* Keep and restore the current mapping, around code that changes it. */
int xpc_ems_save(unsigned short handle);
int xpc_ems_restore(unsigned short handle);
/* Copy between conventional memory and a handle's memory (offset in bytes). Uses window 0 and restores the
 * mapping afterwards. A buffer may be anywhere except in the EMS page frame. */
int xpc_ems_write(unsigned short handle, unsigned long offset, const void *source, unsigned long length);
int xpc_ems_read(unsigned short handle, unsigned long offset, void *destination, unsigned long length);

#endif
