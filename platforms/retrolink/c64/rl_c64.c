/*
 * RetroLink agent for the Commodore 64 with an ACIA 6551 cartridge (SwiftLink/Turbo232 style) at
 * $DE00. Built with cc65:  cl65 -t c64 -O -I ../include -DRL_MAX_PAYLOAD=256 rl_c64.c ../src/retrolink.c rl_c64_asm.s
 *
 * The agent loads at $0801 and stays in control. Put code elsewhere (for example $4000 or $C000)
 * with MEM_WRITE and start it with EXEC; it must end with RTS and must not use zero page $02-$1F.
 * Reception is interrupt driven: the cartridge must be set to raise NMI (the SwiftLink default).
 * NOT tested on real hardware.
 */
#include <conio.h>
#include <cbm.h>
#include <string.h>
#include <ascii_charmap.h>
#include "retrolink.h"

#define ACIA_DATA    (*(volatile unsigned char *)0xDE00)
#define ACIA_STATUS  (*(volatile unsigned char *)0xDE01)
#define ACIA_COMMAND (*(volatile unsigned char *)0xDE02)
#define ACIA_CONTROL (*(volatile unsigned char *)0xDE03)

/* 8N1 from the internal baud generator: 0x18 = 1200, 0x1A = 2400 (the 6551 table, plain ACIA). */
#define ACIA_SETTING 0x1A

#define BREAKPOINTS 4

/* rl_c64_asm.s */
void brk_install(void);
void nmi_install(void);
unsigned char uart_get(void);
extern unsigned char uart_byte;
unsigned char __fastcall__ rl_call(unsigned address);
unsigned char rl_resume_stopped(void);
extern unsigned char brk_a, brk_x, brk_y, brk_p, brk_sp;
extern unsigned brk_pc;      /* address of the BRK instruction plus 2 */
extern unsigned resume_pc;

/* Set by the linker: the agent must not be overwritten. */
extern char _BSS_RUN__[], _BSS_SIZE__[];

static rl_agent agent;
static unsigned bp_address[BREAKPOINTS];
static unsigned char bp_original[BREAKPOINTS];
static unsigned char bp_used[BREAKPOINTS];
static unsigned char stopped;
static unsigned stop_address;

static void uart_write(void *user, const unsigned char *data, unsigned int length)
{
    unsigned int index;

    (void)user;
    for (index = 0; index < length; ++index) {
        while ((ACIA_STATUS & 0x10) == 0) {
        }
        ACIA_DATA = data[index];
    }
}

/* Zero page port, the agent itself and its C stack stay untouched. */
static unsigned char protected_range(unsigned long address, unsigned int length)
{
    unsigned long end = address + length;
    unsigned long agent_end = (unsigned long)(unsigned)_BSS_RUN__ + (unsigned)_BSS_SIZE__;

    if (address < 0x0020UL) return 1;
    if (address < agent_end && end > 0x0801UL) return 1;
    if (address < 0xD000UL && end > 0xC800UL) return 1;
    return 0;
}

static unsigned char c64_mem_read(void *user, unsigned long address, unsigned char *out, unsigned int length)
{
    (void)user;
    if (address > 0xFFFFUL || address + length > 0x10000UL) return RL_INVALID;
    memcpy(out, (const void *)(unsigned)address, length);
    return RL_OK;
}

static unsigned char c64_mem_write(void *user, unsigned long address, const unsigned char *data, unsigned int length)
{
    (void)user;
    if (address > 0xFFFFUL || address + length > 0x10000UL || protected_range(address, length)) return RL_INVALID;
    memcpy((void *)(unsigned)address, data, length);
    return RL_OK;
}

static unsigned char find_breakpoint(unsigned address)
{
    unsigned char index;

    for (index = 0; index < BREAKPOINTS; ++index) {
        if (bp_used[index] && bp_address[index] == address) return index;
    }
    return BREAKPOINTS;
}

static unsigned char c64_break_set(void *user, unsigned long address)
{
    volatile unsigned char *code;
    unsigned char index;

    (void)user;
    if (address > 0xFFFFUL || protected_range(address, 1)) return RL_INVALID;
    if (find_breakpoint((unsigned)address) < BREAKPOINTS) return RL_OK;
    for (index = 0; index < BREAKPOINTS; ++index) {
        if (!bp_used[index]) {
            code = (volatile unsigned char *)(unsigned)address;
            bp_original[index] = *code;
            *code = 0x00; /* BRK */
            if (*code != 0x00) return RL_FAILED; /* ROM */
            bp_address[index] = (unsigned)address;
            bp_used[index] = 1;
            return RL_OK;
        }
    }
    return RL_NO_SPACE;
}

static unsigned char c64_break_clear(void *user, unsigned long address)
{
    unsigned char index = find_breakpoint((unsigned)address);

    (void)user;
    if (index == BREAKPOINTS) return RL_NOT_FOUND;
    *(unsigned char *)bp_address[index] = bp_original[index];
    bp_used[index] = 0;
    return RL_OK;
}

/* Breakpoints are one shot: the original byte comes back when one is hit. */
static unsigned char finish(unsigned char broke, unsigned long *stop)
{
    unsigned char index;

    stopped = broke;
    if (!broke) {
        *stop = 0;
        return RL_EXEC_RETURNED;
    }
    stop_address = brk_pc - 2;
    index = find_breakpoint(stop_address);
    if (index < BREAKPOINTS) {
        c64_break_clear(0, stop_address);
        resume_pc = stop_address;
    } else {
        resume_pc = brk_pc; /* a BRK of the program itself */
    }
    *stop = stop_address;
    return RL_EXEC_BREAKPOINT;
}

static unsigned char c64_exec(void *user, unsigned long address, unsigned long *stop)
{
    (void)user;
    if (address > 0xFFFFUL) return RL_EXEC_FAILED;
    return finish(rl_call((unsigned)address), stop);
}

static unsigned char c64_resume(void *user, unsigned long *stop)
{
    (void)user;
    if (!stopped) return RL_EXEC_FAILED;
    return finish(rl_resume_stopped(), stop);
}

static unsigned char c64_registers(void *user, rl_register *out, unsigned char capacity)
{
    (void)user;
    if (!stopped || capacity < 6) return 0;
    out[0].name = "PC"; out[0].value = stop_address;
    out[1].name = "A";  out[1].value = brk_a;
    out[2].name = "X";  out[2].value = brk_x;
    out[3].name = "Y";  out[3].value = brk_y;
    out[4].name = "P";  out[4].value = brk_p;
    out[5].name = "SP"; out[5].value = brk_sp;
    return 6;
}

/* Files go to device 8 as PRG files. */
static unsigned char drive_status(void)
{
    char status[4];
    int count;

    if (cbm_open(15, 8, 15, "") != 0) return RL_FAILED;
    count = cbm_read(15, status, 2);
    cbm_close(15);
    return (count == 2 && status[0] == '0') ? RL_OK : RL_FAILED;
}

static unsigned char c64_file_begin(void *user, const char *name, unsigned long length)
{
    static char command[RL_NAME_SIZE + 8];
    unsigned char index;
    unsigned char size = (unsigned char)strlen(name);

    (void)user;
    (void)length;
    if (size > 16) return RL_INVALID;
    command[0] = 'S'; command[1] = '0'; command[2] = ':';
    for (index = 0; index < size; ++index) {
        char c = name[index];
        command[3 + index] = (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;
    }
    command[3 + size] = '\0';
    if (cbm_open(15, 8, 15, command) != 0) return RL_FAILED; /* scratch an older copy */
    cbm_close(15);
    command[0] = '0';
    command[1] = ':';
    memmove(command + 2, command + 3, size);
    strcpy(command + 2 + size, ",P,W");
    if (cbm_open(2, 8, 2, command) != 0) return RL_FAILED;
    if (drive_status() != RL_OK) {
        cbm_close(2);
        return RL_FAILED;
    }
    return RL_OK;
}

static unsigned char c64_file_write(void *user, const unsigned char *data, unsigned int length)
{
    (void)user;
    return cbm_write(2, data, length) == (int)length ? RL_OK : RL_FAILED;
}

static unsigned char c64_file_commit(void *user)
{
    (void)user;
    cbm_close(2);
    return drive_status();
}

static void c64_file_abort(void *user)
{
    (void)user;
    cbm_close(2);
}

static const rl_platform platform = {
    0, uart_write, c64_mem_read, c64_mem_write, c64_exec, c64_resume,
    c64_break_set, c64_break_clear, c64_registers,
    c64_file_begin, c64_file_write, c64_file_commit, c64_file_abort,
    0, 0 /* no run or stop: the agent owns the machine */
};

int main(void)
{
    unsigned char version = 0;
    char line[24];
    unsigned char length;
    char value;

    clrscr();
    cputs("RETROLINK AGENT  2400 8N1  ACIA $DE00\r\n");
    brk_install();
    rl_agent_init(&agent, &platform, "Commodore 64", 0x6502);
    agent.extra_capabilities = RL_CAP_CONSOLE;
    agent.baud_flags = 0x100UL; /* 2400 */

    ACIA_STATUS = 0;          /* programmed reset */
    ACIA_CONTROL = ACIA_SETTING;
    nmi_install();
    ACIA_COMMAND = 0x09;      /* DTR on, interrupt on receive */

    for (;;) {
        if (uart_get()) {
            rl_agent_feed(&agent, uart_byte);
            continue;
        }
        if (agent.version != version) {
            version = agent.version;
            cputs(version ? "HOST CONNECTED\r\n" : "HOST GONE\r\n");
            if (version) rl_agent_log(&agent, 1, "C64 agent ready");
        }
        length = 0;
        while (length < sizeof(line) - 7 && rl_agent_console_read(&agent, &value)) {
            if (length == 0) {
                memcpy(line, "echo: ", 6);
                length = 6;
            }
            line[length++] = value;
        }
        if (length != 0) {
            line[length] = '\0';
            rl_agent_log(&agent, 1, line);
        }
    }
}
