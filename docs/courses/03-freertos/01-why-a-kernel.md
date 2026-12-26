# 1. Why a real-time kernel

## Goal

At the end you can say why a program may need a kernel, and you have built and run a program with two tasks under DOS.

## Words you need

- **Kernel**: the part of the software that shares the processor between activities.
- **Task**: a function that the kernel runs as if it had the processor to itself. Each task has its own **stack**, the
  memory for its local variables and calls.
- **Scheduler**: the part of the kernel that chooses the next task.
- **Real time**: a system is real-time when a late answer is a wrong answer. It does not only mean "fast".

## The problem

A program often has to do several things: read keys, update a clock, move data over a cable. With one `main` loop you
must write all of them as small pieces and visit each piece often. This works for small programs. It becomes hard when
one piece takes a long time, because all other pieces wait.

With a kernel you write each activity as its own task, in a simple straight style. When a task has nothing to do, it
waits, and the kernel gives the processor to another task. The processor still does one thing at a time. The kernel
switches so quickly that the tasks seem to run together.

A kernel also costs something: memory for each task, some processor time, and new kinds of faults. You learn all of
these in this course.

## FreeRTOS under 16-bit DOS

DOS itself runs one program. FreeRTOS lives inside that one program. It takes over the timer interrupt of the PC, and
switches between the stacks of your tasks. When the scheduler stops, the program returns to DOS as normal.

## Two tasks

<!-- program: c01/c01.c rtos -->
```c
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"

static void print_three(void *parameters)
{
    const char *name = (const char *)parameters;
    int round;

    for (round = 1; round <= 3; ++round) {
        printf("%s %d\n", name, round);
        vTaskDelay(9);
    }
    vTaskDelete(NULL);
}

static void late_start(void *parameters)
{
    vTaskDelay(4);
    print_three(parameters);
}

static void finish(void *parameters)
{
    (void)parameters;
    vTaskDelay(40);
    vTaskEndScheduler();
}

int main(void)
{
    xTaskCreate(print_three, "ping", configMINIMAL_STACK_SIZE, "ping", 1, NULL);
    xTaskCreate(late_start, "pong", configMINIMAL_STACK_SIZE, "pong", 1, NULL);
    xTaskCreate(finish, "end", configMINIMAL_STACK_SIZE, NULL, 2, NULL);
    vTaskStartScheduler();
    printf("back in DOS\n");
    return 0;
}
```

Read it from `main`. `xTaskCreate` makes a task. Its arguments are: the function, a short name, the stack size in words
(a word is 2 bytes here), a value for the function, the **priority** and a place for the task **handle** (a reference to
the task). `vTaskStartScheduler` starts the kernel. It returns only after some task calls `vTaskEndScheduler`.

`vTaskDelay(9)` means "wake me after 9 ticks, about half a second". While `ping` sleeps, `pong` can run. A task function
must never simply return: it deletes itself with `vTaskDelete(NULL)`.

## Follow along

Save the program as `c01.c` in an empty folder of your own. Open a Windows command prompt in that folder and run the
build file of the course (replace `<repository>` with the folder where you have ClassicStudio):

```bat
<repository>\docs\courses\03-freertos\code\build.bat c01.c out
```

Then start DOSBox and type these lines at its prompt (replace `<folder>` with your folder):

```bat
mount c <folder>\out
c:
c01
```

You see:

<!-- output: c01 -->
```text
ping 1
pong 1
ping 2
pong 2
ping 3
pong 3
back in DOS
```

Now change `vTaskDelay(9)` to `vTaskDelay(2)` and build again. Then change the `4` in `late_start` to `0`. Both tasks
now wake on the same tick, and their lines can mix on the screen. Chapter 9 explains why, and how to prevent it.

## Exercises

1. Add a third task `pang`. The order in each round must be `ping`, `pong`, `pang`. **Check:** the screen shows nine
   lines in that order and then `back in DOS`.
2. Remove the task `finish`. Before you run it, write down what you expect. **Check:** the program never returns to DOS
   (close DOSBox). Explain why.

## Common mistakes

- Letting a task function reach its end. The program crashes. Call `vTaskDelete(NULL)`.
- Forgetting `vTaskDelay` or another waiting call. A task that never waits keeps the processor from all tasks with a
  lower priority.

## Further reading

- Richard Barry, *Mastering the FreeRTOS Real Time Kernel*, and the FreeRTOS reference manual, both at
  [freertos.org](https://www.freertos.org). They describe the current kernel; check the version you use.

## Solutions

[Solutions for chapter 1](solutions/01-why-a-kernel.md).

[Course index](README.md) | [Next chapter](02-tasks.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
