#ifndef PANELS_FREERTOS_H
#define PANELS_FREERTOS_H

/*
 * The part of the FreeRTOS interface that Panels uses, for the Amiga (panels_rtos.c). The tasks are cooperative and all
 * live in one AmigaDOS process: a task runs until it waits (a queue, a delay, the recursive mutex). So every task may
 * call dos.library, on Kickstart 1.3 too, and Exec goes on multitasking the rest of the machine. A program that loops
 * without ever waiting holds up the desktop.
 */

#include <stddef.h>

typedef unsigned long TickType_t;
typedef long BaseType_t;
typedef unsigned long UBaseType_t;
typedef struct PanelsTask *TaskHandle_t;
typedef struct PanelsQueue *QueueHandle_t;
typedef struct PanelsMutex *SemaphoreHandle_t;
typedef void (*TaskFunction_t)(void *);

#define pdFALSE 0
#define pdTRUE  1
#define pdPASS  1
#define pdFAIL  0
#define portMAX_DELAY 0xFFFFFFFFUL
#define configTICK_RATE_HZ 50          /* DateStamp's ticks */

void *pvPortMalloc(size_t size);
void vPortFree(void *block);

#endif
