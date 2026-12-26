#ifndef DWM_BENCH_H
#define DWM_BENCH_H

/* Drawing times for test scripts, see dwm_bench.c. */
#ifndef __amigaos__
int dwm_bench_settled(unsigned ticks);
void dwm_bench_mark(const char *label);
void dwm_bench_presented(void);
#endif

#ifdef __amigaos__
/* The Amiga build has no benchmark: "settle" does not wait and "mark" writes nothing. */
#define dwm_bench_settled(ticks) 1
#define dwm_bench_mark(label) ((void)0)
#define dwm_bench_presented() ((void)0)
#endif

#endif
