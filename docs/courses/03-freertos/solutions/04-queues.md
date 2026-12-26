# Solutions for chapter 4: Queues

## Exercise 1

<!-- program: s04/s04.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"

enum { EV_KEY, EV_CLOSE };

typedef struct Event {
    int type;
    int code;
} Event;

static QueueHandle_t events;

static void producer(void *parameters)
{
    Event event;
    int i;

    (void)parameters;
    event.type = EV_KEY;
    for (i = 1; i <= 5; ++i) {
        event.code = i;
        printf("send %d %s\n", i,
               xQueueSend(events, &event, portMAX_DELAY) == pdPASS ? "ok" : "queue full");
    }
    event.type = EV_CLOSE;
    (void)xQueueSend(events, &event, portMAX_DELAY);
    printf("close sent\n");
    vTaskDelete(NULL);
}

static void consumer(void *parameters)
{
    Event event;

    (void)parameters;
    for (;;) {
        (void)xQueueReceive(events, &event, portMAX_DELAY);
        if (event.type == EV_CLOSE) {
            printf("got close\n");
            vTaskEndScheduler();
        }
        printf("got key %d\n", event.code);
    }
}

int main(void)
{
    events = xQueueCreate(3, sizeof(Event));
    if (events == NULL) {
        return 1;
    }
    xTaskCreate(consumer, "window", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    xTaskCreate(producer, "shell", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: s04 -->
```text
send 1 ok
send 2 ok
send 3 ok
send 4 ok
got key 1
send 5 ok
got key 2
close sent
got key 3
got key 4
got key 5
got close
```

The producer blocks on the fourth send. Each time the consumer takes an item, the producer wakes, sends, and prints
before the consumer prints.

## Exercise 2

The shell draws the screen and reads the input for all programs. If it waited for one busy program to read its events,
the whole desktop would stop.

[Back to the chapter](../04-queues.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
