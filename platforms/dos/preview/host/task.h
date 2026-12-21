#ifndef PREVIEW_TASK_H
#define PREVIEW_TASK_H
#include "FreeRTOS.h"
/* The preview host ends the process on the first delay: the form is drawn by then. */
void vTaskDelay(TickType_t ticks);
#endif
