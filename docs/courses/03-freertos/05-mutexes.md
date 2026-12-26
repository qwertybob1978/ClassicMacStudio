# 5. Semaphores, mutexes and priority inversion

## Goal

At the end you can protect a shared thing with a mutex and explain priority inversion.

## Words you need

- **Semaphore**: a kernel object that a task takes and another gives. A **binary** semaphore is free or taken.
- **Mutex** (mutual exclusion): a lock that the taking task must give back.
- **Priority inversion**: a high priority task waits, and a middle priority task runs instead of the task that holds
  what the high one needs.
- **Priority inheritance**: the holder of a mutex gets the priority of the task that waits for it, until it gives it back.

## Priority inversion

Three tasks, low, medium and high. Low takes a lock. High wants it and blocks. Now medium wakes. It does not need the
lock, but it is more important than low, so low cannot run and cannot give the lock back. High waits for medium, although
high is more important.

A mutex has priority inheritance. A binary semaphore does not. The program shows both:

<!-- program: c05/c05.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "semphr.h"

static SemaphoreHandle_t lock;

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

static void low(void *parameters)
{
    (void)parameters;
    (void)xSemaphoreTake(lock, portMAX_DELAY);
    busy(6);
    printf("  low gives the lock back\n");
    (void)xSemaphoreGive(lock);
    vTaskDelete(NULL);
}

static void high(void *parameters)
{
    (void)parameters;
    vTaskDelay(1);
    (void)xSemaphoreTake(lock, portMAX_DELAY);
    printf("  high has the lock\n");
    (void)xSemaphoreGive(lock);
    vTaskDelete(NULL);
}

static void medium(void *parameters)
{
    (void)parameters;
    vTaskDelay(2);
    busy(12);
    printf("  medium has finished\n");
    vTaskDelete(NULL);
}

static void scenario(const char *name, SemaphoreHandle_t handle)
{
    printf("%s\n", name);
    lock = handle;
    vTaskDelay(1);              /* start just after a tick */
    xTaskCreate(low, "low", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    xTaskCreate(high, "high", configMINIMAL_STACK_SIZE, NULL, 3, NULL);
    xTaskCreate(medium, "medium", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskDelay(40);
}

static void director(void *parameters)
{
    SemaphoreHandle_t plain;
    SemaphoreHandle_t mutex;

    (void)parameters;
    plain = xSemaphoreCreateBinary();
    mutex = xSemaphoreCreateMutex();
    (void)xSemaphoreGive(plain);
    scenario("binary semaphore", plain);
    scenario("mutex", mutex);
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(director, "direct", configMINIMAL_STACK_SIZE, NULL, 4, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c05 -->
```text
binary semaphore
  medium has finished
  low gives the lock back
  high has the lock
mutex
  low gives the lock back
  high has the lock
  medium has finished
```

Compare the two parts. With the binary semaphore, medium finishes first, and high must wait for it. With the mutex, low
gets the priority of high for a short time. It finishes its work, gives the lock back, and high runs at once. Medium
comes last, as it should.

The function `busy(n)` counts `n` changes of the tick **that the task itself sees**, so it is work for the
processor, not a sleep. The line `vTaskDelay(1)` in `scenario` makes each part start just after a tick. Without it, the
result could depend on chance.

## The lock around LVGL

LVGL, the library that draws the widgets of Panels, must not be used by two tasks at once. Panels has one recursive
mutex for it (**recursive**: the same task may take it twice):

<!-- quote: platforms/dos/desktop/dwm_shell.c -->
```c
void dwm_lock(void) { (void)xSemaphoreTakeRecursive(gui_mutex, portMAX_DELAY); }
void dwm_unlock(void) { (void)xSemaphoreGiveRecursive(gui_mutex); }
```

Every program puts `dwm_lock()` and `dwm_unlock()` around its drawing calls.

## Follow along

Save the program as `c05.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c05.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c05
```

Change `busy(12)` of the medium task to `busy(30)`. Predict which of the two parts changes more.

## Exercises

1. In the semaphore part, how long does high wait, and what decides it? **Check:** print `xTaskGetTickCount()` before
   and after `xSemaphoreTake` in `high`, and change the length of `medium`.
2. Task A takes mutex 1 and then mutex 2. Task B takes mutex 2 and then mutex 1. What can happen? How do you prevent it?

## Common mistakes

- Forgetting to give a mutex back on an early `return`.
- Keeping a lock while the task waits for a key or a long delay.
- Using a binary semaphore as a lock. Use a mutex; keep semaphores for signals.

## Solutions

[Solutions for chapter 5](solutions/05-mutexes.md).

[Previous chapter](04-queues.md) | [Course index](README.md) | [Next chapter](06-critical-sections.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
