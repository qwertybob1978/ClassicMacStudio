# 2. Tasks, states and priorities

## Goal

At the end you can explain the states of a task and predict which task runs.

## Words you need

- **Priority**: a number; a higher number means more important.
- **State**: what a task is doing now.
- **Preempt**: to take the processor from a running task because a more important task is ready.

## The states

| State | Meaning |
|---|---|
| Running | it has the processor now |
| Ready | it could run, but another task has the processor |
| Blocked | it waits for a time or for an event |
| Suspended | it was stopped with `vTaskSuspend` and waits for `vTaskResume` |

The rule of the scheduler is short: **the ready task with the highest priority runs**. Tasks of equal priority take turns,
one tick each (this is **time slicing**). The **idle task** has priority 0 and runs when nothing else can.

## Priorities and states in a program

<!-- program: c02/c02.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

static TaskHandle_t sleeper_handle;

static void say_once(void *parameters)
{
    printf("%s runs\n", (const char *)parameters);
    vTaskDelete(NULL);
}

static void sleeper(void *parameters)
{
    (void)parameters;
    for (;;) {
        vTaskDelay(100);
    }
}

static const char *state_name(eTaskState state)
{
    switch (state) {
    case eRunning:   return "running";
    case eReady:     return "ready";
    case eBlocked:   return "blocked";
    case eSuspended: return "suspended";
    default:         return "deleted";
    }
}

static void observer(void *parameters)
{
    (void)parameters;
    vTaskDelay(2);
    printf("sleeper is %s\n", state_name(eTaskGetState(sleeper_handle)));
    vTaskSuspend(sleeper_handle);
    printf("sleeper is %s\n", state_name(eTaskGetState(sleeper_handle)));
    vTaskResume(sleeper_handle);
    printf("sleeper is %s\n", state_name(eTaskGetState(sleeper_handle)));
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(say_once, "low", configMINIMAL_STACK_SIZE, "low", 1, NULL);
    xTaskCreate(say_once, "high", configMINIMAL_STACK_SIZE, "high", 3, NULL);
    xTaskCreate(say_once, "middle", configMINIMAL_STACK_SIZE, "middle", 2, NULL);
    xTaskCreate(sleeper, "sleeper", configMINIMAL_STACK_SIZE, NULL, 2, &sleeper_handle);
    xTaskCreate(observer, "observe", configMINIMAL_STACK_SIZE, NULL, 1, NULL);
    vTaskStartScheduler();
    return 0;
}
```

<!-- output: c02 -->
```text
high runs
middle runs
low runs
sleeper is blocked
sleeper is suspended
sleeper is blocked
```

The task `low` is created first, but `high` runs first. The order of creation does not decide; the priority does.
`vTaskResume` makes the sleeper ready. It has a higher priority than the observer, so it runs at once and blocks again
before the observer prints.

## The Task Manager of Panels

The Task Manager of Panels shows these states for all programs. It asks the kernel for them with
`uxTaskGetSystemState` and turns the numbers into words:

<!-- quote: platforms/dos/desktop/apps/app_taskman.c -->
```c
static const char *const states[] = { "running", "ready", "blocked", "stopped", "ended", "?" };
```

In Panels the shell (the task that draws the screen) has priority 2 and every program has priority 1. So the screen and
the input stay alive even when a program is busy.

## Follow along

Save the program as `c02.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c02.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c02
```

Then look at the real thing. In ClassicStudio choose *File > New*, the platform *MS-DOS Panels (FreeRTOS
multitasking)* and the template *Multitasking desktop*. Press **Build & Run**. The first build takes several minutes.
Open the Task Manager with F10 (the Start menu) and find the states.

## Exercises

1. Give `middle` priority 3, the same as `high`, and create `middle` before `high`. Predict what you will see.
   **Check:** run it.
2. In the Task Manager, why is the Task Manager itself never shown as "blocked"? **Check:** read the loop in
   `platforms/dos/desktop/apps/app_taskman.c` and say when the list is read.

## Common mistakes

- Giving every task a high priority "to be safe". Then priorities mean nothing.
- Thinking that a higher priority makes a task faster. It only decides who runs first.

## Solutions

[Solutions for chapter 2](solutions/02-tasks.md).

[Previous chapter](01-why-a-kernel.md) | [Course index](README.md) | [Next chapter](03-time.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
