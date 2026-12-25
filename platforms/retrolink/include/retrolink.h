/*
 * RetroLink agent core: the target side of the serial debug and transfer protocol.
 *
 * Portable C89 so that cc65, Open Watcom, m68k GCC and host compilers can build it. The core knows
 * the protocol; everything that touches a machine (UART, memory, files, processes) is a callback in
 * rl_platform. A callback that is NULL is simply not advertised to the host.
 *
 * Wire format and message list: docs/retrolink-plan.md and docs/serial-agent-protocol.md.
 */
#ifndef RETROLINK_H
#define RETROLINK_H

/* Largest frame payload the agent accepts. Small machines may lower it (minimum 64). */
#ifndef RL_MAX_PAYLOAD
#define RL_MAX_PAYLOAD 1024
#endif

#define RL_HEADER_SIZE 26
#define RL_CRC_SIZE 2
#define RL_FRAME_SIZE (RL_HEADER_SIZE + RL_MAX_PAYLOAD + RL_CRC_SIZE)
#define RL_PROTOCOL_VERSION 2
#define RL_NAME_SIZE 32
#define RL_CONSOLE_SIZE 64

/* Capability flags of HELLO_ACK. */
#define RL_CAP_PUT          0x0001UL
#define RL_CAP_RUN          0x0002UL
#define RL_CAP_STOP         0x0004UL
#define RL_CAP_LOG          0x0008UL
#define RL_CAP_MEM_READ     0x0010UL
#define RL_CAP_MEM_WRITE    0x0020UL
#define RL_CAP_REGS         0x0040UL
#define RL_CAP_BREAK        0x0080UL
#define RL_CAP_EXEC         0x0100UL
#define RL_CAP_CONSOLE      0x0200UL
#define RL_CAP_CHUNKED_PUT  0x0400UL

/* Result codes. */
#define RL_OK            0
#define RL_INVALID       1
#define RL_UNSUPPORTED   2
#define RL_FAILED        3
#define RL_NO_SPACE      4
#define RL_BUSY          5
#define RL_BAD_CRC       6
#define RL_NOT_FOUND     7

/* EXEC_RESULT codes. */
#define RL_EXEC_RETURNED   0
#define RL_EXEC_BREAKPOINT 1
#define RL_EXEC_FAILED     2

typedef struct rl_register {
    const char *name;      /* for example "A" or "PC" */
    unsigned long value;
} rl_register;

typedef struct rl_platform {
    void *user;

    /* Required: send bytes to the host. */
    void (*write)(void *user, const unsigned char *data, unsigned int length);

    /* Memory access. Return RL_OK or a result code. */
    unsigned char (*mem_read)(void *user, unsigned long address, unsigned char *out, unsigned int length);
    unsigned char (*mem_write)(void *user, unsigned long address, const unsigned char *data, unsigned int length);

    /* Call code at an address. Returns an RL_EXEC_ value and the address where execution stopped. */
    unsigned char (*exec)(void *user, unsigned long address, unsigned long *stop_address);
    /* Continue after a breakpoint; same results as exec. */
    unsigned char (*resume)(void *user, unsigned long *stop_address);
    unsigned char (*break_set)(void *user, unsigned long address);
    unsigned char (*break_clear)(void *user, unsigned long address);
    /* Registers of the last stop. Returns their number (at most capacity). */
    unsigned char (*registers)(void *user, rl_register *out, unsigned char capacity);

    /* File installation: begin, then writes in order, then commit or abort. */
    unsigned char (*file_begin)(void *user, const char *name, unsigned long length);
    unsigned char (*file_write)(void *user, const unsigned char *data, unsigned int length);
    unsigned char (*file_commit)(void *user);
    void (*file_abort)(void *user);

    /* Start the installed file, or ask it to stop. */
    unsigned char (*run)(void *user, const char *name);
    unsigned char (*stop)(void *user);
} rl_platform;

typedef struct rl_agent {
    const rl_platform *platform;
    const char *name;                      /* machine name shown by the host, at most 31 characters */
    unsigned short machine;                /* machine type code */
    unsigned long free_bytes;              /* reported in HELLO_ACK */
    unsigned long baud_flags;              /* reported in HELLO_ACK */
    unsigned long extra_capabilities;      /* for example RL_CAP_CONSOLE when the program reads input */

    unsigned char version;                 /* negotiated; 0 = no session */
    unsigned char session[16];

    unsigned char rx[RL_FRAME_SIZE];
    unsigned int rx_length;
    unsigned char tx[RL_FRAME_SIZE];

    unsigned long log_sequence;

    unsigned char build_id[16];
    char file_name[RL_NAME_SIZE];
    unsigned long file_length;
    unsigned long file_received;
    unsigned long file_crc_expected;
    unsigned long file_crc;
    unsigned char file_state;              /* 0 idle, 1 receiving, 2 finished */
    unsigned char file_result;
    unsigned char installed;

    char console[RL_CONSOLE_SIZE];
    unsigned char console_head;
    unsigned char console_tail;
} rl_agent;

/* Prepare an agent. platform and name must stay valid while the agent is used. */
void rl_agent_init(rl_agent *agent, const rl_platform *platform, const char *name, unsigned short machine);

/* Give the agent one byte received from the host. Replies are sent from inside this call. */
void rl_agent_feed(rl_agent *agent, unsigned char value);

/* Send a log or console line to the host (printable ASCII and tab; others become '?').
   Returns RL_OK, or RL_FAILED when no host is connected. */
unsigned char rl_agent_log(rl_agent *agent, unsigned char severity, const char *text);

/* Take one byte of console input sent by the host. Returns 0 when there is none. */
unsigned char rl_agent_console_read(rl_agent *agent, char *out);

/* The protocol's checksums, usable on their own. */
unsigned short rl_crc16(const unsigned char *data, unsigned int length);
unsigned long rl_crc32_update(unsigned long crc, const unsigned char *data, unsigned int length);

#endif
