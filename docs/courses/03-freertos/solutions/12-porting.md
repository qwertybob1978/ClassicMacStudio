# Solutions for chapter 12: Porting: what a kernel port does

## Exercise 1

<!-- program: s12/s12.c -->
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

static int one_step(int *count)
{
    ++*count;
    return 0;
}

static int five_steps(int *count)
{
    ++*count;
    return *count < 5;
}

int main(void)
{
    Task tasks[3] = {
        { "short", three_steps, 0, 1 },
        { "long", five_steps, 0, 1 },
        { "once", one_step, 0, 1 }
    };
    int alive = 3;

    while (alive > 0) {
        int i;

        for (i = 0; i < 3; ++i) {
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

<!-- output: s12 -->
```text
short 1
long 1
once 1
short 2
long 2
short 3
long 3
long 4
long 5
```

## Exercise 2

A DPMI host (the service that a 32-bit DOS extender runs on) runs hardware interrupts on its own stack. A tick handler
therefore cannot switch tasks by changing the stack pointer as the real-mode port does. The design note lists two
options; neither is built.

[Back to the chapter](../12-porting.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
