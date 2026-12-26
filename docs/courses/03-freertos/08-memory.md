# 8. Memory: stacks, heaps and overflow

## Goal

At the end you can say where the memory of a task comes from, measure it, and react when it is too small.

## Words you need

- **Heap**: memory that a program asks for while it runs.
- **High water mark**: here, the smallest amount of stack that was ever free, counted in words.
- **Stack overflow**: a task uses more stack than it has and damages other memory.

## Where the memory goes

`xTaskCreate` takes the task's stack and its **control block** (the kernel's record of the task) from the kernel heap.
FreeRTOS has several heap files. This course uses `heap_4.c`: a fixed area of `configTOTAL_HEAP_SIZE` bytes, where
freed blocks are joined again. Panels uses `heap_3.c`, which passes requests to the C library's `malloc`, so all free
conventional memory can be used.

<!-- program: c08/c08.c rtos -->
```c
#include <stdio.h>
#include <string.h>
#include "FreeRTOS.h"
#include "task.h"

static void report_heap(const char *when)
{
    printf("%-22s free heap %u\n", when, (unsigned)xPortGetFreeHeapSize());
}

static int use_stack(int seed)
{
    volatile char buffer[300];
    int i;
    int sum = 0;

    for (i = 0; i < 300; ++i) {
        buffer[i] = (char)(seed + i);
    }
    for (i = 0; i < 300; ++i) {
        sum += buffer[i];
    }
    return sum;
}

static void measured(void *parameters)
{
    void *block;

    (void)parameters;
    printf("stack words unused: %u\n", (unsigned)uxTaskGetStackHighWaterMark(NULL));
    (void)use_stack(1);
    printf("stack words unused: %u\n", (unsigned)uxTaskGetStackHighWaterMark(NULL));
    report_heap("before pvPortMalloc");
    block = pvPortMalloc(4000);
    report_heap("after pvPortMalloc");
    vPortFree(block);
    report_heap("after vPortFree");
    vTaskEndScheduler();
}

int main(void)
{
    report_heap("at the start");
    xTaskCreate(measured, "measure", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    report_heap("after xTaskCreate");
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c08 -->
```text
at the start           free heap 0
after xTaskCreate      free heap 22890
stack words unused: 470
stack words unused: 319
before pvPortMalloc    free heap 20584
after pvPortMalloc     free heap 16578
after vPortFree        free heap 20584
```

The first line says 0 because `heap_4` sets up its area at the first request. Your numbers can differ with another kernel
version. The idle and timer tasks take memory when the scheduler starts.

The stack of the task lost about 150 words in `use_stack`: the 300 bytes of `buffer`, plus the call itself.

## Stack overflow

With `configCHECK_FOR_STACK_OVERFLOW` set to 2, the kernel checks at each task switch whether the end of the stack was
written over. If so, it calls your hook function. The hook of Panels silences the music, leaves the graphics mode and stops the computer,
because memory can no longer be trusted:

<!-- quote: platforms/dos/desktop/dwm_shell.c -->
```c
void vApplicationStackOverflowHook(TaskHandle_t task, char *name)
{
    (void)task;
    _disable();
    if (dwm_music_halt != NULL) dwm_music_halt();
    dwm_video_shutdown();
    cprintf("DWM: stack overflow in task %s. Please restart the computer.\r\n", name);
    for (;;) { }
```

The check is not perfect: it can only notice damage at a switch.

## Expanded memory

An 8088 PC can address 1 MB, and DOS programs get at most 640 KB. **Expanded memory** (EMS) is extra memory that is
seen through a small window of 64 KB. Panels gives each program its own pages and switches them in when the task runs,
with the trace macro `traceTASK_SWITCHED_IN` in its `FreeRTOSConfig.h`. See
[dos-multitasking.md](../../dos-multitasking.md).

## Follow along

Save the program as `c08.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c08.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c08
```

Look at `platforms/dos/desktop/apps/app_taskman.c`: the column "Stack" is the high water mark.

## Exercises

1. Change the buffer in `use_stack` to 1200 bytes, more than the stack of the task (1024 bytes). **Check:** the program
   stops with `stack overflow`, or behaves wrongly. Then repair it by giving the task twice the stack.
2. The Task Manager shows 1057 words free for a program with 1536 words. How much did it use so far? Is it safe to make
   the stack 500 words?

## Common mistakes

- Large local arrays. Make them `static`, take them from the heap, or give a larger stack.
- Reading the high water mark right after the start, before the task did its deepest work.

## Solutions

[Solutions for chapter 8](solutions/08-memory.md).

[Previous chapter](07-notifications-and-timers.md) | [Course index](README.md) | [Next chapter](09-dos-and-re-entrancy.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
