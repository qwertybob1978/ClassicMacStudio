#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [string]$Version,
    [ValidateNotNullOrEmpty()]
    [string]$OutputDir = 'dist',
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\installer\InstallerPayload.ps1"

function Find-InnoSetupCompiler {
    $candidates = @()
    if ($env:INNOSETUP_HOME) {
        $candidates += Join-Path $env:INNOSETUP_HOME 'ISCC.exe'
    }
    # Default when no path is set: the standard 32-bit Program Files installation.
    $candidates += 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
    $candidates += (Get-Command ISCC.exe -CommandType Application -All -ErrorAction SilentlyContinue).Source
    foreach ($directory in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:LOCALAPPDATA)) {
        if ($directory) {
            $candidates += Join-Path $directory 'Inno Setup 6\ISCC.exe'
        }
    }
    if ($env:LOCALAPPDATA) {
        $candidates += Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
    }

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate -PathType Leaf)) {
            $compiler = Get-Item -LiteralPath $candidate
            $major = $compiler.VersionInfo.FileMajorPart
            $minor = $compiler.VersionInfo.FileMinorPart
            if ($major -eq 0) {
                # Newer ISCC.exe builds carry no version resource: the uninstaller in the same folder does.
                $uninstaller = Join-Path $compiler.DirectoryName 'unins000.exe'
                if (Test-Path -LiteralPath $uninstaller -PathType Leaf) {
                    $parts = (Get-Item -LiteralPath $uninstaller).VersionInfo.ProductVersion -split '\.'
                    if ($parts.Count -ge 2) { $major = [int]$parts[0]; $minor = [int]$parts[1] }
                }
            }
            if ($major -eq 6 -and $minor -ge 3) {
                return $compiler.FullName
            }
        }
    }
    throw 'Inno Setup 6.3 or later in the 6.x series is required. Install Inno Setup 6 from https://jrsoftware.org/inno-setup/downloads#innosetup6 and add its directory to PATH or set INNOSETUP_HOME to the directory containing ISCC.exe.'
}

$project = Join-Path $PSScriptRoot 'src\ClassicMacIde.App\ClassicMacIde.App.csproj'
$work = Join-Path $PSScriptRoot 'build\installer'
$stage = Join-Path $work 'stage'
$compiled = Join-Path $work 'compiled'
if (-not $PSBoundParameters.ContainsKey('OutputDir')) {
    $OutputDir = Join-Path $PSScriptRoot 'dist'
}
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
$lock = $null

Push-Location -LiteralPath $PSScriptRoot
try {
    $dotnet = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue
    if ($dotnet) {
        $sdk = & $dotnet.Source --version
    }
    if (-not $dotnet -or $LASTEXITCODE -ne 0 -or $sdk -notmatch '^10\.\d+\.\d+') {
        throw 'Install the .NET 10 SDK for Windows from https://dotnet.microsoft.com/download/dotnet/10.0 and make sure dotnet.exe on PATH selects a 10.x SDK in this repository.'
    }
    $iscc = Find-InnoSetupCompiler
    Write-Host "Using .NET SDK $sdk and $iscc"

    if (-not $PSBoundParameters.ContainsKey('Version')) {
        $Version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version
    }
    if ($Version -notmatch '^(0|[1-9][0-9]{0,4})(\.(0|[1-9][0-9]{0,4})){1,3}$' -or
        ($Version.Split('.') | Where-Object { [int]$_ -gt 65534 })) {
        throw 'Version must have two to four numeric components from 0 to 65534, for example 0.1.0.'
    }
    if ($output.TrimEnd('\') -eq $work -or $output.StartsWith("$work\", [StringComparison]::OrdinalIgnoreCase)) {
        throw 'OutputDir must be outside build\installer.'
    }

    foreach ($directory in @((Join-Path $PSScriptRoot 'build'), $work)) {
        $item = [IO.Directory]::CreateDirectory($directory)
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Installer work directory cannot be a reparse point: $directory"
        }
    }
    $lock = [IO.File]::Open((Join-Path $work 'build.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
    foreach ($directory in @($stage, $compiled)) {
        if (Test-Path -LiteralPath $directory) {
            # These are fixed children of the checked work directory. Check for links before deleting.
            $null = Get-InstallerTree $directory
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
        [void][IO.Directory]::CreateDirectory($directory)
    }

    $includeRuntime = $SelfContained.IsPresent.ToString().ToLowerInvariant()
    & $dotnet.Source publish $project -c $Configuration -r win-x64 --self-contained $includeRuntime --output $stage `
        '-p:Deterministic=true' '-p:ContinuousIntegrationBuild=true' '-p:DebugType=none' '-p:DebugSymbols=false' `
        '-p:CopyOutputSymbolsToPublishDirectory=false' "-p:Version=$Version"
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed (exit code $LASTEXITCODE)."
    }

    $null = Get-InstallerTree $stage
    foreach ($relative in @('LICENSE', 'THIRD-PARTY-NOTICES.md', 'LICENSES\Apache-2.0.txt',
                           'LICENSES\PictogrammersFreeLicense.txt', 'docs\installing-tools.md')) {
        $destination = Join-Path $stage $relative
        # A publish item may not replace one of the files or directories reserved for documentation.
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.File]::Copy((Join-Path $PSScriptRoot $relative), $destination)
    }

    [string[]]$payload = @(Assert-InstallerPayload $stage -SelfContained:$SelfContained)
    [Array]::Sort($payload, [StringComparer]::Ordinal)
    $entries = foreach ($relative in $payload) {
        $destination = '{app}'
        $parent = [IO.Path]::GetDirectoryName($relative)
        if ($parent) {
            $destination += "\$parent"
        }
        'Source: "stage\{0}"; DestDir: "{1}"; Flags: ignoreversion touch' -f $relative, $destination
    }
    [IO.File]::WriteAllLines((Join-Path $work 'Payload.iss'), [string[]]$entries)
    [IO.File]::Copy((Join-Path $stage 'LICENSE'), (Join-Path $work 'License.txt'), $true)

    $baseName = "ClassicStudio-$Version-win-x64"
    if ($SelfContained) {
        $baseName += '-self-contained'
    }
    $baseName += '-setup'
    & $iscc "/DAppVersion=$Version" "/F$baseName" (Join-Path $PSScriptRoot 'installer\ClassicStudio.iss')
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC failed (exit code $LASTEXITCODE)."
    }

    $fileName = "$baseName.exe"
    $setup = Get-Item -LiteralPath (Join-Path $compiled $fileName)
    $hash = (Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    [void][IO.Directory]::CreateDirectory($output)
    $setupPath = Join-Path $output $fileName
    [IO.File]::Copy($setup.FullName, $setupPath, $true)
    [IO.File]::WriteAllText("$setupPath.sha256", "$hash  $fileName`n", [Text.Encoding]::ASCII)
    Write-Host "$setupPath ($($setup.Length) bytes)"
    Write-Host "SHA-256 $hash"
}
finally {
    if ($lock) {
        $lock.Dispose()
    }
    Pop-Location
}
