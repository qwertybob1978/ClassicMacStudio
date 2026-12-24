#ifndef CMS_RISCOS_TIME_H
#define CMS_RISCOS_TIME_H
typedef unsigned long time_t;
typedef unsigned long clock_t;
#define CLOCKS_PER_SEC 100
time_t time(time_t *out);
clock_t clock(void);
#endif
