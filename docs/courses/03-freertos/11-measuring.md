# 11. Measuring

## Goal

At the end you can measure latency, stack use and processor time, and record figures from Panels.

## Words you need

- **Latency**: the time between an event and the reaction to it.
- **Run time statistics**: the processor time that the kernel records for each task.

## Measure, do not guess

A feeling that "it is fast enough" is not a test. Decide what you measure, and what value is acceptable.

## Latency

The sender puts the current tick count into a queue. The receiver subtracts it from the tick count at reception.

<!-- program: c11/c11.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"

static QueueHandle_t mailbox;
static volatile TickType_t worst;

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

static void receiver(void *parameters)
{
    TickType_t sent;

    (void)parameters;
    for (;;) {
        (void)xQueueReceive(mailbox, &sent, portMAX_DELAY);
        if ((TickType_t)(xTaskGetTickCount() - sent) > worst) {
            worst = (TickType_t)(xTaskGetTickCount() - sent);
        }
    }
}

static void other_work(void *parameters)
{
    (void)parameters;
    for (;;) {
        TickType_t now = xTaskGetTickCount();

        (void)xQueueSend(mailbox, &now, 0);
        busy(6);
        vTaskDelay(4);
    }
}

static void measure(UBaseType_t receiver_priority)
{
    TaskHandle_t first;
    TaskHandle_t second;

    vTaskDelay(1);              /* start just after a tick */
    worst = 0;
    (void)xQueueReset(mailbox);
    xTaskCreate(receiver, "receive", configMINIMAL_STACK_SIZE, NULL, receiver_priority, &first);
    xTaskCreate(other_work, "other", configMINIMAL_STACK_SIZE, NULL, 2, &second);
    vTaskDelay(50);
    printf("receiver priority %u: worst latency %u ticks\n",
           (unsigned)receiver_priority, (unsigned)worst);
    vTaskDelete(first);
    vTaskDelete(second);
    vTaskDelay(2);
}

static void director(void *parameters)
{
    (void)parameters;
    measure(1);
    measure(3);
    vTaskEndScheduler();
}

int main(void)
{
    mailbox = xQueueCreate(2, sizeof(TickType_t));
    if (mailbox == NULL) {
        return 1;
    }
    xTaskCreate(director, "direct", configMINIMAL_STACK_SIZE, NULL, 4, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c11 -->
```text
receiver priority 1: worst latency 6 ticks
receiver priority 3: worst latency 0 ticks
```

With priority 1 the receiver waits until the other task sleeps. With priority 3 it reacts within the same tick. Ticks are
a rough ruler: "0" means "less than one tick".

## Processor time and stack in Panels

Panels switches on run time statistics (`configGENERATE_RUN_TIME_STATS`). The Task Manager shows the share of each task
and its unused stack. You can also record the figures with a script. `DWM.EXE /s FILE` runs commands from a file:

```text
wait 144
stats STATS.TXT
quit
```

Save this as `S.TXT` next to `DWM.EXE` in the `build` folder of your Panels project and run `dwm /s S.TXT` in DOSBox.
`STATS.TXT` lists every task with its state, priority, run time and free stack, and the free memory. One run of the
desktop template gave these lines:

```text
tasks=3 ticks=1231 total_run_time=1274083
task Shell       state=run priority=2 run_time=1126672 stack_free=2089
task taskman     state=ready priority=1 run_time=77206 stack_free=1057
task IDLE        state=ready priority=0 run_time=69321 stack_free=336
```

Your numbers will differ. Here the shell used most of the processor: drawing is expensive on this machine.

## Follow along

Save the program as `c11.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c11.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c11
```

Then run the Panels script above.

## Exercises

1. Measure with a receiver priority of 2, the same as the other task. **Check:** predict first, then run.
2. From the figures above, what share of the run time did the idle task get?

## Common mistakes

- Measuring only the average. The worst case is what a real-time system must meet.
- Printing inside the measured part. It changes the result.

## Solutions

[Solutions for chapter 11](solutions/11-measuring.md).

[Previous chapter](10-design.md) | [Course index](README.md) | [Next chapter](12-porting.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
