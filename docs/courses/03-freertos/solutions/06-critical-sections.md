# Solutions for chapter 6: Critical sections and interrupts

## Exercise 1

<!-- program: s06/s06.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "semphr.h"

#define ROUNDS 20

static volatile int shared;
static int protect;
static volatile int finished;
static SemaphoreHandle_t lock;

static void adder(void *parameters)
{
    int i;

    (void)parameters;
    for (i = 0; i < ROUNDS; ++i) {
        if (protect) {
            vTaskDelay(1);
            taskENTER_CRITICAL();
            ++shared;
            taskEXIT_CRITICAL();
        } else {
            int copy;

            (void)xSemaphoreTake(lock, portMAX_DELAY);
            copy = shared;
            vTaskDelay(1);              /* the other task must wait for the lock */
            shared = copy + 1;
            (void)xSemaphoreGive(lock);
        }
    }
    ++finished;
    vTaskDelete(NULL);
}

static void run(int with_protection)
{
    shared = 0;
    finished = 0;
    protect = with_protection;
    xTaskCreate(adder, "a", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    xTaskCreate(adder, "b", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    while (finished < 2) {
        vTaskDelay(1);
    }
    printf("with a mutex: %d of %d\n", shared, 2 * ROUNDS);
}

static void director(void *parameters)
{
    (void)parameters;
    lock = xSemaphoreCreateMutex();
    run(0);
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(director, "direct", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: s06 -->
```text
with a mutex: 40 of 40
```

A critical section promises that no other code runs until it ends. A delay hands the processor to another task, which
breaks that promise, and FreeRTOS does not allow calls that can block inside a critical section. A mutex keeps only the
other users of the data out. The rest of the system continues.

## Exercise 2

The byte is read from the port and thrown away. Reading it is necessary, or the port keeps asking. The protocol of
RetroLink checks its frames, so a damaged frame is detected and not used.

[Back to the chapter](../06-critical-sections.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
