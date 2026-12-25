<#
  Builds the RetroLink agents.
    powershell -File platforms/retrolink/build.ps1 -Target c64|dos|host [-Output <folder>]
  c64 needs cc65 (CC65_HOME), dos needs Open Watcom (WATCOM, default C:\WATCOM), host needs gcc on PATH.
#>
param(
    [Parameter(Mandatory)][ValidateSet('c64', 'dos', 'host')][string]$Target,
    [string]$Output = (Join-Path $PSScriptRoot 'build')
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Output | Out-Null
$Output = (Resolve-Path $Output).Path
$core = Join-Path $PSScriptRoot 'src\retrolink.c'
$include = Join-Path $PSScriptRoot 'include'
# Compilers write object files next to the current directory: build in the output folder.
Push-Location $Output
try {
    switch ($Target) {
        'c64' {
            if (-not $env:CC65_HOME) { throw 'Set CC65_HOME to the cc65 folder.' }
            # cc65 puts objects next to their sources, so compile copies.
            Copy-Item $core, (Join-Path $PSScriptRoot 'c64\rl_c64.c'), (Join-Path $PSScriptRoot 'c64\rl_c64_asm.s'), (Join-Path $include 'retrolink.h') $Output -Force
            & (Join-Path $env:CC65_HOME 'bin\cl65.exe') -t c64 -O -I . -DRL_MAX_PAYLOAD=256 -o rlagent.prg -m rlagent.map rl_c64.c retrolink.c rl_c64_asm.s
        }
        'dos' {
            $watcom = if ($env:WATCOM) { $env:WATCOM } else { 'C:\WATCOM' }
            $env:WATCOM = $watcom
            $env:PATH = "$watcom\binnt64;$watcom\binnt;$env:PATH"
            $env:INCLUDE = "$watcom\h"
            & (Join-Path $watcom 'binnt64\wcl.exe') -zq -bt=dos -ms -0 -os -w4 "-i=$include" (Join-Path $PSScriptRoot 'dos\rl_dos.c') $core '-fe=RLAGENT.EXE'
        }
        'host' {
            & gcc -std=c99 -Wall -Wextra -O1 "-I$include" -o host_agent.exe (Join-Path $PSScriptRoot 'host\host_agent.c') $core
        }
    }
    if ($LASTEXITCODE -ne 0) { throw "The $Target agent did not build." }
}
finally { Pop-Location }
