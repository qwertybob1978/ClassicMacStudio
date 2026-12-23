#include "u64_overlay.h"
#include "u64_reu.h"
#include "u64_bank.h"

static const U64Overlay *table;
static unsigned char table_count;
static unsigned char loaded = OVERLAY_NONE;

void overlay_set_table(const U64Overlay *overlays, unsigned char count)
{
    table = overlays;
    table_count = count;
    loaded = OVERLAY_NONE;
}

unsigned char overlay_load(unsigned char id)
{
    const U64Overlay *entry;

    if (id >= table_count) {
        return 0;
    }
    if (id == loaded) {
        return 1;
    }
    entry = &table[id];
    if (entry->length != 0) {
        reu_fetch((void *)entry->ram_addr, entry->reu24, entry->length);
    } else {
        bank_select(entry->bank);
    }
    loaded = id;
    return 1;
}

unsigned char overlay_loaded(void)
{
    return loaded;
}
