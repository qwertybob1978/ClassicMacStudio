#ifndef PANELS_BIOS_H
#define PANELS_BIOS_H
/* The two BIOS services the shared sources use, answered by panels_amiga.c. */
#define _TIME_GETCLOCK 0
#define _KEYBRD_READ   0
#define _KEYBRD_READY  1
/* Ticks of the PC timer (18.2 per second) since midnight. */
int _bios_timeofday(int service, long *ticks);
/* scan code << 8 | character, as the PC keyboard BIOS gives them; 0 when READY and no key waits. */
unsigned _bios_keybrd(unsigned service);
#endif
