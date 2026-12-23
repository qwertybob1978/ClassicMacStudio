# Development and validation

The Windows host uses the .NET 10 SDK. From the repository root, build the IDE and run the
Core tests with PowerShell.

```powershell
dotnet build src\ClassicMacIde.App\ClassicMacIde.App.csproj
dotnet test tests\ClassicMacIde.Core.Tests\ClassicMacIde.Core.Tests.csproj
```

For documentation changes, run the focused link and help checks.

```powershell
dotnet test tests\ClassicMacIde.Core.Tests --filter "FullyQualifiedName~DocumentationLinkTests|FullyQualifiedName~HelpIndexTests"
```

## Broader validation

Install Deno for `deno task test:all`. This task can run compiler and guest checks when local
prerequisites are present. `deno task check` checks the TypeScript harness and `deno task test`
runs its tests. The Windows prerequisite probe, `scripts/windows/verify-toolchain.ps1`, checks
the tools used by the original Macintosh feasibility harness and writes
`feasibility/evidence/latest-toolchain-report.json`. Use the platform guides for the other toolchains.

## Target validation

| Platform | Toolchain and run target |
|---|---|
| [Macintosh](platforms/macintosh.md) | Retro68, Mini vMac or Basilisk II for 68k, PowerPC candidate |
| [MS-DOS / PC](platforms/dos-pc.md) | Open Watcom, DOSBox-X or PCem, FreeRTOS/LVGL forms |
| [Amiga](platforms/amiga.md) | amiga-gcc, WinUAE |
| [Commodore 64 / 128](platforms/commodore-64.md) | cc65, VICE |
| [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) | cc65, VICE or Ultimate hardware |
| [Apple II](platforms/apple-ii.md) | cc65, AppleCommander, AppleWin |
| [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) | Z88DK, VICE in C128 Z80 mode |

A host test can establish game logic or file-format behaviour. Cross-compilation verifies the
build, and an observed run is needed to validate guest rendering, timing and device I/O.
Use the [compatibility matrix](compatibility-matrix.md#evidence-required-per-profile) when
recording a result. The [developer manual](developerManual.md) describes the extension points.
