#ifndef CMS_RETRO_SEGA_H
#define CMS_RETRO_SEGA_H

/* The Sega Master System and Game Gear as ClassicStudio's runtime uses them: SMSlib (part of devkitSMS, shipped with
 * Z88DK) for the video processor, sprites, pads and interrupts, and a few ports of its own. */
#include <arch/sms/SMSlib.h>
#include <stdlib.h>

/* The crt counts video frames here. */
extern volatile unsigned int timer;

#define SEGA_PSG(value) outp(0x7F, (value))

/* Buttons of sega_pad(). Start is the console's Pause button on the Master System. */
#define SEGA_UP    0x01
#define SEGA_DOWN  0x02
#define SEGA_LEFT  0x04
#define SEGA_RIGHT 0x08
#define SEGA_1     0x10
#define SEGA_2     0x20

/* The buttons of the first pad that were held at the last vertical blank. */
static unsigned char sega_pad(void)
{
    return (unsigned char)(SMS_getKeysStatus() & 0x3F);
}

/* 1 once for every press of Start (Game Gear) or Pause (Master System). */
static unsigned char sega_start(void)
{
#ifdef __GAMEGEAR__
    static unsigned char was;
    unsigned char now = (unsigned char)((inp(0x00) & 0x80) == 0), pressed = (unsigned char)(now && !was);
    was = now;
    return pressed;
#else
    if (!SMS_queryPauseRequested()) return 0;
    SMS_resetPauseRequest();
    return 1;
#endif
}

#endif
