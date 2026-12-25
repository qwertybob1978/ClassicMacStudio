/*
 * ss_trs80_file.c - the sheet files of the spreadsheet on the TRS-80 Model 4 and 4P: eight named slots on the boot
 * disk itself. Track 19 sector 0 holds the directory and each slot has two tracks from track 20 on. The build writes
 * the directory; a disk without it (for example a DOS disk, when the /CMD program runs from a DOS) is never written.
 */
#include <string.h>
#include "sheet.h"
#include "trs80m4.h"

#define DIRECTORY_TRACK 19
#define FIRST_SLOT_TRACK 20
#define SLOTS 8
#define SLOT_SECTORS 16
#define BUFFER_SIZE (SLOT_SECTORS * 256)
#define MARK "CSTUDIO SHEETS 1"

/* A directory entry: 12 bytes of name, then the length, low byte first. */
#define ENTRY(slot) (directory + 16 + (slot) * 14)

static unsigned char directory[256];
static char buffer[BUFFER_SIZE];
static unsigned int length, position;
static unsigned char writing, failed, slot;
static char file_name[12];

static unsigned char sector_track(unsigned char index)
{
    return (unsigned char)(FIRST_SLOT_TRACK + slot * 2 + index / 18);
}

static int load_directory(void)
{
    if (m4_disk_read(DIRECTORY_TRACK, 0, directory) != 0) { return 0; }
    return memcmp(directory, MARK, 16) == 0;
}

ss_file ss_fopen(const char *name, int write)
{
    unsigned char i, free_slot = SLOTS;
    memset(file_name, 0, sizeof(file_name));
    strncpy(file_name, name, sizeof(file_name) - 1);
    writing = (unsigned char)write;
    failed = 0;
    position = 0;
    length = 0;
    if (!load_directory()) { return -1; }
    for (slot = 0; slot < SLOTS; ++slot) {
        if (ENTRY(slot)[0] == 0) {
            if (free_slot == SLOTS) { free_slot = slot; }
        } else if (memcmp(ENTRY(slot), file_name, 12) == 0) {
            break;
        }
    }
    if (write) {
        if (slot == SLOTS) { slot = free_slot; }
        return slot == SLOTS ? -1 : 1;          /* -1: all eight slots are in use */
    }
    if (slot == SLOTS) { return -1; }
    length = ENTRY(slot)[12] | ((unsigned int)ENTRY(slot)[13] << 8);
    if (length > BUFFER_SIZE) { return -1; }
    for (i = 0; i < (unsigned char)((length + 255) / 256); ++i) {
        if (m4_disk_read(sector_track(i), (unsigned char)(i % 18), buffer + (unsigned int)i * 256) != 0) { return -1; }
    }
    return 1;
}

int ss_fvalid(ss_file file) { return file >= 0; }

int ss_fclose(ss_file file)
{
    unsigned char i;
    (void)file;
    if (!writing) { return 0; }
    writing = 0;
    if (failed) { return -1; }
    for (i = 0; i < (unsigned char)((length + 255) / 256); ++i) {
        if (m4_disk_write(sector_track(i), (unsigned char)(i % 18), buffer + (unsigned int)i * 256) != 0) { return -1; }
    }
    memcpy(ENTRY(slot), file_name, 12);
    ENTRY(slot)[12] = (unsigned char)length;
    ENTRY(slot)[13] = (unsigned char)(length >> 8);
    return m4_disk_write(DIRECTORY_TRACK, 0, directory) != 0 ? -1 : 0;
}

int io_puts(ss_file file, const char *text)
{
    (void)file;
    while (*text) {
        if (length >= BUFFER_SIZE) { failed = 1; return -1; }
        buffer[length++] = *text++;
    }
    return 0;
}

int io_getline(ss_file file, char *line, int size)
{
    int n = 0;
    (void)file;
    if (position >= length) { return 0; }
    while (position < length) {
        char c = buffer[position++];
        if (c == '\n') { break; }
        if (c != '\r' && n < size - 1) { line[n++] = c; }
    }
    line[n] = 0;
    return 1;
}
