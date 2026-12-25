#ifndef FREERTOS_CONFIG_H
#define FREERTOS_CONFIG_H

/* FreeRTOS configuration of the DOS desktop (16-bit real mode, 8088 and later). */

#include <conio.h>
#include <i86.h>
#include <stddef.h>

#define configCPU_CLOCK_HZ                          ( ( unsigned long ) 4772727UL )
/* 72 Hz: four ticks per DOS tick, so the BIOS clock keeps its 18.2 Hz. */
#define configTICK_RATE_HZ                          72U
#define configUSE_PREEMPTION                        1
#define configUSE_TIME_SLICING                      1
#define configUSE_TICKLESS_IDLE                     0
#define configUSE_PORT_OPTIMISED_TASK_SELECTION     0
#define configMAX_PRIORITIES                        4U
#define configMINIMAL_STACK_SIZE                    384U
#define configMAX_TASK_NAME_LEN                     12U
#define configTICK_TYPE_WIDTH_IN_BITS               TICK_TYPE_WIDTH_16_BITS
#define configIDLE_SHOULD_YIELD                     1
#define configSTACK_DEPTH_TYPE                      unsigned short

#define configSUPPORT_STATIC_ALLOCATION             0
#define configSUPPORT_DYNAMIC_ALLOCATION            1
#define configTOTAL_HEAP_SIZE                       ( ( size_t ) 0 )   /* heap_3: the C far heap */

#define configUSE_TIMERS                            0
#define configUSE_MUTEXES                           1
#define configUSE_RECURSIVE_MUTEXES                 1
#define configUSE_COUNTING_SEMAPHORES               0
#define configUSE_TASK_NOTIFICATIONS                1
#define configUSE_CO_ROUTINES                       0
#define configNUM_THREAD_LOCAL_STORAGE_POINTERS     1

#define configUSE_IDLE_HOOK                         0
#define configUSE_TICK_HOOK                         0
#define configUSE_MALLOC_FAILED_HOOK                0
#define configCHECK_FOR_STACK_OVERFLOW              2
#define configUSE_STATS_FORMATTING_FUNCTIONS        0
#define configQUEUE_REGISTRY_SIZE                   0U

/* Task Manager: task list, states and run time of every task. */
#define configUSE_TRACE_FACILITY                    1
#define configGENERATE_RUN_TIME_STATS               1
#define configRUN_TIME_COUNTER_TYPE                 unsigned long
extern unsigned long dwm_run_time_counter( void );
#define portCONFIGURE_TIMER_FOR_RUN_TIME_STATS()
#define portGET_RUN_TIME_COUNTER_VALUE()            dwm_run_time_counter()

/* EMS task memory: the task switched in gets its own pages in the page frame. */
extern void dwm_task_switched_in( void * pvTag );
#define traceTASK_SWITCHED_IN()                     dwm_task_switched_in( pxCurrentTCB->pvThreadLocalStoragePointers[ 0 ] )

#define INCLUDE_vTaskDelay                          1
#define INCLUDE_vTaskDelayUntil                     1
#define INCLUDE_vTaskDelete                         1
#define INCLUDE_vTaskSuspend                        1
#define INCLUDE_vTaskEndScheduler                   1
#define INCLUDE_uxTaskGetStackHighWaterMark         1
#define INCLUDE_xTaskGetCurrentTaskHandle           1
#define INCLUDE_xTaskGetIdleTaskHandle              1

#endif
