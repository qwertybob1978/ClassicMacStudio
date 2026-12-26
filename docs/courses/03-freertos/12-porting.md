# 12. Porting: what a kernel port does

## Goal

At the end you can name what a port of a kernel must do, and contrast it with cooperative scheduling.

## Words you need

- **Port**: the part of the kernel that is written for one processor and compiler.
- **Context**: the registers of a task, which describe where it is in its work.
- **Context switch**: saving the context of one task and restoring that of another.
- **Cooperative** scheduling: a task keeps the processor until it gives it back.

## The jobs of a port

1. Build the first stack of a new task so that it looks as if the task was interrupted.
2. Start the first task.
3. Switch context when a task yields.
4. Set up the tick interrupt, and switch context from it.
5. Provide critical sections.
6. On exit, give the machine back.

The portable files (`tasks.c`, `queue.c`, `list.c`) do not change from machine to machine.

## The 16-bit DOS port

The port is in the FreeRTOS kernel, folder `portable/oWatcom/16BitDOS`. `port.c` installs a handler on the timer
interrupt and a second one on a software interrupt for yielding, and restores both at the end. The repository has its
own version of one header of the port, because the original uses an instruction that the 8086 does not have. A switch
saves the stack of the old task in its control block, asks the kernel for the next task and loads that task's stack:

<!-- quote: platforms/dos/runtime/portasm.h -->
```c
    #pragma aux portSWITCH_CONTEXT =    "mov    ax, seg pxCurrentTCB"                                                       \
                                        "mov    ds, ax"                                                                     \
                                        "les    bx, pxCurrentTCB"                                                           \
                                        "mov    es:0x2[ bx ], ss"                                                           \
                                        "mov    es:[ bx ], sp"                                                              \
                                        "call   vTaskSwitchContext"                                                         \
                                        "mov    ax, seg pxCurrentTCB"                                                       \
                                        "mov    ds, ax"                                                                     \
                                        "les    bx, dword ptr pxCurrentTCB"                                                 \
                                        "mov    ss, es:[ bx + 2 ]"                                                          \
                                        "mov    sp, es:[ bx ]"                                                              \
```

The excerpt is the form for debug builds; the normal form is the same without the last two steps. The registers are pushed and popped around this by the interrupt
function itself. The first thing in every control block is the saved stack pointer, which is why the code can use
`pxCurrentTCB` directly.

## The other way: cooperative scheduling

You can share a processor with no port at all, if every "task" does a small step and returns:

<!-- program: c12/c12.c -->
```c
#include <stdio.h>

/* A cooperative scheduler: each "task" is a function that does one small step and returns. */
typedef struct Task {
    const char *name;
    int (*step)(int *count);    /* returns 0 when the task has finished */
    int count;
    int alive;
} Task;

static int three_steps(int *count)
{
    ++*count;
    return *count < 3;
}

static int five_steps(int *count)
{
    ++*count;
    return *count < 5;
}

int main(void)
{
    Task tasks[2] = {
        { "short", three_steps, 0, 1 },
        { "long", five_steps, 0, 1 }
    };
    int alive = 2;

    while (alive > 0) {
        int i;

        for (i = 0; i < 2; ++i) {
            if (tasks[i].alive) {
                tasks[i].alive = tasks[i].step(&tasks[i].count);
                printf("%s %d\n", tasks[i].name, tasks[i].count);
                if (!tasks[i].alive) {
                    --alive;
                }
            }
        }
    }
    return 0;
}
```

<!-- output: c12 -->
```text
short 1
long 1
short 2
long 2
short 3
long 3
long 4
long 5
```

It needs no extra stacks and no locks, because nothing is interrupted. But one slow step delays everything, and each
activity must be cut into steps by hand. FreeRTOS can also run cooperatively (`configUSE_PREEMPTION` set to 0).

Build this one without the kernel: `wcl -za99 -bt=dos c12.c`, or with any C compiler on your PC.

## Exercises

1. Add a third task with one step to the cooperative program. **Check:** it prints once, after the first `long 1`.
2. Why does a port for a 32-bit DOS extender need new work, although the processor is related? Read the design note in
   [dos-multitasking.md](../../dos-multitasking.md).

## Common mistakes

- Changing port code without a test program that switches tasks many times.
- Expecting code that worked cooperatively to be safe with preemption.

## Solutions

[Solutions for chapter 12](solutions/12-porting.md).

[Previous chapter](11-measuring.md) | [Course index](README.md) | [Next chapter](13-final-project.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
