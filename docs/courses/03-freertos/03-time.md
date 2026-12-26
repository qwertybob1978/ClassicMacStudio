# 3. The tick, delays and periodic work

## Goal

At the end you can do work at a fixed rate and explain the difference between `vTaskDelay` and `vTaskDelayUntil`.

## Words you need

- **Tick**: a timer interrupt that happens at a fixed rate. The kernel counts ticks.
- **Interrupt**: a signal from hardware that makes the processor run a special function at once.
- **Period**: the time between two starts of repeated work.
- **Drift**: the slow moving of a schedule that should be fixed.

## The tick

The kernel measures time in ticks. `configTICK_RATE_HZ` sets how many there are per second: 18 in this course, 72 in
Panels. A delay can only be a whole number of ticks. At 18 Hz one tick is about 55 milliseconds.

The type of the tick count is 16 bits wide here, so it goes back to 0 after 65535. Compare times by subtracting them,
`(TickType_t)(now - start) >= period`, and the result stays correct across that point.

## Two ways to wait

`vTaskDelay(9)` waits 9 ticks **from now**. If the work before it takes 3 ticks, the period is 12.
`vTaskDelayUntil(&wake, 9)` waits until 9 ticks **after the last wake time**. The period stays 9.

<!-- program: c03/c03.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

/* Uses the processor for about "ticks" ticks. */
static void busy(int ticks)
{
    TickType_t last = xTaskGetTickCount();

    while (ticks > 0) {
        TickType_t now = xTaskGetTickCount();

        if (now != last) {
            last = now;
            --ticks;
        }
    }
}

static void timing(void *parameters)
{
    TickType_t start;
    TickType_t wake;
    int round;

    (void)parameters;
    vTaskDelay(1);
    start = xTaskGetTickCount();
    for (round = 0; round < 4; ++round) {
        printf("delay  %u\n", (unsigned)(xTaskGetTickCount() - start));
        busy(3);
        vTaskDelay(9);
    }

    vTaskDelay(1);
    start = xTaskGetTickCount();
    wake = start;
    for (round = 0; round < 4; ++round) {
        printf("until  %u\n", (unsigned)(xTaskGetTickCount() - start));
        busy(3);
        vTaskDelayUntil(&wake, 9);
    }
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(timing, "timing", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c03 -->
```text
delay  0
delay  12
delay  24
delay  36
until  0
until  9
until  18
until  27
```

## The Clock of Panels

The Clock does not count ticks to know the time of day. It reads the clock of the PC, so it cannot drift. It only uses a
wait of half a second to decide when to look again:

<!-- quote: platforms/dos/desktop/apps/app_clock.c -->
```c
    do {
        _bios_timeofday(_TIME_GETCLOCK, (long *)&now);
        seconds = now * 10UL / 182UL;
        dwm_lock();
        sprintf(text, "%02lu:%02lu:%02lu", (seconds / 3600UL) % 24UL, (seconds / 60UL) % 60UL, seconds % 60UL);
        dwm_set_text(time_label, text);
        sprintf(text, "up %lu s", (now - start) * 10UL / 182UL);
        dwm_set_text(up_label, text);
        dwm_unlock();
    } while (dwm_wait(window, &event, 500) != DWM_EV_CLOSE);
```

This is a good rule: use delays to decide **when to look**, and a real time source to decide **what time it is**.

## Follow along

Save the program as `c03.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c03.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c03
```

Change `busy(3)` to `busy(10)` and run again. Look at the second list: the work is now longer than the period, so
`vTaskDelayUntil` cannot keep it.

## Exercises

1. Write a task that prints `second 1`, `second 2`, `second 3`, exactly one second apart. **Check:** the lines appear one
   second apart and the program ends.
2. A task waits with `while (xTaskGetTickCount() < end) { }`. The tick count is close to 65535 and `end` has wrapped to a
   small number. What happens? Write the safe form.

## Common mistakes

- Using a busy loop to wait. It keeps the processor from lower priority tasks.
- Expecting `vTaskDelay(1)` to wait one full tick. It waits until the next tick, which may be very soon.

## Solutions

[Solutions for chapter 3](solutions/03-time.md).

[Previous chapter](02-tasks.md) | [Course index](README.md) | [Next chapter](04-queues.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
