/*
 * The FreeRTOS port for a 32-bit DOS program under DOS/32A, see portmacro.h and portasm.asm.
 *
 * DOS/32A, when no DPMI host such as Windows is below it, runs the program in ring 0 and delivers a hardware
 * interrupt on the stack of the code it interrupted, with that code's own CS:EIP in the frame. So the tick can switch
 * tasks the way the 16-bit port does: save the registers on the running task's stack, change ESP, restore the other
 * task's and return from the interrupt. An interrupt that arrives on some other stack (the extender's, while it runs a
 * BIOS or DOS call in real mode) only counts the tick; the next tick in the program's own code hands it to the kernel.
 * Under a DPMI host, which switches stacks for every interrupt, the scheduler refuses to start.
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <setjmp.h>
#include <stdlib.h>

#include "FreeRTOS.h"
#include "task.h"

#define PIT_HZ 1193180UL

extern void __interrupt __far port_tick_isr(void);      /* portasm.asm */
extern void port_first_task(void);

/* portasm.asm reads these through CS, before DS is known to be the program's. */
void (__interrupt __far *port_old_tick)(void);
unsigned short port_data_selector, port_code_selector;
unsigned long port_pending_ticks;
static unsigned long dos_tick_counter;
static jmp_buf exit_point;
static int running;

static unsigned short code_selector(void);
#pragma aux code_selector = "mov ax,cs" value [ax];
static unsigned short data_selector(void);
#pragma aux data_selector = "mov ax,ds" value [ax];
static unsigned short stack_selector(void);
#pragma aux stack_selector = "mov ax,ss" value [ax];

/* The frame portasm.asm restores, lowest address first: gs fs es ds edi esi ebp esp ebx edx ecx eax eip cs eflags. */
StackType_t *pxPortInitialiseStack(StackType_t *pxTopOfStack, TaskFunction_t pxCode, void *pvParameters)
{
    int i;
    *pxTopOfStack-- = 0;                                     /* no return address: a task never returns */
    *pxTopOfStack-- = 0x202;                                 /* eflags: interrupts on */
    *pxTopOfStack-- = code_selector();
    *pxTopOfStack-- = (StackType_t)pxCode;
    *pxTopOfStack-- = (StackType_t)pvParameters;             /* eax: the first argument of the register convention */
    for (i = 0; i < 7; ++i) *pxTopOfStack-- = 0;             /* ecx edx ebx esp ebp esi edi */
    for (i = 0; i < 3; ++i) *pxTopOfStack-- = data_selector();       /* ds es fs */
    *pxTopOfStack = data_selector();                         /* gs */
    return pxTopOfStack;
}

/* Called by portasm.asm, on the interrupted task's stack. Returns non-zero when another task should run. */
long port_tick(void)
{
    long wanted = 0;
    ++port_pending_ticks;
    while (port_pending_ticks != 0) {
        --port_pending_ticks;
        if (xTaskIncrementTick() != pdFALSE) wanted = 1;
    }
    return wanted;
}

/* Called for every tick: keeps the BIOS clock at 18.2 Hz. Returns non-zero when the old handler is to be chained,
 * which then acknowledges the interrupt controller; otherwise that is done here. */
long port_tick_acknowledge(void)
{
    if (++dos_tick_counter >= (unsigned long)(configTICK_RATE_HZ * 10UL / 182UL)) {
        dos_tick_counter = 0;
        return 1;
    }
    outp(0x20, 0x20);
    return 0;
}

static void set_timer(unsigned long divisor)
{
    _disable();
    outp(0x43, 0x36);
    outp(0x40, (unsigned)(divisor & 0xFF));
    outp(0x40, (unsigned)(divisor >> 8));
    _enable();
}

/* Ring 0 and interrupts on the program's stack are what the tick needs. */
int port_can_switch_tasks(void)
{
    return (code_selector() & 3) == 0;
}

BaseType_t xPortStartScheduler(void)
{
    if (!port_can_switch_tasks()) return pdFALSE;
    port_data_selector = stack_selector();
    port_code_selector = code_selector();
    port_old_tick = _dos_getvect(8);
    set_timer(PIT_HZ / configTICK_RATE_HZ);
    if (setjmp(exit_point) == 0) {
        running = 1;
        _disable();
        _dos_setvect(8, port_tick_isr);
        port_first_task();
    }
    /* vPortEndScheduler came back: we are on the stack that started the scheduler again. */
    _disable();
    _dos_setvect(8, port_old_tick);
    set_timer(0);                              /* 65536: the BIOS rate */
    running = 0;
    return pdFALSE;
}

void vPortEndScheduler(void)
{
    _disable();
    longjmp(exit_point, 1);
}
