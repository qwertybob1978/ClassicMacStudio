#include "u64_bank.h"

static unsigned char current_bank;

unsigned char bank_register_value(unsigned char n)
{
    return (unsigned char)(n & 0x3F);
}

void bank_select(unsigned char bank)
{
    current_bank = bank_register_value(bank);
    *(volatile unsigned char *)EF_BANK_REG = current_bank;
}

void bank_select_md(unsigned char bank)
{
    current_bank = bank_register_value(bank);
    *(volatile unsigned char *)MD_BANK_REG = current_bank;
}

void bank_mode(unsigned char value)
{
    *(volatile unsigned char *)EF_MODE_REG = value;
}

unsigned char bank_current(void)
{
    return current_bank;
}
