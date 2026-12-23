#include "u64_reu.h"

#define R(addr) (*(volatile unsigned char *)(addr))

unsigned long reu_addr24(unsigned char bank, unsigned int offset)
{
    return ((unsigned long)bank << 16) | offset;
}

/* One DMA transfer of 1..65535 bytes; returns the status register (which also clears its flags). */
static unsigned char reu_dma(unsigned char command, const void *mem, unsigned long reu24, unsigned int len)
{
    unsigned int address = (unsigned int)mem;

    R(REU_C64_LO) = (unsigned char)address;
    R(REU_C64_HI) = (unsigned char)(address >> 8);
    R(REU_ADDR_LO) = (unsigned char)reu24;
    R(REU_ADDR_HI) = (unsigned char)(reu24 >> 8);
    R(REU_ADDR_BANK) = (unsigned char)(reu24 >> 16);
    R(REU_LEN_LO) = (unsigned char)len;
    R(REU_LEN_HI) = (unsigned char)(len >> 8);
    R(REU_IRQ_MASK) = 0;
    R(REU_ADDR_CTL) = 0;
    R(REU_COMMAND) = command;       /* executes at once; the CPU waits until the transfer is done */
    return R(REU_STATUS);
}

unsigned char reu_present(void)
{
    unsigned char a, b, ok;

    a = R(REU_ADDR_LO);
    b = R(REU_ADDR_HI);
    R(REU_ADDR_LO) = 0x55;
    R(REU_ADDR_HI) = 0xAA;
    ok = (unsigned char)(R(REU_ADDR_LO) == 0x55 && R(REU_ADDR_HI) == 0xAA);
    R(REU_ADDR_LO) = 0xAA;
    R(REU_ADDR_HI) = 0x55;
    ok = (unsigned char)(ok && R(REU_ADDR_LO) == 0xAA && R(REU_ADDR_HI) == 0x55);
    R(REU_ADDR_LO) = a;
    R(REU_ADDR_HI) = b;
    return ok;
}

static unsigned char probe_get(unsigned char bank)
{
    unsigned char value = 0;

    reu_dma(REU_CMD_FETCH, &value, reu_addr24(bank, 0), 1);
    return value;
}

static void probe_put(unsigned char bank, unsigned char value)
{
    reu_dma(REU_CMD_STASH, &value, reu_addr24(bank, 0), 1);
}

unsigned int reu_banks(void)
{
    unsigned char orig0, origb, marker;
    unsigned int banks;
    unsigned char k, bank, alias;

    if (!reu_present()) {
        return 0;
    }
    orig0 = probe_get(0);
    banks = 256;
    for (k = 0; k < 8; ++k) {
        bank = (unsigned char)(1u << k);
        origb = probe_get(bank);
        marker = (unsigned char)(orig0 ^ 0xA5);
        probe_put(bank, marker);
        alias = (unsigned char)(probe_get(0) != orig0);
        probe_put(bank, origb);
        if (alias) {
            banks = bank;
            break;
        }
    }
    probe_put(0, orig0);
    return banks;
}

unsigned long reu_size_kb(void)
{
    return (unsigned long)reu_banks() * 64UL;
}

void reu_stash(const void *src, unsigned long reu24, unsigned long len)
{
    const unsigned char *p = (const unsigned char *)src;
    unsigned int chunk;

    while (len > 0) {
        chunk = len > REU_CHUNK ? REU_CHUNK : (unsigned int)len;
        reu_dma(REU_CMD_STASH, p, reu24, chunk);
        p += chunk;
        reu24 += chunk;
        len -= chunk;
    }
}

void reu_fetch(void *dst, unsigned long reu24, unsigned long len)
{
    unsigned char *p = (unsigned char *)dst;
    unsigned int chunk;

    while (len > 0) {
        chunk = len > REU_CHUNK ? REU_CHUNK : (unsigned int)len;
        reu_dma(REU_CMD_FETCH, p, reu24, chunk);
        p += chunk;
        reu24 += chunk;
        len -= chunk;
    }
}

void reu_swap(void *mem, unsigned long reu24, unsigned int len)
{
    reu_dma(REU_CMD_SWAP, mem, reu24, len);
}

unsigned char reu_verify(const void *mem, unsigned long reu24, unsigned int len)
{
    return (unsigned char)((reu_dma(REU_CMD_VERIFY, mem, reu24, len) & REU_STATUS_VERIFY_ERROR) == 0);
}
