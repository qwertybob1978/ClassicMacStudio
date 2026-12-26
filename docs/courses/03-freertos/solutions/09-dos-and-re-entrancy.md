# Solutions for chapter 9: Code that is not re-entrant, DOS included

## Exercise 1

<!-- program: s09/s09.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "semphr.h"

static SemaphoreHandle_t console;
static volatile int finished;

/* One task at a time writes a whole line. */
static void say(const char *text)
{
    (void)xSemaphoreTake(console, portMAX_DELAY);
    while (*text != '\0') {
        putchar(*text++);
        taskYIELD();            /* invite the other task to interfere */
    }
    putchar('\n');
    fflush(stdout);
    (void)xSemaphoreGive(console);
}

static void talker(void *parameters)
{
    int i;

    for (i = 0; i < 3; ++i) {
        say((const char *)parameters);
    }
    if (++finished == 2) {
        vTaskEndScheduler();
    }
    vTaskDelete(NULL);
}

int main(void)
{
    console = xSemaphoreCreateMutex();
    if (console == NULL) {
        return 1;
    }
    xTaskCreate(talker, "one", configMINIMAL_STACK_SIZE, "first line", 1, NULL);
    xTaskCreate(talker, "two", configMINIMAL_STACK_SIZE, "second line", 1, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: s09 -->
```text
first line
first line
first line
second line
second line
second line
```

`taskYIELD()` offers the processor to another task of the same priority. The other task wants the mutex, blocks, and the
first task continues. Remove the two semaphore calls and watch the lines mix.

## Exercise 2

The protection only works when **every** caller uses it. A game or application that was written for plain DOS calls its
file functions without `DOS_BEGIN`, so it can be interrupted in the middle.

[Back to the chapter](../09-dos-and-re-entrancy.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
