#ifndef PORTMACRO_H
#define PORTMACRO_H

/*
 * FreeRTOS on a 32-bit DOS extender (Open Watcom wcc386, flat model, register calling convention, DOS/32A).
 * See port.c for how tasks are switched.
 */
#include <stdint.h>
#include <stddef.h>
#include <conio.h>

#define portCHAR        char
#define portFLOAT       float
#define portDOUBLE      double
#define portLONG        long
#define portSHORT       short
#define portSTACK_TYPE  uint32_t
#define portBASE_TYPE   long

typedef portSTACK_TYPE StackType_t;
typedef long BaseType_t;
typedef unsigned long UBaseType_t;

#if( configTICK_TYPE_WIDTH_IN_BITS == TICK_TYPE_WIDTH_16_BITS )
    typedef uint16_t TickType_t;
    #define portMAX_DELAY ( TickType_t ) 0xffff
#else
    typedef uint32_t TickType_t;
    #define portMAX_DELAY ( TickType_t ) 0xffffffffUL
#endif

/* Critical sections keep the flags on the stack, so they nest. */
void portLocalEnterCritical( void );
#pragma aux portLocalEnterCritical = "pushfd" "cli";
void portLocalExitCritical( void );
#pragma aux portLocalExitCritical = "popfd";
void portLocalDisable( void );
#pragma aux portLocalDisable = "cli";
void portLocalEnable( void );
#pragma aux portLocalEnable = "sti";

#define portENTER_CRITICAL()      portLocalEnterCritical()
#define portEXIT_CRITICAL()       portLocalExitCritical()
#define portDISABLE_INTERRUPTS()  portLocalDisable()
#define portENABLE_INTERRUPTS()   portLocalEnable()

#define portSTACK_GROWTH          ( -1 )
#define portTICK_PERIOD_MS        ( ( TickType_t ) 1000 / configTICK_RATE_HZ )
#define portBYTE_ALIGNMENT        ( 4 )
#define portPOINTER_SIZE_TYPE     uint32_t

extern void vPortYield( void );   /* portasm.asm */
#define portYIELD()               vPortYield()
#define portNOP()

#define portTASK_FUNCTION_PROTO( vTaskFunction, pvParameters ) void vTaskFunction( void *pvParameters )
#define portTASK_FUNCTION( vTaskFunction, pvParameters ) void vTaskFunction( void *pvParameters )

#endif
