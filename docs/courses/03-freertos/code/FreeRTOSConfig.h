/* FreeRTOS settings for the programs of course 3: 16-bit DOS, built with Open Watcom in the large model.
 * The settings follow platforms/dos/runtime/FreeRTOSConfig.h; the course switches on the features it teaches. */
#ifndef FREERTOS_CONFIG_H
#define FREERTOS_CONFIG_H

#include <conio.h>
#include <i86.h>

#define configCPU_CLOCK_HZ                     ( ( unsigned long ) 4772727UL )
#define configTICK_RATE_HZ                     18U
#define configUSE_PREEMPTION                   1
#define configUSE_TIME_SLICING                 1
#define configMAX_PRIORITIES                   5U
#define configMINIMAL_STACK_SIZE               512U
#define configMAX_TASK_NAME_LEN                8U
#define configTICK_TYPE_WIDTH_IN_BITS          TICK_TYPE_WIDTH_16_BITS
#define configIDLE_SHOULD_YIELD                1
#define configUSE_PORT_OPTIMISED_TASK_SELECTION 0

#define configSUPPORT_STATIC_ALLOCATION        0
#define configSUPPORT_DYNAMIC_ALLOCATION       1
#define configTOTAL_HEAP_SIZE                  ( ( size_t ) 24000U )

#define configUSE_MUTEXES                      1
#define configUSE_COUNTING_SEMAPHORES          1
#define configUSE_TASK_NOTIFICATIONS           1
#define configUSE_TIMERS                       1
#define configTIMER_TASK_PRIORITY              3
#define configTIMER_QUEUE_LENGTH               4
#define configTIMER_TASK_STACK_DEPTH           512U

#define configUSE_IDLE_HOOK                    0
#define configUSE_TICK_HOOK                    0
#define configUSE_MALLOC_FAILED_HOOK           1
#define configCHECK_FOR_STACK_OVERFLOW         2
#define configUSE_TRACE_FACILITY               1

#define INCLUDE_vTaskDelay                     1
#define INCLUDE_vTaskDelayUntil                1
#define INCLUDE_vTaskDelete                    1
#define INCLUDE_vTaskSuspend                   1
#define INCLUDE_vTaskPrioritySet               1
#define INCLUDE_uxTaskPriorityGet              1
#define INCLUDE_vTaskEndScheduler              1
#define INCLUDE_uxTaskGetStackHighWaterMark    1
#define INCLUDE_eTaskGetState                  1

#endif
