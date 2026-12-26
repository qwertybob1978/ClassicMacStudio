# 7. Task notifications and software timers

## Goal

At the end you can wake a task with a notification and run short periodic work with a software timer.

## Words you need

- **Task notification**: a small signal that is sent straight to one task.
- **Software timer**: a kernel object that calls your function after a time.
- **Callback**: a function that you give to other code so that it can call it later.
- **One-shot** timer: it runs once. **Auto-reload** timer: it repeats.

## Notifications

Every task has a notification value built in. `xTaskNotifyGive(task)` adds one. `ulTaskNotifyTake(pdTRUE,
portMAX_DELAY)` waits until the value is not zero, returns it, and sets it to zero. A notification is smaller and faster
than a semaphore, but only one task can receive it.

## Software timers

The kernel has one **timer task**. It runs your callbacks. So a callback must be short and must not wait: while it runs,
all other timers wait.

<!-- program: c07/c07.c rtos -->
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
    int job;

    (void)parameters;
    for (job = 1; job <= 4; ++job) {
        (void)ulTaskNotifyTake(pdTRUE, portMAX_DELAY);
        printf("job %d at tick %u\n", job, (unsigned)xTaskGetTickCount());
    }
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

<!-- output: c07 -->
```text
job 1 at tick 5
job 2 at tick 10
one-shot timer at tick 12
job 3 at tick 15
job 4 at tick 20
```

The periodic timer only signals. The worker task does the job. This is the safe pattern: **the timer says when, a task
does the work**.

Panels does not use software timers (`configUSE_TIMERS` is 0 in its settings). Its small background jobs run in the loop
of the shell, for example closing a program that did not react to "close". That saves a task and its stack. It is a fair
choice when one loop already runs often.

## Follow along

Save the program as `c07.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c07.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c07
```

Change `pdTRUE` in `xTimerCreate("five", ...)` to `pdFALSE`. The worker waits for jobs 2, 3 and 4 for ever. Add a time
limit to `ulTaskNotifyTake` and print a message when nothing arrives.

## Exercises

1. Let the worker sleep for 17 ticks before it takes the notification. How many periods does one `ulTaskNotifyTake`
   report? **Check:** print the value it returns.
2. Why is `printf` in a timer callback a risk, even though the program above does it once?

## Common mistakes

- Calling `vTaskDelay` in a timer callback.
- Forgetting that the timer task has a priority too (`configTIMER_TASK_PRIORITY`). A lower one delays all timers.

## Solutions

[Solutions for chapter 7](solutions/07-notifications-and-timers.md).

[Previous chapter](06-critical-sections.md) | [Course index](README.md) | [Next chapter](08-memory.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
