# 13. Final project: a new Panels program

## Goal

At the end you have written a new program for Panels: a window with a counter and a button.

## Words you need

- **Window program**: a function that opens a window with `dwm_open`, handles events and returns when it gets
  `DWM_EV_CLOSE`. The interface is [`dwm.h`](../../../platforms/dos/desktop/dwm.h).

## The rules of a window program

- Open one window with `dwm_open`. If it returns `NULL`, return.
- Put `dwm_lock()` and `dwm_unlock()` around every call that draws.
- Wait with `dwm_wait`, not with a busy loop.
- Leave when the event is `DWM_EV_CLOSE`.
- Get memory with `dwm_alloc`; it is freed when the program ends.
- Static variables keep their value when a program is started again. Set them when the program starts.

The Calculator (`platforms/dos/desktop/apps/app_calc.c`) is a small example to read first.

## The counter

Work in your own copy of the repository, because this step adds a file under `platforms`. Save the program as
`platforms/dos/desktop/apps/app_counter.c`:

```c
/* Counter: a window that counts the seconds it has been open, with a button to start again. */
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "dwm.h"

#define ID_RESET 1

void app_counter(void)
{
    DwmWindow *window = dwm_open("Counter", 120, 44);
    DwmEvent event;
    void *value_label;
    TickType_t last;
    unsigned seconds = 0;
    char text[20];

    if (window == NULL) {
        return;
    }
    dwm_lock();
    value_label = dwm_label(window, 40, 6, "0 s");
    dwm_button(window, 34, 24, 52, 15, "Reset", ID_RESET);
    dwm_unlock();
    last = xTaskGetTickCount();

    for (;;) {
        (void)dwm_wait(window, &event, 200);
        if (event.type == DWM_EV_CLOSE) {
            break;
        }
        if (event.type == DWM_EV_COMMAND && event.code == ID_RESET) {
            seconds = 0;
            last = xTaskGetTickCount();
        } else if ((TickType_t)(xTaskGetTickCount() - last) >= configTICK_RATE_HZ) {
            last += configTICK_RATE_HZ;
            ++seconds;
        } else {
            continue;
        }
        sprintf(text, "%u s", seconds);
        dwm_lock();
        dwm_set_text(value_label, text);
        dwm_unlock();
    }
}
```

It uses three ideas from this course: it blocks while it waits (chapter 4), it compares ticks by subtraction
(chapter 3), and it locks the widgets (chapter 5).

## Follow along

1. Make a Panels project (*File > New*, platform *MS-DOS Panels*, template *Multitasking desktop*).
2. In the project, open `src/apps.cfg`. Add this line before the line that starts with `taskman`:

   ```text
   counter|Counter|builtin||1024|1
   ```

   The fields are: id, title, kind, folder (empty for a built-in program), stack size in words, and flags. Flag 1 starts
   the program with the desktop.
3. Press **Build & Run**.

You see a small window that counts seconds:

![The Counter window of the desktop](../../images/courses/panels-counter.png)

The picture was taken in DOSBox 0.74 with the Hercules setting. The desktop is slow to draw at the default speed.

## Exercises

1. Open the Task Manager. What is the free stack of `counter`? **Check:** read it in the list, or with the `stats`
   command of chapter 11.
2. Add a **Pause** button. **Check:** the number stops and continues.
3. Project of your own: a timer that beeps after a number of minutes (`dwm_beep`). Write the requirements as a list of
   sentences first, and test each one.

## Common mistakes

- Forgetting the line in `apps.cfg`: the program is then not built.
- An id with capital letters or more than 11 characters: the build refuses it.

## Solutions

[Solutions for chapter 13](solutions/13-final-project.md).

[Previous chapter](12-porting.md) | [Course index](README.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
