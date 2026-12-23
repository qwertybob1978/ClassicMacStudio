function Get-InstallerTree {
    param([string]$Path)

    $item = Get-Item -LiteralPath $Path -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Prohibited installer payload path (reparse point): $($item.FullName)"
    }

    $item
    if ($item.PSIsContainer) {
        foreach ($child in Get-ChildItem -LiteralPath $Path -Force) {
            Get-InstallerTree $child.FullName
        }
    }
}

function Get-InstallerAllowedPaths {
    param([string]$Stage, [switch]$SelfContained)

    # First-party publish outputs, direct NuGet dependencies and staged documentation.
    $fixedPaths = @(
        'ClassicStudio.exe', 'ClassicStudio.dll', 'ClassicStudio.deps.json', 'ClassicStudio.runtimeconfig.json'
        'ClassicStudio.Mcp.exe', 'ClassicStudio.Mcp.dll', 'ClassicStudio.Mcp.deps.json', 'ClassicStudio.Mcp.runtimeconfig.json'
        'ClassicMacIde.Core.dll', 'ICSharpCode.AvalonEdit.dll', 'AvalonDock.dll', 'AvalonDock.Themes.VS2013.dll', 'System.IO.Ports.dll'
        'LICENSE', 'THIRD-PARTY-NOTICES.md', 'LICENSES\Apache-2.0.txt', 'LICENSES\PictogrammersFreeLicense.txt'
        'docs\installing-tools.md'
        # Help viewer (Markdown renderer and the WebView2 wrapper; the WebView2 runtime itself is not shipped).
        'Markdig.dll', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.Wpf.dll', 'Microsoft.Web.WebView2.WinForms.dll'
        'WebView2Loader.dll', 'runtimes\win-x64\native\WebView2Loader.dll'
        # The tool installer script and its WSL helpers (they download nothing by themselves and bundle no tool).
        'Tools\install-tools.ps1', 'Tools\wsl\build-retro68.sh', 'Tools\wsl\build-amiga-gcc.sh'
    )
    $fixedPaths

    # New-project wizard previews: screenshots of our own output only.
    $previews = Join-Path $Stage 'Previews'
    if (Test-Path -LiteralPath $previews -PathType Container) {
        foreach ($file in Get-ChildItem -LiteralPath $previews -File -Recurse -Force -Filter '*.png') {
            $file.FullName.Substring($Stage.Length + 1)
        }
    }

    # The SDK adds native and managed files for the exact runtime packs used in a self-contained publish.
    # Windows Desktop satellite assemblies are published but are not listed in the deps file.
    $satelliteAssemblies = @('AvalonDock.dll')
    if ($SelfContained) {
        $deps = Get-Content -LiteralPath (Join-Path $Stage 'ClassicStudio.deps.json') -Raw | ConvertFrom-Json
        $target = $deps.targets.PSObject.Properties[$deps.runtimeTarget.name].Value
        $packs = @($target.PSObject.Properties | Where-Object {
            $_.Name -match '^runtimepack\.Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64/10\.'
        })
        if ($packs.Count -ne 2) {
            throw 'The self-contained publish must include both .NET 10 win-x64 runtime packs.'
        }

        foreach ($pack in $packs) {
            foreach ($group in 'native', 'runtime') {
                foreach ($asset in $pack.Value.$group.PSObject.Properties) {
                    if ($asset.Name -match '^[\w.-]+\.dll$' -or $asset.Name -eq 'createdump.exe') {
                        $asset.Name
                    }
                }
            }
            if ($pack.Name -like 'runtimepack.Microsoft.WindowsDesktop.*') {
                $satelliteAssemblies += $pack.Value.runtime.PSObject.Properties.Name
            }
        }
    }

    foreach ($directory in Get-ChildItem -LiteralPath $Stage -Directory -Force) {
        if ($directory.Name -match '^[a-z]{2,3}(-[a-z0-9]{2,8}){0,2}$') {
            foreach ($assembly in $satelliteAssemblies) {
                Join-Path $directory.Name ([IO.Path]::ChangeExtension($assembly, '.resources.dll'))
            }
        }
    }
}

function Assert-InstallerPayload {
    param([string]$Stage, [switch]$SelfContained, [string[]]$AllowedPaths)

    $root = (Get-Item -LiteralPath $Stage -Force).FullName.TrimEnd('\')
    $entries = @(Get-InstallerTree $root | Select-Object -Skip 1)
    foreach ($entry in $entries) {
        # Check directory names too, including empty and hidden directories.
        if ($entry.Name -match '^(\.|images$|hcm-scrape$|roms?$|amiga[ _-]*files|cc65|retro68|open[ _-]*watcom|watcom|pcem|winuae|dosbox|vice$|x64sc\.|x128\.|applewin|applecommander|z88dk|mini[ _-]*vmac|basilisk)' -or
            $entry.Name -match '(kickstart|workbench|cloanto|system[ _-]*folder|amiga[ _-]*forever)' -or
            $entry.Extension -in '.rom', '.adf', '.dsk', '.hfv', '.img', '.d64', '.d71', '.d81', '.po', '.2mg',
                                 '.hdf', '.hdv', '.woz', '.iso', '.dmg', '.vhd', '.vhdx', '.bin', '.pdb', '.dbg') {
            throw "Prohibited installer payload path: $($entry.FullName.Substring($root.Length + 1))"
        }
    }

    if (-not $PSBoundParameters.ContainsKey('AllowedPaths')) {
        $AllowedPaths = @(Get-InstallerAllowedPaths $root -SelfContained:$SelfContained)
        if (-not (Test-Path -LiteralPath (Join-Path $root 'ClassicStudio.exe') -PathType Leaf)) {
            throw 'ClassicStudio.exe is missing from the installer payload.'
        }
    }

    $allowed = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($path in $AllowedPaths) {
        while ($path) {
            [void]$allowed.Add($path)
            $path = [IO.Path]::GetDirectoryName($path)
        }
    }

    foreach ($entry in $entries) {
        $relative = $entry.FullName.Substring($root.Length + 1)
        if (-not $allowed.Contains($relative)) {
            throw "Installer payload path is not on the allow-list: $relative"
        }
        if (-not $entry.PSIsContainer) {
            $relative
        }
    }
}
