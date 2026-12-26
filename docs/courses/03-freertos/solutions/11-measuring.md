# Solutions for chapter 11: Measuring

## Exercise 1

<!-- program: s11/s11.c rtos -->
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
    measure(2);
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

<!-- output: s11 -->
```text
receiver priority 2: worst latency 1 ticks
```

Tasks of equal priority share the processor tick by tick, so the receiver waits at most about one tick.

## Exercise 2

69321 / 1274083 is about 5 percent.

[Back to the chapter](../11-measuring.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
