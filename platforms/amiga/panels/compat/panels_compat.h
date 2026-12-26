/* Forced into every source of the Amiga build: the 16-bit DOS words the shared Panels sources use. */
#ifndef PANELS_COMPAT_H
#define PANELS_COMPAT_H
#include <string.h>
#define __far
#define __near
#define _fmemset memset
#define _fmemcpy memcpy
#define stricmp strcasecmp
#define strnicmp strncasecmp
#endif
