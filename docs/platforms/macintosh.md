# Macintosh

ClassicStudio builds 68k System 7 applications with Retro68. Use Mini vMac for the monochrome Plus and SE,
or Basilisk II for the integrated colour profiles. PowerPC is a candidate in the profile catalog and the IDE
has no PowerPC build path.

## Install the toolchain and emulator

Start with [Installing tools](../installing-tools.md) for the shared installer and tool-directory lookup.
See [ROMs, system disks and licensed media](../roms-and-media.md#apple-ii-and-macintosh) for the media this target uses.

- Build [Retro68](https://github.com/autc04/Retro68) inside [WSL](https://learn.microsoft.com/windows/wsl/install)
  following [the Retro68 steps below](#building-retro68-in-wsl-ubuntu). Set
  `RETRO68_TOOLCHAIN` to the Linux install path (the default is `$HOME/retro68-build/toolchain`) and `WSL_DISTRO` to
  the name of the WSL distribution (default `Ubuntu`) if using different locations.
- Install [Mini vMac](https://www.gryphel.com/c/minivmac/download.html) in a variation matching your target Mac or
  [Basilisk II](https://basilisk.cebix.net/) for supported color profiles. Set `MINIVMAC_DIR` to the emulator folder or
  use `.local-tools/emulators`. Set `BASILISK_DIR` to the folder containing `BasiliskII.exe` or use
  `.local-tools/emulators/BasiliskII`.
- Put the Macintosh ROMs and System disks you supply in your own folder and set `MAC_IMAGES_DIR`, or use the
  checkout's `images` folder. Choose a ROM and boot disk that match the emulator profile.

## Building Retro68 in WSL Ubuntu

The Retro68 toolchain is installed under the WSL user's home directory, not into the Git worktree. The first-time Ubuntu prerequisite installation, when needed, is:

```powershell
wsl.exe -d Ubuntu -u root -- apt-get update
wsl.exe -d Ubuntu -u root -- apt-get install -y --no-install-recommends `
  cmake libgmp-dev libmpfr-dev libmpc-dev libboost-all-dev bison flex texinfo ruby git
```

Run the reproducible project entrypoint from the repository root:

```powershell
wsl.exe -d Ubuntu -- bash scripts/wsl/build-retro68.sh
```

It clones the [Retro68 upstream source](https://github.com/autc04/Retro68), initializes its submodules, builds classic 68k and PowerPC toolchains without the optional Carbon target, and verifies both compilers and the `Rez` resource compiler under `~/retro68-build/toolchain/bin`. Retro68's `RIncludes` paths are generated include-resource directories, not executable tools. The build does not install or download a Macintosh ROM or system image.

## ROM and System disk selection

The default local layout uses Git-ignored paths.

| Item | Location |
|---|---|
| Mac ROM set | `images/` with the same sub-folders as the original set (`128KB ROMs`, `256KB ROMs`, ...) |
| Mini vMac, Plus build | `.local-tools/emulators/MiniVmac-Plus/Mini vMac.exe` |
| Mini vMac, SE build | `.local-tools/emulators/MiniVmac-SE/Mini vMac.exe` |
| System 7 disk | `images/OS_755_2GB.dsk` (partitioned), or `images/System7_0_1.img` (raw HFS) |

`Core/MacBootDisks.cs` holds the model/disk compatibility table (`Catalog`: file name, description, compatible profile
ids, best first; `DefaultRomRelativePath` per profile). `MacBootDisks.Select(profileId, imagesRoot)` returns a
`MacBootSetup` (disk, ROM or an error that names the missing file and the Tools > Options folder);
`ResolveImagesRoot` honours the `mac-roms` tool directory. `MainWindow.Build.cs` and `MacGuestTestRunner` call it
before launching and pass the result as `-DiskImagePath` / `-RomImagePath` (`MacBuildRunCommand`); the script
`build-and-run-mac-se.ps1` applies the same table when it is run without `-DiskImagePath`. A new System image or model
is one catalogue entry (tests: `MacBootDisksTests`).

The tested combination is the **Macintosh Plus** profile (`mac-plus-68k`): Mini vMac Plus build, the Plus v3
ROM and a System 7.0.1 raw volume. That System 7.0.1 image is a "Minimal" install for the Plus and stops with
a "Minimal software" message on the SE build, so the SE profile needs its own System 7.5.5 image. The run
scripts accept raw HFS volumes, create `:System Folder:Startup Items` when it is missing, check the ROM hash
for the profile and pick the emulator folder per profile. `.gitattributes` keeps the WSL scripts on LF.

## 68k Hello, Mac development loop

The WPF IDE's **Build & Run** command generates the current designer form and
routes it through the same build/boot workflow. To build the tracked Hello Mac
sample directly from Windows PowerShell:

```powershell
.\scripts\windows\build-and-run-mac-se.ps1
```

The default workflow builds the tracked `tutorial/samples/hello-mac` source
with Retro68 in WSL Ubuntu and writes an HFS application disk at
`.local-tools/retro68-hello-mac-build/HelloMac.dsk`. It extracts the source
System 7 disk's HFS partition to disposable boot media, installs the
application in Startup Items, and starts Mini vMac. The source disk and ROM
are not modified.

To run a generated Color QuickDraw form with Basilisk II, select **Run →
Basilisk II** in the IDE, choose a Color Classic, PowerBook 165c or LC III target, and
use **Build & Run**. The matching local ROM is selected by default; the
integrated run uses generic Basilisk II model ID 5 and does not claim exact
hardware emulation. To run the tracked Hello Mac sample directly under the
PowerBook profile, use:

```powershell
.\scripts\windows\build-and-run-mac-se.ps1 `
  -Emulator BasiliskII `
  -TargetProfileId mac-powerbook-165c-68k `
  -GuestScreenWidth 640 `
  -GuestScreenHeight 400
```

The Color Classic target uses `-TargetProfileId mac-color-classic-68k` and
512 × 384 dimensions. Use the native form mailbox on the Plus and SE profiles for Build & Test.

The matching launch-only command is available when an application disk has already been built:

```powershell
.\scripts\windows\boot-mac-se.ps1 `
  -DiskImagePath .\images\OS_755_2GB.dsk `
  -RomImagePath ".\images\256KB ROMs\1987-03 - B2E362A8 - Mac SE.ROM" `
  -AppDiskImagePath .\.local-tools\retro68-hello-mac-build\HelloMac.dsk
```

## High-resolution games (colour Mac, 640 x 480)

On the **Macintosh II** (13 and 16 inch) and **LC III** profiles the graphical games that have native colour art, and
Vector Arena, Crypt Delve and Pong Duel, draw a 512 x 384 picture: 32 x 24 cells of 16 x 16 pixels with art made for
that size and a smoothed 16 x 16 font, unscaled in a window. The art is `assets/sprites/<game>_hires.cmsprites`; edit it
in the Sprites editor and build again. Projects made before this change keep the old 256 x 192 picture until created
again. HCM, Lantern Reach, Thistle Raid and Mars Conquest have no high-resolution colour art. The Color Classic
(512 x 384) and PowerBook 165c (640 x 400) screens are too small for the window with the menu bar and keep 256 x 192.

**Build & Run** starts Basilisk II for the LC III profile with a 1 MB LC III ROM that you supply and a System 7.5.5 disk.
The Macintosh II profiles have no configured emulator (Basilisk II does not run the Mac II ROM).

![Depot Shift on a colour Macintosh at 640 x 480](../images/games/depot-mac-hires.png)

## Templates, display and input

Under **Desktop application**, choose a native form such as **Blank window**, **Click counter**, **Alert demo**,
**Stopwatch** or **Launch counter**, or select **LVGL form**. Native forms use the Toolbox event loop, with
keyboard and mouse input and the guest System appearance. Sound in games uses the Mac Sound Manager.
The Plus and SE are 512 × 342 monochrome. The emulator-backed colour profiles have 8-bit windows at
512 × 384 (Color Classic), 640 × 400 (PowerBook 165c) and 640 × 480 (LC III). Check the application's memory partition in
the Finder settings. The LVGL runtime requests a 2 MB partition.

The portable games run as ordinary applications: a titled window with a close box, an Apple menu (About and the desk
accessories) and **File > Quit** (Command-Q). The native 1-bit editions of Mars Conquest, Lantern Reach and Thistle
Raid on the Plus, SE and Classic use the whole screen and have no window edition: a menu bar and title bar leave less
than their 512 x 342.

The spreadsheet has a toolbar, formula bar and QuickDraw charts, and holds 26 × 100 cells. The word
processor uses TextEdit, Standard File, font and size menus, and has room for 30,000 characters.
Its documents are Macintosh TEXT files with creator code MWPR. Build & Run uses a disposable System
volume. Use persistent media for files you want to keep across runs. The Plus spreadsheet passed its
save/open self-test in Mini vMac. See the [common self-test instructions](../platforms-and-examples.md#save-and-open-are-tested).

The Macintosh also has the [Serial Terminal demo](../../tutorial/samples/serial-terminal/README.md),
the [RetroTerm tutorial](../../tutorial/guides/classic-mac-for-dummies-4-retroterm.md) and
the [serial and transfer components](../serial-and-transfer.md).

Graphical examples include Depot Shift, HCM, Sunset Circuit, Vector Arena, Orbit Pinball and Metro Planner.
Sunset Circuit uses the tile-based road renderer. The game manuals identify text variants and controls.

See the [captured game runs](../overview-parts/mac.md) and the [game manuals and screenshots](../games-overview.md).

![Spreadsheet on the Macintosh Plus](../images/apps/spreadsheet-mac-plus.png)
![LVGL form on a Mac Plus (Mini vMac)](../images/mac-lvgl-form.png)
![Word processor on a Mac Plus](../images/apps/word-processor-mac-plus.png)

## System 7 designer and QuickDraw

The eight-widget showcase builds with Retro68 and has completed a Mini vMac
Build & Test run on the Mac SE/System 7.5.5 profile. Guest telemetry reported
all eight widget types and handled clicks for all seven interactive types.
Pixel-by-pixel visual comparison against a physical System 7 desktop remains
pending.

The built-in catalog contains the classic System 7 controls listed below. It
does not include custom CDEFs, appearance-era controls, or later convenience
widgets.

| Widget | Classic implementation | Designer properties |
|---|---|---|
| Static Text | DITL `StaticText` | Text |
| Editable Text | DITL `EditText` | Text |
| Push Button | DITL `Button` | Text |
| Checkbox | DITL `CheckBox` | Text, checked |
| Radio Button | DITL `RadioButton` | Text, group, selected |
| Popup Menu | DITL button plus a `MENU` resource and `PopUpMenuSelect` | Text, menu items, selected index |
| List Box | DITL `UserItem` initialized with List Manager | Items, selected index |
| Scrollbar | DITL `UserItem` initialized with Control Manager `NewControl` | Minimum, maximum, value |

The **Graphics** palette is separate from the control palette and contains
QuickDraw primitives:

| Primitive | Variants | Guest drawing API |
|---|---|---|
| Line | Line | `MoveTo` / `LineTo` |
| Rectangle | Outline, solid, dithered | `FrameRect`, `PaintRect`, `FillRect` |
| Circle / oval | Outline, solid, dithered | `FrameOval`, `PaintOval`, `FillOval` |
| Arc | Outline, solid, dithered | `FrameArc`, `PaintArc`, `FillArc` |

Graphics are ordinary designer instances with target-pixel bounds. Circles
become ovals when resized to a non-square aspect ratio. Arc properties are
`startAngle` (0–359 degrees) and `sweepAngle` (1–359 degrees). Color-target
graphics expose a `Color` property in `#RRGGBB` form; dithered variants also
expose `Dither background`. The generated Color QuickDraw draw procedure uses
`RGBForeColor`/`RGBBackColor` and QuickDraw's `qd.gray` pattern. These color
properties are hidden for monochrome targets, which keep black drawing and the
standard black/white dither. Native Dialog Manager controls continue to follow
the guest system appearance; they do not have per-widget RGB properties.
The guest uses DITL `UserItem` draw procedures and standard QuickDraw calls; no
custom CDEF resource is required.

Line instances store `startX`, `startY`, `endX`, and `endY` as percentages of
their bounding box. Drag either endpoint grip to change the line's slope; the
designer expands or rebases the box as needed while keeping both endpoints
inside the form.

Popup menus use the Menu Manager rather than a popup CDEF resource. The list
widget creates its list with the List Manager; the standalone scrollbar uses a
Control Manager scrollbar. These implementations avoid requiring custom system
extensions.

## LVGL on the classic Macintosh

The Mac LVGL form (`MacLvglForm`, template id `lvgl-form`) reuses the shared LVGL pieces: the widget catalogue
(`FreeRTOSx86WidgetCatalog`) and the code generator (`AmigaLvglForm.GenerateForm` over `FreeRTOSx86GuiCodeGenerator`).
A project is marked by form type name `LvglForm` (`MacLvglForm.IsLvglProject`); loaders pick its registry with
`MacLvglForm.RegistryForProjectJson`, and the IDE passes it to `ApplyPlatform` so palette and Widgets ribbon show the
LVGL groups. Such a project has `src/form.c` (generated, `form_create()`) and a generated `CMakeLists.txt`, but no
`main.c`/`user_events.c`: `platforms/mac/runtime/mac_gui.c` supplies `main()`.

The driver (`platforms/mac/runtime`) renders LVGL into a 24-line partial buffer; the flush callback converts the area
into a full-frame off-screen image (1 bpp, bit inverted because QuickDraw 1 is black; or 8-bit RGB332 with a matching
colour table) and `CopyBits` blits it to a document window. Input: `GetMouse`/`Button`, keyDown events (arrows, Return,
Delete, Tab) into a default LVGL group. Tick: `TickCount`. `lv_conf.h` is LVGL 8.3 with all widgets, big-endian;
`LV_COLOR_DEPTH` (1 or 8) comes from the target profile through the CMake file, `lvgl_size.r` sets a 2 MB partition
and `main()` reserves 48 KB of stack. LVGL itself is referenced in place (`platforms/dos/runtime/third_party/lvgl-v8.3`);
`scripts/wsl/build-hello-mac.sh` passes `CLASSICMAC_RUNTIME_DIR` and `LVGL_DIR` to CMake.

Verified: 1-bit build run in Mini vMac (Mac Plus, mouse and click on widgets). The 8-bit LVGL path was compiled for the Color Classic and PowerBook profiles. The recorded Basilisk II smoke runs exercised native QuickDraw forms.

## Native form generation

The Core project owns immutable designer instances, widget metadata, registry
validation, target constraints, the test bridge protocol, and the Macintosh
resource/source generator. The WPF application renders the registry's preview
IDs, edits the shared designer model, and submits that model to the generator.
Each widget definition supplies a guest code-generation strategy; optional
strategy hooks contribute resources, declarations, initialization, simulated
test actions, event handling, runtime bounds updates, and cleanup.

```mermaid
flowchart LR
    UI[WPF designer] -->|creates and edits| Model[DesignerControl]
    UI -->|resolves| Registry[DesignerWidgetRegistry]
    Registry --> Definition[DesignerWidgetDefinition]
    Definition --> Category[Controls or Graphics palette]
    Definition --> Preview[WPF preview renderer]
    Definition --> Strategy[IMacWidgetCodeGenerator]
    Model --> Generator[MacFormCodeGenerator]
    Model -->|event bindings| EventCode[DesignerEventCodeSynchronizer]
    EventCode --> UserSource[user_events.c]
    Model -->|OnClick dispatch| Generator
    Strategy --> Generator
    Generator --> Rez[DITL and Rez resources]
    Generator --> C[68k C application]
    Generator --> Bindings[Stable-ID component accessors]
    Rez --> Retro68[Retro68 build]
    C --> Retro68
    Retro68 --> HFS[Application HFS disk]
    HFS --> MiniVmac[Mini vMac]
    HFS --> Basilisk[Basilisk II]
```

### Designer model and catalog

`DesignerControl` is an immutable instance with a stable ID, widget type ID,
display text, target-pixel bounds, an immutable string property map, and an
immutable event-to-handler map. `WithText`, `WithGeometry`, `WithProperty`, and
`WithEvent` return updated copies while preserving the other designer state.
The registry resolves a widget type, creates instances using its defaults, and
checks minimum size, property values, and event bindings before generation.

`DesignerWidgetDefinition` is the palette and schema entry: stable ID, display
name, preview renderer ID, default/minimum size, default text, interactivity,
property and event schemas, toolbox category, accessor capabilities, and guest generator.
`ClassicMacWidgetCatalog.CreateRegistry` creates both the standard controls and
QuickDraw graphics. Applications may create another registry and register
additional definitions without changing the existing definitions.

The designer provides an adjustable 2–64 pixel dot grid, optional snap-to-grid,
Ctrl-click multi-selection, edge alignment, and eight Visual Studio-style
resize grips for a single selected widget. Directional cursors indicate the
edge or corner being dragged. Grips are available while selected; dragging the
widget body in Select / Move preserves group spacing. Resizing respects each
widget's minimum size and form bounds. Graphic lines additionally show two
independent endpoint grips. The preview renders graphics in the selected
target's color mode and requests the classic Chicago font; Windows may
substitute a local fallback font, so the preview is not a bit-exact
reproduction of Apple's original font rasterization.

```mermaid
classDiagram
    class DesignerControl {
        +Id
        +WidgetTypeId
        +Text
        +X
        +Y
        +Width
        +Height
        +Properties
        +Events
        +WithText()
        +WithGeometry()
        +WithProperty()
        +WithEvent()
    }
    class DesignerWidgetRegistry {
        +Register(definition)
        +GetRequired(widgetTypeId)
        +CreateControl(...)
        +ValidateControl(control)
    }
    class DesignerWidgetDefinition {
        +Id
        +PreviewRendererId
        +DefaultWidth
        +DefaultHeight
        +MinimumWidth
        +MinimumHeight
        +Properties
        +Events
        +CodeGenerator
    }
    class IMacWidgetCodeGenerator {
        <<interface>>
        +AppendResourceItem()
        +AppendAdditionalResources()
        +AppendDeclarations()
        +AppendInitialization()
        +AppendTestInteraction()
        +AppendEventHandling()
        +AppendControlBoundsSetter()
        +AppendCleanup()
    }
    DesignerWidgetRegistry o-- DesignerWidgetDefinition
    DesignerWidgetDefinition --> IMacWidgetCodeGenerator
    DesignerControl --> DesignerWidgetDefinition : WidgetTypeId
```

### Generation and execution

The generator validates IDs, resource strings, widget properties, minimum
geometry, and the target form bounds before producing a DLOG/DITL resource,
guest C source, and CMake project. DITL coordinates include the dialog title-bar
offset; designer coordinates remain relative to the form content.

`designer_form.c` exposes `MacStudioRunForm()`, which initializes the Toolbox,
creates designer widgets, calls `MacStudioFormDidLoad()`, and then enters the
dialog event loop. The editable `main.c` owns `main()` and the form-load hook;
the generated C header defines the configurable form type (default
`MainForm`) as an alias for `DialogPtr`. `main.c` is created only when absent,
so builds do not overwrite user code. `user_events.c` is also preserved across
regeneration.

```mermaid
flowchart TD
    Entry[Editable main.c] -->|main| Runtime[MacStudioRunForm]
    Runtime --> Init[Initialize Toolbox and widgets]
    Init --> Hook[MacStudioFormDidLoad]
    Hook --> Loop[Dialog event loop]
    Loop -->|unbound legacy click| Legacy[user_events.c callback]
    Loop -->|bound OnClick| Handler[Named user_events.c handler]
```

### Object Inspector events

The event editor follows the Delphi 7 / C++Builder Object Inspector workflow:
select a visual component, inspect its **Events** page, and double-click the
handler value to create or open its implementation. The selected interactive
widget switches the inspector to Events, where the built-in controls expose
`OnClick`. This mirrors the Object Inspector's event-handler flow described in
the [Embarcadero event-handler guide](https://docwiki.embarcadero.com/RADStudio/Sydney/en/Event_Handlers)
and [Events page reference](https://docwiki.embarcadero.com/RADStudio/Athens/en/Events_page).

`DesignerControl.Events` persists the event name and C handler identifier in
the project JSON; legacy schema-1 controls without an `events` field load with
no binding. `DesignerWidgetDefinition.Events` describes which events a widget
supports, allowing the inspector to add events without changing its layout.
The current Macintosh runtime generates `OnClick`; an unbound control retains
the older `MacStudioUserControlClicked` callback for compatibility.

Enter a handler name and press **Go**, or double-click the value. The IDE
validates the name, adds a no-op implementation to `src/user_events.c` only if
one does not exist, saves the project binding, and opens the implementation.
For example:

```c
void RunButtonClick(MainForm form, short item)
{
    Rect bounds;
    if (MacStudioGetControlBounds(form, "run-button", &bounds) == noErr)
    {
        bounds.left += 8;
        bounds.right += 8;
        MacStudioSetControlBounds(form, "run-button", &bounds);
    }
}
```

`designer_form.h` declares bound handlers using the selected form type and the
Dialog Manager item number. Generated dispatch invokes the bound method
directly; handlers with the same name can be shared by multiple controls.
Renaming the form type updates bound handler prototypes and implementations.
The binding is persisted with the visual model, while the implementation
remains user-owned and is never replaced by form generation.

The generated application initializes the Dialog, Control, List, and Menu
Managers as needed. Its interactive event loop dispatches dialog actions to
widget handlers and stays open while the form is running; close an IDE-owned
session with **Stop Emulator**. In
`Build & Test`, the host stages a versioned request file on a disposable HFS
volume. The guest exercises registered widget test actions and writes form,
widget type, bounds, events, and errors to telemetry. The generated test actions
also check editable-text round-tripping, checkbox/radio state, popup/list
selection, and scrollbar values. Mini vMac locks mounted
disk images exclusively, so the existing host workflow uses the screen marker
to detect completion, stops the emulator, and then extracts the mailbox.

Mini vMac's FAQ states that the emulator does not currently support networking
and its emulated serial ports have nothing attached. The IDE therefore uses
disk-image transfer and the guest mailbox rather than assuming live TCP/IP or
serial IPC. Source: [Mini vMac FAQ](https://www.gryphel.com/c/minivmac/faq.html).

### Working with generated forms

Click the empty form canvas to select the form and edit form-level properties.
The inspector controls the title bar, grow/resize, close and zoom boxes,
title-bar dragging, launch visibility, centering, initial client size, and
screen position. A titleless form cannot use title-bar controls. Resizable
forms generate a classic grow box and handle grow, zoom, drag, and close events;
closing the window runs normal component cleanup. Width and height are limited
to the selected target's usable screen area, and controls must remain within
the configured client bounds. Hidden-on-launch forms remain visible in the
designer so they can still be edited.

The project creates editable `src/main.c` and `src/user_events.c` files if they
are absent. The Project Explorer exposes them immediately, and the AvalonEdit
tab can open and save them; generated `designer_form.c`, `designer_form.h`,
`designer_form.r`, and `CMakeLists.txt` remain read-only. Build & Run writes
generated form sources under `src` and builds into `build`, preserving both
user files.

Use `MacStudioFormDidLoad(DialogPtr form)` in `main.c` to initialize or position
widgets after the generated controls exist. `designer_form.h` defines the
project's configurable C form type and stable-ID accessors. The generic
`MacStudioSetControlBounds` and per-widget named `...Bounds` setters accept a
`Rect` relative to the content area, validate it against the target form, and
update the corresponding native control, list, scrollbar, or QuickDraw item.
The getters and setters return `noErr` on success and `paramErr` for invalid
IDs, bounds, or unsupported items. For example:

```c
void MacStudioFormDidLoad(DialogPtr form)
{
    Rect bounds;
    if (MacStudioGetControlrun_002DbuttonBounds(form, &bounds) == noErr)
    {
        bounds.left += 8;
        bounds.right += 8;
        MacStudioSetControlrun_002DbuttonBounds(form, &bounds);
    }
}
```

The event loop invokes a bound `OnClick` handler for controls with an assigned
method. Unbound controls still reach
`MacStudioUserControlClicked(DialogPtr dialog, const char *controlId, short item)`
in `user_events.c`, including Build & Test actions. Keep click behavior in that
file so designer regeneration does not overwrite it. Include `designer_form.h`
to use generated component accessors. Stable IDs mean handlers do not depend
on item numbers that can change when controls are reordered:

```c
short checked;
if (MacStudioGetControlValue(dialog, "include-details", &checked) == noErr && checked)
{
    /* Checkbox is enabled. */
}
```

For every component, `designer_form.h` generates a stable-ID macro and named
bounds getters and setters. Text-bearing and value-bearing widgets receive
matching accessors, for example
`MacStudioGetControlinclude_002DdetailsValue` for the stable ID
`include-details`. Non-alphanumeric ID characters are encoded in the generated
C symbol. The generic API remains available for dynamic IDs. Bounds are
reported relative to the form content area, excluding the title bar.

The legacy callback receives a stable component ID and can keep shared
dispatch logic by comparing that ID. A bound handler is component-specific and
can use its generated named accessors directly:

```c
if (strcmp(controlId, MACSTUDIO_ID_CONTROLINCLUDE_002DDETAILS) == 0)
{
    short checked;
    if (MacStudioGetControlinclude_002DdetailsValue(dialog, &checked) == noErr && checked)
    {
        /* Respond to the checked component. */
    }
}
```

## Native form components

The **Components** palette follows the Delphi/C++Builder nonvisual component
pattern. Instances appear in the component tray, expose their properties and
events in the inspector, and are saved with the project. Menu items generate
native Menu Manager resources and dispatch a bound `OnClick` handler. A
Standard File component exposes `MacStudioFileLoad` and `MacStudioFileSave`;
file-operation failures dispatch `OnError`, while canceling a Standard File
dialog returns `-128` without treating cancellation as an error.

| Component | Configurable properties | Events |
|---|---|---|
| Standard File | Open/save prompts, default name, four-character file type | `OnError` |
| Menu Item | Menu title, caption, optional shortcut, enabled state | `OnClick` |
| Serial Port | Modem/Printer port, 300–57600 baud, 7/8 data bits, parity, 1/2 stop bits, flow control | `OnDataAvailable`, `OnError` |
| Protocol Transfer | Required serial component reference, XMODEM/XMODEM-CRC/XMODEM-1K/ZMODEM, 1–120 second timeout, ZMODEM file name | `OnProgress`, `OnComplete`, `OnError` |

A Serial Port component configures the built-in Modem or Printer serial driver.
`MacStudioSerialOpen`, `MacStudioSerialClose`, `MacStudioSerialRead`, and
`MacStudioSerialWrite` operate on its configured port; I/O failures dispatch
`OnError`. The generated event loop polls `SerGetBuf` and dispatches
`OnDataAvailable` when bytes are waiting. Only one component may claim each
physical port in a project. `MacStudioSerialOpen` opens the selected Macintosh
serial input and output drivers and retains their returned reference numbers
for reset, read, write, and close operations. Mini vMac does not provide
serial-device passthrough. Basilisk II has been verified with the configured
VSPE pair COM30 (IDE) and COM31 (Serial A / Modem) at 9600 baud, 8-N-1, with
ASCII traffic in both directions. This confirms the emulator path only; real
hardware still requires a suitable serial adapter and null-modem cable.

## Standard Menus and Preferences components

**Standard Menus** (`standard-menus`) adds an Apple menu (About plus desk accessories), an optional File menu
with Quit (Cmd-Q) and an optional Edit menu (Cmd-Z/X/C/V) wired to the dialog's active text field through
TextEdit and the scrap. Cmd keys go through `MenuKey`. `HandleDesignerMenuChoice` dispatches menu choices from
the menu bar, Cmd keys and test requests, and also serves Menu Item components.

**Preferences** (`preferences`) generates a struct of typed settings from `name:type:default` entries separated
by semicolons (`int`, `bool`, `string`), with `MacStudioPrefsLoad<Id>()`, `MacStudioPrefsSave<Id>()` and
`MacStudioPrefsDefaults<Id>()`. The file lives in the System Folder's Preferences folder (the application
folder without Folder Manager) and is loaded when the form starts.

The wizard also offers a *Stopwatch* (Timer) and a *Launch counter* (Preferences) template.

## Application identity, alerts, timers, and the developer loop

**Application (Finder) settings.** With the form selected, the inspector's
*Application (Finder)* section sets the creator code, the version (`1.2.3`), a
version note, the preferred and minimum memory partition, background and 32-bit
flags, and an optional Finder icon. They generate the `SIZE` and `vers`
resources and, with an icon, a `BNDL`, `FREF` and a default `ICN#`; the creator
code is passed to Retro68's `add_application`. A project with no settings
generates exactly what it always did. The settings are saved in the project
file (schema 3, `applicationInfo`) and are part of undo. Creator codes made only
of lowercase letters are reserved by Apple and are rejected.

**Alert component.** An *Alert* component (kind Note, Caution or Stop; message;
OK or OK/Cancel) generates `ALRT`/`DITL` resources and
`short MacStudioAlertShow<Name>(const char *message)`, which returns 1 for OK
and 2 for Cancel. Pass `NULL` to show the designed message.

**Timer component.** A *Timer* component (interval in milliseconds, enabled at
start) raises `OnTimer` from the event loop using `TickCount()` (60 ticks per
second, so the resolution is 1/60 s). Its API is
`MacStudioTimerStart<Name>()`, `MacStudioTimerStop<Name>()` and
`MacStudioTimerSetInterval<Name>(long ms)`. A project with a timer makes
`WaitNextEvent` sleep one tick instead of thirty so the timer stays accurate.

**New Project wizard.** *File -> New Project* offers templates (Blank window,
Click counter, Alert demo) and a target profile. Templates bring their own
`user_events.c`; existing files are never overwritten. Every template that has
widgets is compiled with Retro68 by the test suite.

**Problems and build output.** The bottom pane has *Output*, *Memory* and
*Problems* tabs. After a build, compiler, Rez, linker and CMake messages are
parsed into the Problems list; double-click (or press Enter) to open the file at
that line. The *Memory* tab measures the linked program with Retro68's `size`
tool and compares code, globals and an allowance for the stack with the `SIZE`
partition. The free-heap figure is an estimate. *Run -> Check Code* looks for
common mistakes in your C files: a C string passed where a Pascal string is
expected (`PASCAL001`), an endless loop that never calls `WaitNextEvent`
(`LOOP001`), `printf`-style console output (`IO001`) and over-long Pascal
literals (`PSTR001`). These are text heuristics, not a compiler.

**Builds, cleaning and disk images.** Generated files are rewritten only when
their content changes. CMake builds directly into the project's `build` folder
and reuses its objects when you build again. That folder holds the HFS disk image,
the MacBinary used for deployment and the linked program used for the memory report. *Run ->
Clean Build Output* removes the project's `build` folder and any legacy `.build` output. *Run -> Deploy
to Disk Image* copies the last build into an HFS image (`.dsk`, `.hda`, `.img`)
using Retro68's `hmount`/`hcopy`, replacing a file of the same name; the image is
modified in place, so close any emulator that has it open.



## Adding a widget

1. Choose a stable lowercase ID and add a `DesignerWidgetDefinition` with
   target-pixel defaults/minimums and typed property editor metadata.
2. Register the definition in the selected `DesignerWidgetRegistry`.
3. Add a preview renderer for `PreviewRendererId` to the WPF preview factory.
   Render monochrome black and white, and keep the preview within the supplied
   target pixel bounds.
4. Implement `MacWidgetCodeGenerator` for resource syntax and any additional
   Rez resources, initialization, event handling, Build & Test interaction, and
   cleanup. Leave unused hooks empty.
5. Add registry, generator, and bridge tests. If the widget is interactive,
   ensure its Build & Test action is routed through the same guest handler as a
   normal user action.
6. Build and exercise a form containing the widget on the intended emulator and
   operating-system profile before describing the target as verified.

Widget C and Rez extensions must use APIs present in the classic Toolbox and
Retro68's `Multiverse.h`/`Multiverse.r`. Some Control and List Manager APIs are
declared only in the umbrella header in the installed Retro68 interface set.

## Debugging and guest tests

**Build & Test** uses the disposable HFS mailbox with native System 7 forms on the Mini vMac Plus and SE
profiles. For source breakpoints, the separate scripted MAME Mac Plus target uses GDB. See the
[MAME and GDB setup and limitations](../debug-architecture.md).

## Build & Test mailbox protocol

The host writes `MacStudio.in` onto the disposable System volume; the app reads it at start, runs the
commands and writes `MacStudio.out`. Commands (one per line, header `MACSTUDIO/2`): `QUERY_FORM`,
`CLICK|id`, `GET_TEXT|id` (answers `TEXT|id|value`), `WAIT|ticks` (runs the event loop so timers fire),
`MENU|menuId|item` (answers an `EVENT|MENU|Menu_<id>_<item>` record) and `QUIT`. A modal alert answers its
default button during a test session instead of waiting for a person. The host finds the completion marker by
searching the lower part of the guest screen, so any form size or window kind works.

## Scenario files and `cms-test`

A scenario is JSON: a name and steps `click`, `wait`, `menu` (`[menuId, item]`) and `expectText`
(`{ "control", "equals" }`). `MacGuestScenario` parses and validates it, `MacGuestTestRunner` generates the
sources, builds, runs them in the emulator and compares the telemetry, and `ToJUnitXml` writes the report.

```
cms-test init <project.cmideproj>      # writes scenarios/default.scenario.json (one click per control)
cms-test run  <project.cmideproj> [--scenario f.json]... [--junit report.xml] [--workspace dir] [--profile id]
```

Exit code 0 means every scenario passed, 1 a scenario failed, 2 a usage or setup error. Without `--scenario`
it runs `scenarios/*.scenario.json`, or the default click-everything scenario.

The xunit class `EmulatorGuestTests` and `MacGuestScenarioTests` run real emulator sessions (about a minute
each) and are skipped when the prerequisites are missing; set `CMS_REQUIRE_EMULATOR=1` to make that a failure.

## Compatibility evidence

| Candidate | CPU | System software | Display | Compiler/resource tools | Emulator | Build | Guest boot / app launch | Result |
|---|---|---|---|---|---|---|---|---|
| Macintosh SE | 68k | System 7.5.5 (user-supplied image) | 512×342, 1-bit | Retro68 68k; HelloMac built with GCC 16.1.0 and Rez | Mini vMac 36.04, custom Windows x64 `-m SE` variation | Passed; HFS app disk SHA-256 `8cad665941c8f77528380ce8304b479d948595a6fa589302790c44743d32aea8` | Finder boot observed; “Hello, Mac!” dialog captured from the mounted app disk | HelloMac sample verified on this setup; broader application compatibility not yet tested |
| Macintosh Color Classic | 68k | System 7.5.5 (user-supplied image) | 512×384, 8-bit window | Retro68 68k; generated Color QuickDraw smoke app built | Basilisk II 2025-01-24, generic model ID 5, local Color Classic ROM | Passed; generated app disk | Red, dithered blue/cyan, and green QuickDraw shapes visible in the guest | Generic Basilisk II color app run verified; exact Color Classic hardware remains a candidate |
| PowerBook 165c | 68k | System 7.5.5 (user-supplied image) | 640×400, 8-bit window | Retro68 68k; generated Color QuickDraw smoke app built | Basilisk II 2025-01-24, generic model ID 5, local PowerBook ROM | Passed; generated app disk | Red, dithered blue/cyan, and green QuickDraw shapes visible in the guest | Generic Basilisk II color app run verified; exact PowerBook hardware and LCD mapping remain candidates |
| Macintosh LC III | 68k | System 7.5.5 (user-supplied image) | 640×480, 8-bit | Retro68 68k; high-resolution games built | Basilisk II 2025-01-24, generic model ID 5, local LC III ROM | Passed; app in Startup Items | 512×384 native game pictures visible | Generic Basilisk II run verified; exact LC III hardware remains a candidate |
| Power Macintosh 6100 | PowerPC | System 7.5.5 candidate | 640×480, color candidate | Retro68 | SheepShaver 24-01-2025 available locally; profile not configured | Not run | Not run | Candidate; unverified |

The profile catalog also lists Macintosh II display variants as candidates. The SE boot used the user-supplied SE ROM (SHA-1 `58532b7d0d49659fd5228ac334a1b094f0241968`) and a temporary copy of the user's disk. The ROM matches the MAME Mac SE ROM definition. The source disk checksum was SHA-256 `4b7d468906b65c5814e96f0326d12ca3af7ece61c1edfa0d1a9a898681482bbc`; it was not modified.

Boot evidence: [Mac SE System 7.5.5 Finder desktop](../../feasibility/evidence/mac-se-system-7-5-5-desktop.png). Mini vMac's visible Demo overlay is a free-variation notice; the Finder desktop and mounted `2GB 7.5.5` volume are visible.

Application evidence: [HelloMac running in the Mac SE/System 7.5.5 guest](../../feasibility/evidence/mac-se-hello-mac.png). The screenshot shows the dialog after opening the application from the mounted second disk; it was captured from the emulator window on the secondary monitor.

Color QuickDraw evidence: the generated smoke app used the production form
generator and rendered red, dithered blue/cyan, and green graphics in Basilisk
II with the local Color Classic and PowerBook ROMs. Basilisk II's active model
was ID 5 (Mac IIci), not either exact target model. Screenshots:
[Color Classic](../../feasibility/evidence/basilisk-color-classic-quickdraw.png) and
[PowerBook 165c](../../feasibility/evidence/basilisk-powerbook-165c-quickdraw.png).
Default ROM paths:

- Color Classic: `images\1MB ROMs\1993-02 - ECD99DC0 - Color Classic.ROM`
- PowerBook 165c: `images\1MB ROMs\1992-10 - E33B2724 - Powerbook 160 & 165 & 165c & 180 & 180c.ROM`

Exact-model Color Classic and PowerBook guest runs, LC III, Macintosh II and PPC builds remain open.
The MAME SE and exact colour models require additional matching firmware. See the
[development and validation guide](../development.md) for how to record new evidence.

### Host and tool evidence

The feasibility records used Retro68 GCC 16.1.0 and Rez to build the 68k sample, Mini vMac 36.04
to boot System 7.5.5 and Basilisk II's 2025-01-24 Windows build for colour QuickDraw. A PowerPC
compiler was present in the toolchain probe. The host records also listed a SheepShaver Windows
archive and MAME 0.289. These tool-presence observations describe that checkout's recorded setup.

## Configured candidate run

1. Copy [feasibility/profile-config.example.json](../../feasibility/profile-config.example.json) to a user-managed local JSON file and edit the selected profile. Keep the local file out of source control.
2. Set `build.command` and `build.args` to the exact approved local build command. For WSL, call `wsl.exe` with an explicit distribution and script path; do not embed a shell command string when an argument array will do.
3. Set `artifactPath` to the exact output path produced by the build. The same path must be visible to the Windows emulator.
4. Set `emulator.command` and `emulator.args` for the installed emulator. Include the literal `{artifact}` as exactly one argument. Point emulator preferences to system software/ROMs the user is legally entitled to use; do not place images or ROMs in this project.
5. Review the local commands, then run:

```powershell
.\scripts\windows\build-and-launch-hello-mac.ps1 `
  -Profile mac-se-68k `
  -ConfigPath .\feasibility\profile-config.local.json
```

The script stops if the build fails or the expected artifact is absent. It starts the configured emulator and records its process ID. It does **not** wait for, inspect, or claim a successful guest boot/application launch. Observe the emulator manually, retain appropriate evidence, and update the compatibility matrix only after that verification. Use a distinct `-EvidencePath` for each run if you need to preserve several records.

## IDE serial terminal and demo project

Open **Window → Serial Terminal** to show the separate host-side terminal.
Select the COM port paired with the guest endpoint, choose the baud rate, and
connect. The terminal uses ASCII, 8 data bits, no parity, one stop bit, and
no flow control. Enter a line and press **Send** or Enter to transmit it with
a carriage return; incoming carriage returns are displayed as new lines.

The **Basilisk COM port** and **Guest port** fields configure the other endpoint
for future Basilisk II runs. Serial A is the Macintosh Modem port and serial B
is the Printer port. **Apply to Basilisk** saves the selected COM endpoint in
the IDE session; **Build & Run** passes it to Basilisk II as `--seriala` or
`--serialb`. The IDE-side COM port and Basilisk-side COM port must be different
members of the same virtual null-modem pair. The IDE does not install a driver
or create that pair. On Windows, [com0com](https://com0com.sourceforge.net/)
can be used to create the virtual null-modem pair; assign one endpoint to the
IDE terminal and the paired endpoint to Basilisk II. If com0com is unsupported
on the Windows version in use, [Eterlogic Virtual Serial Ports Emulator
(VSPE)](https://eterlogic.com/Products.VSPE_Download.html) is another option;
check its current Windows support and licensing. A physical serial connection
with a suitable null-modem cable can be used instead.

The loadable Color Classic example is
[SerialTerminal.cmideproj](../../tutorial/samples/serial-terminal/SerialTerminal.cmideproj).
Its `SerialPort1` component opens the Modem port at 9600 baud, 8-N-1. The
editable `main.c` opens the serial component when the form loads, and
`user_events.c` implements Send, Clear, receive, and error handlers. Open the
project, apply the guest COM endpoint in the terminal window, connect the
paired IDE endpoint, and choose **Run → Basilisk II** before **Build & Run**.
The project is usable without a COM pair, but its guest connection cannot be
tested until a real or virtual serial link is available.

Protocol Transfer components expose the `serialPortId`, `protocol`,
`timeoutSeconds`, and `fileName` properties. The protocol options are XMODEM
checksum, XMODEM CRC, XMODEM-1K, and ZMODEM. The serial reference is required
and must name a Serial Port component in the same project. ZMODEM's file name
must be printable ASCII and no longer than 63 characters. These properties and
the `OnProgress`, `OnComplete`, and `OnError` events persist with the project.

The generated API is declared in `designer_form.h`:

```c
short MacStudioProtocolSend(
    const char *componentId, const unsigned char *data, long length);
short MacStudioProtocolReceive(
    const char *componentId, unsigned char *data, long capacity, long *length);
short MacStudioProtocolGetProgress(
    const char *componentId, short *percentage);
```

Send and receive are synchronous and use the referenced Serial Port component.
The runtime opens that serial component on demand and leaves it open after a
transfer. Configure both endpoints with compatible baud, data bits, parity,
stop bits, and flow control. Pass the transfer component's stable ID, or use
its generated component-ID macro. Receive buffers are caller-owned; insufficient
capacity fails with `memFullErr` rather than overrunning the buffer. A valid
transfer reports `OnProgress` as the percentage changes, `OnComplete` only
after a successful protocol exchange, and `OnError` for runtime/configuration
or protocol failures. Invalid API pointers and unknown component IDs return
`paramErr`.

XMODEM supports checksum and CRC 128-byte blocks, and CRC 1024-byte XMODEM-1K
blocks. The runtime validates block numbers, complements and checksums, retries
failed blocks, handles cancellation and timeout, and acknowledges EOT. XMODEM
does not transmit the original file length, so the receiver strips trailing
`0x1A` padding bytes; a binary file that legitimately ends in those bytes
cannot be distinguished from padding by this API.

ZMODEM supports the generated memory-buffer, single-file transfer flow:
ZHEX and ZBIN16/32 headers, CRC-16/CRC-32 data subpackets, ZDLE escaping,
metadata, ZRPOS recovery, ZEOF, and the ZFIN/OO session close. CRC-32 data is
used only when the peer advertises CANFC32; otherwise the sender uses CRC-16.
The receiver advertises CRC-32 support. It accepts one file per API call and
does not implement batch sessions, resume persistence, conversion modes,
attention sequences, or arbitrary ZMODEM extensions. Receive has no output
path; its caller must store the returned buffer. The configured `fileName`
is ZMODEM transfer metadata only.

The XMODEM and ZMODEM byte engines passed host serial-loopback tests, and a
generated transfer-enabled project compiled and linked with the 68k Retro68
toolchain. The loopback validates protocol exchange between two instances of
this implementation, not third-party modem interoperability. Mini vMac does
not expose serial passthrough, so validate hardware-level serial behavior with
a real Macintosh or an emulator backend that exposes a serial connection.

Text accessors read or update Pascal strings on static text, editable text, and
standard button controls. Value accessors support checkbox/radio state (`0` or
`1`), zero-based popup and list selection, and scrollbar position. A list getter
returns `-1` when there is no selection; its setter accepts `-1` to clear the
selection. Invalid IDs, unsupported properties, and out-of-range values return
`paramErr`; successful operations return `noErr`.

## LVGL full screen and 1-bit

Besides **LVGL form** (a document window) there is **LVGL form (full screen)**, which covers the menu bar and ends with
Cmd-Q or Esc. On 1-bit profiles the form uses LVGL's mono theme, black on white. The common interface is
`platforms/lvgl/cs_gui.h` (see the developer manual).

![1-bit LVGL form, full screen](../images/lvgl-mac-1bit-full.png)
