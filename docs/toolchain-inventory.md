# Toolchain inventory

What ClassicMacStudio needs to build, test and deploy Macintosh applications,
as checked on the development machine (Windows 11, WSL 2 Ubuntu) on
2026-12-20. This is the starting point for a future installer; no installer
exists yet.

## Needed and verified

| Tool | Used for | Where | Notes |
|---|---|---|---|
| .NET 10 SDK | Build and run the IDE and tests | Windows | `net10.0-windows` WPF app |
| WSL 2 + Ubuntu | Runs the Retro68 toolchain | Windows | The distribution must be named `Ubuntu` |
| CMake | Configures generated projects | WSL (`apt`) | Found at `/usr/bin/cmake` |
| Retro68 68k toolchain | Compiles C, Rez resources, links, makes disk images | WSL, `~/retro68-build/toolchain` | `scripts/wsl/build-retro68.sh` builds it (GCC 16.1.0 on this machine) |
| Retro68 binutils | `m68k-apple-macos-size` for the Memory tab | Same folder, `bin` | |
| Retro68 HFS tools | `hformat`, `hmount`, `hcopy`, `hls`, `hdel`, `humount` for Deploy to Disk Image | Same folder, `bin` | Bundled with Retro68; `apt install hfsutils` is not needed |
| Retro68 headers | Source of the Toolbox index for code completion | `.../m68k-apple-macos/include/Multiverse.h` | Parsed on first use and cached in `%LOCALAPPDATA%\ClassicMacStudio\toolbox-index.json` |
| Git for Windows | Source Control window | Windows | 2.45.2 on this machine |
| Deno | Optional repository validation (`deno task test:all`) | Windows | Not needed to run the IDE |

## User-supplied (never distributed)

Mini vMac (Mac SE build), Basilisk II, a Macintosh ROM image for each target,
and a System 7 disk image. They are not present on this machine, so Build &
Run and Build & Test could not be exercised in this session; generated code is
compile-checked with Retro68 only. Keep them in the ignored `.local-tools/`
folder or the folders named in the build scripts.

## Not available here

`gdb`, QEMU and any Macintosh ROM or system image. `sudo` needs a password, so
nothing can be installed with `apt` without the owner. These block the debugger
(workstream W3) and the QEMU, PowerPC and Carbon runners (W4 T2-T5).

## Checks

- `dotnet test tests/ClassicMacIde.Core.Tests -c Release` runs the unit tests and,
  when the Retro68 toolchain is present, compiles every shipped sample and
  template (about a minute). Without the toolchain those tests are skipped.
- `ClassicMacStudio.exe --smoke-test [project.cmideproj]` starts every window
  off-screen and runs the built-in self-checks.
