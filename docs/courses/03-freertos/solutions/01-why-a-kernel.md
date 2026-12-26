# Solutions for chapter 1: Why a real-time kernel

## Exercise 1

The second and third task start later than the first, each by 3 ticks:

<!-- program: s01/s01.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

static void print_three(void *parameters)
{
    const char *name = (const char *)parameters;
    int round;

    for (round = 1; round <= 3; ++round) {
        printf("%s %d\n", name, round);
        vTaskDelay(9);
    }
    vTaskDelete(NULL);
}

static void start_at_3(void *parameters)
{
    vTaskDelay(3);
    print_three(parameters);
}

static void start_at_6(void *parameters)
{
    vTaskDelay(6);
    print_three(parameters);
}

static void finish(void *parameters)
{
    (void)parameters;
    vTaskDelay(40);
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(print_three, "ping", configMINIMAL_STACK_SIZE, "ping", 1, NULL);
    xTaskCreate(start_at_3, "pong", configMINIMAL_STACK_SIZE, "pong", 1, NULL);
    xTaskCreate(start_at_6, "pang", configMINIMAL_STACK_SIZE, "pang", 1, NULL);
    xTaskCreate(finish, "end", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    printf("back in DOS\n");
    return 0;
}
```

<!-- output: s01 -->
```text
ping 1
pong 1
pang 1
ping 2
pong 2
pang 2
ping 3
pong 3
pang 3
back in DOS
```

## Exercise 2

Nothing calls `vTaskEndScheduler`. When the two printing tasks are deleted, only the kernel's **idle task** is left. It
runs when no other task can. The scheduler keeps running, so `main` never continues.

[Back to the chapter](../01-why-a-kernel.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
