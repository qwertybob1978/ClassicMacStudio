/* The native 1-bit canvas of the flight games (flight_mono.c). */
#ifndef CMS_FLIGHT_MONO_H
#define CMS_FLIGHT_MONO_H

#include "flight_edition.h"

/* Provided by the platform file of the project (mars_herc.c or mars_mac1.c). */
extern unsigned char *mars_mono_screen(void);
extern void mars_mono_dirty(short top, short bottom);

extern void flight_mono_blit(short x, short y, unsigned char wbytes, unsigned char h, const unsigned char *image,
                             const unsigned char *mask);

#endif
