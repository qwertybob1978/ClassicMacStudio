# Getting started

## Install ClassicStudio

Run the Windows x64 setup executable on Windows 10 or 11, then open **ClassicStudio** from the Start menu.
Press **F1** for the embedded help. Follow [Installing tools](installing-tools.md) for runtime requirements,
the tool installer and **Tools > Options**.

## Platforms

Pick the machine and display profile you want to use, then install the compiler and run tools listed in its
guide. Keep any [required media](./roms-and-media.md) and local tools in ignored folders.

| Platform | Toolchain and run target |
|---|---|
| [Macintosh](platforms/macintosh.md) | Retro68, Mini vMac or Basilisk II for 68k, PowerPC candidate |
| [MS-DOS / PC](platforms/dos-pc.md) | Open Watcom, DOSBox-X or PCem, FreeRTOS/LVGL forms |
| [Amiga](platforms/amiga.md) | amiga-gcc, WinUAE |
| [Commodore 64 / 128](platforms/commodore-64.md) | cc65, VICE |
| [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) | cc65, VICE or Ultimate hardware |
| [Apple II](platforms/apple-ii.md) | cc65, AppleCommander, AppleWin |
| [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) | Z88DK, VICE in C128 Z80 mode |

## Build the IDE from source

Clone this repository and open its root in Windows. Install the x64 .NET 10 SDK from the
[.NET downloads page](https://dotnet.microsoft.com/download/dotnet/10.0). Run the WPF app from PowerShell.

```powershell
dotnet build src\ClassicMacIde.App\ClassicMacIde.App.csproj
dotnet run --project src\ClassicMacIde.App\ClassicMacIde.App.csproj
```

## First-run checks

1. Open **Tools > Options** and verify the paths for your target. If the run depends on checkout files,
   launch the installed IDE with the checkout as its working directory.
2. Use **File > New**, pick the platform, hardware, software type and a starter template, and save
   the project in a writable folder.
3. Use **Build & Run** on a profile that supports it. Read **Output** for the compiler result and
   launch details. Follow the platform guide for any guest commands or additional drivers.
4. Confirm the application starts and responds to input. Try a small edit and rebuild. See the
   [user manual](userManual.md) for editing and [compatibility matrix](compatibility-matrix.md) for recorded results.
