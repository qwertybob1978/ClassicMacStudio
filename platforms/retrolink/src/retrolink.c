/*
 * RetroLink agent core. See include/retrolink.h.
 * C89: declarations at the start of blocks, no 64-bit arithmetic, no heap.
 */
#include <string.h>
#ifdef __CC65__
#include <ascii_charmap.h> /* the protocol is ASCII; cc65 would otherwise translate literals to PETSCII */
#endif
#include "retrolink.h"

#define MSG_HELLO         0x01
#define MSG_HELLO_ACK     0x02
#define MSG_PUT_BEGIN     0x10
#define MSG_READY         0x11
#define MSG_PUT_COMPLETE  0x12
#define MSG_PUT_DATA      0x13
#define MSG_PUT_DATA_ACK  0x14
#define MSG_RUN           0x20
#define MSG_RUN_RESULT    0x21
#define MSG_DEBUG_RECORD  0x30
#define MSG_DEBUG_ACK     0x31
#define MSG_STOP          0x40
#define MSG_STOP_RESULT   0x41
#define MSG_MEM_READ      0x50
#define MSG_MEM_DATA      0x51
#define MSG_MEM_WRITE     0x52
#define MSG_MEM_ACK       0x53
#define MSG_REGS_READ     0x54
#define MSG_REGS          0x55
#define MSG_EXEC          0x56
#define MSG_EXEC_RESULT   0x57
#define MSG_BREAK_SET     0x58
#define MSG_BREAK_ACK     0x59
#define MSG_BREAK_CLEAR   0x5A
#define MSG_RESUME        0x5B
#define MSG_CONSOLE_INPUT 0x5C
#define MSG_CONSOLE_ACK   0x5D
#define MSG_DISCONNECT    0x7E
#define MSG_ERROR         0x7F

#define RL_MAX_REGISTERS 12

static unsigned int get16(const unsigned char *p)
{
    return (unsigned int)(((unsigned int)p[0] << 8) | p[1]);
}

static unsigned long get32(const unsigned char *p)
{
    return ((unsigned long)p[0] << 24) | ((unsigned long)p[1] << 16) |
           ((unsigned long)p[2] << 8) | (unsigned long)p[3];
}

static void put16(unsigned char *p, unsigned int value)
{
    p[0] = (unsigned char)(value >> 8);
    p[1] = (unsigned char)value;
}

static void put32(unsigned char *p, unsigned long value)
{
    p[0] = (unsigned char)(value >> 24);
    p[1] = (unsigned char)(value >> 16);
    p[2] = (unsigned char)(value >> 8);
    p[3] = (unsigned char)value;
}

/* CRC-16/CCITT-FALSE one byte at a time without a table or a bit loop: fast enough for a 1 MHz 6502. */
unsigned short rl_crc16(const unsigned char *data, unsigned int length)
{
    unsigned short crc = 0xFFFFU;
    unsigned int index;
    unsigned char x;

    for (index = 0; index < length; index++) {
        x = (unsigned char)((crc >> 8) ^ data[index]);
        x ^= (unsigned char)(x >> 4);
        crc = (unsigned short)((crc << 8) ^ ((unsigned short)x << 12) ^ ((unsigned short)x << 5) ^ x);
    }
    return crc;
}

/* Start with 0xFFFFFFFF and invert the final value (CRC-32/ISO-HDLC). */
unsigned long rl_crc32_update(unsigned long crc, const unsigned char *data, unsigned int length)
{
    unsigned int index;
    unsigned char bit;

    for (index = 0; index < length; index++) {
        crc ^= (unsigned long)data[index];
        for (bit = 0; bit < 8; bit++) {
            if (crc & 1UL) {
                crc = (crc >> 1) ^ 0xEDB88320UL;
            } else {
                crc >>= 1;
            }
        }
    }
    return crc;
}

/* The payload of the reply is written to agent->tx + RL_HEADER_SIZE before this call. */
static void send_frame(rl_agent *agent, unsigned char type, unsigned int length)
{
    unsigned char *tx = agent->tx;

    tx[0] = 'M';
    tx[1] = 'S';
    tx[2] = 'A';
    tx[3] = 'G';
    tx[4] = 1; /* framing version */
    tx[5] = type;
    tx[6] = 0;
    tx[7] = 0;
    memcpy(tx + 8, agent->session, 16);
    put16(tx + 24, length);
    put16(tx + RL_HEADER_SIZE + length, rl_crc16(tx, RL_HEADER_SIZE + length));
    agent->platform->write(agent->platform->user, tx, RL_HEADER_SIZE + length + RL_CRC_SIZE);
}

#define REPLY(agent) ((agent)->tx + RL_HEADER_SIZE)

static void send_result(rl_agent *agent, unsigned char type, unsigned char result)
{
    REPLY(agent)[0] = result;
    send_frame(agent, type, 1);
}

static void send_address_result(rl_agent *agent, unsigned char type, unsigned long address, unsigned char result)
{
    put32(REPLY(agent), address);
    REPLY(agent)[4] = result;
    send_frame(agent, type, 5);
}

static void send_error(rl_agent *agent, unsigned char rejected, unsigned int code, const char *reason)
{
    unsigned char *reply = REPLY(agent);
    unsigned int length = (unsigned int)strlen(reason);

    put16(reply, code);
    reply[2] = rejected;
    reply[3] = (unsigned char)length;
    memcpy(reply + 4, reason, length);
    send_frame(agent, MSG_ERROR, 4 + length);
}

static unsigned long capabilities(const rl_agent *agent)
{
    const rl_platform *p = agent->platform;
    unsigned long caps = RL_CAP_LOG | agent->extra_capabilities;

    if (p->file_begin && p->file_write && p->file_commit) caps |= RL_CAP_PUT | RL_CAP_CHUNKED_PUT;
    if (p->run) caps |= RL_CAP_RUN;
    if (p->stop) caps |= RL_CAP_STOP;
    if (p->mem_read) caps |= RL_CAP_MEM_READ;
    if (p->mem_write) caps |= RL_CAP_MEM_WRITE;
    if (p->registers) caps |= RL_CAP_REGS;
    if (p->break_set && p->break_clear && p->resume) caps |= RL_CAP_BREAK;
    if (p->exec) caps |= RL_CAP_EXEC;
    return caps;
}

static void abort_file(rl_agent *agent)
{
    if (agent->file_state == 1 && agent->platform->file_abort) {
        agent->platform->file_abort(agent->platform->user);
    }
    agent->file_state = 0;
}

static void handle_hello(rl_agent *agent, const unsigned char *session, const unsigned char *payload, unsigned int length)
{
    unsigned char *reply;
    unsigned int name_length;
    unsigned char version;

    if (length != 4 || payload[0] > RL_PROTOCOL_VERSION || payload[1] < 1 || payload[0] > payload[1]) {
        return;
    }
    version = payload[1] < RL_PROTOCOL_VERSION ? payload[1] : RL_PROTOCOL_VERSION;
    if (agent->version == 0 || memcmp(agent->session, session, 16) != 0) {
        abort_file(agent);
        agent->log_sequence = 0;
        agent->console_head = 0;
        agent->console_tail = 0;
    }
    memcpy(agent->session, session, 16);
    agent->version = version;

    reply = REPLY(agent);
    reply[0] = version;
    reply[1] = 1; /* agent version 1.0.0 */
    reply[2] = 0;
    reply[3] = 0;
    reply[4] = 0; /* system version: not reported */
    reply[5] = 0;
    put16(reply + 6, agent->machine);
    put32(reply + 8, capabilities(agent));
    put32(reply + 12, agent->free_bytes);
    put32(reply + 16, agent->baud_flags);
    if (version < 2) {
        send_frame(agent, MSG_HELLO_ACK, 20);
        return;
    }
    name_length = (unsigned int)strlen(agent->name);
    if (name_length > RL_NAME_SIZE - 1) name_length = RL_NAME_SIZE - 1;
    put16(reply + 20, RL_MAX_PAYLOAD);
    reply[22] = (unsigned char)name_length;
    memcpy(reply + 23, agent->name, name_length);
    send_frame(agent, MSG_HELLO_ACK, 23 + name_length);
}

static unsigned char valid_name(const unsigned char *name, unsigned int length)
{
    unsigned int index;

    if (length == 0 || length > RL_NAME_SIZE - 1 || name[0] == '.') return 0;
    for (index = 0; index < length; index++) {
        unsigned char c = name[index];
        /* No path separators, drive letters or control characters. */
        if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
              c == '_' || c == '-' || c == '.')) {
            return 0;
        }
    }
    return 1;
}

static void handle_put_begin(rl_agent *agent, const unsigned char *payload, unsigned int length)
{
    const rl_platform *p = agent->platform;
    unsigned char result;
    unsigned int name_length;

    if (!(capabilities(agent) & RL_CAP_PUT)) {
        send_result(agent, MSG_READY, RL_UNSUPPORTED);
        return;
    }
    if (length < 27 || length != 26u + payload[25] || !valid_name(payload + 26, payload[25]) ||
        get32(payload + 16) == 0) {
        send_result(agent, MSG_READY, RL_INVALID);
        return;
    }
    if (payload[24] != 2) { /* only the framed transfer mode */
        send_result(agent, MSG_READY, RL_UNSUPPORTED);
        return;
    }
    abort_file(agent);
    name_length = payload[25];
    memcpy(agent->build_id, payload, 16);
    memcpy(agent->file_name, payload + 26, name_length);
    agent->file_name[name_length] = '\0';
    agent->file_length = get32(payload + 16);
    agent->file_crc_expected = get32(payload + 20);
    agent->file_crc = 0xFFFFFFFFUL;
    agent->file_received = 0;
    agent->installed = 0;
    result = p->file_begin(p->user, agent->file_name, agent->file_length);
    if (result == RL_OK) agent->file_state = 1;
    send_result(agent, MSG_READY, result);
}

static void send_put_complete(rl_agent *agent)
{
    unsigned char *reply = REPLY(agent);

    memcpy(reply, agent->build_id, 16);
    reply[16] = agent->file_result;
    put32(reply + 17, (agent->file_crc ^ 0xFFFFFFFFUL) & 0xFFFFFFFFUL);
    send_frame(agent, MSG_PUT_COMPLETE, 21);
}

static void send_data_ack(rl_agent *agent, unsigned char result)
{
    put32(REPLY(agent), agent->file_received);
    REPLY(agent)[4] = result;
    send_frame(agent, MSG_PUT_DATA_ACK, 5);
}

static void handle_put_data(rl_agent *agent, const unsigned char *payload, unsigned int length)
{
    const rl_platform *p = agent->platform;
    unsigned long offset;
    unsigned int count;

    if (length < 5) {
        send_data_ack(agent, RL_INVALID);
        return;
    }
    if (agent->file_state == 2) { /* our PUT_COMPLETE was lost: send it again */
        send_put_complete(agent);
        return;
    }
    offset = get32(payload);
    count = length - 4;
    if (agent->file_state != 1) {
        send_data_ack(agent, RL_FAILED);
        return;
    }
    if (offset != agent->file_received) {
        /* A repeated block (lost acknowledgement) or a gap: tell the host where we are. */
        send_data_ack(agent, RL_OK);
        return;
    }
    if (count > agent->file_length - agent->file_received) {
        abort_file(agent);
        send_data_ack(agent, RL_INVALID);
        return;
    }
    if (p->file_write(p->user, payload + 4, count) != RL_OK) {
        abort_file(agent);
        send_data_ack(agent, RL_NO_SPACE);
        return;
    }
    agent->file_crc = rl_crc32_update(agent->file_crc, payload + 4, count);
    agent->file_received += count;
    if (agent->file_received < agent->file_length) {
        send_data_ack(agent, RL_OK);
        return;
    }
    if (((agent->file_crc ^ 0xFFFFFFFFUL) & 0xFFFFFFFFUL) != agent->file_crc_expected) {
        abort_file(agent);
        agent->file_result = RL_BAD_CRC;
    } else if (p->file_commit(p->user) != RL_OK) {
        abort_file(agent);
        agent->file_result = RL_FAILED;
    } else {
        agent->file_result = RL_OK;
        agent->installed = 1;
    }
    agent->file_state = 2;
    send_put_complete(agent);
}

static void handle_run_stop(rl_agent *agent, unsigned char type, const unsigned char *payload, unsigned int length)
{
    const rl_platform *p = agent->platform;
    unsigned char *reply = REPLY(agent);
    unsigned char result;

    if (length != 16) {
        send_error(agent, type, RL_INVALID, "build id must be 16 bytes");
        return;
    }
    if (type == MSG_RUN) {
        if (!p->run) result = 2;                                                   /* launch failed */
        else if (!agent->installed || memcmp(payload, agent->build_id, 16) != 0) result = 1;
        else result = p->run(p->user, agent->file_name) == RL_OK ? 0 : 2;
    } else {
        result = (p->stop && p->stop(p->user) == RL_OK) ? 0 : 3;
    }
    memcpy(reply, payload, 16);
    reply[16] = result;
    send_frame(agent, type == MSG_RUN ? MSG_RUN_RESULT : MSG_STOP_RESULT, 17);
}

static void handle_mem_read(rl_agent *agent, const unsigned char *payload, unsigned int length)
{
    const rl_platform *p = agent->platform;
    unsigned char *reply = REPLY(agent);
    unsigned long address;
    unsigned int count;
    unsigned char result = RL_OK;

    if (length != 6) {
        send_error(agent, MSG_MEM_READ, RL_INVALID, "bad memory read");
        return;
    }
    address = get32(payload);
    count = get16(payload + 4);
    put32(reply, address);
    if (!p->mem_read) result = RL_UNSUPPORTED;
    else if (count == 0 || count > RL_MAX_PAYLOAD - 5) result = RL_INVALID;
    else result = p->mem_read(p->user, address, reply + 5, count);
    reply[4] = result;
    send_frame(agent, MSG_MEM_DATA, result == RL_OK ? 5 + count : 5);
}

static void send_exec_result(rl_agent *agent, unsigned long address, unsigned char result, unsigned long stop)
{
    unsigned char *reply = REPLY(agent);

    put32(reply, address);
    reply[4] = result;
    put32(reply + 5, stop);
    send_frame(agent, MSG_EXEC_RESULT, 9);
}

static void handle_registers(rl_agent *agent)
{
    const rl_platform *p = agent->platform;
    unsigned char *reply = REPLY(agent);
    rl_register registers[RL_MAX_REGISTERS];
    unsigned char count;
    unsigned char index;
    unsigned int offset = 2;

    if (!p->registers) {
        reply[0] = RL_UNSUPPORTED;
        reply[1] = 0;
        send_frame(agent, MSG_REGS, 2);
        return;
    }
    count = p->registers(p->user, registers, RL_MAX_REGISTERS);
    reply[0] = RL_OK;
    for (index = 0; index < count; index++) {
        unsigned int name_length = (unsigned int)strlen(registers[index].name);

        if (offset + 1 + name_length + 4 > RL_MAX_PAYLOAD) break;
        reply[offset++] = (unsigned char)name_length;
        memcpy(reply + offset, registers[index].name, name_length);
        offset += name_length;
        put32(reply + offset, registers[index].value);
        offset += 4;
    }
    reply[1] = index;
    send_frame(agent, MSG_REGS, offset);
}

static void handle_console(rl_agent *agent, const unsigned char *payload, unsigned int length)
{
    unsigned int index;
    unsigned int used = (unsigned char)(agent->console_head - agent->console_tail) % RL_CONSOLE_SIZE;

    if (!(capabilities(agent) & RL_CAP_CONSOLE)) {
        send_result(agent, MSG_CONSOLE_ACK, RL_UNSUPPORTED);
        return;
    }
    if (length > RL_CONSOLE_SIZE - 1 - used) {
        send_result(agent, MSG_CONSOLE_ACK, RL_NO_SPACE);
        return;
    }
    for (index = 0; index < length; index++) {
        agent->console[agent->console_head] = (char)payload[index];
        agent->console_head = (unsigned char)((agent->console_head + 1) % RL_CONSOLE_SIZE);
    }
    send_result(agent, MSG_CONSOLE_ACK, RL_OK);
}

static void handle_frame(rl_agent *agent, unsigned int length)
{
    const rl_platform *p = agent->platform;
    unsigned char type = agent->rx[5];
    const unsigned char *session = agent->rx + 8;
    const unsigned char *payload = agent->rx + RL_HEADER_SIZE;
    unsigned long address;
    unsigned long stop = 0;
    unsigned char result;

    if (type == MSG_HELLO) {
        handle_hello(agent, session, payload, length);
        return;
    }
    if (agent->version == 0 || memcmp(session, agent->session, 16) != 0) return;

    address = length >= 4 ? get32(payload) : 0;
    switch (type) {
    case MSG_DISCONNECT:
        abort_file(agent);
        agent->version = 0;
        break;
    case MSG_DEBUG_ACK:
        break;
    case MSG_PUT_BEGIN:
        handle_put_begin(agent, payload, length);
        break;
    case MSG_PUT_DATA:
        handle_put_data(agent, payload, length);
        break;
    case MSG_RUN:
    case MSG_STOP:
        handle_run_stop(agent, type, payload, length);
        break;
    case MSG_MEM_READ:
        handle_mem_read(agent, payload, length);
        break;
    case MSG_MEM_WRITE:
        if (!p->mem_write) result = RL_UNSUPPORTED;
        else if (length < 5) result = RL_INVALID;
        else result = p->mem_write(p->user, address, payload + 4, length - 4);
        send_address_result(agent, MSG_MEM_ACK, address, result);
        break;
    case MSG_REGS_READ:
        handle_registers(agent);
        break;
    case MSG_EXEC:
        if (!p->exec || length != 4) {
            send_exec_result(agent, address, RL_EXEC_FAILED, 0);
        } else {
            result = p->exec(p->user, address, &stop);
            send_exec_result(agent, address, result, stop);
        }
        break;
    case MSG_RESUME:
        if (!p->resume) {
            send_exec_result(agent, 0, RL_EXEC_FAILED, 0);
        } else {
            result = p->resume(p->user, &stop);
            send_exec_result(agent, 0, result, stop);
        }
        break;
    case MSG_BREAK_SET:
    case MSG_BREAK_CLEAR:
        if (!(capabilities(agent) & RL_CAP_BREAK)) result = RL_UNSUPPORTED;
        else if (length != 4) result = RL_INVALID;
        else if (type == MSG_BREAK_SET) result = p->break_set(p->user, address);
        else result = p->break_clear(p->user, address);
        send_address_result(agent, MSG_BREAK_ACK, address, result);
        break;
    case MSG_CONSOLE_INPUT:
        handle_console(agent, payload, length);
        break;
    default:
        send_error(agent, type, RL_UNSUPPORTED, "unknown message");
        break;
    }
}

/* Remove the first byte and everything up to the next possible start of a frame. */
static void resynchronize(rl_agent *agent)
{
    unsigned int start;

    for (start = 1; start < agent->rx_length; start++) {
        if (agent->rx[start] == 'M') break;
    }
    agent->rx_length -= start;
    memmove(agent->rx, agent->rx + start, agent->rx_length);
}

void rl_agent_init(rl_agent *agent, const rl_platform *platform, const char *name, unsigned short machine)
{
    memset(agent, 0, sizeof(*agent));
    agent->platform = platform;
    agent->name = name;
    agent->machine = machine;
}

void rl_agent_feed(rl_agent *agent, unsigned char value)
{
    static const char magic[4] = { 'M', 'S', 'A', 'G' };
    unsigned int length;

    if (agent->rx_length >= RL_FRAME_SIZE) resynchronize(agent);
    agent->rx[agent->rx_length++] = value;

    for (;;) {
        unsigned int index;

        for (index = 0; index < 4 && index < agent->rx_length; index++) {
            if (agent->rx[index] != (unsigned char)magic[index]) break;
        }
        if (index < 4) {
            if (index == agent->rx_length) return; /* a prefix of the magic, or empty */
            resynchronize(agent);
            continue;
        }
        if (agent->rx_length < RL_HEADER_SIZE) return;
        length = get16(agent->rx + 24);
        if (agent->rx[4] != 1 || agent->rx[6] != 0 || agent->rx[7] != 0 || length > RL_MAX_PAYLOAD) {
            resynchronize(agent);
            continue;
        }
        if (agent->rx_length < RL_HEADER_SIZE + length + RL_CRC_SIZE) return;
        if (get16(agent->rx + RL_HEADER_SIZE + length) != rl_crc16(agent->rx, RL_HEADER_SIZE + length)) {
            resynchronize(agent);
            continue;
        }
        handle_frame(agent, length);
        agent->rx_length -= RL_HEADER_SIZE + length + RL_CRC_SIZE;
        memmove(agent->rx, agent->rx + RL_HEADER_SIZE + length + RL_CRC_SIZE, agent->rx_length);
    }
}

unsigned char rl_agent_log(rl_agent *agent, unsigned char severity, const char *text)
{
    unsigned char *reply = REPLY(agent);
    unsigned int length = 0;

    if (agent->version == 0 || text == 0) return RL_FAILED;
    while (text[length] != '\0' && length < RL_MAX_PAYLOAD - 7 && length < 512) {
        unsigned char c = (unsigned char)text[length];

        reply[7 + length] = (unsigned char)((c == '\t' || (c >= 0x20 && c <= 0x7E)) ? c : '?');
        length++;
    }
    agent->log_sequence++;
    put32(reply, agent->log_sequence);
    reply[4] = severity;
    put16(reply + 5, length);
    send_frame(agent, MSG_DEBUG_RECORD, 7 + length);
    return RL_OK;
}

unsigned char rl_agent_console_read(rl_agent *agent, char *out)
{
    if (agent->console_head == agent->console_tail) return 0;
    *out = agent->console[agent->console_tail];
    agent->console_tail = (unsigned char)((agent->console_tail + 1) % RL_CONSOLE_SIZE);
    return 1;
}
