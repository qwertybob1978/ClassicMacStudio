/*
 * A RetroLink agent for the host computer: the reference platform of the core and the peer of the
 * IDE's end-to-end tests. It talks over standard input and output and never opens a serial port.
 *
 * Simulated machine: 64 KB of memory; "code" is a run of bytes ending in 0x60 (RTS), so EXEC walks
 * it and stops there or at a breakpoint. Files are stored in the directory given as the argument.
 * Console input is echoed back as log lines.
 */
#include <stdio.h>
#include <string.h>
#ifdef _WIN32
#include <fcntl.h>
#include <io.h>
#define read_input(buffer, size) _read(0, buffer, size)
#else
#include <unistd.h>
#define read_input(buffer, size) (int)read(0, buffer, size)
#endif
#include "retrolink.h"

#define MEMORY_SIZE 0x10000UL
#define BREAKPOINTS 4

static unsigned char memory[MEMORY_SIZE];
static unsigned long breakpoints[BREAKPOINTS];
static unsigned char breakpoint_used[BREAKPOINTS];
static unsigned long program_counter;
static const char *directory = ".";
static FILE *output_file;
static char temporary_path[600];
static char final_path[600];
static rl_agent agent;

static void host_write(void *user, const unsigned char *data, unsigned int length)
{
    (void)user;
    fwrite(data, 1, length, stdout);
    fflush(stdout);
}

static unsigned char host_read_memory(void *user, unsigned long address, unsigned char *out, unsigned int length)
{
    (void)user;
    if (address >= MEMORY_SIZE || length > MEMORY_SIZE - address) return RL_INVALID;
    memcpy(out, memory + address, length);
    return RL_OK;
}

static unsigned char host_write_memory(void *user, unsigned long address, const unsigned char *data, unsigned int length)
{
    (void)user;
    if (address >= MEMORY_SIZE || length > MEMORY_SIZE - address) return RL_INVALID;
    memcpy(memory + address, data, length);
    return RL_OK;
}

static int find_breakpoint(unsigned long address)
{
    int index;

    for (index = 0; index < BREAKPOINTS; index++) {
        if (breakpoint_used[index] && breakpoints[index] == address) return index;
    }
    return -1;
}

static unsigned char walk(unsigned long *stop, int skip_first)
{
    while (program_counter < MEMORY_SIZE) {
        int index = find_breakpoint(program_counter);

        if (index >= 0 && !skip_first) {
            breakpoint_used[index] = 0; /* one shot, as on the real targets */
            *stop = program_counter;
            return RL_EXEC_BREAKPOINT;
        }
        skip_first = 0;
        if (memory[program_counter] == 0x60) {
            *stop = program_counter;
            return RL_EXEC_RETURNED;
        }
        program_counter++;
    }
    return RL_EXEC_FAILED;
}

static unsigned char host_exec(void *user, unsigned long address, unsigned long *stop)
{
    (void)user;
    if (address >= MEMORY_SIZE) return RL_EXEC_FAILED;
    program_counter = address;
    rl_agent_log(&agent, 1, "exec started");
    return walk(stop, 0);
}

static unsigned char host_resume(void *user, unsigned long *stop)
{
    (void)user;
    return walk(stop, 1);
}

static unsigned char host_break_set(void *user, unsigned long address)
{
    int index;

    (void)user;
    if (address >= MEMORY_SIZE) return RL_INVALID;
    if (find_breakpoint(address) >= 0) return RL_OK;
    for (index = 0; index < BREAKPOINTS; index++) {
        if (!breakpoint_used[index]) {
            breakpoint_used[index] = 1;
            breakpoints[index] = address;
            return RL_OK;
        }
    }
    return RL_NO_SPACE;
}

static unsigned char host_break_clear(void *user, unsigned long address)
{
    int index = find_breakpoint(address);

    (void)user;
    if (index < 0) return RL_NOT_FOUND;
    breakpoint_used[index] = 0;
    return RL_OK;
}

static unsigned char host_registers(void *user, rl_register *out, unsigned char capacity)
{
    (void)user;
    if (capacity < 2) return 0;
    out[0].name = "PC";
    out[0].value = program_counter;
    out[1].name = "A";
    out[1].value = memory[program_counter & 0xFFFFUL];
    return 2;
}

static unsigned char host_file_begin(void *user, const char *name, unsigned long length)
{
    (void)user;
    if (length > 1048576UL) return RL_NO_SPACE;
    snprintf(final_path, sizeof(final_path), "%s/%s", directory, name);
    snprintf(temporary_path, sizeof(temporary_path), "%s/RETROLNK.TMP", directory);
    output_file = fopen(temporary_path, "wb");
    return output_file ? RL_OK : RL_FAILED;
}

static unsigned char host_file_write(void *user, const unsigned char *data, unsigned int length)
{
    (void)user;
    return fwrite(data, 1, length, output_file) == length ? RL_OK : RL_FAILED;
}

static unsigned char host_file_commit(void *user)
{
    (void)user;
    if (fclose(output_file) != 0) return RL_FAILED;
    output_file = NULL;
    remove(final_path);
    return rename(temporary_path, final_path) == 0 ? RL_OK : RL_FAILED;
}

static void host_file_abort(void *user)
{
    (void)user;
    if (output_file) fclose(output_file);
    output_file = NULL;
    remove(temporary_path);
}

static unsigned char host_run(void *user, const char *name)
{
    char line[80];

    (void)user;
    snprintf(line, sizeof(line), "running %s", name);
    rl_agent_log(&agent, 1, line);
    return RL_OK;
}

static unsigned char host_stop(void *user)
{
    (void)user;
    return RL_OK;
}

static const rl_platform platform = {
    0, host_write, host_read_memory, host_write_memory, host_exec, host_resume,
    host_break_set, host_break_clear, host_registers,
    host_file_begin, host_file_write, host_file_commit, host_file_abort, host_run, host_stop
};

int main(int argc, char **argv)
{
    unsigned char buffer[512];
    int count;

    if (argc > 1) directory = argv[1];
#ifdef _WIN32
    _setmode(0, _O_BINARY);
    _setmode(1, _O_BINARY);
#endif
    rl_agent_init(&agent, &platform, "Host reference agent", 0);
    agent.extra_capabilities = RL_CAP_CONSOLE;
    agent.free_bytes = 1048576UL;

    while ((count = read_input(buffer, sizeof(buffer))) > 0) {
        int index;

        for (index = 0; index < count; index++) {
            char value;
            char line[80];
            unsigned int length = 0;

            rl_agent_feed(&agent, buffer[index]);
            while (length < sizeof(line) - 7 && rl_agent_console_read(&agent, &value)) {
                if (length == 0) {
                    memcpy(line, "echo: ", 6);
                    length = 6;
                }
                line[length++] = value;
            }
            if (length > 0) {
                line[length] = '\0';
                rl_agent_log(&agent, 1, line);
            }
        }
    }
    return 0;
}
