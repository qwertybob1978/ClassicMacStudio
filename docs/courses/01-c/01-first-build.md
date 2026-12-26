# 1. Installing, and the first build

## Goal

At the end you can create a project in ClassicStudio, build it, run it in DOSBox, change one line and see the change.

## Words you need

- **Source code**: the text of a program, written by a person.
- **Build**: turn the source code into a program that runs.
- **Project**: a folder with the source code, the pictures and the settings of one program.
- **Emulator**: a program that behaves like another computer. DOSBox behaves like an old PC with MS-DOS.

## Install the tools

1. Get the ClassicStudio repository (the folder with all its files) and install the IDE. The
   [getting started guide](../../getting-started.md) explains how. The IDE builds DOS programs with scripts from the
   repository, so start the IDE from inside that folder.
2. In the IDE, choose **Help > Install tools**. You can also run the script yourself in PowerShell, from the repository
   folder:

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1 -Components watcom,dosbox-x,freertos,dosbox
   ```

   The script asks you to agree to a disclaimer. It installs Open Watcom (the compiler), DOSBox-X (the emulator that
   the IDE starts), the FreeRTOS kernel (needed in course 3) and DOSBox. See [installing tools](../../installing-tools.md).
3. Restart the IDE.

**DOSBox or DOSBox-X?** DOSBox-X is a variant of DOSBox. The IDE starts DOSBox-X by itself. This course also shows how
to start the program in DOSBox, so that you understand what happens.

## Create your first project

1. Choose **File > New Project**.
2. Platform: **MS-DOS (FreeRTOS + LVGL)**.
3. Version: **MS-DOS 8088 (640 KB, 16-bit)**.
4. Hardware: the **8088 / Hercules** profile. Hercules is an old graphics card that shows two colours, with a sharp
   picture of 720 x 348 dots.
5. Software type: **Game**. Template: **Depot Shift (graphics)**.
6. Enter a name, for example `MyDepot`, and a location. Select **Create**.

The IDE opens the project. In the **Project** pane, under **Source Files**, you see files that end in `.c` and `.h`.
`main.c` is where the program starts.

## Build and run

1. Select **Build & Run** on the **Home** ribbon.
2. Watch the **Output** pane. The first lines show which compiler runs. A line that starts with `Built` means success.
3. DOSBox-X starts and shows the game. Move the worker with `W`, `A`, `S` and `D`. Push each crate onto a goal.
   Press `Q` to quit.

Your program is now the file `build\FRTOSGUI.EXE` inside the project folder. All DOS builds use this name.

### Run it in DOSBox

1. Create a text file `hercules.conf` in the project folder with these two lines:

   ```ini
   [dosbox]
   machine=hercules
   ```

2. Start DOSBox with it (adjust the path if DOSBox is elsewhere):

   ```powershell
   & "C:\Program Files (x86)\DOSBox-0.74-3\DOSBox.exe" -conf hercules.conf
   ```

3. In the DOSBox window, type these commands. Replace the path with your own project folder. `mount` makes a Windows
   folder appear as a DOS drive.

   ```
   mount c C:\Users\you\MyDepot\build
   c:
   FRTOSGUI
   ```

You see the game:

![Depot Shift in DOSBox with a Hercules screen](../../images/courses/depot-shift-dosbox-hercules.png)

## Read a little code

`main.c` of Depot Shift begins like this:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/depot_main.c -->
```c
/* Depot Shift: original warehouse puzzles with one-crate pushes. */
#include <stdio.h>
#include "depot_engine.h"
```

- The first line is a **comment**. The compiler ignores it. It is for people.
- `#include` copies the contents of another file into this one. `<stdio.h>` comes with the compiler.
  `"depot_engine.h"` belongs to the project.

You do not need to understand the rest yet.

## Change one thing

1. Open `src/main.c` and find these lines:

   <!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/depot_main.c -->
   ```c
   #else
   #define NOTICE_PUSH "PUSH EACH CRATE ONTO A GOAL"
   ```

2. Change the text between the quotation marks. Keep it short: at most 30 characters.
3. Save the file, then **Build & Run** again. The new text is at the bottom of the game screen.

A text between quotation marks is called a **string**.

## Exercises

1. **Your name.** Change the text of the line `Q QUIT` in `src/depot_gfx.h` so that it also shows your first name.
   *Check:* the game screen shows `Q QUIT` and your name.
2. **A new title.** Change the title `DEPOT SHIFT` to a title of your choice.
   *Check:* the top line of the game screen shows your title.
3. **Break it, then mend it.** Delete one quotation mark in `main.c` and build. Read the first error line. Which file
   and which line does it name? Put the quotation mark back.
   *Check:* the build succeeds again.

[Solutions](solutions/01-first-build.md)

## Common mistakes

| What you see | Likely cause |
|---|---|
| `Cannot build, missing: Open Watcom` | The tools are not installed, or the IDE was not restarted. |
| The program builds but no emulator starts | DOSBox-X is not installed or not set in **Tools > Options**. |
| A black or broken screen in DOSBox | DOSBox does not emulate Hercules. Check `hercules.conf`. |
| Your change does not appear | You did not build again, or the build failed. Read the **Output** pane. |

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
