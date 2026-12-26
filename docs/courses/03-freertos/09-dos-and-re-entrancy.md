# 9. Code that is not re-entrant, DOS included

## Goal

At the end you can recognise code that must not be entered twice, and protect DOS calls.

## Words you need

- **Re-entrant**: a function is re-entrant when it can be called again before the first call has finished, without harm.
- **Library**: ready-made functions that your program uses.

## DOS is not re-entrant

DOS keeps its own data in one place. If a task switch happens in the middle of a DOS call and another task calls DOS,
the data can be damaged. The same is true for many library functions and for the memory manager of expanded memory.

There are two common answers:

1. **Suspend the scheduler** around the call: `vTaskSuspendAll()` and `xTaskResumeAll()`. No other task runs, but
   interrupts still work.
2. **Give the thing to one task.** Other tasks send it requests through a queue (chapter 10).

The File Manager and RetroLink of Panels use the first answer, with two short names:

<!-- quote: platforms/dos/desktop/apps/app_retrolink.c -->
```c
#define DOS_BEGIN vTaskSuspendAll()
#define DOS_END (void)xTaskResumeAll()
```

A program using this must not call a blocking kernel function between the two.

## A log that two tasks write

<!-- program: c09/c09.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

#define LINES 20

static volatile int finished;

/* DOS is not re-entrant: no task switch may happen while a DOS call runs. */
static void log_line(const char *who, int number)
{
    FILE *file;

    vTaskSuspendAll();
    file = fopen("LOG.TXT", "a");
    if (file != NULL) {
        fprintf(file, "%s %d\n", who, number);
        fclose(file);
    }
    (void)xTaskResumeAll();
}

static void writer(void *parameters)
{
    const char *who = (const char *)parameters;
    int i;

    for (i = 1; i <= LINES; ++i) {
        log_line(who, i);
        vTaskDelay(1);
    }
    ++finished;
    vTaskDelete(NULL);
}

static void checker(void *parameters)
{
    FILE *file;
    char who;
    int number;
    int a = 0;
    int b = 0;

    (void)parameters;
    while (finished < 2) {
        vTaskDelay(5);
    }
    vTaskSuspendAll();
    file = fopen("LOG.TXT", "r");
    if (file != NULL) {
        while (fscanf(file, " %c %d", &who, &number) == 2) {
            if (who == 'A') {
                ++a;
            } else if (who == 'B') {
                ++b;
            }
        }
        fclose(file);
    }
    (void)xTaskResumeAll();
    printf("A wrote %d lines, B wrote %d lines\n", a, b);
    vTaskEndScheduler();
}

int main(void)
{
    remove("LOG.TXT");
    xTaskCreate(writer, "writerA", configMINIMAL_STACK_SIZE * 2, "A", 1, NULL);
    xTaskCreate(writer, "writerB", configMINIMAL_STACK_SIZE * 2, "B", 1, NULL);
    xTaskCreate(checker, "check", configMINIMAL_STACK_SIZE * 2, NULL, 2, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c09 -->
```text
A wrote 20 lines, B wrote 20 lines
```

The whole group "open, write, close" is inside one protected section. Suspending only around `fprintf` would not be
enough.

The screen is shared too. In chapter 1 two tasks that woke on the same tick could mix their lines, because `printf` was
interrupted in the middle. The answer for a screen is a mutex around each line, or one task that owns the screen.

## Follow along

Save the program as `c09.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c09.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c09
```

After the program ends, type `type log.txt` in DOSBox. Look at the order of the lines.

## Exercises

1. Write a function `say(text)` that prints a whole line while other tasks try to print too. Protect it with a mutex.
   **Check:** call `taskYIELD()` between the characters; no line may be mixed.
2. Why does Panels say that two programs must not save files at the same moment, although the File Manager uses
   `DOS_BEGIN`?

## Common mistakes

- Protecting the writing but not the opening and closing.
- Calling `vTaskDelay` while the scheduler is suspended.

## Solutions

[Solutions for chapter 9](solutions/09-dos-and-re-entrancy.md).

[Previous chapter](08-memory.md) | [Course index](README.md) | [Next chapter](10-design.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
