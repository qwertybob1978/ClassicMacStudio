/*
 * RetroLink agent for MS-DOS PCs with an 8250/16550 serial port. Real mode, Open Watcom:
 *   wcl -bt=dos -ms -0 -os -wx -i=..\include -dRL_MAX_PAYLOAD=1024 rl_dos.c ..\src\retrolink.c -fe=RLAGENT.EXE
 *
 * Usage: RLAGENT [COM1|COM2] [9600|19200|38400|57600|115200]      default COM1 9600, 8N1. Esc quits.
 *
 * Offers file transfer into the current directory, run, memory read and write, log and console.
 * While a program started with RUN runs, the agent does not answer. NOT tested on real hardware.
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <process.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "retrolink.h"

#define RING_SIZE 2048

static unsigned int uart_base = 0x3F8;
static unsigned char uart_irq = 4;
static unsigned char old_mask, old_ier, old_mcr, old_lcr;
static void (__interrupt __far *old_vector)(void);
static volatile unsigned char ring[RING_SIZE];
static volatile unsigned int ring_head;
static unsigned int ring_tail;
static rl_agent agent;
static FILE *file;
static const char temporary_name[] = "RETROLNK.$$$";
static char final_name[13];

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

static void uart_open(unsigned long baud)
{
    unsigned int divisor = (unsigned int)(115200UL / baud);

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
    outp(uart_base + 3, 0x03);             /* 8N1 */
    outp(uart_base + 2, 0x07);             /* FIFO on a 16550 */
    outp(uart_base + 4, 0x0B);             /* DTR, RTS, OUT2 (gates the IRQ) */
    _dos_setvect(8 + uart_irq, serial_interrupt);
    outp(0x21, old_mask & ~(1 << uart_irq));
    outp(uart_base + 1, 0x01);             /* receive interrupt */
    _enable();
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

static void dos_write(void *user, const unsigned char *data, unsigned int length)
{
    unsigned int index;

    (void)user;
    for (index = 0; index < length; index++) {
        while (!(inp(uart_base + 5) & 0x20)) {
        }
        outp(uart_base, data[index]);
    }
}

/* Addresses are 20 bit linear real-mode addresses. */
static void __far *far_pointer(unsigned long address)
{
    return MK_FP((unsigned int)(address >> 4), (unsigned int)(address & 0x0F));
}

static unsigned char dos_mem_read(void *user, unsigned long address, unsigned char *out, unsigned int length)
{
    (void)user;
    if (address >= 0x100000UL || length > 0x100000UL - address) return RL_INVALID;
    _fmemcpy(out, far_pointer(address), length);
    return RL_OK;
}

static unsigned char dos_mem_write(void *user, unsigned long address, const unsigned char *data, unsigned int length)
{
    (void)user;
    if (address >= 0x100000UL || length > 0x100000UL - address) return RL_INVALID;
    _fmemcpy(far_pointer(address), data, length);
    return RL_OK;
}

static unsigned char dos_file_begin(void *user, const char *name, unsigned long length)
{
    const char *dot = strchr(name, '.');
    size_t base = dot ? (size_t)(dot - name) : strlen(name);

    (void)user;
    (void)length;
    /* 8.3 names only, so that DOS cannot silently cut two names to the same file. */
    if (base == 0 || base > 8 || (dot && (strlen(dot + 1) > 3 || strchr(dot + 1, '.')))) return RL_INVALID;
    strcpy(final_name, name);
    file = fopen(temporary_name, "wb");
    return file ? RL_OK : RL_FAILED;
}

static unsigned char dos_file_write(void *user, const unsigned char *data, unsigned int length)
{
    (void)user;
    return fwrite(data, 1, length, file) == length ? RL_OK : RL_NO_SPACE;
}

static unsigned char dos_file_commit(void *user)
{
    (void)user;
    if (fclose(file) != 0) {
        file = NULL;
        return RL_NO_SPACE;
    }
    file = NULL;
    remove(final_name);
    return rename(temporary_name, final_name) == 0 ? RL_OK : RL_FAILED;
}

static void dos_file_abort(void *user)
{
    (void)user;
    if (file) fclose(file);
    file = NULL;
    remove(temporary_name);
}

static unsigned char dos_run(void *user, const char *name)
{
    char path[16];
    int result;

    (void)user;
    strcpy(path, ".\\");
    strcat(path, name);
    printf("Running %s\n", name);
    /* The child may use the port itself: stop our interrupts while it runs. */
    outp(uart_base + 1, 0);
    result = (int)spawnl(P_WAIT, path, name, NULL);
    outp(uart_base + 4, 0x0B);
    outp(uart_base + 1, 0x01);
    return result < 0 ? RL_FAILED : RL_OK;
}

static const rl_platform platform = {
    0, dos_write, dos_mem_read, dos_mem_write,
    0, 0, 0, 0, 0, /* no exec, resume, breakpoints or registers yet */
    dos_file_begin, dos_file_write, dos_file_commit, dos_file_abort,
    dos_run, 0
};

int main(int argc, char **argv)
{
    unsigned long baud = 9600;
    unsigned long baud_flags = 1; /* bit 0 = 9600 */
    unsigned char version = 0;
    char line[72];
    int index;

    for (index = 1; index < argc; index++) {
        if (stricmp(argv[index], "COM1") == 0) {
            uart_base = 0x3F8;
            uart_irq = 4;
        } else if (stricmp(argv[index], "COM2") == 0) {
            uart_base = 0x2F8;
            uart_irq = 3;
        } else {
            baud = strtoul(argv[index], NULL, 10);
            if (baud == 19200UL) baud_flags = 2;
            else if (baud == 38400UL) baud_flags = 4;
            else if (baud == 57600UL) baud_flags = 8;
            else if (baud != 9600UL && baud != 115200UL) {
                puts("Usage: RLAGENT [COM1|COM2] [9600|19200|38400|57600|115200]");
                return 2;
            }
        }
    }
    rl_agent_init(&agent, &platform, "MS-DOS PC", 0x8088);
    agent.extra_capabilities = RL_CAP_CONSOLE;
    agent.baud_flags = baud_flags;
    uart_open(baud);
    printf("RetroLink agent: COM%d %lu 8N1. Esc quits.\n", uart_base == 0x3F8 ? 1 : 2, baud);

    for (;;) {
        char value;
        unsigned int length = 0;

        while (ring_tail != ring_head) {
            unsigned char byte = ring[ring_tail];

            ring_tail = (ring_tail + 1) % RING_SIZE;
            rl_agent_feed(&agent, byte);
        }
        if (agent.version != version) {
            version = agent.version;
            puts(version ? "Host connected." : "Host disconnected.");
            if (version) rl_agent_log(&agent, 1, "DOS agent ready");
        }
        while (length < sizeof(line) - 7 && rl_agent_console_read(&agent, &value)) {
            if (length == 0) {
                memcpy(line, "echo: ", 6);
                length = 6;
            }
            line[length++] = value;
        }
        if (length != 0) {
            line[length] = '\0';
            puts(line + 6);
            rl_agent_log(&agent, 1, line);
        }
        if (kbhit() && getch() == 27) break;
    }
    dos_file_abort(0);
    uart_close();
    return 0;
}
