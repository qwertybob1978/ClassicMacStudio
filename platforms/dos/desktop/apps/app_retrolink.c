/*
 * RetroLink: the target side of the IDE's serial link (platforms/retrolink) in a window. Choose the port and speed and
 * press Start; the IDE can then send files into the folder the desktop was started from, read and write memory, and
 * exchange console lines. Unlike the full-screen RLAGENT.EXE it cannot run what it received: DOS has one screen.
 *
 * Received bytes are collected by interrupt; the program answers from its own task. DOS calls are made with the
 * scheduler suspended.
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <stdio.h>
#include <string.h>
#include "FreeRTOS.h"
#include "task.h"
#include "../dwm_internal.h"
#include "../dwm_icon.h"
#include "retrolink.h"

#define RING_SIZE 2048
#define LOG_LINES 7
#define WIDTH 328
#define HEIGHT (40 + LOG_LINES * 10 + 4)

enum { CMD_PORT = 1, CMD_SPEED, CMD_START };

static DwmWindow *window;
static unsigned int uart_base;
static unsigned char uart_irq, old_mask, old_ier, old_mcr, old_lcr;
static void (__interrupt __far *old_vector)(void);
static volatile unsigned char ring[RING_SIZE];
static volatile unsigned int ring_head;
static unsigned int ring_tail;
static rl_agent agent;
static int running, port = 1;
static unsigned speed_index;
static int file = -1;
static unsigned long received;
static char final_name[13];
static const char temporary_name[] = "RETROLNK.$$$";
static char lines[LOG_LINES][44];
static void *log_label[LOG_LINES], *status_label, *port_button, *speed_button, *start_icon;

static const unsigned long speeds[] = { 9600UL, 19200UL, 38400UL, 57600UL, 115200UL };
static const unsigned long speed_flags[] = { 1, 2, 4, 8, 0 };

#define DOS_BEGIN vTaskSuspendAll()
#define DOS_END (void)xTaskResumeAll()

static void __interrupt __far serial_interrupt(void)
{
    while (inp(uart_base + 5) & 0x01) {
        unsigned char value = (unsigned char)inp(uart_base);
        unsigned int next = (ring_head + 1) % RING_SIZE;
        if (next != ring_tail) {
            ring[ring_head] = value;
            ring_head = next;
        }
    }
    outp(0x20, 0x20);
}

/* 0: the computer has no such port (the BIOS lists the ports it found at 0040:0000). */
static int uart_open(int number, unsigned long baud)
{
    unsigned int divisor = (unsigned int)(115200UL / baud);
    uart_base = *(unsigned int __far *)MK_FP(0x40, (number - 1) * 2);
    if (uart_base == 0) return 0;
    uart_irq = (unsigned char)(number == 1 ? 4 : 3);
    ring_head = ring_tail = 0;

    _disable();
    old_vector = _dos_getvect(8 + uart_irq);
    old_mask = (unsigned char)inp(0x21);
    old_ier = (unsigned char)inp(uart_base + 1);
    old_lcr = (unsigned char)inp(uart_base + 3);
    old_mcr = (unsigned char)inp(uart_base + 4);
    outp(uart_base + 1, 0);
    outp(uart_base + 3, 0x80);
    outp(uart_base, divisor & 0xFF);
    outp(uart_base + 1, divisor >> 8);
    outp(uart_base + 3, 0x03);                  /* 8N1 */
    outp(uart_base + 2, 0x07);                  /* the FIFO of a 16550 */
    outp(uart_base + 4, 0x0B);                  /* DTR, RTS, OUT2 (lets the interrupt through) */
    _dos_setvect(8 + uart_irq, serial_interrupt);
    outp(0x21, old_mask & ~(1 << uart_irq));
    (void)inp(uart_base);
    outp(uart_base + 1, 0x01);
    _enable();
    return 1;
}

static void uart_close(void)
{
    _disable();
    outp(uart_base + 1, 0);
    outp(0x21, (inp(0x21) & ~(1 << uart_irq)) | (old_mask & (1 << uart_irq)));
    _dos_setvect(8 + uart_irq, old_vector);
    outp(uart_base + 3, old_lcr);
    outp(uart_base + 4, old_mcr);
    outp(uart_base + 1, old_ier);
    _enable();
}

/* ---- the agent's callbacks ---------------------------------------------------------------------------------- */

static void note(const char *text)
{
    int i;
    for (i = 0; i + 1 < LOG_LINES; ++i) strcpy(lines[i], lines[i + 1]);
    strncpy(lines[LOG_LINES - 1], text, sizeof lines[0] - 1);
    lines[LOG_LINES - 1][sizeof lines[0] - 1] = 0;
    dwm_lock();
    for (i = 0; i < LOG_LINES; ++i) dwm_set_text(log_label[i], lines[i]);
    dwm_unlock();
}

static void link_write(void *user, const unsigned char *data, unsigned int length)
{
    unsigned int index;
    unsigned long patience;
    (void)user;
    for (index = 0; index < length; index++) {
        for (patience = 200000UL; !(inp(uart_base + 5) & 0x20); --patience)
            if (patience == 0) return;          /* a port that never becomes ready must not hang the desktop */
        outp(uart_base, data[index]);
    }
}

static void __far *far_pointer(unsigned long address)
{
    return MK_FP((unsigned int)(address >> 4), (unsigned int)(address & 0x0F));
}

static unsigned char mem_read(void *user, unsigned long address, unsigned char *out, unsigned int length)
{
    (void)user;
    if (address >= 0x100000UL || length > 0x100000UL - address) return RL_INVALID;
    _fmemcpy(out, far_pointer(address), length);
    return RL_OK;
}

static unsigned char mem_write(void *user, unsigned long address, const unsigned char *data, unsigned int length)
{
    (void)user;
    if (address >= 0x100000UL || length > 0x100000UL - address) return RL_INVALID;
    _fmemcpy(far_pointer(address), data, length);
    return RL_OK;
}

static unsigned char file_begin(void *user, const char *name, unsigned long length)
{
    const char *dot = strchr(name, '.');
    size_t base = dot ? (size_t)(dot - name) : strlen(name);
    unsigned error;
    char text[48];
    (void)user;
    /* 8.3 names in this folder only. */
    if (base == 0 || base > 8 || (dot && (strlen(dot + 1) > 3 || strchr(dot + 1, '.'))) || strchr(name, '\\') ||
        strchr(name, '/') || strchr(name, ':'))
        return RL_INVALID;
    strcpy(final_name, name);
    DOS_BEGIN;
    error = _dos_creat(temporary_name, _A_NORMAL, &file);
    DOS_END;
    if (error) { file = -1; return RL_FAILED; }
    received = 0;
    sprintf(text, "Receiving %s, %lu bytes", name, length);
    note(text);
    return RL_OK;
}

static unsigned char file_write(void *user, const unsigned char *data, unsigned int length)
{
    unsigned written = 0, error;
    (void)user;
    DOS_BEGIN;
    error = _dos_write(file, data, length, &written);
    DOS_END;
    if (error || written != length) return RL_NO_SPACE;
    received += length;
    return RL_OK;
}

static unsigned char file_commit(void *user)
{
    char text[48];
    int ok;
    (void)user;
    DOS_BEGIN;
    ok = _dos_close(file) == 0;
    if (ok) {
        (void)remove(final_name);
        ok = rename(temporary_name, final_name) == 0;
    }
    DOS_END;
    file = -1;
    sprintf(text, ok ? "Saved %s (%lu bytes)" : "Could not save %s", final_name, received);
    note(text);
    return ok ? RL_OK : RL_FAILED;
}

static void file_abort(void *user)
{
    (void)user;
    if (file < 0) return;
    DOS_BEGIN;
    _dos_close(file);
    (void)remove(temporary_name);
    DOS_END;
    file = -1;
}

static const rl_platform platform = {
    0, link_write, mem_read, mem_write,
    0, 0, 0, 0, 0,                                  /* no exec, resume, breakpoints or registers */
    file_begin, file_write, file_commit, file_abort,
    0, 0                                            /* no run, no stop */
};

/* ---- the window --------------------------------------------------------------------------------------------- */

static void show(void)
{
    char text[64];
    dwm_lock();
    sprintf(text, "COM%d", port);
    dwm_set_text(lv_obj_get_child((lv_obj_t *)port_button, 0), text);
    sprintf(text, "%lu", speeds[speed_index]);
    dwm_set_text(lv_obj_get_child((lv_obj_t *)speed_button, 0), text);
    dwm_icon_change((lv_obj_t *)start_icon, running ? DWM_ICON_STOP : DWM_ICON_PLAY);
    dwm_set_text(status_label, !running ? "Stopped. Press the arrow to listen."
                               : agent.version ? "Connected to the IDE" : "Listening: connect from the IDE");
    dwm_unlock();
}

static void stop(void)
{
    if (!running) return;
    file_abort(0);
    uart_close();
    running = 0;
}

static void start(void)
{
    char text[48];
    rl_agent_init(&agent, &platform, "MS-DOS Panels", 0x8088);
    agent.extra_capabilities = RL_CAP_CONSOLE;
    agent.baud_flags = speed_flags[speed_index];
    if (!uart_open(port, speeds[speed_index])) {
        sprintf(text, "This computer has no COM%d", port);
        note(text);
        return;
    }
    running = 1;
    sprintf(text, "COM%d at %lu, 8N1", port, speeds[speed_index]);
    note(text);
}

/* Feeds what has arrived to the agent and shows what the IDE typed. */
static void serve(void)
{
    static unsigned char version;
    char line[44], value;
    unsigned int length = 0, budget = RING_SIZE;

    while (ring_tail != ring_head && budget--) {
        unsigned char byte = ring[ring_tail];
        ring_tail = (ring_tail + 1) % RING_SIZE;
        rl_agent_feed(&agent, byte);
    }
    if (agent.version != version) {
        version = agent.version;
        note(version ? "Host connected" : "Host disconnected");
        if (version) (void)rl_agent_log(&agent, 1, "DOS agent ready");
        show();
    }
    while (length < sizeof line - 1 && rl_agent_console_read(&agent, &value)) line[length++] = value;
    if (length) {
        line[length] = 0;
        note(line);
        (void)rl_agent_log(&agent, 1, line);
    }
}

void app_retrolink(void)
{
    DwmEvent event;
    lv_obj_t *button;
    int i;

    window = dwm_open("RetroLink", WIDTH, HEIGHT);
    if (window == NULL) return;
    running = 0;
    file = -1;
    memset(lines, 0, sizeof lines);
    dwm_lock();
    button = (lv_obj_t *)dwm_icon_button(window, 4, 2, 24, 19, DWM_ICON_PLAY, CMD_START);
    start_icon = lv_obj_get_child(button, 1);                   /* child 0 is the button's empty label */
    port_button = dwm_button(window, 36, 4, 48, 15, "COM1", CMD_PORT);
    speed_button = dwm_button(window, 90, 4, 64, 15, "115200", CMD_SPEED);
    status_label = dwm_label(window, 6, 26, "");
    for (i = 0; i < LOG_LINES; ++i) log_label[i] = dwm_label(window, 6, 40 + i * 10, "");
    dwm_unlock();
    show();

    for (;;) {
        (void)dwm_wait(window, &event, running ? 30 : -1);
        if (event.type == DWM_EV_CLOSE) break;
        if (event.type == DWM_EV_COMMAND || event.type == DWM_EV_KEY) {
            int what = event.type == DWM_EV_COMMAND ? event.code
                       : event.code == 13 ? CMD_START : event.code == 'p' ? CMD_PORT : event.code == 's' ? CMD_SPEED : 0;
            if (what == CMD_START) {
                if (running) { stop(); note("Stopped"); }
                else start();
            } else if ((what == CMD_PORT || what == CMD_SPEED) && !running) {
                if (what == CMD_PORT) port = 3 - port;
                else speed_index = (speed_index + 1) % (sizeof speeds / sizeof speeds[0]);
            } else if (what) {
                note("Stop first to change the port or speed");
            }
            if (what) show();
        }
        if (running) serve();
    }
    stop();
}
