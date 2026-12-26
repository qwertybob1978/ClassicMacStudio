# 6. Critical sections and interrupts

## Goal

At the end you can find a lost update, protect shared data, and explain what an interrupt handler may do.

## Words you need

- **Race condition**: a result that depends on which task runs when.
- **Atomic**: done in one step that cannot be interrupted.
- **Critical section**: code during which interrupts are off, so no other task and no interrupt runs.
- **Interrupt handler**: the function that runs when an interrupt happens. It is also called an **ISR**.

## A lost update

`++shared` looks like one step, but it is three: read the value, add one, write it back. If a task switch happens between
them, another task reads the old value. One of the two additions is lost.

The program makes the fault easy to see by waiting between the read and the write. In real code the gap is tiny, so the
fault appears rarely, which makes it hard to find.

<!-- program: c06/c06.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

#define ROUNDS 20

static volatile int shared;
static int protect;
static volatile int finished;

static void adder(void *parameters)
{
    int i;

    (void)parameters;
    for (i = 0; i < ROUNDS; ++i) {
        if (protect) {
            vTaskDelay(1);
            taskENTER_CRITICAL();
            ++shared;
            taskEXIT_CRITICAL();
        } else {
            int copy = shared;          /* read */

            vTaskDelay(1);              /* another task runs here */
            shared = copy + 1;          /* write an old value */
        }
    }
    ++finished;
    vTaskDelete(NULL);
}

static void run(int with_protection)
{
    shared = 0;
    finished = 0;
    protect = with_protection;
    xTaskCreate(adder, "a", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    xTaskCreate(adder, "b", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    while (finished < 2) {
        vTaskDelay(1);
    }
    printf("%s: %d of %d\n", with_protection ? "protected" : "unprotected",
           shared, 2 * ROUNDS);
}

static void director(void *parameters)
{
    (void)parameters;
    run(0);
    run(1);
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(director, "direct", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c06 -->
```text
unprotected: 21 of 40
protected: 40 of 40
```

The number in the first line can differ on another machine. The second line must always be 40.

`taskENTER_CRITICAL()` and `taskEXIT_CRITICAL()` switch interrupts off and on. Keep the section very short, and never
call a function that waits inside it. `vTaskSuspendAll()` is a softer tool: it stops task switches but leaves interrupts
on (chapter 9).

## The serial interrupt of RetroLink

The RetroLink window of Panels receives bytes over a serial cable. Each byte causes an interrupt. The handler does very
little: it moves bytes into a **ring buffer** (a fixed array that is used in a circle) and tells the interrupt chip that
it has finished.

<!-- quote: platforms/dos/desktop/apps/app_retrolink.c -->
```c
static void __interrupt __far serial_interrupt(void)
{
    while (inp(uart_base + 5) & 0x01) {
        unsigned char value = (unsigned char)inp(uart_base);
        unsigned int next = (ring_head + 1) % RING_SIZE;
        if (next != ring_tail) {
            ring[ring_head] = value;
            ring_head = next;
        }
    }
    outp(0x20, 0x20);
```

The handler writes only `ring_head` and the task writes only `ring_tail`. Each index has one writer, so they need no
lock. While the program changes the interrupt vector (the address of the handler), it switches interrupts off with
`_disable()` and on again with `_enable()`.

This handler calls no kernel function. When an interrupt handler must wake a task, FreeRTOS has special functions whose
names end in `FromISR`. The normal functions must not be called from a handler. With the DOS port, read the port code
before you use them.

## Follow along

Save the program as `c06.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c06.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c06
```

Then open `platforms/dos/desktop/apps/app_retrolink.c` and find where the task empties the ring buffer.

## Exercises

1. Fix the unprotected adder with a mutex instead of a critical section, keeping the `vTaskDelay(1)` between read and
   write. **Check:** the result is 40 of 40. Why can you not keep the delay inside a critical section?
2. In `serial_interrupt`, what happens to a byte when the ring buffer is full? Is that a good choice?

## Common mistakes

- Thinking that `volatile` makes an update safe. It only forces the compiler to read and write memory.
- Long critical sections. The tick is lost or late, and serial bytes are dropped.

## Solutions

[Solutions for chapter 6](solutions/06-critical-sections.md).

[Previous chapter](05-mutexes.md) | [Course index](README.md) | [Next chapter](07-notifications-and-timers.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
