/* What happens when the kernel finds a fault. Both functions stop the program with a message. */
#include <stdio.h>
#include <stdlib.h>
#include "FreeRTOS.h"
#include "task.h"

void vApplicationMallocFailedHook(void)
{
    printf("FreeRTOS heap is full\n");
    exit(2);
}

void vApplicationStackOverflowHook(TaskHandle_t task, char *name)
{
    (void)task;
    printf("stack overflow in %s\n", name);
    exit(3);
}
