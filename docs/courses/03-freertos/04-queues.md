# 4. Queues

## Goal

At the end you can pass messages between tasks with a queue and handle a full queue.

## Words you need

- **Queue**: a list of fixed size where one task puts items at one end and another takes them from the other.
- **Message**: one item in a queue. The queue keeps a **copy** of it.
- **Block time**: how long a call may wait before it gives up.

## Why queues

Two tasks that share variables can disturb each other (chapter 6). A queue lets them work together without sharing: one
sends a copy, the other receives it. A receiver that finds the queue empty blocks and uses no processor time.

## The events of a Panels window

Each window of Panels has a queue of events: keys, clicks, commands and "close". An event is this structure:

<!-- quote: platforms/dos/desktop/dwm.h -->
```c
typedef struct DwmEvent {
    unsigned char type;
    int code;
    int x, y;
} DwmEvent;
```

The shell sends events without waiting (block time 0). A "close" event goes to the **front** of the queue, so a program
sees it first:

<!-- quote: platforms/dos/desktop/dwm_shell.c -->
```c
    if (type == DWM_EV_CLOSE) {
        window->closing = 1;
        window->close_tick = xTaskGetTickCount();
        (void)xQueueSendToFront(window->queue, &event, 0);
        return;
    }
    (void)xQueueSend(window->queue, &event, 0);
```

A program receives with `dwm_wait`, which calls `xQueueReceive`.

## Full queues

<!-- program: c04/c04.c rtos -->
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
               xQueueSend(events, &event, 0) == pdPASS ? "ok" : "queue full");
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

<!-- output: c04 -->
```text
send 1 ok
send 2 ok
send 3 ok
send 4 queue full
send 5 queue full
close sent
got key 1
got key 2
got key 3
got close
```

The queue holds three events. The producer has the higher priority, so nothing is taken out while it sends. With block
time 0 the fourth and fifth events are lost, and the program knows it. The close event is sent with `portMAX_DELAY`
(wait for ever), so it arrives. When the consumer takes one item, the producer wakes at once, because it is more
important.

## Follow along

Save the program as `c04.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c04.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c04
```

Change the queue length from 3 to 8. Predict the output first.

## Exercises

1. Send all five keys with block time `portMAX_DELAY`. Predict the order of the lines before you run it. **Check:** no
   line says `queue full`, and all five keys arrive.
2. The shell of Panels sends with block time 0. Why must it not wait?

## Common mistakes

- Sending a pointer to a local variable. The queue copies the pointer, not the data. When the receiver reads it, the
  variable may be gone. Send the data itself, or use memory that stays.
- Ignoring the result of `xQueueSend`. A lost message is then silent.

## Solutions

[Solutions for chapter 4](solutions/04-queues.md).

[Previous chapter](03-time.md) | [Course index](README.md) | [Next chapter](05-mutexes.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
