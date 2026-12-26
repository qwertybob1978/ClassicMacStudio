/* ss_term_cc65.c - terminal layer on cc65 conio: Commodore 64, Commodore 128 (40 or 80 columns), Apple II, Atari
   8-bit and VIC-20. */
#include <conio.h>
#include <string.h>
#if defined(__APPLE2ENH__)
#include <apple2enh.h>
#endif
#if defined(__C64__) || defined(__C128__) || defined(__VIC20__)
#include <cbm.h>
#endif
#include "ss_term.h"
#ifdef DUAL_SCREEN
#include "dualscreen.h"
#endif
#ifdef __C128__
#include <c128.h>
#endif

void term_init(void)
{
#if defined(__APPLE2ENH__)
    videomode(VIDEOMODE_80COL);
#endif
#ifdef DUAL_SCREEN
    videomode(VIDEOMODE_80COL);                   /* the application's screen; the manual is on the other */
#endif
#ifdef TERM_C128_80
    videomode(VIDEOMODE_80COL);                   /* also when the machine started on the 40 column screen */
#endif
#if defined(__C128__) && !defined(DUAL_SCREEN)
    {
        unsigned char x, y;
        screensize(&x, &y);
        if (x == 80) { fast(); }                  /* 2 MHz: the 40 column chip is not shown */
    }
#endif
    clrscr();
    cursor(0);
#if defined(__C64__) || defined(__C128__)
    bgcolor(COLOR_BLACK);
    bordercolor(COLOR_BLACK);
    textcolor(COLOR_WHITE);
#elif defined(__VIC20__)
    bgcolor(COLOR_BLUE);
    bordercolor(COLOR_BLUE);
    textcolor(COLOR_WHITE);
#endif
}

void term_mixed_case(void)
{
#if defined(__VIC20__) || defined(__C64__) || defined(__C128__)
    cbm_k_bsout(14);                              /* the lower / upper case character set */
#endif
}

void term_done(void)
{
#ifdef __C128__
    slow();
#endif
    revers(0);
    cursor(1);
    clrscr();
}

int term_width(void)
{
    unsigned char x, y;
    screensize(&x, &y);
    return x;
}

int term_height(void)
{
    unsigned char x, y;
    screensize(&x, &y);
    return y;
}

void term_clear(void)
{
    clrscr();
}

void term_at(int x, int y, const char *text, int inverse)
{
    revers((unsigned char)inverse);
    gotoxy((unsigned char)x, (unsigned char)y);
    cputs(text);
    revers(0);
}

int term_key(void)
{
    int key;
#ifdef SS_DEMO
    /* Test builds only: scripted keystrokes (term key codes) are returned before the real keyboard is read. */
#include "ss_demo.h"
    static const char *demo = SS_DEMO_KEYS;
    if (*demo != 0) { return (unsigned char)*demo++; }
#endif
    key = cgetc();
#ifdef DUAL_SCREEN
    /* The manual pages and the REU slots have the function keys; a loaded document makes the caller draw again. */
    {
        unsigned char used = ds_key((unsigned char)key);
        if (used == DS_LOADED) { return 0; }
        if (used == DS_HANDLED) { return term_key(); }
    }
#endif
#ifdef CH_CURS_UP
    if (key == CH_CURS_UP) { return K_UP; }
#endif
#ifdef CH_CURS_DOWN
    if (key == CH_CURS_DOWN) { return K_DOWN; }
#endif
#ifdef CH_CURS_LEFT
    if (key == CH_CURS_LEFT) { return K_LEFT; }
#endif
#ifdef CH_CURS_RIGHT
    if (key == CH_CURS_RIGHT) { return K_RIGHT; }
#endif
#ifdef CH_DEL
    if (key == CH_DEL) { return K_BS; }
#endif
#ifdef CH_HOME
    if (key == CH_HOME) { return K_HOME; }
#endif
#ifdef CH_ENTER
    if (key == CH_ENTER) { return K_ENTER; }    /* the Atari's RETURN is 0x9B, not 0x0D */
#endif
#ifdef CH_ESC
    if (key == CH_ESC) { return K_ESC; }
#endif
#if defined(__C64__) || defined(__C128__)
    if (key == 0x03) { return K_ESC; }          /* RUN/STOP cancels */
#elif defined(__VIC20__)
    if (key == 0x03) { return K_ESC; }          /* RUN/STOP cancels */
#endif
#ifndef __ATARI__
    if (key == 0x7F) { return K_BS; }           /* the Atari's 0x7F is the TAB key */
#endif
    if (key == 0x05) { return K_UP; }            /* WordStar diamond: ^E ^X ^S ^D */
    if (key == 0x18) { return K_DOWN; }
    if (key == 0x04) { return K_RIGHT; }
    return key;
}

const char *term_name(void)
{
#if defined(__C128__)
    return "COMMODORE 128";
#elif defined(__C64__)
    return "COMMODORE 64";
#elif defined(__APPLE2ENH__)
    return "APPLE IIE";
#elif defined(__PET__)
    return "COMMODORE PET";
#elif defined(__PLUS4__) || defined(__C16__)
    return "COMMODORE TED";
#elif defined(__TELESTRAT__)
    return "ORIC TELESTRAT";
#elif defined(__ATARI__)
    return "ATARI";
#elif defined(__VIC20__)
    return "VIC-20";
#else
    return "APPLE II";
#endif
}
