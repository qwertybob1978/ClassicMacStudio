/* dualscreen - see dualscreen.h. */
#include <conio.h>
#include <string.h>
#include "u64_reu.h"
#include "dualscreen.h"

#define REG(a) (*(volatile unsigned char *)(a))
#define VIC_SCREEN ((unsigned char *)0x0400)
#define VIC_COLOR ((unsigned char *)0xD800)
#define KERNAL_VM1 REG(0x0A2C)          /* the KERNAL copies this to $D018 while the screen editor runs */

#define MANUAL_AT   0x010000UL
#define PAGES_AT    0x010100UL
#define SLOT_AT(s)  ((unsigned long)(15 + (s)) << 16)

#define VDC_LOWER 0x80                  /* attribute bit 7: the second (lower case) character set */

static unsigned char target;            /* DS_MANUAL_VIC or DS_MANUAL_VDC */
static unsigned char state;
static unsigned char columns, rows, pages, page;
static unsigned char slot = 1, slot_count;
static const ds_block *document;
static unsigned char block_count;
static unsigned char line[81];

/* ---- the two screens ---- */

static void vdc_write(unsigned char reg, unsigned char value)
{
    REG(0xD600) = reg;
    while (!(REG(0xD600) & 0x80)) {
    }
    REG(0xD601) = value;
}

static unsigned char vdc_read(unsigned char reg)
{
    REG(0xD600) = reg;
    while (!(REG(0xD600) & 0x80)) {
    }
    return REG(0xD601);
}

/* Copies length bytes (or, when data is 0, the byte fill) to VDC memory at address. */
static void vdc_block(unsigned int address, const unsigned char *data, unsigned char fill, unsigned char length)
{
    vdc_write(18, (unsigned char)(address >> 8));
    vdc_write(19, (unsigned char)address);
    while (length--) {
        vdc_write(31, data ? *data++ : fill);
    }
}

/* Draws one line of screen codes in one colour on the manual screen; on the other screen when screen says so. */
static void put_row(unsigned char screen, unsigned char row, const unsigned char *codes, unsigned char color)
{
    unsigned int at;
    if (screen == DS_MANUAL_VIC) {
        at = row * 40u;
        memcpy(VIC_SCREEN + at, codes, 40);
        memset(VIC_COLOR + at, color, 40);
    } else {
        at = row * 80u;
        vdc_block(((unsigned int)vdc_read(12) << 8 | vdc_read(13)) + at, codes, 0, 80);
        vdc_block(((unsigned int)vdc_read(20) << 8 | vdc_read(21)) + at, 0, (unsigned char)(color | VDC_LOWER), 80);
    }
}

static void prepare_screen(void)
{
    if (target == DS_MANUAL_VIC) {
        KERNAL_VM1 = 0x16;              /* screen $0400, lower case character set */
        REG(0xD018) = 0x16;
        REG(0xD011) = 0x1B;
        REG(0xD020) = 0;
        REG(0xD021) = 0;
    }
}

static unsigned char code_of(char c)
{
    /* cc65 turns C text into PETSCII: lower case is 65..90, upper case 193..218. */
    unsigned char u = (unsigned char)c;
    if (u >= 193 && u <= 218) return (unsigned char)(u - 128);
    if (u >= 65 && u <= 90) return (unsigned char)(u - 64);
    return u < 64 ? u : 32;
}

/* Writes text (at most the screen width) into the line buffer and draws it. */
static void say(unsigned char screen, unsigned char row, const char *text, unsigned char color)
{
    unsigned char i, width = screen == DS_MANUAL_VIC ? 40 : 80;
    for (i = 0; i < width; ++i) line[i] = 32;
    for (i = 0; i < width && *text; ++i) line[i] = code_of(*text++);
    put_row(screen, row, line, color);
}

/* VIC colour numbers and their closest VDC (RGBI) colours. */
static unsigned char colour(unsigned char screen, unsigned char which)
{
    static const unsigned char vic[3] = {7, 15, 3};       /* heading, body, keys */
    static const unsigned char vdc[3] = {13, 14, 7};
    return screen == DS_MANUAL_VIC ? vic[which] : vdc[which];
}

/* ---- the manual ---- */

static void status(const char *text)
{
    char note[24];
    unsigned char width = columns ? columns : 40, at, i;
    /* The slot line is the last row but one: "slot 3  saved". */
    memset(note, ' ', sizeof note);
    memcpy(note, "slot ", 5);
    note[5] = (char)('0' + slot / 10);
    note[6] = (char)('0' + slot % 10);
    at = 8;
    while (*text && at < sizeof note - 1) note[at++] = *text++;
    note[sizeof note - 1] = 0;
    for (i = 0; i < width; ++i) line[i] = 32;
    for (i = 0; note[i]; ++i) line[1 + i] = code_of(note[i]);
    put_row(target, 23, line, colour(target, 2));
}

void ds_show(unsigned char number)
{
    unsigned char row;
    unsigned long at;
    if (state != DS_OK || number >= pages) return;
    page = number;
    at = PAGES_AT + (unsigned long)number * columns * rows;
    for (row = 0; row < rows; ++row) {
        reu_fetch(line, at, columns);
        put_row(target, row, line, colour(target, row == 0 ? 0 : row == (unsigned char)(rows - 1) ? 2 : 1));
        at += columns;
    }
    if (document) status("");
}

unsigned char ds_pages(void) { return pages; }
unsigned char ds_page(void) { return page; }

static void no_reu(void)
{
    static const char *const text[] = { "REU required", "Attach an REU (16 MB) and restart.", "Press a key." };
    unsigned char screen, row;
    for (screen = DS_MANUAL_VIC; screen <= DS_MANUAL_VDC; ++screen) {
        target = screen;
        prepare_screen();
        for (row = 0; row < 25; ++row) say(screen, row, "", 1);
        for (row = 0; row < 3; ++row) say(screen, (unsigned char)(10 + row), text[row], colour(screen, row ? 1 : 0));
    }
    cgetc();
}

unsigned char ds_start(unsigned char manual_screen)
{
    unsigned char header[8], row;
    unsigned int banks;

    target = manual_screen;
    state = DS_NO_REU;
    banks = reu_banks();
    if (banks == 0) {
        no_reu();
        return state;
    }
    slot_count = banks <= 16 ? 0 : banks - 16 > DS_MAX_SLOTS ? DS_MAX_SLOTS : (unsigned char)(banks - 16);
    prepare_screen();
    reu_fetch(header, MANUAL_AT, 8);
    columns = manual_screen == DS_MANUAL_VIC ? 40 : 80;
    rows = 25;
    /* The magic is plain ASCII, so it is compared by value. */
    if (header[0] != 0x4D || header[1] != 0x41 || header[2] != 0x4E || header[3] != 0x31 || header[4] != columns ||
        header[5] != rows || header[6] == 0) {
        state = DS_NO_MANUAL;
        for (row = 0; row < 25; ++row) say(target, row, "", 1);
        say(target, 10, "No manual in the REU:", colour(target, 0));
        say(target, 11, "start this program's cartridge (.crt).", colour(target, 1));
        return state;
    }
    pages = header[6];
    state = DS_OK;
    ds_show(0);
    return state;
}

/* ---- documents ---- */

void ds_document(const ds_block *blocks, unsigned char count)
{
    document = blocks;
    block_count = count > DS_MAX_BLOCKS ? DS_MAX_BLOCKS : count;
    if (state == DS_OK) status("");
}

unsigned char ds_slots(void) { return slot_count; }

typedef struct slot_header {
    unsigned char magic[4];
    unsigned char count;
    unsigned int size[DS_MAX_BLOCKS];
} slot_header;

static slot_header head;

static void make_header(void)
{
    unsigned char i;
    memset(&head, 0, sizeof head);
    head.magic[0] = 0x44;               /* "DOC1" */
    head.magic[1] = 0x4F;
    head.magic[2] = 0x43;
    head.magic[3] = 0x31;
    head.count = block_count;
    for (i = 0; i < block_count; ++i) head.size[i] = document[i].size;
}

unsigned char ds_save(unsigned char number)
{
    unsigned char i;
    unsigned long at;
    if (number < 1 || number > slot_count || !document) return 0;
    make_header();
    at = SLOT_AT(number);
    reu_stash(&head, at, sizeof head);
    at += sizeof head;
    for (i = 0; i < block_count; ++i) {
        reu_stash(document[i].data, at, document[i].size);
        at += document[i].size;
    }
    return 1;
}

unsigned char ds_load(unsigned char number)
{
    static slot_header stored;
    unsigned char i;
    unsigned long at;
    if (number < 1 || number > slot_count || !document) return 0;
    make_header();
    at = SLOT_AT(number);
    reu_fetch(&stored, at, sizeof stored);
    if (memcmp(&stored, &head, sizeof head) != 0) return 0;
    at += sizeof head;
    for (i = 0; i < block_count; ++i) {
        reu_fetch(document[i].data, at, document[i].size);
        at += document[i].size;
    }
    return 1;
}

unsigned char ds_key(unsigned char key)
{
    if (state == DS_NO_REU) return DS_IGNORED;
    switch (key) {
    case CH_F5:
        if (page > 0) ds_show((unsigned char)(page - 1));
        return DS_HANDLED;
    case CH_F7:
        ds_show((unsigned char)(page + 1));
        return DS_HANDLED;
    case CH_F1:
        if (!document) return DS_IGNORED;
        status(ds_save(slot) ? "saved" : "cannot save");
        return DS_HANDLED;
    case CH_F3:
        if (!document) return DS_IGNORED;
        if (ds_load(slot)) {
            status("loaded");
            return DS_LOADED;
        }
        status("is empty");
        return DS_HANDLED;
    case CH_F2:
        if (!document) return DS_IGNORED;
        if (slot_count) slot = slot >= slot_count ? 1 : (unsigned char)(slot + 1);
        status("");
        return DS_HANDLED;
    default:
        return DS_IGNORED;
    }
}
