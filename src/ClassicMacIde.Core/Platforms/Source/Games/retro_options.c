
#include "retro_input.h"
#include "retro_game.h"
#include <stdio.h>
#include <string.h>

#if RETRO_GRAPHICS
#include "retro_gfx.h"
#define CLEAR() retro_gfx_clear(0)
#define TEXT(x,y,s) retro_gfx_text(x,y,1,s)
#define PRESENT() retro_gfx_present()
#else
#define CLEAR() retro_clear()
#define TEXT(x,y,s) retro_text(x,y,s)
#define PRESENT() retro_wait_frame()
#endif

void retro_options_defaults(const RetroCfg *cfg)
{
    unsigned int i;
    for (i = 0; i < cfg->setting_count; ++i) cfg->values[i] = cfg->settings[i].initial;
}

static unsigned char encode(const RetroCfg *cfg, unsigned char bytes[70])
{
    unsigned int i, at = 5, sum = 0, value;
    bytes[0] = 67; bytes[1] = 70; bytes[2] = 71; bytes[3] = 49;
    bytes[4] = (unsigned char)(cfg->setting_count * 2);
    for (i = 0; i < cfg->setting_count; ++i) {
        value = cfg->values[i];
        if (value < cfg->settings[i].min || value > cfg->settings[i].max) value = cfg->settings[i].initial;
        bytes[at++] = (unsigned char)value;
        bytes[at++] = (unsigned char)(value >> 8);
    }
    for (i = 0; i < at; ++i) sum += bytes[i];
    bytes[at++] = (unsigned char)sum;
    return (unsigned char)at;
}

#if defined(__ATMOS__) || defined(__BBC__) || defined(__CPC__) || defined(__TRS80M4__) || defined(__SORCERER__)
/* The tape-only Oric Atmos and Exidy Sorcerer, the BBC start-up code and the CPC and TRS-80 builds have no stdio files:
   options last until the program ends. */
int retro_options_save(const RetroCfg *cfg, const char *path)
{
    (void)cfg;
    (void)path;
    return 0;
}

int retro_options_load(const RetroCfg *cfg, const char *path)
{
    (void)path;
    retro_options_defaults(cfg);
    return 0;
}
#else
int retro_options_save(const RetroCfg *cfg, const char *path)
{
    FILE *file;
    unsigned char bytes[70], count;
    int ok;
    count = encode(cfg, bytes);
    file = fopen(path, "wb");
    if (!file) return 0;
    ok = fwrite(bytes, 1, count, file) == count;
    if (fclose(file) != 0) ok = 0;
    return ok;
}

int retro_options_load(const RetroCfg *cfg, const char *path)
{
    FILE *file;
    unsigned char bytes[70], count;
    unsigned int i, at, sum = 0, value;
    int ok;
    retro_options_defaults(cfg);
    count = (unsigned char)(6 + cfg->setting_count * 2);
    file = fopen(path, "rb");
    if (!file) return 0;
    ok = fread(bytes, 1, count, file) == count && fgetc(file) == EOF;
    fclose(file);
    if (!ok || bytes[0] != 67 || bytes[1] != 70 || bytes[2] != 71 || bytes[3] != 49 || bytes[4] != count - 6) return 0;
    for (i = 0; i + 1 < count; ++i) sum += bytes[i];
    if ((unsigned char)sum != bytes[count - 1]) return 0;
    for (i = 0, at = 5; i < cfg->setting_count; ++i, at += 2) {
        value = bytes[at] | ((unsigned int)bytes[at + 1] << 8);
        if (value < cfg->settings[i].min || value > cfg->settings[i].max) return 0;
    }
    for (i = 0, at = 5; i < cfg->setting_count; ++i, at += 2)
        cfg->values[i] = (unsigned short)(bytes[at] | ((unsigned int)bytes[at + 1] << 8));
    return 1;
}

#endif

static void number(char text[6], unsigned short value)
{
    unsigned int i = 0, j;
    char reverse[5];
    do { reverse[i++] = (char)('0' + value % 10); value /= 10; } while (value);
    for (j = 0; j < i; ++j) text[j] = reverse[i - j - 1];
    text[i] = '\0';
}

int retro_options_run(const RetroCfg *cfg)
{
    unsigned short previous[32], value;
    unsigned char selected = 0, start, i, row;
    char digits[6], line[31];
    const char *display;
    int key;
    memcpy(previous, cfg->values, cfg->setting_count * sizeof(unsigned short));
    for (;;) {
        CLEAR();
        TEXT(1, 0, "Options");
        start = selected >= 10 ? selected - 9 : 0;
        for (i = start, row = 2; i < cfg->setting_count && row < 12; ++i, ++row) {
            value = cfg->values[i];
            if (cfg->settings[i].type == RETRO_CFG_CHOICE) display = cfg->settings[i].choices[value];
            else if (cfg->settings[i].type == RETRO_CFG_BOOL) display = value ? "On" : "Off";
            else { number(digits, value); display = digits; }
            line[0] = i == selected ? '>' : ' ';
            line[1] = ' ';
            strncpy(line + 2, cfg->settings[i].label, 17); line[19] = '\0';
            strcat(line, ": ");
            strncat(line, display, 9);
            TEXT(0, row, line);
        }
        TEXT(0, 13, "W/S select  A/D change");
        TEXT(0, 14, "Enter apply  Esc cancel");
        PRESENT();
        retro_input_poll();
        key = retro_input_key();
        if (key == 13) return 1;
        if (retro_input_quit()) {
            memcpy(cfg->values, previous, cfg->setting_count * sizeof(unsigned short));
            return 0;
        }
        if (!cfg->setting_count) continue;
        if ((key == 87 || key == RETRO_CFG_UP) && selected) --selected;
        else if ((key == 83 || key == RETRO_CFG_DOWN) && selected + 1 < cfg->setting_count) ++selected;
        else if (key == 65 || key == RETRO_CFG_LEFT) {
            if (cfg->values[selected] > cfg->settings[selected].min) --cfg->values[selected];
            else cfg->values[selected] = cfg->settings[selected].max;
        } else if (key == 68 || key == RETRO_CFG_RIGHT) {
            if (cfg->values[selected] < cfg->settings[selected].max) ++cfg->values[selected];
            else cfg->values[selected] = cfg->settings[selected].min;
        }
    }
}
