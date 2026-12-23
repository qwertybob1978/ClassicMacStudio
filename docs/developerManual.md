# ClassicStudio Developer Manual

## Build the Windows installer

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and
[Inno Setup 6](https://jrsoftware.org/inno-setup/downloads#innosetup6) (6.3 or later in the 6.x series).
The script finds `ISCC.exe` in `INNOSETUP_HOME`, on `PATH`, and, when no path is set, in `C:\Program Files (x86)\Inno Setup 6` (then the other standard installation folders).
Run these commands from the repository root in PowerShell.

```powershell
.\build-installer.ps1
.\build-installer.ps1 -Configuration Release -Version 0.1.0 -OutputDir .\dist -SelfContained
.\installer\Test-InstallerPayload.ps1
```

The default is a Release, framework-dependent `win-x64` build using the version in the app project. Setup and the
app use the same version. The self-contained variant includes the x64 .NET runtime and adds `-self-contained` to
the output name. The setup executable and its `.exe.sha256` file are written to `dist/` by default. To verify the
download, compare the digest in that file to `Get-FileHash -Algorithm SHA256` on the executable.

The script publishes into a fresh `build/installer/stage/` directory and adds the license, notices and first-run
guide. The allow-list admits the known application files and NuGet dependencies, approved documentation, and the
Microsoft runtime pack files and their satellites for self-contained builds. The deny-list takes precedence and
checks names throughout the stage, including hidden and empty directories. ROMs, disk images, vendor folders,
`images/`, `.local-tools/`, scraped museum data, debug symbols and other unapproved files fail the build.

`installer/ClassicStudio.iss` compiles explicit, ordinally sorted file entries generated from the validated stage.
Deterministic .NET compilation, CI build mode, disabled debug symbols and fixed UTC Inno payload timestamps keep
builds repeatable. For a byte-for-byte comparison, use the same checkout contents, .NET SDK, runtime and NuGet
package versions, Inno Setup version and script parameters. The checksum describes the unsigned output of that build.

## Scope and compatibility

This IDE runs on Windows and generates Macintosh 68k applications. A
Macintosh SE / System 7.5.5 app launch was verified in Mini vMac, and generated
color QuickDraw smoke apps were launched with Color Classic and PowerBook ROMs
in Basilisk II. The designer stores widget geometry in target-screen pixels.

| Target profile | Designer display | State |
|---|---|---|
| Macintosh SE | 512 × 342, 1-bit monochrome | Mini vMac app launch verified on the System 7.5.5 setup |
| Macintosh Color Classic | 512 × 384, 8-bit color | Basilisk II Color QuickDraw smoke app rendered; exact hardware profile remains a candidate |
| PowerBook 165c | 640 × 400, 8-bit color LCD | Basilisk II Color QuickDraw smoke app rendered; exact hardware profile remains a candidate |

Select **Run → Mini vMac** for the Mac SE, or **Run → Basilisk II** for the two
color profiles. Build & Test remains limited to Mini vMac and Mac SE. Basilisk
II ran with generic model ID 5 (Mac IIci), using the Color Classic or
PowerBook ROM and target-sized 8-bit display windows; it does not emulate
those exact hardware models. These app runs validate generated color drawing
in that setup, not full hardware or application compatibility. MAME recognizes
the exact color models, but the additional firmware needed to boot them is not
present locally. MAME reports 640 × 480 output geometry for the PowerBook, so
its mapping to the native 640 × 400 LCD remains unverified.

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

## Architecture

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

### Emulator selection and run support

**Amiga runs (`WinUaeRunner`).** `CreateLaunch` writes `build/winuae-run.uae`, `s/Startup-Sequence` (`DH1:<program>`,
`AmigaBootMedia.StartupSequence`) and `<program>.info` (`AmigaBootMedia.CreateToolIcon`, an original WBTOOL DiskObject)
next to the program, which is mounted as `DH1:Project`. Kickstart 2.0+ machines (A500+, A600, A1200, A3000, A4000) autoboot
that folder (bootpri 0). `AmigaMachine.BootsFromFolder` is false for Kickstart 1.3 (A500): `AmigaBootMedia.CreateBootDisk`
generates an original 880 KB OFS floppy (boot block that only starts dos.library, root/bitmap blocks, `s/Startup-Sequence`)
attached as `floppy0`, and `SourceBuildPlan` links those builds with `-mcrt=nix13` because the default libnix startup
needs utility.library (not in 1.3). Config keys: `cpu_24bit_addressing` (false from the 68020 up) and
`chipset_compatible=A3000` for the A3000 ROM. No Cloanto disk is referenced or copied. Tests: `AmigaBootMediaTests`.

The **Run** menu selects an emulator independently of the designer target:

- **Mini vMac (Mac SE)** runs the 512 × 342, 1-bit Mac SE profile and supports
  Build & Test through its System 7.5.5 mailbox.
- **Basilisk II (Color Classic / PowerBook)** runs the 512 × 384 Color Classic
  and 640 × 400 PowerBook 165c profiles. The IDE uses model ID 5, an 8-bit
  window, and the matching local ROM image. These profiles are enabled for
  Build & Run but are not certified as exact machine emulation.

Build & Run extracts the Apple_HFS partition to a disposable volume, installs
the generated app in System 7 Startup Items, and launches the emulator with
that volume and the application disk attached. The source disk and ROM are
never modified. Basilisk II's generic machine model and display mapping can
differ from real Color Classic or PowerBook hardware; use a physical target or
an exact-model emulator to make hardware compatibility claims.

## Projects, files, and code

The top ribbon groups frequent actions into **Home**, **Components**, and
**Design** tabs: target/designer selection and Build & Run/Test/Stop; component
type selection and tray actions; then grid snapping and alignment. The sidebar
continues to expose the full visual and nonvisual palettes. Ribbon commands
reuse the same handlers as the existing workflows, and the ribbon/sidebar
component selectors stay synchronized. Its small vector icons are embedded as
WPF path geometry from [Pictogrammers Material Design Icons](https://github.com/Templarian/MaterialDesign);
see [third-party notices](../THIRD-PARTY-NOTICES.md) and the included
[Apache 2.0 license](../LICENSES/Apache-2.0.txt). No icon-font or UI-theme
package is required.

A project is stored as a versioned `.cmideproj` JSON file. Schema version 1
stores its name, target profile ID, visible form title, C form type name, stable
control IDs, widget types, target-pixel bounds, widget properties, and optional
event bindings. Its optional `components` collection stores nonvisual component
instances; older version-1 projects without it load with an empty collection.
Event mappings absent from older version-1 controls default to empty. The
optional form type field defaults to `MainForm` when loading older version-1
files. The optional `formProperties` object stores classic window behavior;
older version-1 files use the default centered, visible, titled, fixed-size
dialog. New names must be non-keyword C identifiers of at most 31 characters.
Loading validates the target, widget schema, unique IDs, event bindings,
component properties and references, and form bounds before changing the
designer.

Click the empty form canvas to select the form and edit form-level properties.
The inspector controls the title bar, grow/resize, close and zoom boxes,
title-bar dragging, launch visibility, centering, initial client size, and
screen position. A titleless form cannot use title-bar controls. Resizable
forms generate a classic grow box and handle grow, zoom, drag, and close events;
closing the window runs normal component cleanup. Width and height are limited
to the selected target's usable screen area, and controls must remain within
the configured client bounds. Hidden-on-launch forms remain visible in the
designer so they can still be edited.

The Project Explorer shows the project folder and expands directories on
demand. It omits build output and VCS internals. Double-click a text file to
open it in the AvalonEdit editor; C and Rez files use C++ syntax highlighting,
and common JSON, XML, C#, Markdown, PowerShell, and shell extensions have
matching definitions when available. Generated `designer_form.c`,
`designer_form.h`, `designer_form.r`, and `CMakeLists.txt` are read-only in the
editor.

The project creates editable `src/main.c` and `src/user_events.c` files if they
are absent. The Project Explorer exposes them immediately, and the AvalonEdit
tab can open and save them; generated `designer_form.c`, `designer_form.h`,
`designer_form.r`, and `CMakeLists.txt` remain read-only. Build & Run writes
generated form sources under `src` and builds into `.build`, preserving both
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

### Nonvisual components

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

### IDE serial terminal and demo project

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
[SerialTerminal.cmideproj](../tutorial/samples/serial-terminal/SerialTerminal.cmideproj).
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

## Editing, settings, and startup

**Start wizard and recent projects.** `StartWindow` (App) is shown by `MainWindow.ShowStartWizard` from
`App.OnStartup` (at application-idle priority) when there is no project argument, `ShowStartWizard` is true in
settings and `CLASSICSTUDIO_NO_START_WIZARD` is unset; `--smoke-test` returns before it. The most recently used
list lives in `settings.json`: `RecentProjects` (full paths, newest first, case-insensitively de-duplicated, capped at
`ClassicMacIdeSettings.MaxRecentProjects` = 20), `RecentProjectOpened` (path to UTC time), `ShowStartWizard` and
`LastProjectLocation`. `RecentProjectCatalog.Entries` (Core) turns them into rows (name, platform read with
`ClassicMacProjectSerializer.PeekPlatformId`, last opened, `Exists`); missing files stay visible as *(missing)* until
removed. *Create* reuses `NewProjectWindow`, whose last page collects name and location
(`location\name\name.cmideproj`) and then `MainWindow.RunNewProjectWizard` writes the project and scaffolds
the `GameWorkspace`. Tests: `StartWizardTests`.

**Platform relevance.** `PlatformRelevance` (Core, `Platforms/PlatformRelevance.cs`) is the capability table: for a
platform id (or null when no project is open) and a `PlatformCommand` it says whether the shell shows, disables or
hides it. Mac-only: emulator choice, Deploy to Disk Image, Check Code, Build & Test, Serial Agent Connection; Native
preview is DOS-only. `MainWindow.ApplyPlatformRelevance` applies it (called from `UpdateBuildRunAvailability` and
`UpdateWindowTitle`). A new platform-specific command adds an enum value and a row in the table, plus a case in
`PlatformMenuTests`.

**Application icon.** The master art is `src/ClassicMacIde.App/Assets/ClassicStudio.ico` (16, 24, 32, 48, 64, 128 and
256 px, transparent background) with `ClassicStudio.png` (256 px). The csproj uses it as `ApplicationIcon` (exe and
taskbar) and embeds both as WPF resources. `AppIcon.Install` (called first in `App.OnStartup`) gives every `Window`
the icon on load, so windows created later need no code; `AboutWindow` and `StartWindow` show the picture.

**Edit menu.** Undo and Redo (`Ctrl+Z`, `Ctrl+Y`) cover designer edits: adding,
deleting, moving, resizing, property changes, event bindings, nonvisual
components, and form properties. Drags and typing in one field merge into a
single step. The history keeps 200 steps and starts fresh when a project is
opened. It does not undo target-profile changes or edits in the code editor
(which has its own undo), and renaming the form type clears it because that
rewrites `user_events.c`.

Cut, Copy, Paste, Duplicate, Delete, and Select All work on visual components
(`Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Ctrl+D`, `Del`, `Ctrl+A`). Pasted components get
new unique IDs (`button-1` becomes `button-2`), are offset by 8 pixels and kept
inside the form, and keep their event handler names, so they share the original
handlers. **Edit → Order** changes stacking order; the order is also the item
order in the generated resources. The **Tree** tab in the toolbox lists the
components topmost first and stays in sync with the selection.

**Designer view.** Choose **Fit** or 100–300% zoom above the designer. Rulers
show form-content pixels (zero at the form's top-left, matching control
coordinates), with a marker that follows the mouse.

**Settings.** Per-user settings are stored in
`%LOCALAPPDATA%\ClassicStudio\settings.json` (override the directory with the
`CLASSICSTUDIO_DATA_DIR` environment variable). They hold recent projects
(**File → Recent Projects**), the selected emulator, the Basilisk II COM
endpoints, pane visibility, grid, zoom, rulers, and window placement. A corrupt
file is kept as `settings.json.bad` and defaults are used. The `toolPaths`
entry holds the tool directories (see below).

**Tool directories.** `ToolDirectories.cs` in Core defines `ToolDirectoryCatalog` (one `ToolDirectoryDefinition` per
tool: id, label, group, environment variable, validation, default candidates), `ToolDirectoryResolver` (setting, then
environment variable, then auto-detected default; `ToolDirectoryResolution.Source` says which) and the static
`ToolDirectories` (the settings, loaded lazily from `settings.json` `toolPaths` or pushed with `Configure`). The
toolchain and emulator locators (`Cc65Toolchain`, `Z88dkToolchain`, `AppleCommanderTool`, `AmigaGccToolchain`,
`DosToolchain`, the `IEmulatorRunner.Locate` implementations, `SourceBuildPlan.LocateCpmSystemDisk`, `LocateCc65`,
`HfsImageDeployer`, `Retro68Tools`) take an optional `Func<string,string?> environment`; the default is
`ToolDirectories.Environment`, which answers a tool's variable from its configured folder first (shaped as the locator
expects: a folder for `CC65_HOME`, an executable for `DOSBOX_X`) and from the real environment otherwise. An invalid
setting is skipped, so it never hides a working variable. New tools add a catalogue entry and use the variable name in
their locator; tests pass `resolver.Environment` explicitly (`ToolDirectoryTests`). The Macintosh PowerShell scripts get
`MINIVMAC_DIR`, `BASILISK_DIR` and `MAC_IMAGES_DIR` from `ToolDirectories.MacScriptEnvironment()` and `-WslDistribution`
from the WSL entry. The UI is `ToolOptionsWindow` (Tools > Options). PCem reads `roms` beside `PCem.exe`; the PCem ROM
entry is validated and shown but PCem itself is not redirected.

**Music designer.** The Sound editor (id `sound`, document `MainWindow.SoundDesigner.cs`) is integrated like the Form and
Flow designers. Core: `DockIds.MusicInspector`, `DockIds.Instruments` and `DockIds.Mixer` (`DockIds.MusicPanes`) are tool panes
in `DockLayouts.DefaultPlan` (right, left and bottom, hidden by default); the editor still belongs to
`PanelGroup.Behaviour`. App: `ApplyMusicDesignerState` (run on every document selection change and from
`EnforceToolRules`) shows the contextual `Music` ribbon tab and the three panes while the Sound document is the active one,
hides them otherwise, gives the document's pane most of the width (`DockWorkspace.SetDocumentEmphasis`) and opens or closes the
MIDI device. The Window menu has an entry per pane; Window > Layout and the remembered project layout include the panes. The
panes are registered with `RegisterTool` in `BuildMusicDesigner`; the old controls (`_soundChipBox`, `_soundTempoBox`, ...)
keep their names and are only re-parented, so the playback, file and export code did not change. Views: pattern grid
(`MainWindow.SoundTracker.cs`), piano roll and waveform (canvas drawings in `SoundDesigner.cs`). Mixer state lives in the
song: `SoundMixer` (`Sound/SoundMixer.cs`: mute, solo, `ChannelVolumes` 0-15, `Gain`, applied by `SoundSequencer`).
Pattern edits that are independent of WPF are in `SoundPatternOps` (transpose, volume interpolation, insert/delete row, resize).
Tests: `MusicDesignerTests`, `DockLayoutTests`; `SelfTestMusicDesigner` runs in the smoke test.


**Game sound.** The example games share a small sound layer in `Platforms/Source/Games`: `retro_sound.h` (a frame-driven
sequencer: `retro_sfx(id)`, `retro_music(on)`, `retro_sound_tick()`, `retro_sound_key()`), the backend call
`retro_gfx_tone(voice, note, noise)` declared in `retro_gfx.h` and implemented by every `retro_gfx_<platform>.c`, and the
generated `game_sound.h`. Data are byte pairs `{ note, frames }` (0 rest, 1..127 MIDI note, +128 noise, 255 end of list; the
tune loops, an effect stops); `GameSoundExporter` (`Sound/GameSoundExporter.cs`, export format `SoundExportFormat.GameSound`
of the Music designer, which writes `src/game_sound.h`) builds them from a `.cmsound`: the tune is channel 1 of the order list,
the effects are `SoundProject.Effects` (stepped pitch sweeps, two frames per step) plus the patterns named `Jingle ...` outside
the order list; `SFX_<NAME>` constants are generated from their names. `retro_sound.h` itself redefines `retro_gfx_present()` (so every
presented frame calls the tick) and `retro_gfx_poll_key()` (so the mute key, `M` or `RETRO_SOUND_MUTE_KEY`, is swallowed), which
makes games on `retro_gfx_game.h` and games that call `retro_gfx_*` directly (Vector Arena, Crypt Delve, Pong Duel) behave alike.
A game that reads keys in another translation unit (`retro_input.c`, Pong Duel) passes the key through `retro_sound_key()` itself. Builds with
`RETRO_NO_SOUND` or `RETRO_TEST_HOOKS` (the Game Test host driver) and text editions get empty `retro_sfx`/`retro_music` macros, so
nothing is linked and the engines stay deterministic. `GameSoundLibrary` (`Platforms/Source/GameSoundLibrary.cs`) holds the
original compositions as note strings (`E4:2 r:2 ...`, C4 = middle C, a note of two rows or more is released on its last row)
and creates each game's document with the chip of the platform; `PortableGameTemplate.ReadSourceFiles` adds `<stem>.cmsound` and
`game_sound.h` to every graphical edition, `GameSoundLibrary.SilentBecause` writes a silent header where the program has no room
(Watershed on the Apple II and C64, Breakwater Ledger, Ember Ledges, Flip Fields, Twenty-One Table, Lucky Reels and Comet Courier on the Apple II, HCM on the C64: measured with
the cc65 link map, the sound layer costs 600 to 1000 bytes on the 6502 and these programs end within a few hundred bytes of the
limit), and prefixes the backend with `#define RETRO_NO_SOUND 1` so the tone code is left out too. The Amiga run configuration turns WinUAE sound output on when `src/game_sound.h` exists.

| Platform | `retro_gfx_tone` | Voices (`RETRO_GFX_VOICES`) | Notes |
|---|---|---|---|
| C64 | SID voice 1 (tune and effects; voice 2 is used when `RETRO_GFX_VOICES` is set to 2), pulse or noise, PAL frequency table of one octave shifted | 1 | the effect takes over the voice and the tune goes on after it (one voice costs less code) |
| Amiga | audio.device, one channel per voice, an 8 byte square or 32 byte noise wave looped by DMA, Paula period table | 2 | a voice that cannot be allocated stays silent |
| DOS | PC speaker through `sound()`/`nosound()`, noise is a rattling pitch | 1 | the effect replaces the tune while it plays; no AdLib or Sound Blaster driver |
| Mac | Sound Manager note synthesiser channel, `freqCmd` with MIDI numbers, noise sounds as a tone | 1 | needs the Sound Manager (Gestalt checked); silent without |
| Apple II | speaker toggling at `$C030` | 0 | blocking effects of about one frame per step, no tune; pitch is approximate |
| CP/M, text editions | none | - | no sound code |

**Recipe for a new game (the follow-up pass).** Done for all existing examples, including Vector Arena, Crypt Delve, Pong Duel, Metro Planner and Orbit Pinball.
1. `GameSoundLibrary.cs`: add the base id to `Games` and `Stem`, and a `Create` case (notation `E4:2 r:2`, notes MIDI 36..83, tune 8 to 45 s, a "Jingle ..." pattern per ending, 4 to 12 effects, jingles at most 250 frames, other effects at most 60). A game that already has a `.cmsound` starter (Pinball, Metro) returns that document from `Create` and stops writing its own copy and its own sound header. Use `Phrase`/`Jingle` with the document's channel count.
2. The template already ships `retro_sound.h`, `<stem>.cmsound` and `game_sound.h` to every graphical edition of a game in `Games`.
3. In the main file include `game_sound.h` before the `*_gfx.h` (under `#if RETRO_GRAPHICS` with no-op `retro_sfx`/`retro_music` macros if the game has a text edition), call `retro_music(1)` after opening and `retro_sfx(SFX_...)` from before/after state diffs. Define `RETRO_SOUND_MUTE_KEY` before the include when M is a game key.
4. Add nothing to `GameSoundTests` by hand: it takes `GameSoundLibrary.Games`. Check the C64 and Apple II fit with the cc65 link map (the program must end below $8800 on the C64); when it does not fit, add the game and backend to `GameSoundLibrary.SilentBecause`.
5. Add a "## Sound" section to the game manual and a note to `docs/game-progress.md`.

To give a new game sound: create its `GameSoundLibrary` entry (or any `.cmsound` with a tune and effects), add `game_sound.h`
to its template files, include it before the game's `*_gfx.h`, call `retro_music(1)` after opening and `retro_sfx(SFX_...)` at the
game's events (compare the state before and after the engine tick, as the real-time games do), and add the game to `GameSoundTests`
(`Games` theory data). `GameSoundTests` check each document (valid, within every chip's note range, lengths, size budget),
render the tune and effects with `SoundSynth` and the chip synthesisers (audible, not clipped, the length of the data), compile the
sequencer with `gcc -std=c89 -pedantic` against a recording `retro_gfx_tone` for one and two voices (note order, timing, effect
priority, mute) and check that test-hook builds stay silent. No test can listen: a listening pass on real machines is manual.

**MIDI input.** `Sound/MidiInput.cs`: `MidiMessage` (status/data bytes, `FromPacked` for the winmm callback word, a note-on
with velocity 0 is a note-off), `IMidiInput` (devices, open, close, `MessageReceived`) and `MidiInputSettings`
(`midi-input.json` beside the IDE settings: device name, channel filter, step entry, velocity, quantise, overdub, count-in,
metronome, program change, mod wheel, controller mixer, latency). `Sound/MidiRecorder.cs`: `MidiRecorder` turns a timed
message stream into pattern cells (sustain pedal, program change, mod wheel vibrato when `SoundFx.ForChip` has it, quantise to
1/2/4 rows, `SoundVoiceAllocator` for the voice reduction, overdub or replace, patterns of the range in order and wrapping),
`MidiStepEntry` (cursor entry with chords and note-off) and `MidiMetronome` (count-in and clicks mixed into the PCM; the
preview player is a single `SoundPlayer`, so the click is part of the rendered audio). The Windows implementation is
`WinmmMidiInput.cs` in the App (`midiInOpen` with a callback delegate, messages stamped on a steady clock and marshalled to the
UI thread by `HandleMidiMessage`); a 2 s timer rescans for hot-plugged devices. Tests: `MidiRecorderTests` use synthetic
message streams; the smoke test feeds `HandleMidiMessage` with a step entry and a recorded take and checks the undo.
Not covered by automatic tests: the winmm device itself (it needs hardware or a virtual port).

**Sound import.** `Sound/SoundImport.cs`: `SoundImporter.FromMidi` / `FromMod` reduce both formats to `NoteEvent`s
(start/end row, pitch, volume, instrument, source), `SoundVoiceAllocator.Allocate` spreads them over the chip's voices
(octave transposition into the chip range; preferred voice = source channel; a new note takes a free voice, steals the
lowest-priority sounding note if its own priority is higher, otherwise it is dropped; priority = volume + pitch/4 +
min(length, 16)), and `Fill` writes 64-row patterns and a `SoundImportResult` with human-readable notes. SMF: format 0/1,
running status, meta/sysex skipping, tempo map converted to seconds then rows at the first tempo (4 rows per beat), no
SMPTE division. MOD: `M.K.`, `4CHN`, `6CHN`, `8CHN`, `FLT4/8`, `nnCH`; the order list is walked once, `Dxx` is honoured,
`Bxx` and effects other than the first `Fxx` are not imported; period 428 maps to MIDI 48 (the Paula `BaseNote`).
`SoundDefaultTunes.Create(chipId)` builds the original eight-bar test tune through the same pipeline, so every chip
shows the same voice reduction. Tests: `SoundImportTests` build MIDI and MOD byte arrays.

**Sound preview transport and device (`Sound/SoundPlayback.cs`, `App/WaveOutPlayer.cs`).** One player serves the Sound tab:
`WaveOutPlayer` (winmm waveOut P/Invoke, no package) plays 16-bit mono PCM on a chosen device from an offset and reports the
device position; pause stores the position and stops, resume restarts at that offset. `SoundTransport` is the device-free
state machine (Stopped/Playing/Paused, Rewind, Loop, `Update(position)` returns `Looped`/`Finished`, time formatting); the
playhead row comes from `SoundSequencer` frames at `position * FrameHz`. One-shot previews (instrument, note, effect) use the
same player through `PlaySound`. `AudioOutputDevice` and `SoundOutputSelection.Resolve` map the saved name
(`ClassicMacIdeSettings.SoundOutputDevice`, empty = default) to a device. `SoundPlaybackAdvisor.Assess(platform, card, chip,
engine, output, available)` returns the intended device name and the warnings behind the banner (generic synth, no chip model,
chip not on the card, platform without sound, missing output). MIDI output is not implemented. Tests: `SoundPlaybackTests`.

**Bundled examples (`Sound/SoundExamples.cs`).** `Sound/Examples/*.mod|*.mid` are embedded as
`ClassicMacIde.MusicExamples.<file>` and listed in `SoundExamples.All` (title, author, licence, source). A test imports each
one through `SoundImporter` and checks that every entry is documented in `MUSIC-EXAMPLES-LICENSES.md`. Add a file only after
reading its licence on the source page, and add it to both places.

**Project schema.** Projects are schema version 2, which adds an `ide` stamp
recording the saving version. Version 1 files open unchanged and are migrated in
memory. The first save over an older file keeps a one-time copy as
`<project>.cmideproj.v1.bak`. Files from a newer IDE are rejected with a message.
Add one migration step in `ClassicMacProjectSerializer` for each future schema
change.

**Target profiles.** Which emulators and Build & Test a profile supports is data
in `MacTargetProfiles` (`SupportedEmulators`, `SupportsBuildAndTest`, `CanBuild`);
`ApplyTargetProfile()` pushes the selected profile into the UI. Add a profile or
capability there, not in the window code.

**Command line.** `ClassicStudio.exe [project.cmideproj]` opens a project at
startup. `ClassicStudio.exe --smoke-test [project.cmideproj]` builds every
window off-screen against a throwaway data directory, runs self-checks (undo and
redo, copy/delete/reorder, profile and emulator availability, zoom), and exits 0
or 1. On failure the reason is written to `smoke-test.log` in the newest
`%TEMP%\cms-smoke-*` directory. Setting `CLASSICSTUDIO_SMOKE_SHOT=<file.png>`
also saves a screenshot of the main window.

**Source layout.** The main window is a partial class split by topic:
`MainWindow.xaml.cs` (state, constructor, window title), `.Project`, `.Editor`,
`.Surface` (placing, selecting, moving, resizing), `.Preview` (widget rendering),
`.Inspector`, `.Events`, `.Components`, `.FormProperties`, `.Targets`, `.Build`,
`.Serial`, `.Panes`, `.Edit`, `.History`, `.Settings`, `.Zoom`, and `.Startup`.
Do not name a file `*.Designer.cs`; the compiler treats it as generated code.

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
partition. The free-heap figure is an estimate. *Run -> Check C_ode* looks for
common mistakes in your C files: a C string passed where a Pascal string is
expected (`PASCAL001`), an endless loop that never calls `WaitNextEvent`
(`LOOP001`), `printf`-style console output (`IO001`) and over-long Pascal
literals (`PSTR001`). These are text heuristics, not a compiler.

**Builds, cleaning and disk images.** Generated files are rewritten only when
their content changes, so an unchanged project does not recompile. *Run ->
Clean Build Output* deletes only the project's `.build` folder. *Run -> Deploy
to Disk Image* copies the last build into an HFS image (`.dsk`, `.hda`, `.img`)
using Retro68's `hmount`/`hcopy`, replacing a file of the same name; the image is
modified in place, so close any emulator that has it open.

**Source control.** *Window -> Source Control* shows the changed files of the
Git repository that contains the project, a diff, stage/unstage, commit, and
history. It warns before staging ROMs, disk images, keys and local tool folders.
It never pushes.

**Compile tests.** The test suite generates every shipped sample and template and
builds it with the Retro68 68k toolchain in WSL (about a minute). They are skipped
when the toolchain is absent; set `CMS_REQUIRE_RETRO68=1` to make that a failure.
Notes for WSL calls: `wsl.exe` expands `$VARIABLES` in an outer shell, so spell
`$HOME/retro68-build/...` out in every command instead of assigning it to a variable.

## MCP server for AI assistants

`ClassicStudio.Mcp` (project `src/ClassicMacIde.Mcp`) is a small Model Context
Protocol server that speaks JSON-RPC over stdio (one message per line). The
catalog and analysis tools are read-only. The editing tools (below) change the
project file or write generated sources; they are marked `readOnlyHint: false`
in `tools/list`, and setting `CMS_MCP_READONLY=1` in the server's environment
hides them.

| Tool | What it returns |
|---|---|
| `list_widgets`, `list_components`, `list_target_profiles` | The catalogs the designer uses |
| `read_project` | A summary of a `.cmideproj`: controls, bounds, handlers, components |
| `validate_project` | Runs the real generator in memory and reports the first error |
| `check_code` | The Check Code advice for the project's C files |
| `toolbox_lookup` | Toolbox signatures and trap numbers (uses the index saved by code completion) |
| `get_guidelines` | Rules for writing C for generated projects |
| `add_control`, `update_control`, `remove_control` | Edit the form: widget type, position and size, text, widget properties, event handlers |
| `add_component`, `update_component`, `remove_component` | Edit nonvisual components and their handlers |
| `set_form_title` | Change the window title |
| `generate_sources` | Write `designer_form.c/.h/.r` and `CMakeLists.txt` into `src` (user files only when missing) |

Edits go through `ClassicMacProjectEditor`, which runs the loader's own validation on the result, so an
invalid edit (control outside the form, unknown property or event, bad handler name) is refused and the file
stays as it was. A project file at an older schema is backed up once as `<file>.v<n>.bak` by the serializer.
The IDE watches the open project file: after an outside edit it reloads when there are no unsaved changes,
and otherwise tells you in the status bar and keeps your edits.

Build it with `dotnet build src/ClassicMacIde.Mcp -c Release` and register
`dotnet <repo>\src\ClassicMacIde.Mcp\bin\Release\net10.0\ClassicStudio.Mcp.dll`
as a stdio server in your client. For Claude Code:
`claude mcp add classicstudio -- dotnet <path-to-dll>`. For VS Code, add a
server with `"type": "stdio"`, `"command": "dotnet"` and the DLL as its argument
to `.vscode/mcp.json`. The protocol is covered by tests that drive the server in
process and through a real `dotnet` process; it has not been tried with a
specific client product.

## Assistant pane (AI)

Window > Assistant opens a chat tab at the bottom. It works on the open project: the model reads it and
edits it through the same tools as the MCP server (`McpTools`), and **every tool that changes a file asks
you first** (Yes/No with the tool name and arguments). After an edit the IDE reloads the project file. An
unsaved project is saved before the chat starts. Providers (Settings... in the pane):

| Provider | Notes |
|---|---|
| `anthropic` | Claude through the Messages API; default model `claude-sonnet-5-5` |
| `openai` | OpenAI chat-completions or any compatible service (Ollama, LM Studio, OpenRouter...): set the base URL and a model name; a local server needs no key |

The API key is stored in the Windows Credential Manager (target `ClassicStudio/ai-key`), never in the
settings file. The code lives in `ClassicMacIde.Core/Ai` (message types, the two providers, `AiAgent` with a
bounded tool-calling loop and an approval callback) and is tested with fake HTTP handlers and a scripted
provider. It was also run end to end in the IDE against a local fake OpenAI-compatible server; it has not been
tried against the live services.

## DOS mouse support (INT 33h)

`platforms/dos/runtime/dos_mouse.h` is one header, original code written from the public INT 33h documentation, with two
parts. The **pure logic** (compiled with `-DDOSMOUSE_NO_HW` it has no DOS calls) holds the `DosMouse` state,
`dosmouse_native_x` (the driver doubles x in 320-pixel modes), `dosmouse_text_cell` (80/40 columns: 8/16 virtual pixels
per cell), `dosmouse_logical` with a `DosMouseMap` (origin and num/den scale from native pixels to the 256 x 192 game
frame, per display mode), `dosmouse_hit`, `dosmouse_edges`, hotspots (`dosmouse_find_hotspot`), the per-mode table
`dosmouse_modes` (virtual versus native size for text, CGA, EGA, VGA, Hercules) with `dosmouse_to_native`,
`dosmouse_scale`, `dosmouse_integrate`/`dosmouse_follow` (motion counters, with the absolute position as the fallback) and
`dosmouse_cal_map` (two-corner calibration). The **hardware part** wraps the calls: `dosmouse_reset` (vector check, AX=0),
show/hide (1, 2), `dosmouse_poll` (3, with press and release edges), set position (4), range (7, 8), motion counters (0Bh),
mickey ratio (0Fh), text cursor (0Ah). Without a driver `dosmouse_reset` returns 0 and `present` stays 0; every call is then
a no-op.

Users of the module: `retro_gfx_dos.c` (pointer arrow with save-under drawn in the frame, `retro_gfx_mouse()`,
`retro_gfx_mouse_hotspots()` with `RETRO_GFX_HOT`, click to key mapping in `retro_gfx_poll_key()`, emulator-only F9 Hercules
calibration stored in `MOUSE.CAL`), `retro_game_dos.c` (XOR pointer on the Hercules page, `retro_mouse_click()`), and
`platforms/dos/runtime/gui.c` (LVGL pointer input device and a cursor object). The header is embedded in the Core assembly
(`ClassicMacIde.Games.dos_mouse.h`) and `PortableGameTemplate.ReadSourceFiles` adds it to DOS game projects.

Hercules graphics is programmed directly, so the BIOS (and therefore the driver) still sees text mode: AX=3 returns the
640 x 200 text space in whole cells, and DOSBox-X in integration mode reports no mickeys. The programs map it with the fixed table
(`dosmouse_modes`, "text80x25" to "herc720x348"), which real hardware needs too. Workarounds are **emulator-only**,
selected by `dosmouse_emulator()` (DOS variable `CSEMU=1`, which `DosboxXRunner` sets in the AUTOEXEC, or a `MOUSE.CAL`
file; PCem is treated like real hardware): `dosmouse_follow` (motion counters with scaled absolute fallback),
`dosmouse_set_ratio`, `MOUSE.CAL` loading and the F9 calibration. Real hardware never calls `AX=7/8` or calibrates.

The **user-supplied driver** is `DosMouseDriver` (`ClassicMacIde.Core/Platforms/Dos/DosMouseDriver.cs`): found through the
`dos-mouse` tool directory (setting, `CLASSICSTUDIO_DOS_MOUSE`, `.local-tools/dos-mouse[/driver]`). `DosboxXRunner.CreateConfig`
adds `mount d`, `int33 = false`, `serial1 = serialmouse` and the start line when a driver is given and adds nothing without
one. `PcemRunner.CreateLaunch` calls `PrepareForPcem`, which writes `build/pcem-mouse/` (driver copy, `mouse.img` as a
FAT12 floppy built by `Fat12Floppy`, `AUTOEXEC.ADD`). Nothing is written to the sources, so the driver cannot end up in git
(`build/` and `.local-tools/` are ignored).

The DOS desktop apps (`Platforms/Source/Apps/ss_dos.c`, `wp_dos_text.c`) use the same module: hit testing goes through
`dosmouse_span_index` (toolbar buttons), `dosmouse_col_at`/`dosmouse_row_at` (spreadsheet cells) and `wp_pos_at` in the
portable `wp_core.c` (click to caret, tested in `wp_core_test.c`). Their `build.bat` lines add the runtime folder to the
include path (`-i="%~dp0."`) for `dos_mouse.h`. `scripts/windows/dos-app-mouse-live-test.ps1 -App sheet|wp` builds and
clicks them in DOSBox-X.

Tests: `tests/dos-mouse/dosmouse_logic_test.c` (table of scaling per video mode including Hercules, hit testing, hotspots,
calibration) is compiled with Open Watcom for the host and run by `DosMouseTests`; the same file checks the driver
configuration (present and absent), the PCem floppy image and that the mouse-enabled games build with Open Watcom in each
mode. `scripts/windows/dos-mouse-live-test.ps1 -Mode GFX_HERC [-Calibrate] [-Relative] [-UserDriver <folder>]` runs the
graphics test program in DOSBox-X, moves the host pointer, clicks and saves screenshots.

## Emulator tests, scenarios, standard menus and preferences

### Where the emulators and disks come from

Nothing here is committed. Put these in place (all paths are git-ignored):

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

### Build & Test mailbox protocol

The host writes `MacStudio.in` onto the disposable System volume; the app reads it at start, runs the
commands and writes `MacStudio.out`. Commands (one per line, header `MACSTUDIO/2`): `QUERY_FORM`,
`CLICK|id`, `GET_TEXT|id` (answers `TEXT|id|value`), `WAIT|ticks` (runs the event loop so timers fire),
`MENU|menuId|item` (answers an `EVENT|MENU|Menu_<id>_<item>` record) and `QUIT`. A modal alert answers its
default button during a test session instead of waiting for a person. The host finds the completion marker by
searching the lower part of the guest screen, so any form size or window kind works.

### Scenario files and `cms-test`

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

### Standard Menus and Preferences components

**Standard Menus** (`standard-menus`) adds an Apple menu (About plus desk accessories), an optional File menu
with Quit (Cmd-Q) and an optional Edit menu (Cmd-Z/X/C/V) wired to the dialog's active text field through
TextEdit and the scrap. Cmd keys go through `MenuKey`. `HandleDesignerMenuChoice` dispatches menu choices from
the menu bar, Cmd keys and test requests, and also serves Menu Item components.

**Preferences** (`preferences`) generates a struct of typed settings from `name:type:default` entries separated
by semicolons (`int`, `bool`, `string`), with `MacStudioPrefsLoad<Id>()`, `MacStudioPrefsSave<Id>()` and
`MacStudioPrefsDefaults<Id>()`. The file lives in the System Folder's Preferences folder (the application
folder without Folder Manager) and is loaded when the form starts.

The wizard also offers a *Stopwatch* (Timer) and a *Launch counter* (Preferences) template.

### Debugging in MAME

See `docs/debug-architecture.md`. `scripts/wsl/mame-debug.sh` runs a built app in MAME's Macintosh Plus and
stops at a named function through the gdb stub; `scripts/wsl/mame-prepare.py` builds the ROM set and a
bootable SCSI image. The integration test is `MameDebugTests`.
## Workspaces, game profiles and editor layouts

`GameWorkspace` (Core/Platforms) defines the project folder layout and `Scaffold` creates it for every new project:
`src/`, `assets/<kind>/` (only the kinds the platform and game profile use), `docs/`, `build/`, `README.md`,
`.gitignore`. Asset files in a template's source set move to their folder by extension (`AssetFolderFor`). Editors use
`GameWorkspace.ResolveAssetPath` so projects with a flat `assets/` folder keep working.

`EditorLayouts` decides which editors a project shows:

- `Capabilities(platform)`: what the platform can do (designer, flow, sprites, tiles, palette, data, animation,
  entities, sound, hex map, rules, scene, track, charset, tests). Nothing beyond it is ever shown. Rules is on every platform,
  Scene and Track need sprites, Charset is C64, C128, Apple II and Amiga (`CharsetPlatforms`).
- `Defaults(platform, kind, GameProfile?)`: applications get designer + flow; games get the editors of their
  `GameProfile` (`Puzzle`, `Sports`, `Management`, `Strategy`, `RealTime`, `Board`, `Adventure`, `Racing`, `TextGame`). `GameProfile.Detect` recognises the game
  from workspace files (`watershed.cmhex`, `touchline.cmdata`, `harbor.cmdata`, `maze_engine.h`, or any `.cmscene`,
  `.cmtrack`, `.cmchars` or board/card `.cmrules` file under `assets/`).
  `GameProfile` (`Puzzle`, `Sports`, `Management`, `Strategy`, `RealTime`, `Arcade`, `Platform`, `Scroller`, `TopDown`).
  `GameProfile.Detect` recognises the game from workspace files (`watershed.cmhex`, `touchline.cmdata`, `harbor.cmdata`,
  `maze_engine.h`, `arcade_engine.h`, `ledge_engine.h`, `canyon_engine.h`, `crypt_engine.h`, `pinball_engine.h`, `comet_engine.h`).
- `Resolve(...)`: defaults adjusted by `EditorPrefs` (`editors.cmprefs`, written by Window > Editors).

`IdeWindows.For(platformId, projectOpen)` (Core, `Platforms/IdeWindows.cs`) lists every editor and tool pane with whether the
platform supports it and the reason when not; it supplies the titles of Window > Editors and the Home ribbon's **Window**
drop-down (`MainWindow.WindowMenu.cs`). Both go through `SetEditorsVisible` (writes `editors.cmprefs`, applies once);
`ShowIdeWindow(id)` shows and activates one window, `ShowAllWindows()` and `ResetDockLayout()` back the last two entries.
`C64DesktopDesignerTests` creates every desktop template of every C64 and C128-native profile (all VIC-II models and modes)
and requires the designer; the C128 Z80 / CP/M profiles (platform `cpm-z80`) and the Apple II have no form toolkit yet, so
their desktop projects show no designer until one is registered through `ISourceFormSupport`.
`IdeWindowsTests` covers the per-platform enabling and the smoke test opens a hidden pane from the drop-down.

To add an editor, add its ID to `EditorIds`, its capability to `EditorLayouts.Capabilities`, its default to the game
profiles that need it, a tab in `ApplyPlatformEditors`, and a case in `EditorLayoutTests`. To add a game archetype,
add a `GameProfile` and its detection rule.

Graphical game variants use the logical 256x192 `retro_gfx.h` API. One backend source per machine
(`retro_gfx_mac.c`, `_dos.c` with `-DGFX_VGA|CGA4|CGA2|HERC`, `_amiga.c`, `_c64.c`, `_apple2.c`, `_host.c` for tests);
`retro_gfx_text` replaces whole 8x8 cells (glyph on black). The Apple II build links at `0x4000` (Hi-Res page 1 is
`$2000-$3FFF`) with a 768-byte C stack (`-Wl -D,__STACKSIZE__=0x0300`; HIMEM `$9600` is the limit) and trims the ProDOS
template disk.

### Game rendering and performance switches

The Macintosh, DOS and Amiga backends collect changed 8×8 cells in `retro_gfx_dirty.h`. Present merges adjacent
cells and consecutive full-width bands before copying. Software sprite saves and the DOS mouse pointer invalidate their
old footprints after the copy. The Apple II page-flip edition tracks spans of HGR byte columns so it can also copy the
palette bit in bytes shared across logical cells. The C64 and single-page Apple II backends draw into visible memory.

`RETRO_GFX_CELL_DIFF` is set by the Mac, DOS and Amiga game builds. Bellroot Caravan's map, Floodplain Signals and
Glass Archive compose their opaque cells before updating the display. Changes to map art invalidate the shadow.
Bellroot combat continues to draw its free-position portrait. Lucky Reels caches symbols between draws and resets the
cache after a clear. Apple II keeps the existing reel renderer because HGR cells can share a byte and its palette.

The game project templates ship the dirty-map and FPS headers with the backends that include them. New headers are
embedded by the Core project's game-header glob. Inline native code and custom-chip calls stay in their backend
translation units. The [improvement manual](../docs/improvement-manual.md) lists the optional defines, build switches and target
checks. The host test backend continues to use the original C view and game timing.

### Real-time archetype engines

`starfall-guard` (`FIXED_ARCADE`), `ember-ledges` (`PLATFORM`), `comet-courier` (profile `Scroller`, detected by `comet_engine.h`), `canyon-strike` (`SCROLLER`) and `torchlight-crypt`
(`ACTION_TOPDOWN`) follow Cellar Chase: `<name>_engine.h` is a pure frame stepper (`arc_tick`, `ledge_tick`, `can_tick`,
`td_tick`), `<name>_gfx.h` draws (opaque tiles through a screen shadow so only changed cells are written, sprites in slot
order), `<name>_main.c` is the loop. They are graphical only (`PortableGameTemplate.ArcadeId` etc., listed in
`GraphicsTemplates`). Starter assets travel with the template (`ReadSourceFiles`): `<game>.cmsprites` (generated from the
art in `retro_art.h`, kept in step by `GameArtDatasetTests`), `<game>.cmdata` (tuning, plus `terrain` and `spawns` for
Canyon Strike), exported to `<game>_data.h` with `DataTableExporters.ToC`, and `.cments` starters for the games whose
profile shows the Entity editor. Memory: all four build with cc65 for the C64 (BSS ends below `$8800`); on the Apple II
Starfall Guard and Ember Ledges fit, Canyon Strike, Torchlight Crypt and graphical Watershed Councils do not, so
`PortableGameTemplate.Fits(templateId, platformId, hardwareId)` hides them there unless the hardware is the
`apple-iiee-128k` profile (`AppleGraphics.Enhanced128Id`, machine iiee, AppleWin `-model apple2ee`).

#### Comet Courier engine

`comet_engine.h` keeps all state in one struct `cm` (hero in pixels, vertical speed in 1/16 px per frame; foes, shots and the
`taken` bit set of collected items), so `comet_tick` is deterministic and tools such as the play-through solver can snapshot
it by copying. The 96x24 world is the `level` Data table (21 rows of 96 characters, lower rows repeat the last one); the
camera moves one tile per frame outside a dead zone (`cmt_camera`) and `comet_gfx.h` redraws changed cells via a shadow.
Tuning (`tuning`, `foes`) comes from `comet_data.h`. Memory: C64 builds define `RETRO_C64_MAX_TILES 40` (prepended in
`ReadSourceFiles`) so BSS ends below `$8800`; the Apple II 128K build wraps `cmt_key` and `cmt_pickup` in
`#pragma code-name (push,"LCX")` (Language Card segment, `RETRO_A2_LCX`) and uses `register` locals and hand-formatted HUD
text to fit. The `win`, `perfect` and `lose` routes in `GameScriptCatalog` were found with a beam search over `comet_tick`.

#### Sunset Circuit (`RACING_P3D`, `race_engine.h`)

The only game that uses the Track editor. `race_engine.h` is a frame stepper (`race_tick`) with a projection
(`race_project`) and a placement function (`race_screen`); `race_gfx.h` draws; `race_main.c` is the loop and key map.
Everything is integer maths: positions are `unsigned short` in sixteenths of a slice (a lap has at most 4095 slices,
enforced with `#error`), sideways positions are 1/1024 of the road half width, speed is in sixteenths of a slice per frame.
The clock counts frames (`RACE_FPS` per second).

Projection. Line `k` below the horizon (`k = 1 .. RACE_N`, `RACE_N = 104`, horizon at screen line `RACE_HZ = 88`) shows the road
`RACE_ZK / k` sixteenth slices ahead (`RACE_ZK = 3328`), the half width is `hw0 * k / RACE_N`. Bands are `RACE_BAND` lines
(2 in the full edition, 8 in the reduced one); going from the camera outwards `dx += curve(segment)` and `x += dx` (curves
accumulate twice), `dy += hill(segment)` (once), each scaled by `k`. `race_project` fills `race_cx`, `race_hw`, `race_top`,
`race_bot` and the stripe parity `race_par` per band; the reduced edition does it with 16-bit arithmetic only, 13 bands and no
hills (the 6502 and the 68000 spend 5 to 30 times as long on `long` operations). Objects and rivals use
`race_screen(distance, lateral, &sx, &sy)` for their position and a size class by `k` (small, medium, large sprite).

Editions. `RACE_REDUCED` is defined for `__C64__`, `__APPLE2__` and, from `PortableGameTemplate.ReadSourceFiles`
(`#define RACE_REDUCED 1` prepended to `main.c`), for the Amiga and Macintosh backends: tile road in 13 rows
(`race_shown`/`race_sig` skip rows whose road did not move and cells whose tile did not change), 2 rival and 5 object sprite
slots (stable slot per car or object so a C64 hardware sprite is not converted again every frame), `race_main.c` runs two
`race_tick` calls per picture. The DOS builds and the host test build use the full renderer. The C64 build prepends
`RETRO_C64_MAX_TILES 64` and `SAVE_POOL 8` (BSS has to end below `$8800`). The Apple II is not offered: with the 128 KB
profile's program memory `$4000..$9300` the C code, strings and BSS need about 1.7 KB more even with all static data moved into
LOWBSS.

Data. `race.cmtrack` (`TrackDocument`, PascalCase JSON like all game assets) holds the circuit; `RaceTrackExporter.ToHeader`
wraps `TrackDocument.ToC` and adds the generic aliases `TRK_SEGMENTS`, `TRK_SLICES`, `TRK_ROAD_WIDTH`, `TRK_LAPS`,
`TRK_OBJECTS`, `TRK_CHECKPOINTS`, `TRK_CARS`, `TRK_TYPES` and `trk_length[]`, `trk_curve[]`, `trk_hill[]`, `trk_obj_segment[]`,
`trk_obj_type[]`, `trk_obj_offset[]`, `trk_checkpoints[]`, `trk_car_speed[]`, `trk_car_lane[]`, `trk_car_names[]`,
`trk_obj_types[]` (so the engine does not depend on the track's name), and checks the engine limits (4095 slices, 200
objects, 12 per segment). The result is `src/race_track.h`, generated at project creation and again by the Track editor's
*Export C*. `race.cmdata` has the one-row table `tuning` (`start_time`, `bonus_time`, `top_speed`, `accel`, `drift`,
`podium`, `crashes`) exported to `race_data.h`. Object type names containing `sign` or `board` select the sign and billboard
sprites, other names the palm. The art is `RETRO_ART_RACE` in `retro_art.h` (63 tiles) and `race.cmsprites`.

Tests. `GameTestGames` lists the endings `win`, `timeup`, `place` and `wrecked` (outcomes 1, -1, -2, -3);
`test_dump` prints `outcome`, `lap`, `rank`, `time`, `speed`, `crashes`, `checkpoint`, `score`. The key scripts in
`GameScriptCatalog` were found with an autopilot that steers from the engine's own `race_screen` and are replayed by
`GameHostTests`/`GameTestPanelTests`; **change the engine, the track or `race.cmdata` and the scripts must be searched again**.

#### Orbit Pinball (`orbit-pinball`, `GameProfile.Pinball`)

`pinball_engine.h` is a frame stepper (`pin_tick`) with integer-only physics, files `pinball_gfx.h`, `pinball_main.c`,
`pinball.cmdata`, `pinball.cmsprites` and `pinball.cmsound` (`PinballStarterAssets`, shipped through `GameStarterAssets`).
`GameProfile.Pinball` (Sprites, Tiles, Palette, Data, Sound) is detected by `pinball_engine.h`.

* **Fixed point.** The ball is `long pin_x, pin_y, pin_vx, pin_vy` in 8.8 (1/256 pixel; speeds per frame). Gravity is added once
  per frame; the frame is split into `tuning[0].substeps` steps (`pin_step_ball`), each moving the ball by `v / substeps` and
  calling `pin_collide`. Speeds are clamped to `PIN_MAXV` (11 px/frame); with the ball radius `PIN_R` = 3 and at least 4 sub-steps
  a step never exceeds the radius, so thin walls cannot be tunnelled. All divisions truncate toward zero (the same on every
  compiler), there is no `float`, and `pin_isqrt` is the only root; the same keys on the same frames give the same game.
* **Collision.** `pin_hit_seg` takes a segment in pixels: bounding box test (cheap, 16-bit), projection parameter `t` in 8.8,
  closest point, squared distance against `(R*256)^2` (guarded so it cannot overflow), then push-out along the normal and a
  reflection with restitution (restitution is 0 below a small normal speed so the ball comes to rest). `kick` adds speed along
  the normal (slingshots, bumpers use `pin_hit_bumper` for circles); `surf` is the speed of a moving surface scaled by the
  contact position `t` (flippers swinging up); `oneway` makes the plunger-lane gate stop only a ball that falls onto it.
  Flipper angles are `pin_fl_pos` in quarter steps (0..24); `pin_fdx/pin_fdy` hold the tip offsets of the seven whole angles.
* **Table data.** `pinball.cmdata` tables `rows`, `segs`, `bumpers`, `lanes`, `flippers`, `tuning`, `scores`, `bonus` are exported
  with `DataTableExporters.ToC` to `pinball_data.h` (`PortableGameTemplate.ReadSourceFiles`). `pin_build_map` turns `rows`
  (characters ` .#W|`) into the tile map `pin_map` (24 x 72 bytes) and writes the slingshot, target, lane and bumper tiles from
  their tables; later changes (a lit bumper, a dropped target) write single cells with `pin_set` and set `pin_dirty`, which the
  view answers by redrawing the visible rows through its screen shadow. The tile ids written to the map (`PIN_T_*`) are the
  indices of `art_pinball` in `retro_art.h`; the flipper poses start at `PINA_FLL0_0` (12 tiles each, 3 poses, left then right).
  The `rows` and `segs` shapes were generated together (cells outside the table are solid, rails are marked where a rail
  segment passes), so edit both when a wall moves.
* **Game flow.** `pin_state` is `PIN_WAIT` (ball on the plunger, charging while the key repeats refresh `plunge_hold`),
  `PIN_PLAY`, `PIN_BONUS` (count of the bonus, then the next ball) or `PIN_OVER` (`pin_outcome` +1 at or above
  `tuning.target_score`, -1 below). Ball save, tilt (`pin_nudge`), the skill lane and a ball search for a resting ball are in
  `pin_tick`. Events for sound are the `PIN_SFX_*` codes in `pin_sfx`; `pinball_main.c` maps them to `SFX_*` of the shared sound layer (`pinball.cmsound`, mute key X).
* **Tests.** The endings are `win`, `lose` and `quit` (`test_endings`, `test_ending`, `test_dump`), their scripts are
  `GameScriptCatalog` entries found with a bot that plays the engine headless (the lose script never touches a flipper, the
  quit script ends with `q`; only an explicit `q` sets `pin_quit`, the end of a script does not), `OrbitPinballTests` checks
  the table data, the sound project, the offered platforms and strict `-std=c89 -pedantic` compilation, `GameHostTests` plays
  and checksums a launch.
* **Memory.** About 27 KB of code and tables (the 32-bit arithmetic is costly with cc65) plus the 24 x 72 map: it fits the Mac,
  DOS and Amiga builds and overflows the C64 (`$8800` limit) and the Apple II 128 KB layout, so `PortableGameTemplate.Fits`
  does not offer it on `c64` and `apple2`; CP/M has no graphics backend.

#### Apple IIe enhanced 128 KB profile (`Apple128k.cs`)

The 64 KB link (`--start-addr 0x4000`, HIMEM `$9600`) leaves about 21 KB. The profile builds with the cc65 `apple2enh` target
(65C02 library, smaller) and a custom linker config `apple2enh-128k.cfg` (derived from the cc65 `apple2enh.cfg`) that adds a
segment `LCX` in its own output file `%O.lcx` at `$D400`, size `$0C00`. `SourceBuildPlan` writes the config, compiles with
`-DRETRO_A2_LCX=1` and puts the file on the disk as `GAME.LCX` (`AppleCommanderTool.CreateBinaryStep`, `-p ... bin 0x4000`).
`retro_gfx_apple2.c` places the cold graphics code (`cls7` to `define_tile`) and tables (recipe, rank, c0tab, font) in `LCX`
with `#pragma code-name/rodata-name`. At start `retro_gfx_open` reads `GAME.LCX` with raw ProDOS MLI calls (a 7-byte stub at
`$0300`; OPEN, READ, CLOSE, plus GET_PREFIX/ON_LINE/SET_PREFIX when no prefix is set; MLI buffers reuse Hi-Res page 1 before
it is shown) and copies it to Language Card bank 2 (`$C083` twice to write, `$C080` to read RAM). Only `$D400-$DFFF` of bank 2
is free under ProDOS 8, hence the 3072-byte limit (image is about 2.6 KB). cc65 stdio was not used: it costs about 2 KB.
ProDOS file names are at most 15 characters and start with a letter (`SourceBuildPlan` truncates). Code cannot run from
auxiliary memory, so `retro_aux.h` (shipped into 128K graphical projects) only offers a data API for the 64 KB auxiliary
bank: `retro_aux_present()` (atomic RAMWRT probe, the cc65 `a2e_auxmem_emd` driver does not probe), `retro_aux_open()`,
`retro_aux_write/read` (190 pages of 256 bytes) for large spreadsheet grids or word-processor buffers. Games may define
`RETRO_GFX_LINE_CACHE` (Crypt and Canyon do) so unchanged HUD lines are not redrawn, which removes sprite flicker caused by
`retro_gfx_text` lifting software sprites. Tests: `Apple128kTests` (profile, Fits, launch args, linker config, link tests
that skip without cc65). Sources: see THIRD-PARTY-NOTICES.md. Tests: the host harness plays each engine (`GameHostTests`), `LiveGameBuildTests`
(env `CMS_LIVE_GAMES`) builds a workspace through `SourceBuildPlan` and writes the runner's launch command, and
`CMS_EXPORT_GAME_SOURCES` writes the sources for manual cross-compiler checks.

### HCM museum mystery

`PortableGameTemplate.Hcm` and its graphical variant share `hcm_engine.h` (the engine: 12 pages, the minute
clock, the notebook bit set, the attach state machine) and `hcm_main.c` (rendering through a few `hcm_*`
primitives). `hcm_gfx.h` draws the pictures, the side panel and the time bar through `retro_gfx.h`;
`hcm_terminal.h` adds ASCII art to the text builds. The C64 renderer uses a three-pixel-wide font for
multicolour mode. Native C128 80-column builds use the wide screen for a column of ASCII art. The CP/M C128
profile uses ADM-31 console control codes. Define `HCM_ANSI_TERMINAL` in the CP/M backend to use an ANSI terminal.

**Data.** `hcm.cmdata` has the tables `tuning` (one row: 80 minutes and the travel, examine, talk, ask and attach
costs), `media`, `machines` (year, era, specs, ports, a bit mask of the media it accepts), `places`, `cases`
(medium, machine, brief) and `leads` (`scenario`, `topic`, `text`: 16 rows per case). `hcm_rooms.cmscene` has seven
scenes (the rooms), 25 items (the topics) and the hotspots: a `Take` hotspot gives a topic, a `Goto` hotspot is a
door, `Needs` gates a topic and `Use` is `t` (talk, 3 minutes) or `e` (examine, 2 minutes). A case overrides the
generic item text with its `leads` row, which is how one scene serves five cases. `HcmTemplateAssets.Add`
exports `hcm_data.h` (`DataTableExporters.ToC`) and `hcm_rooms.scene.h` (`SceneDocument.ToC`).

**Art pipeline.** `hcm_art.cmsprites` is the master art: 23 pictures of 128 x 72 pixels in one 256-colour palette
(places 0-6, title 7, nine computers 8-16, six media 17-22). It is generated from cached museum photographs by
`tools/HcmArt` (a small WPF tool; `hcm-art-catalog.json` lists the sources, `Core/Assets/PhotoArt.cs` has the
resampling, median cut, error diffusion, ordered dither, multicolour reduction and ASCII shading). Only the master
art and the catalog are committed. `HcmArt.Convert` turns the master into the target's art when a project is
created: VGA keeps all 256 colours (palette in `hcm_palette.h`), the Amiga snaps 32 pens to 12 bits with
Floyd-Steinberg and loads them as the Intuition palette, the C64 reduces to multicolour cells (black plus three
colours per cell), Macintosh, Hercules and CGA ordered-dither to 1 or 2 bits and text builds use ASCII shading.
`hcm_pictures[id]` has width 0 for a picture that an edition does not carry.

**Editions.** The C64 graphics program and its BSS must end below `$8800` (`retro_gfx_open` fails otherwise), so
`HcmTemplateAssets.Compact` keeps `CompactTopics` (12 lead topics), one case and the eight place/title pictures
for it. The graphical Apple II edition does not fit above Hi-Res page 1; `PortableGameTemplate.Fits` offers the text
edition there, and `SourceBuildPlan` frees disk space for it by dropping the ProDOS utilities.

**Tests.** `HcmScripts` builds the `.cmtest` key scripts from the scene and data (`GameTestGenerator.ForGame`
adds one per ending and case: `hcm-win`, `hcm-win-2` ... `hcm-closed-5`). `HostGameTestDriver` runs them with gcc
against `retro_gfx_host.c`, using the `test_endings`, `test_ending` and `test_dump` hooks of the engine.

`GameProfile.MuseumMystery` enables Scenes, Data, Sprites, Palette and Sound, and no Rules or Tiles editor
(`EditorLayoutTests.AnHcmWorkspaceShowsOnlyInvestigationEditorsOnEveryPlatform`). See the
[HCM manual](games/types/adventure/investigation/hcm.md) and the
[sources note](games/types/adventure/investigation/SOURCES.md).

### Party RPG, grid tactics, fighting and stealth

The four engines sit beside their respective main files under `Platforms/Source/Games`. Their shared loop polls
the portable input module, updates the game, presents changed frames and routes sound events. RPG, tactics and
stealth share `expedition_grid.h`. RPG and tactics can build against `retro_game.h` for text. Mutable game state is
statically allocated and the RPG and fighter use the same masked 16-bit LCG for enemy targeting and CPU choices.

`WorkshopGameAssets` builds starter documents using existing models and exports C89 tables from those documents.
Platform source generation and `GameTestGames.ProjectSources` read saved assets before building. Tiles are packed to
cell bytes and 8?8 logical colour pixels. Palette entries are matched to the portable palette at generation time.
Config exports through `ConfigExporters`, dialogue through `SceneDocument.ToC` and fighter boxes through
`AnimationExporters`. The stealth exporter converts Entities waypoints to tile coordinates and the authored cone
angle to a fixed-point slope. Generated tables carry the `LicenseHeader` and the pack is checked against the target's
static asset budget.

| Engine | Data and state | Decisions |
|---|---|---|
| `bellroot_engine.h` | Party, enemies, XP thresholds and shop rows. A quest stage gates transitions from village to moor to cistern. | Speed determines attack order. The LCG picks living party targets. |
| `floodplain_engine.h` | Classes, deployments and scenario objectives. An 8?8 starter map can grow to 16?12. | Breadth-first movement respects walls and occupied cells. The CPU scores legal destinations by cover, distance, damage and knockout opportunities, with row-major tie order. |
| `kiln_circuit_engine.h` | Move rows select animation states. The frame determines active boxes and attack data. | Mirrored rectangles are intersected before resolving either fighter's hit. CPU cadence and block odds come from the difficulty table. |
| `glass_archive_engine.h` | Floor rows set starting positions, route masks, noise and alarm duration. | Guards step toward waypoints or react to noise and visible players. An integer cone test and Bresenham ray determine visibility. |

Each game registers its original score and cues in `GameSoundLibrary`. `WorkshopGameAssets` regenerates
`game_sound.h` via `GameSoundExporter` when the score is saved and the game is built. `expedition_loop.h` starts the
loop and dispatches victory, defeat and quit jingles. Engines trigger gameplay cues at the state change. Because
`retro_input.c` reads keys in another translation unit, the shared loop passes the key to `retro_sound_key()`.
Kiln Circuit reserves V for mute and uses M for match mode. The game test build compiles the sound calls to no-ops.
The Tests pane plays `.cmtest` scripts through ordinary input and checks engine state and the ending ID.


### Game test scripts and the Tests pane

Namespace `ClassicMacIde.Core.Testing`; the UI is `GameTestPane` (a self-contained `UserControl` built in code) hosted by
`MainWindow.GameTests.cs` (`InitializeGameTests`, `ApplyGameTests`, one hook each in `ApplyPlatformEditors` and the
constructor). `EditorIds.Tests` / `EditorLayout.Tests` register the pane: every platform is capable, games show it by
default (`EditorLayouts.Defaults` appends it to the profile's editors), applications never do; tests are in
`EditorLayoutTests` and `GameTestPanelTests`. Scripts live in `assets/tests` (`GameWorkspace.TestsFolder`, extension `.cmtest`).

**Script format** (`GameTestScript`, version 1, JSON with string enums): `Name`, `Game` (a portable engine id, or
`rules:<kind>` / `scene:<name>` for asset-derived scripts), `Ending { Id, Name, Kind }` with `Kind` one of `Win`, `Lose`,
`Draw`, `Timeout`, `Branch`, `Description`, `Source`, `MaxFrames`, `Steps` and `Assertions`. A step is `Key` (`Keys`, one frame
per character), `Wait` (`Frames`), `Joystick` (`Direction`, `Fire`), `Mouse` (`X`, `Y`, `Button`) or `Repeat` (`Count`,
nested `Steps`). An assertion is `State` (`Name`, `Op`, `Value`), `Ending` (`Value` = ending id, `none` while running) or `Text`
(substring of a screen row), checked after `After` top-level steps (-1 = at the end), which is how a failure names its step.

**Engine hooks.** Every portable engine exposes the same three things, compiled only with `-DRETRO_TEST_HOOKS=1` so no real
target build changes: `test_endings[]` (the ending ids), `test_ending()` (index of the ending reached, -1 while running) and
`test_dump()` (the observable state as `key=value` lines). They sit at the end of `<engine>_engine.h` (Breakwater Ledger:
`harbor_main.c`, where the company lives). `GameTestGames` lists the endings per game and a test checks the list against the
C tables; a new engine must add its hooks, a `GameTestGames` entry and scripts. The host backend also records the text
drawn by `retro_gfx_text` (`retro_gfx_host_text(row)`) for text assertions.

**Metro Planner simulation model.** `metro_engine.h` holds the whole model with integer arithmetic and an LCG (`*25173+13849`). `tick_month` order: `refresh_net` (power flood fill limited by `plants * power_cap`, road access), `update_maps` (pollution, land value), `compute_demand`, `grow`, `burn_step`, `disaster`, `finance`, `judge`. Rule values come from `metro.cmdata` through `DataTableExporters.ToC` into `metro_data.h` (`tools`, `tuning`, `scenarios`, `terrain`); art is `metro.cmsprites` exported to `metro_art.h` and the sound sheet `metro.cmsound` to `metro_snd.h`. Audio goes through the shared sound layer (`game_sound.h` from `metro.cmsound`, `metro_main.c` maps `EV_*` and the endings to `SFX_*`). Sources: `MetroTemplateAssets.cs`, `MetroScripts.cs`. The template is excluded from C64 and Apple II by `PortableGameTemplate.Fits` (memory) and reuses the Management profile (`metro.cmdata` marker).

**Generators** (`GameTestGenerator`): `ForGame`/`ForTemplate`/`ForProject` give one script per ending. Depot Shift's win
script comes from `DepotLevelPack.Solutions` (breadth-first with parent links); the other engines use known play-throughs in
`GameScriptCatalog` (compact `GameKeyScript` text), found by beam search over the engines' own state with the hooks. They
depend on the tuning data, so a changed table can make one fail, which is the point of the tests. `FromRulesPack` uses
`RulesSolutions` (Sokoban and sliding tiles, with moves rather than counts); `FromScenes` walks the (scene, inventory) graph
and emits the clicks to each scene without an exit.

**Runner.** `GameTestRunner.Run/RunAll` evaluates a script through an `IGameTestDriver` (`CanRun`, `Play(script, stepCount)` returning
a `GameTestSnapshot` of state, ending and screen text). `HostGameTestDriver` writes the project's C sources (or the bundled
template when the project is a text variant or predates the hooks), adds `retro_gfx_host.c`, builds with gcc and a generated
driver that runs `main()` with the script (a file of host keys, `.` = idle frame) and prints the dump. A joystick step becomes
`a d w s` plus space for fire; mouse steps are refused (SKIP). **An emulator driver** has to boot the game's disk or
image in the runner, inject keys, joystick or mouse events frame by frame through the emulator's own input path (for example
the MAME Lua/`-autoboot` keyboard hooks, WinUAE/VICE key events or the Mini vMac mailbox), stop after the last step and read
the same state back, either from the memory of `test_dump` data (addresses from the map file) or over the serial agent;
`CanRun` then also accepts mouse steps. Nothing else in the pane changes.

### Level and shared art assets

`.cmlevel` is UTF-8 JSON with `version: 1` and camel-case properties. `name` and `arrayName` are C identifiers.
`width` and `height` range from 1 to 256 with at most 65,535 cells. `tileWidth` and `tileHeight` range from 1 to 64.
Each tile definition stores a unique C byte value, an art index (`-1` for no thumbnail), and wall and collectible flags.
The background `cells`, optional `foreground`, and optional `collision` arrays are base64-encoded row-major bytes.
They each contain width ? height bytes when present. Foreground byte 255 is empty. Collision bits 0?3
represent solid, ladder, hazard and door. Objects have a kind, cell coordinates, start flags, an optional export byte
and optional string properties. Level names, list order, tile dataset and music are stored in the document.

`LevelExporters` reads literal C string rows and flat or nested byte arrays. It exports C89 static tables with the
`/* cms-level: name */` marker and width/height macros. Object symbols overlay the base C values for engines that
store starts in the map. Separate optional layer tables carry foreground, collision and object coordinates. The
budget includes cell bytes, string terminators, target-width row pointers and five bytes per exported object. Validation
can check player-to-collectible reachability using a four-neighbour traversal with the tile and collision walls.
The editable JSON is the full-fidelity representation for layer metadata and object properties.

`LevelProjectAssets` refreshes generated headers for Mac, DOS, portable targets and the host game-test sources.
Cellar Chase reads `maze_rows` from `maze_level.h` and draws templates from `maze_art.h`, preserving the engine's
existing map and art slots. The workspace asset is `assets/levels/maze.cmlevel` and the art comes from
`assets/sprites/maze.cmsprites`. Other games keep their existing engine contracts.

The shared art dataset keeps tiles as sprite frames and optionally adds a `tile` record with a display name, group
and flags. Sprite names remain stable keys for engine exports and animation references. Older datasets infer a tile
set from frames of common dimensions and colour count. The editor remaps the art indices in loaded levels on tile
reorder or removal. Legacy expedition maps continue to keep their engine-specific map and tile IDs in `*.tiles.json`.
Project save writes changed documents and refreshes the generated headers used by the workspace. The recovery timer
copies modified assets into the project's ignored `build/asset-recovery` folder.

### Rules, Scene, Track and Charset editors

Each has a Core model with versioned JSON, validation and C export (`Core/Assets`), and a tab built in code in its own
`MainWindow.<Name>.cs`; `ApplyGameEditorTabs` (`MainWindow.GameAssets.cs`) is the single visibility hook and
`InitializeGameEditors` the single init. Shared helpers (`GameButton`, `GameAssetPath`, `OpenGameAsset`) are in
`MainWindow.GameAssets.cs`; the canvases are in `GameEditorControls.cs`. Files save through `GameWorkspace.EnsureAssetPath`,
which creates the asset kind's folder on demand in a scaffolded workspace.

| Editor | Model | File | Folder | Check |
|---|---|---|---|---|
| Rules | `RulesPack`, `RulesChecker` | `.cmrules` | `assets/rules` | breadth-first solvers for Sokoban (bitboards) and sliding tiles (with a parity test); board and card packs validate only |
| Scene | `SceneDocument` | `.cmscene` | `assets/scenes` | `Playthrough()` searches (scene, inventory) states: unreachable rooms, unobtainable items, dead hotspots |
| Track | `TrackDocument` | `.cmtrack` | `assets/tracks` | `Project()` gives the scanline road (segment-based pseudo-3D: depth falls off as 1/y, curves accumulate sideways offset) |
| Charset | `CharsetDocument` | `.cmchars` | `assets/charsets` | `ToBinary()` adapts bit order (Apple II hi-res: leftmost pixel in bit 0, 7 pixels) |

The designs use open concepts only (Sokoban rules, the 15-puzzle parity rule, point-and-click hotspot/inventory graphs,
the public pseudo-3D road technique, character-cell bitmaps); no third-party code is included. Tests are in
`GameEditorsTests` and `EditorLayoutTests`.

### Mesh, Generator and Config assets

The three editors use UTF-8 version 1 JSON with lower camel case property names. Project workspaces store them under
`assets/meshes`, `assets/generators` and `assets/config`. `GameProfile.Detect` adds editors for matching assets
while retaining the project's existing profile. The Config defaults are Arcade, Sports and Board. The Mesh default is
Vector and the Generator default is Roguelike. The dock placement table assigns inspectors to the right, and Parts and
Steps to the left. F1 opens the corresponding user manual section.

New game workspaces use `src/` on all targets. The DOS build and Project tree also recognise previously created DOS
game workspaces whose sources are under `generated/`.

- **Mesh** stores signed coordinates, unordered edges, outward-wound faces, poses in 256ths of a turn and a camera.
  Scene instances reference the name of a mesh in the project. Nonplanarity is reported as a warning. `MeshProjection`
  and `retro_mesh.c` rotate Y, X, Z using the same 8.8 sine table and floor rounding. Projection and clipping truncate
  toward zero. `retro_mesh_set_camera`, `retro_mesh_project` and `retro_mesh_draw` accept the exported
  `RetroMesh` and camera tables. Flat mode fills stable depth-sorted front faces with horizontal spans. Reduced 6502
  builds use 64 vertex slots and wireframe drawing. Define `RETRO_MESH_RECIP_TABLE` for exact table-assisted division.
- **Generator** stores five rule families and ordered operations. Dungeon supports rooms, corridors and BSP. Cave supports
  cellular automata and corridors. Maze supports depth-first or randomized frontier growth. Terrain uses integer
  octaves, and Life uses B/S masks. Each family accepts scatter and objects. Runtime recipes encode an opcode and six
  parameter bytes. `retro_gen_seed` selects the stream and `retro_gen_run` fills caller-owned row-major tiles and
  objects. Generation uses the 16-bit LCG `s = (25173*s + 13849) mod 65536`. Region marking, maze parents and cellular
  updates use temporary high bits in the tile buffer. Flood fill uses a 256-byte queue and completes wide frontiers
  with tile marks. BSP uses a depth-six recursion stack and terrain uses four 16-bit salts. No operation allocates a second grid. After retries,
  return value -1 indicates a failed seed. `retro_gen_last_seed` and `retro_gen_object_count` describe the last output.
  Reduced runtime recipes on Apple II and CP/M support rooms, corridors, maze, scatter and objects up to 40 × 24.
  The map exporter uses the Tiles editor's `TileMap` format with 16-bit little-endian tile indices.
- **Config** stores players, action IDs, physical bindings, typed settings and serial metadata. `retro_input_init`
  installs the binding table. Call `retro_input_poll` once per frame to cache the action masks returned by
  `retro_input_actions(player)`. Polling keeps raw cursor events distinct from WASD for configurable input.
  `retro_options_run` edits the live values. `retro_options_load` and `retro_options_save` use a binary record with
  ASCII `CFG1`, one payload-length byte, little-endian 16-bit settings values and an 8-bit sum of the preceding bytes.
  Invalid files restore defaults. Settings files use the guest C library. Split and link describe the selected mode
  for the game engine. The Config runtime handles local input and options, while the game supplies viewport and serial
  transport logic.

Each exporter returns a C89 header and source. Runtime files are embedded under `Platforms/Source/Games`. Export writes
them alongside generated tables in `src/`, and the build includes those modules. Each generated source carries the
`LicenseHeader` notice. The validation status lists static table size against the target limit. Mesh budgets include
the shared sine table once. The sample projects ship their editable assets and one `.cmtest` for each ending.

The Core tests compile these exporters under strict host C89, compare the managed and C mesh pipeline at 200 poses,
compare seven generator recipes at 100 seeds each using FNV-1a fixtures, and test reachability across 1,000 seeds.
The Config test covers input masks and options-file corruption. `--smoke-test` opens all three shipped assets, and
`CLASSICSTUDIO_SMOKE_ASSET_SHOTS` saves their IDE screenshots to the chosen folder.

## Music and voice budget

The Music designer and the exporters share one description of what the sound hardware of a platform offers and how a tune and
the sound effects share it. It lives in `src/ClassicMacIde.Core/Sound/VoiceBudget.cs`.

**Voices per platform.** `VoiceBudgets.For(chipId, sidCount)` returns a `VoiceBudget`: the voices of the chip, the role of each
(`Music`, `Effect` reserved for sound effects, or `Shared`: a music track that an effect may take over) and a default level.
Values marked *verify* were taken from the vendor documentation or the chip data sheets and not measured on hardware.

| Platform / chip | Voices | Music | Stealable | Effects | Notes |
|---|---|---|---|---|---|
| Commodore 64, one SID (6581/8580) | 3 | 2 | 1 | 0 | The third voice carries the least important track; an effect takes it for its length. No per-voice volume: the level is the sustain. |
| Commodore 64 Ultimate, 2 SIDs | 6 | 4 | 1 | 1 | SID 1 and the first voice of SID 2 play the tune; the last voice is for effects. |
| Commodore 64 Ultimate, 4 SIDs | 12 | 9 | 0 | 3 | SID 4 is for effects (verify on hardware). |
| Commodore 64 Ultimate, 8 SIDs | 24 | 18 | 0 | 6 | SIDs 7 and 8 are for effects; 8 independent filters (verify on hardware). |
| Amiga Paula | 4 | 3 | 0 | 1 | Channel 4 plays effects; channels pair left/right. |
| MS-DOS PC speaker | 1 | 0 | 1 | 0 | One 1-bit voice: an effect interrupts the tune. |
| MS-DOS AdLib (OPL2) | 9 | 7 | 0 | 2 | Two-operator FM voices. |
| MS-DOS Sound Blaster Pro 2/16 (OPL3) | 18 | 15 | 0 | 3 | Two-operator voices; the second register bank. |
| MS-DOS Gravis UltraSound | 14 active | 11 | 0 | 3 | 14 voices at 44.1 kHz, up to 32 at lower rates (verify). |
| General MIDI | 16 channels | 13 | 0 | 3 | |
| Apple II speaker | 1 | 0 | 1 | 0 | 1-bit, the CPU is busy while it sounds. |
| Apple II Mockingboard (2 x AY-3-8910) | 6 | 4 | 1 | 1 | |
| Macintosh Sound Manager | 4 | 3 | 0 | 1 | Software mixed (the preview mixes four channels; verify the channel count on a real Mac). |

**Levels and headroom.** `MixBalance.WithDefaultLevels` gives the music (and stealable) voices together `1 - headroom`
of full scale (75 percent when the chip has effect voices) and the effect voices the rest, so the sum of all default levels is
exactly 1: every voice at full volume together never exceeds full scale (a unit test per chip renders full polyphony and
checks for clipping). A track's level is its voice's default level times the mixer fader (0-15). The chip synths
use `ChannelTick.Gain` (the level relative to the loudest voice): SID voices scale their amplitude (the exporters scale the
sustain nibble, the SID having no volume per voice), OPL and AY scale the output level, Paula the volume. Several SIDs add as
uncorrelated signals (each divided by the square root of the SID count), and the preview ends in a soft limiter
(`SoundChipRenderer.SoftLimit`) that never reaches full scale, so no combination clicks by hard clipping.

**Allocation and stealing.** `VoiceAssignment.Resolve` maps track *n* to the *n*th tune voice (music voices, then stealable
ones), further tracks to the effect-reserved voices (marked *FX*: the tune exports leave them silent), and an explicit
`SoundProject.TrackSids` entry to the next free voice of that SID. At run time `VoiceAllocator` (mirrored by the C sound layer,
below) follows these rules: an effect takes a free reserved voice, then a free stealable voice; when none is free it replaces
the busy effect of the lowest priority (the oldest on a tie) if its own priority is at least as high, otherwise it is dropped.
Music-only voices are never stolen. A voice that changes hands is released for `StealGapFrames` (1) frame before the new note,
so the change does not click, and the stolen track sounds again from its next note.

**File format (`.cmsound`, version 3).** Version 3 adds `SidCount` (1, 2, 4 or 8), `TrackSids` (explicit SID per track, -1 or missing
is automatic), `ReserveEffectVoices` (the song follows its chip's voice budget) and allows up to 32 tracks (`ChannelCount`). A
song that uses none of this is still written as version 2, so older programs open it, and version 1 and 2 files load unchanged
(`SidCount` 1, no reserved voices: every track is a plain music track, exactly as before).

**`MusicArranger`** adds supporting tracks around track 1 (bass, broken chord, echo, percussion, held chord tones and further
layers, up to 18 tracks) derived from the lead's own scale and chord tones: original to the tune and in its key.

**Players and exports.**
- *Games* (`retro_sound.h`, `retro_gfx.h`): the classic one- and two-voice layers are unchanged. A game that carries
  `RETRO_SOUND_MULTI` (set by `game_sound.h`, which the Music designer's Game sound export writes when the song reserves effect
  voices and has several tracks) plays one tune track per voice with reserved effect voices and priorities
  (`snd_sfx_pri[]`), on the Commodore 64 (3 SID voices, or `RETRO_C64_SIDS` SIDs on the Commodore 64 Ultimate) and the Amiga (4
  channels). The platform backend (`retro_gfx_c64.c`, `retro_gfx_amiga.c`) must agree: `PortableGameTemplate` and the Music
  designer's export put `#define RETRO_SOUND_MULTI 1` and `#define RETRO_C64_SIDS n` at the top of it
  (`GameSoundExporter.BackendPrefix` / `ApplyBackendPrefix`). Which games get it is `GameSoundLibrary.FullEdition`.
- *Tracker players* (SidPlayer export): one SID keeps the original small `c64sid.s`; several SIDs use `c64sidn.s`, which
  writes every voice through address tables (`voicelo/voicehi`, `sidlo/sidhi`) generated from `SidLayout` and has a master
  volume and filter routing per SID. The `.sid` file is a version 3 PSID for two SIDs (second SID address `$42`) and is not
  written for more than three SIDs (PSID cannot name them); the `.prg` always is.
- *OPL stream and MOD export* skip tracks that sit on effect-reserved voices.

**Multi-SID address layout** (`SidLayout`), from the Ultimate documentation page "Setting up 4 and 8 UltiSIDs": UltiSID 1 at
`$D400`, UltiSID 2 at `$D420`; the range split on A6 gives `$D400 $D420 $D440 $D460` (4 SIDs); the split on A7 and A8 with auto
address mirroring off gives `$D400 $D420 $D480 $D4A0 $D500 $D520 $D580 $D5A0` (8 SIDs, 24 voices, 8 filters). The Ultimate's
audio mixer lists UltiSID 1 and 2 (volume off, -42 to +6 dB, pan Left 5 to Right 5; defaults 0 dB, centre); whether UltiSID 3 to 8
appear there is **verify on hardware**. In VICE the layout is `-sidextra n -sid2address 0xd420 ...` (the test uses the same
addresses).

**Tests.** `VoiceBudgetTests` (budgets, levels, assignment, allocation and steals, no clipping at full polyphony for SID 1/2/4/8,
Paula, OPL2/3, AY, Mac; format round trip and old files), `MultiSidPlayerTests` (the exported players run on a small 6502 core
in the test project, `Mos6502.cs`, which records every write to `$D400-$D7FF`: each voice of 1, 2, 4 and 8 SIDs writes its notes,
envelope and gate at the address of the layout; and VICE with `-sidextra`), `GameSoundTests` (the C sequencer with two SIDs: tracks per voice,
effects on reserved voices, a gap frame before a steal, priority replacement), `GfxBackend6502Tests` (cc65 compiles the backend for
1, 2, 4 and 8 SIDs without warnings).

## Word processor examples (portable core and platform interfaces)

*Amiga high resolution and the self-test.* On a profile 640 pixels wide and at least 480 high
(`SpreadsheetApp.IsAmigaHighResolution`) the Amiga template writes `WP_HIRES` into `wp_config.h` and a `gui_config.h`
(`GUI_WIDTH 640`, `GUI_HEIGHT`, `GUI_INTERLACE`); `platforms/amiga/runtime/amiga_gui.c` includes `gui_config.h` when the project
has one and opens a `HIRESLACE` PAL screen (`0x00029004`), and `wp_amiga.c` then uses Montserrat 16 / 18 with 64 x 17 rows
and a one-row 30 pixel toolbar. `amiga_gui.c` now calls `SetChipRev(SETCHIPREV_BEST)` before opening the screen: on an AGA
machine graphics.library starts in ECS compatible mode and refuses 8 bitplanes (and 5 bitplanes in hires) with
`OSERR_TOODEEP`, which made every LVGL program on the A1200 silently fall back to 32 colours. The runtime also returns
21, 22 or 23 when the screen, window or frame buffer cannot be created. `WP_SELFTEST` (`wp_config.h`) runs
`wp_selftest.h` (all platforms) or the equivalent code in `wp_amiga.c`; both save, clear, load and compare, and load the
file of an earlier run when it exists.

`Platforms/Source/Apps/WordProcessorTemplate.cs` registers the `word-processor` (and DOS `word-processor-text`) desktop
templates for every platform (`For`, `Describe`, `Create`, `CreateWorkspace`). `MacRetroPlatform`, `DosRetroPlatform`
and `SourceRetroPlatform` call it with one line each. The C sources are embedded resources
(`ClassicMacIde.Apps.<file>`, see `ClassicMacIde.Core.csproj`):

| File | Role |
|---|---|
| `wp_core.c/.h` | portable C89 core: `wp_doc`, insert/delete, selection, row layout (`wp_next_line`, `wp_row_of`), movement, `wp_find`, `wp_replace_all`, styles, `wp_serialize/deserialize/load/save`, `wp_welcome`. `WP_NO_STDIO` removes the file functions. Format: text, `0x01` then `'@'+style` (bold 1, italic 2, underline 4), `0x02` then `'0'+align`; CR is ignored on load |
| `wp_mac.c/.r` | Retro68 application (TextEdit with `TEStyleNew`, QuickDraw toolbar, Standard File). `MacProjectSourceWriter` detects `wp_mac.c` as a standalone backend and writes `add_application(... CREATOR "MWPR" ...)` |
| `wp_dos_events.c` | LVGL `user_events.c` for the DOS form; `platforms/dos/runtime/gui.c` has a key ring (`gui_read_key`, `gui_set_escape_exits`) and `build.bat` compiles `user_sources.txt` entries (also from `generated`) |
| `wp_dos_text.c` | text-mode build, `build.bat` branch `:BuildTextProgram` when `generated\wp_dos_text.c` exists |
| `wp_amiga.c` | LVGL application; the generated `form.c` calls the optional weak hook `form_ready()` after `form_create`. Uses `lv_snprintf` because libnix `printf` needs `mathieeedoubbas.library` |
| `wp_c64_events.c` | petwin `user_events.c`; re-initialises petwin with the lower-case charset (resets `pwf_desktop.shown`). cc65 translates character literals to PETSCII, so the document holds ASCII and only numeric codes are used for conversion |
| `wp_apple2_main.c` | `apple2enh` 80-column MouseText UI. `SourceBuildPlan` selects the cc65 `apple2enh` target when a source includes `<apple2enh.h>` and deletes the template utilities to make room on the ProDOS disk |
| `wp_cpm_main.c` | terminal abstraction (ANSI, `WP_TERM_ADM31` for the C128 console); `-DWP_HOST` builds it for a host terminal |

Tests (`tests/ClassicMacIde.Core.Tests/Apps`): `wp_core_test.c` (55 checks, strict C89 with gcc), template and workspace
tests, `ToolbarLabelsFitTheirButtons` (label width from the platform font against the generated button width, and no
overlap or leaving the screen), and compile tests per toolchain that skip when it is missing (`SourcePlatformWorkspacesCompileWithTheirToolchain`,
`MacWorkspaceCompilesWithRetro68`, `DosWorkspaceCompilesWithOpenWatcom`, `DosTextModeWorkspaceCompilesWithOpenWatcom`).
`LiveAppBuildTests` (with `CMS_LIVE_APPS=<platform>:<profile>`, `CMS_REPO_ROOT`, `CMS_LIVE_OUT`) builds the workspaces
through `SourceBuildPlan` and writes `launch.txt` for a manual run.
## Commodore 64 Ultimate (`c64u`)

The specification is [platform-specs/c64-ultimate.md](platform-specs/c64-ultimate.md); this section is how phase 1 is built. Items about memory models are marked **planned** (phase 2).

**Platform definition.** `c64u` is a normal platform in `RetroPlatformCatalog` (a `SourceRetroPlatform` over `DescribedRetroPlatform.CreateCommodore64Ultimate()`), with the hardware profiles `c64u-u64`, `c64u-elite2` and `c64u-stock` (ids in `PlatformFamily`). `PlatformFamily.Base(id)` maps `c64u` to `c64`: every code path that is decided by the VIC-II, the SID or the asset formats asks for the base platform (`PlatformEditors`, `PaletteCapabilities`, `EditorAssetExport`, the Charset, Mesh, Hex, Animation, Entity, Config and Sound availability tables, `PortableGameTemplate.GraphicsBackend` and `Fits`, the petwin and gfxwin support, the word processor and spreadsheet sources). The main window reads the same through `AssetPlatformId`. New C64-keyed code must use `PlatformFamily.Base`; the c64u hardware ids are listed in `EditorLayoutTests` (`Platforms`) so the layouts are compared with the C64. The wizard templates are shared with the C64 (`CommodoreTemplates()`), so everything offered on the C64 is offered on `c64u` and builds to the same bytes (a test compares the PRGs).

**Build.** `SourceBuildPlan` reuses the C64 cc65 path for `c64u` and adds `-DC64U=1` (`-DU64_BOARD_ELITE2=1` for the Elite-II profile) through `Cc65Toolchain.CreateBuild(..., defines)`. A project's `src/cartridge.bin`, when present, gets an EasyFlash image (`CrtWriter.EasyFlash`, sub type 1) as a post step and `SourceBuildPlan.CartridgePath`; the runner passes it to VICE. `UltimateRuntime.SelectSources` compiles the `u64_*.c` modules only when a compiled source includes their header (a module's dependencies are followed).

**Runtime modules** (`Platforms/Source/Ultimate/*.c|h`, embedded as `ClassicMacIde.Ultimate.*`, copied into every c64u project by `SourceRetroPlatform.CreateProject`). cc65 C89 with a little inline assembler only in `u64_measure_mhz`. `u64_detect`: writability test of `$D031`. `u64_turbo`: the two speed tables, `u64_turbo_for_mhz` (next lower speed), set/get/restore (the first set remembers the old register value), and the measuring loop (a fixed-cycle block counted until the raster crosses line 248 again: one PAL frame). `u64_reu`: `$DF00` registers, commands `$90` stash, `$91` fetch, `$92` swap, `$93` verify, 64 KB chunking, a wrap-around capacity probe that restores what it touches. `u64_bank`: `$DE00` for EasyFlash and Magic Desk (the EasyFlash mode register `$DE02` is only named: the values are **verify on hardware**). `u64_overlay`: an overlay table registered at run time, `overlay_load`, the trampoline macros (**planned**: the generated table and the linker configurations). `u64_frame`: `wait_frame()` on raster line `$F8`, `work_budget`, `work_units`. The pure logic (speed tables, index mapping, the 24-bit address helper, the frame budget, the bank register value) is tested in the sim65 simulator that ships with cc65 (`UltimateRuntimeTests`), and the tables are compared with `UltimateBoards` in C#. Every module is also compiled and all modules are linked for the c64 target. The measuring loop was checked in VICE (1 MHz reads 1; VICE steals badline cycles, so it reads a few percent low); turbo speeds are on the hardware checklist.

**CRT format** (`CrtWriter`). VICE `.crt`: 64-byte header (`C64 CARTRIDGE   `, header length `0x40`, version `0x0100`, hardware type, EXROM, GAME, sub type, 32-byte name; all big endian), then CHIP packets (`CHIP`, packet length, chip type, bank, load address, size, data). EasyFlash (type 32) is written as one ROML (`$8000`) and one ROMH (`$A000`) 8 KB packet per bank (chip type 2, flash), up to 64 banks, EXROM 1 and GAME 0 (Ultimax start), sub type 0 or 1 (sub type 1 keeps `$DF00-$DF1F` free for the REU). Magic Desk (type 19) is one 8 KB packet per bank at `$8000`, EXROM 0 and GAME 1. `CrtWriter.Read` decodes an image; `SampleEasyFlash` is a tiny Ultimax cartridge that cycles the border (used by the tests, also in VICE).

**Runners.** `ViceRunner("c64u")` starts x64sc with `-reu -reusize 16384` (not for `c64u-stock`) and `-cartcrt` when `EmulatorRunRequest.CartridgePath` exists, else `-autostart`; VICE has no turbo emulation. `UltimateRunner` (Core, `Platforms/Ultimate`) is the REST client (HTTP, `X-Password`, timeouts 15 s): `GetInfoAsync`, `RunPrgAsync` (POST body, fallback to `PUT ...?file=`), `RunCrtAsync`, `RunPrgFileAsync`, `ResetAsync`, `SetConfigAsync`; failures are `UltimateDeviceException` with a kind (403 is `Unauthorized`, timeouts `Timeout`). The password is passed in by the caller, put only in the request header, and never appears in the log callback or in a message. The App keeps it in `CredentialStore` (`ClassicStudio/ultimate-password`); the other values are `ClassicMacIdeSettings.Ultimate*`. `PlatformCommand.RunOnHardware` is shown only for `c64u`. `FakeUltimate` in `UltimateRunnerTests` is a local HTTP listener that records method, path, query, header and body.

**Memory models (planned, phase 2).** `flat` (the existing PRG), `reu` (resident core plus overlays and assets in the REU), `crt` and `crt+reu` (EasyFlash, assets streamed to the REU) as in the specification. Phase 1 ships only the module interfaces and the CRT writer; the asset directory exporter, the overlay table generator, the linker configurations, the decompressor and the `c64u` output formats of the exporters are not built yet.

## Table games (board, cards, casino)

`Flip Fields`, `Twenty-One Table` and `Lucky Reels` live in `Platforms/Source/Games` (`flip_*`, `twentyone_*`, `reels_*`,
registered in `PortableGameTemplate.TableGames`). Shared helpers: `table_ui.h` is a 32 x 24 (graphics) or 40 x 16 (text)
line layer with a per-row hash cache so unchanged lines are not redrawn (important on the 6502 machines), and `table_rng.h`
is a 32-bit LCG masked to `0xFFFFFFFF` so it behaves the same on 32- and 64-bit `long`. The seed is the number of idle
frames on the title screen plus the rules `seed`; tests fix it by sending a scripted key sequence.

- Flip Fields reads `flip.cmrules` (a `RulesKind.Board` pack): `RulesPack.ToC` writes `flip_rules.h` (board, start
  positions, tuning). The AI is a negamax with alpha-beta over a static weight table, integer-only, depth capped at 2 when
  `__CC65__`, `__Z80`, `__SDCC` or `__Z88DK` is defined. Easy is a greedy flip count.
- Twenty-One Table reads `twentyone.cmrules` (`RulesKind.Cards`, 52-card deck) via `twentyone_rules.h`.
- Lucky Reels reads `reels.cmdata` via `DataTableExporters.ToC` into `reels_data.h` (tables `symbols`, `strips`, `pays`,
  `tuning`); `TableGamesTests` checks the return to player stays within 85 to 98 percent. It uses the Management editor
  profile (no Rules tab); Flip Fields and Twenty-One use the `board-cards` profile.
- Test hooks (`RETRO_TEST_HOOKS`): each engine defines `test_endings[]`, `test_ending()` and `test_dump()`; the catalog entries in
  `GameTestGames` and the recorded scripts in `GameScriptCatalog` must match them (`TheEndingTableOfEveryEngineMatchesTheCatalog`).
- The graphics tiles must use at most two colours per 8 x 8 cell (C64 bitmap and CGA); `flip_art.h`, `cards_art.h` and
  `reels_art.h` are generated and checked against the `.cmsprites` files by `TableGameArtTests` (`UPDATE_GAME_ART=1` regenerates).

## Licence headers

`LicenseHeader` (Core) is the one place that knows the notice text. `LicenseHeader.Apply(fileName, content)` puts a comment
header on top of a source file in the syntax of its extension (`/* */` for `.c .h .cpp .r`, `;` for `.s .asm .inc`, `#` for
`CMakeLists.txt .cmake .mk`); data and JSON assets (`.cmdata`, `.cmsprites`, ...) are left alone. It keeps a leading BOM and
a `#!` line first, follows the file's line endings and does nothing when the marker text is already near the top, so it is
idempotent. It is applied at the funnels, so a new template cannot forget it: the `MacTemplateOutput` constructor (every
platform's `CreateProject`, including the portable game sources and their generated data headers),
`MacProjectSourceWriter.WriteIfChanged` and `EnsureUserSourceFiles` (all generated form code, runtimes, CMake files, which
stay unchanged on rewrite), and the platform writers of `user_events.c` and `main.c`. `GameWorkspace.Scaffold`,
`MacProjectTemplates.WriteProject` and `ExampleGames.Create` write `LICENSE-NOTICE.md` (`LicenseHeader.WriteNotice`); each
tutorial sample folder and `tutorial/games` carry one, and the sample sources carry the header in the repository. Tests
(`LicenseHeaderTests`) check every platform's template sources, the regeneration idempotency, the tutorial samples and the
scaffold.

## Docking workspace (AvalonDock)

The main window hosts a `Dirkster.AvalonDock` `DockingManager` (`DockHost`; Ms-PL, see THIRD-PARTY-NOTICES.md) with the
VS2013 light/dark theme following the IDE theme.

Core (`Platforms/DockLayout.cs`, tested in `DockLayoutTests`/`EditorLayoutTests`):

- `PanelGroup` (Source, Design, Art, World, Behaviour) and `EditorPanels.GroupOf(editorId)` map every editor to a panel;
  `PaneOf` returns the one document pane every group docks into (the group only fixes the tab order).
- `PanelPlacement` (`Platforms/PanelPlacement.cs`) is the placement rule. Each tool pane is a `PaneInfo` with a
  `PaneRole` (Navigator = tall list/tree -> left, Properties -> right, Log = wide short -> bottom), a preferred width and
  height (the zone size) and a `DockZone`; editors are always `DockZone.Centre`. `Relevant(editorId, paneId)` says
  whether a pane belongs to the front editor (`AlwaysVisible`: Project, Output; Components and Inspector: the widget
  designer; Instruments, Music inspector and Mixer: Sound). The sizes follow the reference IDE (left 230, right 300,
  bottom about 200). `CentreShare(width, panes)` keeps the centre >= 55% at 1280 and 1920 px. The Window menu stays driven by
  `IdeWindows`; tests assert each pane is relevant to some editor (or always visible) and listed by `IdeWindows.For`.
- `DockLayouts.LayoutVersion` (2) is stamped into every saved `DockLayoutFile`; a file with a lower `Version`
  (`IsCurrent` false) is ignored and the default plan is used. Bump it when the default arrangement changes
  incompatibly.
- `DockIds` names the code document and the tool panes (Project, Components, Inspector, Output; `Tests` is reserved).
- `DockLayouts.DefaultPlan(kind, EditorLayout)` returns the default `DockPlan`: tool panes (zone side, zone size from
  `PanelPlacement`, visible) and one document pane with all ordered editors. Only editors the `EditorLayout` shows are in the plan, so panels obey
  `EditorLayouts`.
- `DockLayoutFile`/`DockLayoutStore` (named layouts, `<settings>/layouts/*.cmlayout`, JSON wrapper around the docking
  library's layout XML) and `ProjectDockLayout` (`docking.cmlayout` beside `editors.cmprefs`).

App:

- `DockWorkspace` adapts the old tab API: editor code still creates `TabItem`s and sets their `Visibility`; adding one
  to `WorkspaceTabs.Items` turns it into a `LayoutDocument` (the tab keeps title and visibility, the dock owns the
  content). `SelectedItem`/`SelectedIndex`/`SelectionChanged` keep working. Tool panes are registered with
  `RegisterTool(id, title, element)`. `Reset(plan)`, `Serialize()`, `Deserialize(xml)`, `Fingerprint(xml)` (layout without
  generated pane ids, used to detect user changes) and `SetToolVisible` are the commands.
- `MainWindow.Dock.cs` builds the shell (`InitializeDock`), runs `ApplyDockLayout()` at the end of
  `ApplyPlatformEditors()` (a new project, platform or game profile loads the remembered or default layout; otherwise
  documents are only synchronised with the editor layout), applies `DockWorkspace.ApplyRelevance(frontEditor)` on every selection change (hides irrelevant side panes without
  losing their place; panes opened by hand via `SetToolVisible(..., byUser: true)` stay, closed ones stay closed, floating
  ones are untouched), saves
  the remembered layout on project switch and on exit (only when it differs from the default), and implements
  Window > Layout. `SelfTestDockLayout` is part of the smoke test.
- The XAML keeps the pane controls in a collapsed `DockStaging` grid; `InitializeDock` moves them into the dock.
- Screenshots and tests: `CLASSICSTUDIO_SMOKE_SHOT=<png>`, `CLASSICSTUDIO_SMOKE_TAB=<editor title>` and
  `CLASSICSTUDIO_SMOKE_THEME=<theme id>` with `ClassicStudio.exe --smoke-test <project>` save a screenshot of a
  given editor and theme.

To add an editor: give it a `PanelGroup` in `EditorPanels.GroupOf` and `Editors`, create its `TabItem` (header listed in
`DockWorkspace.TabIds`) and add it to `WorkspaceTabs.Items`. To add a tool pane: a `DockIds` constant, a `ToolPaneSpec` in
`PanelPlacement.Panes` (role and size), `PanelPlacement.Relevant` and `DefaultPlan`, a `Relevant` rule, and `RegisterTool` in `InitializeDock`.

## Spreadsheet example application

`src/ClassicMacIde.Core/Platforms/Source/Apps/` holds the sources of the Spreadsheet template; they are embedded in
the Core assembly (`ClassicMacIde.Apps.<file>`) and written into new projects by `SpreadsheetApp` (the template id is
`spreadsheet`, registered by the Mac, DOS and Source platforms for the Desktop software type).

* `sheet.h` / `sheet.c`: the portable C89 engine, no libm or printf. The grid and number type scale with
  `SS_COLS`, `SS_ROWS`, `SS_POOL`, `SS_STACK`, `SS_FIXED` (chosen per compiler in `sheet.h`). Recalculation is an
  iterative depth-first walk with an explicit stack; a cycle gives `#CIRC!`. `ss_display` formats numbers to fit a
  column (fewer decimals, scientific notation, then `###`).
* `ss_mac.c` (Toolbox, built by a generated CMake file that globs `*.c`), `ss_dos.c` (Open Watcom, VGA mode 12h, built
  by the `:BuildSheet` branch of `platforms/dos/runtime/build.bat`), `ss_amiga.c` (installed as `main.c`, needs `-lm`),
  and `ss_text.c` + `ss_term_cc65.c` / `ss_term_cpm.c` (shared character UI for cc65 and Z88DK targets). On Apple II the
  cc65 build selects `apple2enh` with a 768-byte C stack when `ss_term_cc65.c` is in the sources.
* The Amiga run configuration mounts `Shared\dir\System` of the Amiga Forever folder read-only as `DH2:` and the
  generated startup sequence adds its `Libs` to `LIBS:` (`WinUaeRunner`).
* `ss_term_cc65.c` can be built with `-DSS_DEMO` and an `ss_demo.h` defining `SS_DEMO_KEYS` to feed scripted keys for
  screenshots (test builds only).
* Tests: `tests/ClassicMacIde.Core.Tests/Apps/sheet_selftest.c` (host gcc, also run on sim65 and z88dk-ticks by hand;
  `-DSS_FIXED` for the fixed point build) is run by `SpreadsheetAppTests`, which also checks the template registration,
  compiles the Mac (Retro68) and DOS (Open Watcom) apps, and checks that every toolbar label fits its button and the
  toolbar fits the screen. The cc65 and Z88DK builds are in `SourcePlatformTests` style theory
  `TemplatesCreateProjectsThatBuildWithTheInstalledToolchain`.
* The file format and formula language are documented in [spreadsheet-formulas.md](spreadsheet-formulas.md).
* **Amiga variants.** `SpreadsheetApp.IsAmigaHighResolution(profile)` is true for a profile 640 pixels wide and at least 480
  high. The template then writes `ss_config.h` with `SS_HIRES_LACE` and `SS_SCREEN_H`; `ss_amiga.c` selects the geometry
  from those defines (640 x 512 `HIRES | LACE`, 14 pixel cells, 30 pixel toolbar, 28 rows, status line of 16 pixels),
  otherwise the 640 x 256 layout. Every other platform gets an `ss_config.h` that only holds the self-test switch.
  The toolbar widths are checked by `ToolbarLabelsFitTheirButtons` for both variants.
* **File tests.** `sheet_selftest.c` runs `test_save_load_full` (every cell, format, width and value of a 26 x 100 sheet,
  and byte-stable re-saving) in three builds: double, `-DSS_FIXED` and `-DSS_FIXED -DSS_FORCE_RAWIO`, the last one
  compiling the `open` / `read` / `write` file code of the cc65 machines on the host. That test found a real fault: the
  shared 64 byte buffer was not reset when a file was opened for writing, so an Open followed by a Save wrote stale bytes.
* **Live self-test.** `ss_selftest.h` (header only, used by `ss_text.c`, `ss_dos.c`, `ss_mac.c`; `ss_amiga.c` has the same
  test inline with a full snapshot) saves the sheet to `SS_TEST_FILE`, clears it, loads it and compares a checksum of all
  cells. It runs when `ss_config.h` defines `SS_SELFTEST`. If the file already exists it is loaded instead of written
  (a restart check). The word processors do the same through `wp_selftest.h` (`WP_SELFTEST` in `wp_config.h`).
* **Apple II memory.** cc65's ProDOS `open()` takes a 1 KB page-aligned buffer from the heap. The spreadsheet program is
  linked below HIMEM ($9600) with a 768 byte C stack, so `sheet.h` keeps the Apple II grid at 8 x 16 and the pool at 512
  bytes (about 1.3 KB of heap stay free); a larger grid made Save fail with ENOMEM (`errno` 2, `_oserror` 0).

## gfxwin: graphical forms on the C64 and C128

`platforms/c64/gfxwin` is the C runtime (embedded in `ClassicMacIde.Core` as `gfxwin/*`; one source). The Core side is in
`Platforms/Source/Gfxwin`:

| File | Role |
|---|---|
| `GfxWinWidgetCatalog.cs` | the `gw-*` widgets as a `DesignerWidgetRegistry` (ribbon kinds set explicitly, events `OnClick/OnChange/OnSelect`) |
| `GfxWinAssets.cs` | parses `gfxwin_font.h` and `gfxwin_icons.h` (the same files cc65 compiles), `TextWidth`, runtime file reader |
| `GfxWinLayout.cs` | `RequiredWidth` / `Fits` / `FittedWidth`: text-fits-widget rules used by the generator and the tests |
| `GfxWinCodeGenerator.cs` | `gfxwin_cfg.h`, `gfxwin_form.c/.h`, `user_events.h`, handler stubs; widens narrow widgets |
| `GfxWinRenderer.cs` | one-bit pictures of widgets for the WPF preview (`MainWindow.GfxWinPreview.cs`) and the tests |
| `GfxWinFormSupport.cs` | `GfxWinForm` (template id `gfxwin-form`, form type name `GfxWinForm`), `GfxWinFormSupport`, `C64FormSupport` |

The C64 platform registers `C64FormSupport`, which routes petwin and gfxwin by template id and by the project's form type
name; `ISourceFormSupport.OffersTemplate` hides the petwin template on bitmap profiles. As on the Mac LVGL form, the
form type name decides the widget registry when a project is opened (`GfxWinForm.IsGfxWinProjectJson`,
`MacLvglForm.RegistryForProjectJson` for the CLI and MCP server). The Designer and Flow editors appear through the usual
`EditorLayouts` rule (the C64 platform has a widget registry).

Runtime layering: `gfxwin.c` (clipped primitives, text, widgets, window stack, event loop) calls the hardware layer
`gfxwin_hw.c`, which implements `gwb_span`, `gwb_bits`, `gwb_attr`, `gwb_pointer` for the VIC-II (bitmap `$A000`, colour
RAM `$8C00`, sprite pointer data `$8800`) or the VDC (`GW_VDC 1`, 80 bytes per scan line, R25 bitmap bit). `gfxwin_cfg.h`
is generated per profile and selects the backend. Damage repair is a repaint of a clip rectangle from the window stack.
Strings are PETSCII as cc65 compiles them; `glyph_of` maps them to the ASCII font. On the C128 the KERNAL interrupt
rewrites the VIC-II registers unless `GRAPHM ($D8)` is `$20` and `VM2 ($0A2D)` holds the screen/bitmap base; the backend
sets both. VICE x128 runs: `-80col` for the VDC profile, `-40col` for the VIC-II profile; screenshots of the VIC-II
screen use `-exitscreenshotvicii`.

Tests: `tests/ClassicMacIde.Core.Tests/Gfxwin/GfxWinTests.cs` (registry, generator, template on every profile, fit rules,
cc65 builds for C64/C128 VIC/C128 VDC, and `LiveBuildThroughTheIdePipeline`, which builds a sample into
`GFXWIN_LIVE_DIR` for a VICE run). Not done: a form designer for the `cpm-z80` platform (C128 Z80 mode) and Apple II.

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

Verified: 1-bit build run in Mini vMac (Mac Plus, mouse and click on widgets). Compile-only: the 8-bit colour path
(Color Classic/PowerBook profiles), not yet run in Basilisk II; the SE ROM with the available System 7.0.1 "Minimal"
disk does not boot, so the Plus profile was used.

## MacStudio Serial Agent menus

The System 7 MacStudio Agent has **Port**, **Baud Rate**, and **Agent** menus.
Choose **Modem (Serial A)** or **Printer (Serial B)** from **Port**, or select a
supported rate from **Baud Rate**. A successful change closes both drivers for
the old configuration before opening the selected port and rate, resets the
serial session, and saves the setting in the Agent application's
`MacStudio/AgentPort` or `MacStudio/AgentBaudRate` file. If opening the new
configuration fails, the Agent attempts to reopen the previous configuration.

**Agent → Restart Agent** closes and reopens the current serial connection and
resets its protocol session without relaunching the Macintosh process.
**Agent → Diagnose Ports** writes Mac serial-driver open/close and status
results to `MacStudio/Agent.log` without transmitting probe bytes. **Agent →
Exit** closes the serial drivers and exits cleanly. Configuration changes,
restart, diagnostics, and exit are deferred while a package transfer is
active. After a successful handshake, the Agent log also includes a compact
host OS/runtime/COM-port snapshot. The Windows host separately records
connection, COM-open, handshake, transfer, and error events under
`%LOCALAPPDATA%\\ClassicStudio\\Logs\\SerialAgentHost.log`, which can be
exported with **Save Host Log...**.

The port probe can confirm driver open/status results, not cable continuity,
RS-422 polarity, or a remote peer. A successful HELLO handshake is required for
end-to-end confirmation. On a Macintosh Classic, AppleTalk/LocalTalk commonly
uses the Printer port; disable AppleTalk or move it to another port before
assigning that port to the Agent.

## Testing

The isolated control runs reported one control each and `DONE`; the graphics
showcase reported all ten QuickDraw variants. The full eight-control regression
reported all seven interactive clicks as `HANDLED`. The IDE-owned Mini vMac
process stopped after the guest completion marker and mailbox extraction.
Project format and round-trip validation are covered by
`ClassicMacProjectTests`; the WPF Release build validates the project explorer,
graphics palette, and AvalonEdit integration.

The editable form-load hook was also tested in Mini vMac: it moved a button,
List Manager list, Control Manager scrollbar, and QuickDraw line, then read all
four updated bounds back successfully. Build & Test reported the moved bounds,
handled the button event, and returned `DONE`. The screenshot still shows
residual desktop artifacts, so this is a runtime-behavior pass, not a clean
visual-fidelity result.

The IDE's **Help → IDE Help** window includes this manual, the C/Retro68
language guide, and repository setup instructions for offline use.

Run the Core tests with:

```powershell
dotnet test tests\ClassicMacIde.Core.Tests\ClassicMacIde.Core.Tests.csproj --configuration Release
```

Run the IDE startup check after any change to the WPF project:

```powershell
src\ClassicMacIde.App\bin\Release\net10.0-windows\ClassicStudio.exe --smoke-test
```

Run the repository's full validation with:

```powershell
deno task test:all
```

The full validation also builds the WPF app and runs the Deno feasibility
checks. Guest compatibility must be established separately by building and
running generated applications with the intended emulator and target;
unit tests do not prove System 7 rendering or exact-hardware behavior.

## Themes

`IdeTheme` (Core) is a set of colour tokens; `IdeThemeCatalog` loads the built-in Light and Dark themes and custom
`*.theme.json` files. `ThemeManager` (App) turns a theme into `Theme.<Token>` brush resources, overrides the
`SystemColors` keys so stock control templates follow, and sets `Application.ThemeMode` (Fluent) for dark themes.
Rules that keep every surface in step:

- `App.OnStartup` calls `ThemeManager.Install(persistedThemeId)`: the stored theme is applied before the first window
  exists, and a class handler gives every `Window` (dialogs, Options, Help, floating panes) `Theme.Window` and
  `Theme.WindowText` unless it sets its own. Windows therefore never flash the wrong colours and need no per-window code.
- UI chrome built in code uses `SetResourceReference` or `DynamicResource` with a `Theme.*` key, never a fixed brush
  (the designer ruler reads the theme on every render and repaints on `ThemeChanged`). Canvases that show game or form
  art (sprite sheets, tile maps, the hex map, the form preview) keep neutral colours on purpose.
- `MainWindow.Dock.cs` switches the AvalonDock `Vs2013LightTheme`/`Vs2013DarkTheme` on `ThemeChanged`.
- `SelfTestTheme` (smoke test) switches dark, light and dark again, asserts the dock theme, the window and code editor
  backgrounds and scans every editor tab plus the Options and Help windows for chrome surfaces whose background
  contradicts the theme. `CLASSICSTUDIO_SMOKE_DARK_SHOT` / `CLASSICSTUDIO_SMOKE_LIGHT_SHOT` save the screenshots,
  `CLASSICSTUDIO_SMOKE_THEME` starts a run in a theme.

## Help system

The help is built from the manuals, with no second copy of any text. `ClassicMacIde.Core.Help`:

- `MarkdownDocument` reads the manuals (headings, paragraphs, nested lists, fenced code, tables, quotes, inline bold,
  italic, code, link, image).
- `HelpLibrary` lists the sources (`docs/userManual.md`, `developerManual.md`, `classic-c-language.md`, the toolchain,
  compatibility and serial-agent manuals, the README and every `docs/games/**/*.md`); `HelpIndex.Build` turns each
  manual's headings into topics (level 1 = the manual, levels 2 and 3 = child topics, deeper headings stay in their topic).
  Topic ids are `source-id/heading-slug` (a leading number is dropped: `user-manual/sprites`).
- `HelpIndex.Search` (all words must match, titles rank first), `ResolveLink` (topic, anchor, `file.md#anchor`, external,
  image, repository file or broken) and `BrokenLinks` (used by the tests).
- `HelpIndex.EditorTopics` maps every `EditorIds` and `DockIds` value to its topic; F1 uses it.

The App embeds the manuals as `Help/<repository path>` resources (`ClassicMacIde.App.csproj`), so editing a manual
changes the help at the next build. `HelpWindow` shows the contents tree (or the search results), Back/Forward and the
topic, which `HelpMarkdownRenderer` converts to a themed `FlowDocument`. `MainWindow.Help.cs` opens it and implements F1:
the pane that has the keyboard focus wins (Project, Components, Inspector, Output, Tests), otherwise the selected editor.

To document a new editor: add a `### <Name>` section to `docs/userManual.md` under *Editing assets*, add the id and the
heading's slug to `HelpIndex.EditorTopics`; `HelpIndexTests` fails until every editor and pane has a topic and every link
in the manuals resolves. Keep links in the manuals relative (`other.md#heading`); files outside the help (licences,
sample projects) are shown as plain text.

## Performance work

Where assembler and platform tricks would speed up the games (backend primitives, per-platform hardware, per-game bottlenecks, memory fit) and how to do it without breaking the C reference and the tests: see the [improvement manual](../docs/improvement-manual.md).

## Game specifications and the content rule

New games with a new editor or a new engine technique are specified first in `docs/game-specs/` ([Mars Conquest](game-specs/mars-conquest.md), a real-time strategy game, and [Ridgefall](game-specs/bump-mapped-fps.md), a bump-mapped first-person shooter). Every game keeps its content in editable assets with a WYSIWYG editor, and adds an editor when none fits: see section 1.7 of [editor-specs.md](../docs/editor-specs.md).

## Tool installer script

`scripts/windows/install-tools.ps1` is a Windows PowerShell 5.1 script. It shows a disclaimer and exits unless the user types `I AGREE`; there is no bypass switch. Each component is an entry in the `$core` (plain download) or `$optional` (winget, WSL) table with a `Setting` (the id of a `ToolDirectoryCatalog` entry), a `Check` that finds the installed folder, and an `Install` block. After installing it merges `ToolPaths` in `settings.json` (honouring `CLASSICSTUDIO_DATA_DIR`, with a timestamped backup). A new tool therefore needs a catalogue entry in `ToolDirectories.cs`, a component entry, a row in [installing-tools.md](installing-tools.md), and, when it needs licensed media, a paragraph in [roms-and-media.md](../docs/roms-and-media.md). `InstallToolsScriptTests` checks that every `Setting` id exists in the catalogue. The installer never downloads ROMs or system disks.
