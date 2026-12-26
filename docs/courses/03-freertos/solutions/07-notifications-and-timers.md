# Solutions for chapter 7: Task notifications and software timers

## Exercise 1

<!-- program: s07/s07.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "timers.h"

static TaskHandle_t worker_handle;

static void every_five(TimerHandle_t timer)
{
    (void)timer;
    (void)xTaskNotifyGive(worker_handle);
}

static void once(TimerHandle_t timer)
{
    (void)timer;
    printf("one-shot timer at tick %u\n", (unsigned)xTaskGetTickCount());
}

static void worker(void *parameters)
{
    unsigned long waiting;

    (void)parameters;
    vTaskDelay(17);             /* too busy to listen for a while */
    waiting = ulTaskNotifyTake(pdTRUE, portMAX_DELAY);
    printf("%lu timer periods passed\n", waiting);
    vTaskEndScheduler();
}

int main(void)
{
    TimerHandle_t periodic;
    TimerHandle_t single;

    xTaskCreate(worker, "worker", configMINIMAL_STACK_SIZE, NULL, 2, &worker_handle);
    periodic = xTimerCreate("five", 5, pdTRUE, NULL, every_five);
    single = xTimerCreate("once", 12, pdFALSE, NULL, once);
    if (periodic == NULL || single == NULL) {
        return 1;
    }
    (void)xTimerStart(periodic, 0);
    (void)xTimerStart(single, 0);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: s07 -->
```text
one-shot timer at tick 12
3 timer periods passed
```

The timer fired at ticks 5, 10 and 15. The notifications were counted, not lost.

## Exercise 2

`printf` needs stack space and time, and in DOS it calls the system. All callbacks share the stack and the time of the
timer task. Keep callbacks to a signal.

[Back to the chapter](../07-notifications-and-timers.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
