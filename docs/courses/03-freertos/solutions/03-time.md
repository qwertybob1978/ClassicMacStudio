# Solutions for chapter 3: The tick, delays and periodic work

## Exercise 1

<!-- program: s03/s03.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

static void seconds(void *parameters)
{
    TickType_t wake = xTaskGetTickCount();
    int second;

    (void)parameters;
    for (second = 1; second <= 3; ++second) {
        vTaskDelayUntil(&wake, configTICK_RATE_HZ);
        printf("second %d\n", second);
    }
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(seconds, "seconds", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: s03 -->
```text
second 1
second 2
second 3
```

## Exercise 2

The loop ends at once, because the current count is already larger than `end`. The safe form subtracts:

```c
TickType_t start = xTaskGetTickCount();

while ((TickType_t)(xTaskGetTickCount() - start) < period) {
    vTaskDelay(1);
}
```

[Back to the chapter](../03-time.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
