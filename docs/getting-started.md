# Getting started: requirements, tools and first run

How to prepare a Windows machine for ClassicStudio: the requirements, the WSL/Retro68 toolchain, local emulator assets, building the IDE and the first-run checks. Third-party tools can also be located in **Tools > Options**; see the [user manual](userManual.md).

## Install ClassicStudio

Run the Windows x64 setup executable, then start ClassicStudio from the Start menu and press **F1** to open Help.
Follow [Installing tools](installing-tools.md) for the .NET Desktop Runtime, platform tools and source checkout
needed by Build & Run. The steps below cover building and running the IDE from source.

## Requirements

- 64-bit Windows 10/11 with Visual Studio Code or Visual Studio (for editing
  and development).
- .NET 10 SDK (the IDE is a WPF `net10.0-windows` application).
- WSL 2 with an Ubuntu distribution, `git`, CMake, and the packages listed in
  [Retro68 setup](#1-install-wsl-ubuntu-and-build-retro68).
- Retro68's 68k GCC and Rez tools built under the WSL user's home directory.
- For Mac SE runs, a Mini vMac build configured for a Macintosh SE. For color
  profile runs, the Basilisk II Windows build and the corresponding Color
  Classic or PowerBook ROM. A legally usable ROM and System 7 disk image are
  required; none are distributed with the project.
- Deno is needed only for the repository's full `deno task test:all`
  validation; it is not needed to launch the IDE or build a form.

Install .NET 10 from the
[.NET downloads page](https://dotnet.microsoft.com/download/dotnet/10.0).
Install WSL 2 and Ubuntu using Microsoft's
[WSL installation guide](https://learn.microsoft.com/windows/wsl/install).
Install Deno from the [official Deno installation guide](https://docs.deno.com/runtime/getting_started/installation/)
only if you plan to run the full validation task.

## Get the workspace ready

Clone this repository and open its root directory in Windows. Do not copy
copyrighted Macintosh ROMs, operating-system disks, or emulator assets from
another party into Git. The repository ignores `*.ROM`, `*.rom`, `*.dsk`, and
`.local-tools/`; keep all local media and binaries there or in the ignored
`images/` folder.

### 1. Install WSL Ubuntu and build Retro68

If WSL 2 and Ubuntu are not already installed, install them using Microsoft's
Windows instructions. In an elevated PowerShell, install Retro68's Ubuntu build
prerequisites:

```powershell
wsl.exe -d Ubuntu -u root -- apt-get update
wsl.exe -d Ubuntu -u root -- apt-get install -y --no-install-recommends `
  cmake libgmp-dev libmpfr-dev libmpc-dev libboost-all-dev bison flex texinfo ruby git
```

From the repository root, build the toolchain:

```powershell
wsl.exe -d Ubuntu -- bash scripts/wsl/build-retro68.sh
```

The script clones Retro68 into `~/retro68-src` and builds the toolchain in
`~/retro68-build`. It checks for:

- `~/retro68-build/toolchain/bin/m68k-apple-macos-gcc`
- `~/retro68-build/toolchain/bin/powerpc-apple-macos-gcc`
- `~/retro68-build/toolchain/bin/Rez`

The current IDE build workflow uses the 68k GCC and Rez tools. The PowerPC
compiler is installed by the reproducible toolchain script but is not a
verified IDE target.

### 2. Install local emulator assets

Place the assets at these default paths relative to the repository root:

```text
images\
  OS_755_2GB.dsk
  256KB ROMs\
    1987-03 - B2E362A8 - Mac SE.ROM
.local-tools\
  emulators\
    MiniVmac-SE\
      Mini vMac.exe
    BasiliskII\
      BasiliskII.exe
```

For Basilisk II color runs, keep the corresponding 1 MB ROM under
`images\1MB ROMs\` (the default Color Classic and PowerBook ROM names are
listed in the compatibility matrix). The IDE passes the selected ROM
explicitly, uses a disposable copy of the System 7 HFS volume, and launches the
generated application from Startup Items. Basilisk II runs with generic model
ID 5; this is a color-rendering/app-launch test, not exact Color Classic or
PowerBook hardware emulation.

`OS_755_2GB.dsk` is the source System 7.5.5 disk image used by the current
scripts. The IDE picks a disk that is compatible with the selected Mac target
and stops with a message naming the missing file when there is none (the
minimal `System7_0_1.img` only starts on the Mac Plus; other models show a
"Minimal software" dialog). The folder can be set in Tools > Options > Mac ROMs
and disk images. The ROM must be the Mac SE ROM accepted by the boot helper; it checks
the expected ROM hash before launch. The emulator executable must be a Windows
Mini vMac variation configured for a Mac SE and compatible with the ROM. The
Windows variation can be generated with the
[Mini vMac variation service](https://www.gryphel.com/c/minivmac/var_serv.html);
select a Macintosh SE and Windows target when configuring it. The boot helper
copies it to a temporary directory, gives the temporary ROM the name
`MacSE.ROM`, extracts a disposable HFS boot volume, and adds a separate
application disk. It does not modify the source disk or ROM.

If your file names or locations differ, the PowerShell scripts accept explicit
`-DiskImagePath`, `-RomImagePath`, and `-EmulatorPath` arguments. The IDE's
current Build & Run workflow uses the defaults above.

> System software and ROM images are not included. Obtain and use them only if
> you have the right to do so. Never commit them to this repository.

### 3. Build and launch the IDE

```powershell
dotnet build src\ClassicMacIde.App\ClassicMacIde.App.csproj
dotnet run --project src\ClassicMacIde.App\ClassicMacIde.App.csproj
```

The IDE is a Windows desktop WPF application. Open an existing `.cmideproj`
project or use **File → New Project**. Add controls and components, edit
properties and event bindings, then use **Home → Build & Run** or **Build &
Test**.

Generated project sources are stored under the project's `src` directory;
build output is kept in the project `.build` directory. For an unsaved
temporary project, the IDE uses `.local-tools/designer-form/`. The build
workflow invokes PowerShell, copies the source into WSL, invokes Retro68, and
launches the resulting app in the selected emulator. Choose **Run → Mini vMac**
for the Mac SE or **Run → Basilisk II** for the Color Classic and PowerBook
165c profiles. Build & Test is available only for Mini vMac / Mac SE. Build
output appears in the IDE.

## First-run checks

Check the toolchain from PowerShell:

```powershell
.\scripts\windows\verify-toolchain.ps1
```

Build the sample application and start it in the guest:

```powershell
.\scripts\windows\build-and-run-mac-se.ps1
```

You can also boot the supplied System 7 disk without building an application:

```powershell
.\scripts\windows\boot-mac-se.ps1 `
  -DiskImagePath .\images\OS_755_2GB.dsk `
  -RomImagePath ".\images\256KB ROMs\1987-03 - B2E362A8 - Mac SE.ROM"
```

For a Basilisk II PowerBook 165c run, the default local ROM and display
settings can be selected with:

```powershell
.\scripts\windows\build-and-run-mac-se.ps1 `
  -Emulator BasiliskII `
  -TargetProfileId mac-powerbook-165c-68k `
  -GuestScreenWidth 640 `
  -GuestScreenHeight 400
```

The Color Classic profile uses `-TargetProfileId mac-color-classic-68k` and a
512 × 384 display. Both color runs use Basilisk II's generic model ID 5 and are
not exact-model compatibility claims.

For the complete feasibility setup, direct build/boot commands, and toolchain
details, see [feasibility/README.md](toolchain-and-emulators.md).


## Macintosh emulator compatibility

Compatibility is deliberately conservative. The Mac SE / System 7.5.5 profile
has a visible application launch in Mini vMac. Generated color QuickDraw smoke
apps also rendered in Basilisk II with Color Classic and PowerBook 165c ROMs.
Those color profiles remain candidates for exact-hardware compatibility:
Basilisk II was configured with its generic Mac IIci model ID 5, not those
machines' hardware, and the smoke run does not establish general application
compatibility. **Run → Basilisk II** enables Build & Run for the two color
profiles; automated Build & Test remains limited to Mini vMac and Mac SE.
Standard Dialog Manager controls keep the guest system's appearance.
QuickDraw graphics accept `#RRGGBB` color values on color targets; monochrome
projects retain black and dithered rendering.

MAME 0.289 recognizes the exact Color Classic (`maccclas`) and PowerBook 165c
(`macpb165c`) models, and the local main ROM images match MAME's corresponding
ROM definitions. Guest boot is not yet possible with the local files: Color
Classic needs the separate CUDA firmware set, while PowerBook 165c also needs
the PowerBook video and PMU firmware. No ROMs or system disks are included or
distributed by this project. See the [compatibility matrix](compatibility-matrix.md)
for the current verification state.
The installed Mini vMac variation is SE-only, and its official variation
service does not list either color model. Basilisk II provides the working
color-app path, but it does not verify exact Color Classic or PowerBook
hardware emulation.
