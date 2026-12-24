# Classic Mac for Dummies 1: How to program a Notepad Application

This guide builds a small System 7 notepad using the visual designer and C.
You draw the interface in the IDE, bind buttons to C functions, then build and
run the application in a Macintosh emulator.

The finished project is [Notepad.cmideproj](../samples/notepad/Notepad.cmideproj);
its editable C sources are in
[src](../samples/notepad/src/). The target is a 512 × 342,
one-bit Macintosh SE. The text control and file format are limited to 255
bytes, matching classic Pascal strings.

## 1. Start a project

1. Start ClassicStudio.
2. Select **File → New Project...** (or **New** on the Home ribbon). The New
   Project wizard asks five questions: **Platform** (Classic Macintosh),
   the **System version** (System 7), the **hardware** (Macintosh SE), the
   **Type of software** (Desktop) and the **Starting template** (Blank
   window). Choose **Next...** after the last step and give the project the
   name `Notepad`. The IDE creates a complete workspace: `Notepad.cmideproj`
   plus the folders `src/`, `assets/`, `docs/` and `build/`. Keep the
   checked-in sample unchanged if you are following along; you can open it
   any time with **File → Open Project...**.

   ![The wizard asks for the type of software](../evidence/tutorial-wizard-software-type.png)

   ![The Desktop templates on the Macintosh SE](../evidence/tutorial-wizard-template.png)

3. The wizard has already chosen the **Target profile**; the **Target
   profile** selector on the Home ribbon and the Project pane on the left
   show **Macintosh SE**, 512 × 342 pixels, one-bit monochrome.
4. In the **Inspector** on the right (the **Properties** tab), set the form
   title to `Tiny Notepad`. Keep the title bar on and set the initial
   position to left `24`, top `32`, with **Center on screen** turned off.
   This keeps the test marker inside the predictable Mac SE window bounds.
5. Save with **File → Save Project**.

The IDE is a docking workspace. The **Designer** and **Code** documents share
the middle pane, the **Project** pane (a **Tree** of the form's controls and a
**Project** tab with the files) is on the left and the **Inspector** is on the
right. The **Window** button on the Home ribbon lists every pane and editor,
so you can bring back anything you closed. Drag a tab to rearrange the
panes; **Window → Layout → Reset to default** restores the standard layout.

The form uses target pixels, not Windows display pixels. A control at `(12,36)`
means 12 pixels from the left and 36 pixels below the form's content origin.

## 2. Draw the notepad form

Open the **Widgets** ribbon tab. It groups the System 7 controls (buttons and
toggles, text and input, selection, values and indicators, graphics). Click a
widget to place it on the form, then drag it into position. Select a placed
widget (on the canvas, or by its name in the **Tree** tab of the Project
pane) to edit its stable ID, text and bounds in the **Inspector → Properties**
tab. Keep every control within the form; the sample leaves room for the
title bar on the small Mac SE display.

![The Widgets ribbon](../evidence/tutorial-widgets-ribbon.png)

Add these controls:

| Widget | Stable ID | Display text | Suggested position (x, y, w, h) |
|---|---|---|---|
| Static Text | `Instructions` | `Write up to 255 characters. Save stores Note.txt beside the app.` | 12, 12, 438, 16 |
| Editable Text | `NoteText` | *(empty)* | 12, 36, 438, 132 |
| Push Button | `SaveButton` | `Save` | 12, 182, 72, 24 |
| Push Button | `LoadButton` | `Load` | 96, 182, 72, 24 |
| Push Button | `ClearButton` | `Clear` | 180, 182, 72, 24 |
| Static Text | `StatusText` | `Ready.` | 12, 220, 390, 20 |

Stable IDs are for code and event bindings; the visible button caption can be
changed without changing the C function name. Save the project after arranging
the controls.

![Notepad form in the visual designer](../evidence/tutorial-notepad-designer.png)

## 3. Connect the buttons to C events

For each button:

1. Select the button on the canvas.
2. Open the **Events** tab of the Inspector.
3. Type the function name shown below into **OnClick**. Use a valid C
   identifier. **Go** (or a double-click on the value) creates the handler
   in `user_events.c` and opens it in the Code editor.
4. Repeat for the other buttons, then save the project.

| Control | OnClick handler |
|---|---|
| `SaveButton` | `NotepadSaveClick` |
| `LoadButton` | `NotepadLoadClick` |
| `ClearButton` | `NotepadClearClick` |

The project generator writes the corresponding declarations to
`designer_form.h`. Keep your implementation in `user_events.c`; generated
files such as `designer_form.c` are recreated when you build.

![Notepad button event bindings in the Events inspector](../evidence/tutorial-notepad-events.png)

## 4. Write the application code

Open the **Project** tab of the Project pane, expand **Source Files** and
double-click `src\main.c`. It opens in the **Code** document next to the
Designer. The entry point starts the generated form; the IDE calls the
form-load hook after initializing controls.

```c
#include "designer_form.h"

int main(void)
{
    return MacStudioRunForm();
}

void MacStudioFormDidLoad(NotepadForm form)
{
    (void)form;
}
```

Open `src/user_events.c` and implement the three handlers. `form` is the
generated dialog handle; `item` is the Dialog Manager item number. Prefer
stable control IDs such as `"NoteText"` over hard-coded item numbers.

The sample's Save handler retrieves the editable field as a Pascal string, then
uses the File Manager to open `Note.txt` in the same HFS folder as the running
application:

```c
unsigned char text[256];
OSErr error = MacStudioGetControlText(form, "NoteText", text);
if (error == noErr)
    error = SaveNote(text);

SetStatus(form, error == noErr
    ? "Saved Note.txt beside the application."
    : "Save failed; check the disk and note length.");
```

`SaveNote` finds the app's `FSSpec` with `GetProcessInformation`, creates
`Note.txt` if needed, truncates the old file, and writes the text bytes without
the Pascal length byte. Load reads at most 255 bytes and updates the field.
Clear empties only the field; it deliberately does not delete the saved note.
All three complete handlers are in the finished project's
[user_events.c](../samples/notepad/src/user_events.c).

![Notepad file operations in the IDE code editor](../evidence/tutorial-notepad-code.png)

Classic TextEdit strings store their length in byte zero, followed by the
characters. Keep the 255-byte limit in mind; do not assume a modern
null-terminated or Unicode string. The sample reports file errors in
`StatusText` instead of silently claiming the save succeeded.

## 5. Build and run

1. Save all project and C files (**File → Save Project**, **File → Save
   File**).
2. Select **Run → Mini vMac (Mac SE)**. The toolchain (Retro68 in WSL),
   Mini vMac and the Mac ROM and System disk are not shipped with the IDE;
   point **Tools → Options** at them first (see the
   [setup guide](../../docs/installing-tools.md) and the
   [user manual](../../docs/userManual.md#6-tool-directories-tools--options)).
3. Choose **Build & Test** on the Home ribbon. The IDE generates the form
   resources, builds the 68k application with Retro68, launches a disposable
   System 7.5.5 guest, and checks form metadata and dispatches each
   interactive widget. The **Output** pane opens by itself and shows the
   build log.
4. Choose **Build & Run** for an interactive session. Before it starts the
   emulator, the IDE picks a System disk that works for the target from the
   Mac images folder (**Tools → Options → Mac ROMs and disk images**):
   `OS_755_2GB.dsk` (System 7.5.5) is preferred, and the minimal
   `System7_0_1.img` is used only for the Mac Plus. If no suitable disk or
   ROM is found, the build stops and the Output pane names the missing file.
   Type a short note, click **Save**, click **Clear**, then **Load**. The text
   should return and the status should say `Loaded Note.txt.`. **Stop
   Emulator** ends the session.

The generated application disk is written under the project `.build` folder.
The IDE currently names its generated executable `DesignerForm`; the form
window title remains `Tiny Notepad`.

![Notepad running in Mini vMac](../evidence/tutorial-notepad-running.png)

The following captures show a real Mini vMac run: the sample saved `HELLO MAC`,
cleared the field, then loaded the same text from `Note.txt`. They are cropped
to the application window; the emulator's desktop and the Macintosh System
software are not part of this repository's images.

![Notepad after saving a note](../evidence/tutorial-notepad-saved.png)

![Notepad after clearing the field](../evidence/tutorial-notepad-cleared.png)

![Notepad after loading the saved note](../evidence/tutorial-notepad-loaded.png)

The moving `Demo` label in guest screenshots is Mini vMac's free-variation
overlay, not part of the application.

## 6. Write useful tests

The IDE's generated Build & Test verifies that controls exist at the expected
bounds and that bound click handlers are reached. It does not assert every
application-specific message or file byte. Add these explicit checks when
testing the finished app:

The interactive Mini vMac run verified save, clear, and reload in one session.
Quitting and relaunching, boundary-length, missing-file, and disk-error cases
remain useful additional tests.

| Case | Action | Expected result |
|---|---|---|
| Save and reload | Enter `hello`, Save, Clear, Load | Field contains `hello`; status reports loaded |
| Persistence | Save, quit, launch again, Load | The same note is restored |
| Overwrite | Save `first`, replace it with `second`, Save, Load | Only `second` is loaded |
| Empty file | Clear, Save, Load | Field remains empty; no stale bytes reappear |
| Length boundary | Save and reload 255 printable bytes | All 255 bytes are preserved |
| Missing file | Remove `Note.txt`, then Load | A clear “not saved yet” message appears |
| Disk error | Try a read-only or full test volume | Save reports failure and does not claim success |

Repeat the tests after changing file handling or event bindings. Use short
ASCII/MacRoman-compatible text for this beginner sample; the field is not a
Unicode editor.

## 7. Test on a real Macintosh

This project is designed for the Mac SE's monochrome 512 × 342 display, but
physical hardware compatibility has not been certified.

1. Back up the target HFS disk and confirm the Mac boots System 7.
2. Build the application in the IDE. If the Mac runs System 7.5.5 and has the
   MacStudio Agent installed, open PowerShell at the repository root and
   export the app disk (in the project's `.build` folder) as MacBinary II:

   ```powershell
   $repoWindows = (Get-Location).Path
   $repoWsl = (wsl.exe --distribution Ubuntu -- bash -lc "wslpath -a '$repoWindows'").Trim()
   $command = "cd '$repoWsl' && scripts/wsl/mac-test-bridge.sh export-macbinary tutorial/samples/notepad/.build/DesignerForm.dsk DesignerForm tutorial/samples/notepad/.build/Notepad.bin"
   wsl.exe --distribution Ubuntu -- bash -lc $command
   ```

3. In **Window → Serial Agent Connection**, connect at the same baud rate as
   the Agent, choose **Send MacBinary Package...**, and transfer the generated
   `Notepad.bin`. See the [Serial Agent connection
   manual](../../docs/serial-agent-manual.md) before wiring a physical serial
   link.
4. On the Mac, launch the transferred app. Save a note, quit, relaunch, and
   load it. Confirm `Note.txt` is created beside the application on the HFS
   volume.

The Agent transfer procedure is documented and emulator-tested, but the
physical Mac/MOXA connection is not yet verified. The Agent's System 7.0
behavior is also pending; for that OS version, use a known-good HFS transfer
method and treat the run as experimental.
