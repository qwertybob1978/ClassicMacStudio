# 10. Designing a multitasking program

## Goal

At the end you can split a program into tasks with clear owners, and explain how the Panels shell is built.

## Words you need

- **Owner**: the one task that may use a piece of data or a device.
- **Pipeline**: a chain of tasks where each sends its result to the next.

## Questions to ask

1. What must react quickly? Give it a higher priority.
2. What may take a long time? Give it its own task, at a low priority.
3. Who owns each piece of data and each device? One owner each is best.
4. How do the tasks talk? Queues and notifications before shared variables.
5. How does each task end?

Fewer tasks are better. Each task costs a stack, and each link between tasks is a place for faults.

## Input, model, view

<!-- program: c10/c10.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"

static QueueHandle_t keys;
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
        (void)xQueueSend(pictures, &total, portMAX_DELAY);
        if (value == 0) {
            vTaskDelete(NULL);
        }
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
    pictures = xQueueCreate(4, sizeof(int));
    if (keys == NULL || pictures == NULL) {
        return 1;
    }
    xTaskCreate(view_task, "view", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    xTaskCreate(model_task, "model", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    xTaskCreate(input_task, "input", configMINIMAL_STACK_SIZE, NULL, 3, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c10 -->
```text
total is now 5
total is now 12
total is now 10
total is now 10
```

No variable is shared. Each task can be read alone. The last message, 0, tells the model to stop.

## The Panels shell

Panels follows the same ideas, at a larger size:

- One **shell task** (priority 2) owns the screen, the keyboard, the mouse and the windows.
- Every program is a task at priority 1 with a queue of events.
- LVGL has one lock, `dwm_lock()`.
- A program that does not answer "close" within three seconds is deleted by the shell.

The shell starts a program like this:

<!-- quote: platforms/dos/desktop/dwm_shell.c -->
```c
    if (xTaskCreate(program_task, app->id, app->stack_words, slot, 1, &slot->task) != pdPASS) {
```

[dos-multitasking.md](../../dos-multitasking.md) describes the design and its limits.

## Follow along

Save the program as `c10.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c10.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c10
```

Then draw the tasks and queues of Panels on paper: boxes for tasks, arrows for messages. Compare your drawing with
`platforms/dos/desktop/dwm_shell.c`.

## Exercises

1. Add a step between model and view that doubles each total, as its own task. **Check:** the view prints 10, 24, 20,
   20 and no other task changes.
2. Design a program that copies a file and shows the progress, with a "stop" key. Write down its tasks, priorities and
   messages.

## Common mistakes

- One task for every small thing.
- Two owners of one device, "only for a moment".

## Solutions

[Solutions for chapter 10](solutions/10-design.md).

[Previous chapter](09-dos-and-re-entrancy.md) | [Course index](README.md) | [Next chapter](11-measuring.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
