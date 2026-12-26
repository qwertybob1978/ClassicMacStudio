# Course 3: FreeRTOS in depth

This is an advanced course. You learn how a **real-time kernel** works: a small piece of software that runs several
activities of one program "at the same time" and decides which one runs next. The kernel is **FreeRTOS**. The machine is an
MS-DOS PC in DOSBox. The large example is **MS-DOS Panels**, the window system of this repository, where every program
is one FreeRTOS task.

## Before you start

- You know C: functions, pointers, structures. [Course 1](../01-c/README.md) gives this.
- You have **Open Watcom** (the C compiler for DOS) and **DOSBox**. ClassicStudio's *Help > Install tools* can install them.
- You have the **FreeRTOS kernel** source. It is not part of this repository. The
  [DOS platform page](../../../platforms/dos/README.md) explains where to put it, or set the environment variable
  `FREERTOS_KERNEL` to the folder that holds `tasks.c`. FreeRTOS has its own licence (MIT).

## The course files

| File | Purpose |
|---|---|
| [`code/build.bat`](code/build.bat) | builds one program of this course with the kernel |
| [`code/FreeRTOSConfig.h`](code/FreeRTOSConfig.h) | the settings of the kernel for this course |
| [`code/hooks.c`](code/hooks.c) | what happens when memory runs out or a stack overflows |

The course uses 18 ticks per second. Panels uses 72. Chapter 3 explains what a tick is.

The outputs shown in this course come from DOSBox 0.74 with its normal speed setting. Tick numbers can differ by one on
another setting.

## Chapters

| No. | Chapter | Solutions |
|---|---|---|
| 1 | [Why a real-time kernel](01-why-a-kernel.md) | [solutions](solutions/01-why-a-kernel.md) |
| 2 | [Tasks, states and priorities](02-tasks.md) | [solutions](solutions/02-tasks.md) |
| 3 | [The tick, delays and periodic work](03-time.md) | [solutions](solutions/03-time.md) |
| 4 | [Queues](04-queues.md) | [solutions](solutions/04-queues.md) |
| 5 | [Semaphores, mutexes and priority inversion](05-mutexes.md) | [solutions](solutions/05-mutexes.md) |
| 6 | [Critical sections and interrupts](06-critical-sections.md) | [solutions](solutions/06-critical-sections.md) |
| 7 | [Task notifications and software timers](07-notifications-and-timers.md) | [solutions](solutions/07-notifications-and-timers.md) |
| 8 | [Memory: stacks, heaps and overflow](08-memory.md) | [solutions](solutions/08-memory.md) |
| 9 | [Code that is not re-entrant, DOS included](09-dos-and-re-entrancy.md) | [solutions](solutions/09-dos-and-re-entrancy.md) |
| 10 | [Designing a multitasking program](10-design.md) | [solutions](solutions/10-design.md) |
| 11 | [Measuring](11-measuring.md) | [solutions](solutions/11-measuring.md) |
| 12 | [Porting: what a kernel port does](12-porting.md) | [solutions](solutions/12-porting.md) |
| 13 | [Final project: a new Panels program](13-final-project.md) | [solutions](solutions/13-final-project.md) |

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
