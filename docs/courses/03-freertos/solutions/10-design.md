# Solutions for chapter 10: Designing a multitasking program

## Exercise 1

<!-- program: s10/s10.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"

static QueueHandle_t keys;
static QueueHandle_t totals;
static QueueHandle_t pictures;

/* Input: turns the outside world into messages. */
static void input_task(void *parameters)
{
    static const int script[] = { 5, 7, -2, 0 };
    int i;

    (void)parameters;
    for (i = 0; i < 4; ++i) {
        vTaskDelay(3);
        (void)xQueueSend(keys, &script[i], portMAX_DELAY);
    }
    vTaskDelete(NULL);
}

/* Model: the only owner of the data. */
static void model_task(void *parameters)
{
    int total = 0;
    int value;

    (void)parameters;
    for (;;) {
        (void)xQueueReceive(keys, &value, portMAX_DELAY);
        total += value;
        (void)xQueueSend(totals, &total, portMAX_DELAY);
        if (value == 0) {
            vTaskDelete(NULL);
        }
    }
}

/* A new step: it changes messages and touches nothing else. */
static void double_task(void *parameters)
{
    int total;

    (void)parameters;
    for (;;) {
        (void)xQueueReceive(totals, &total, portMAX_DELAY);
        total *= 2;
        (void)xQueueSend(pictures, &total, portMAX_DELAY);
    }
}

/* View: the only task that writes to the screen. */
static void view_task(void *parameters)
{
    int total;
    int count;

    (void)parameters;
    for (count = 0; count < 4; ++count) {
        (void)xQueueReceive(pictures, &total, portMAX_DELAY);
        printf("total is now %d\n", total);
    }
    vTaskEndScheduler();
}

int main(void)
{
    keys = xQueueCreate(4, sizeof(int));
    totals = xQueueCreate(4, sizeof(int));
    pictures = xQueueCreate(4, sizeof(int));
    if (keys == NULL || totals == NULL || pictures == NULL) {
        return 1;
    }
    xTaskCreate(view_task, "view", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    xTaskCreate(model_task, "model", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    xTaskCreate(double_task, "double", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    xTaskCreate(input_task, "input", configMINIMAL_STACK_SIZE, NULL, 3, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: s10 -->
```text
total is now 10
total is now 24
total is now 20
total is now 20
```

## Exercise 2

One possible design. A copy task (priority 1) reads and writes one block at a time and sends a "percent done" message
after each block. A user interface task (priority 2) owns the screen and keyboard. It shows the messages and, on the
stop key, sends a notification to the copy task. The copy task looks for it between blocks, closes both files and removes
the incomplete copy. Only the copy task calls the DOS file functions.

[Back to the chapter](../10-design.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
