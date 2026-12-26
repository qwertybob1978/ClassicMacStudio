#ifndef DWM_BENCH_H
#define DWM_BENCH_H

/* Drawing times for test scripts, see dwm_bench.c. */
int dwm_bench_settled(unsigned ticks);
void dwm_bench_mark(const char *label);
void dwm_bench_presented(void);

#endif
