#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\InstallerPayload.ps1"

$stage = Join-Path ([IO.Path]::GetTempPath()) "ClassicStudio-payload-$([guid]::NewGuid().ToString('N'))"
try {
    [void][IO.Directory]::CreateDirectory($stage)
    [IO.File]::WriteAllText((Join-Path $stage 'ClassicStudio.exe'), 'test')
    $allowed = @(Assert-InstallerPayload $stage)
    if ($allowed.Count -ne 1 -or $allowed[0] -ne 'ClassicStudio.exe') {
        throw 'Expected the harmless payload to pass.'
    }

    $prohibited = @(
        'legacy.ROM', 'disk.adf', 'disk.dsk', 'disk.hfv', 'disk.img', 'disk.d64', 'disk.d71',
        'disk.d81', 'disk.po', 'disk.2mg', 'nested\images\readme.txt',
        '.local-tools\cc65\cl65.exe', 'nested\Amiga Files\readme.txt', 'pcem\pcem.exe',
        'Kickstart 3.1', 'Workbench.txt', 'Cloanto.txt', 'System Folder\Finder',
        '.hcm-scrape\data.json', 'nested\hcm-scrape\data.json', 'debug.pdb'
    )
    foreach ($relative in $prohibited + @('unreviewed.dll', 'profile-config.local.json')) {
        $path = Join-Path $stage $relative
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        [IO.File]::WriteAllText($path, 'test')

        $paths = @('ClassicStudio.exe')
        $expected = 'allow-list'
        if ($relative -in $prohibited) {
            # A deny-list hit must fail even when the file is on the allow-list.
            $paths += $relative
            $expected = 'Prohibited installer payload path'
        }
        try {
            $null = Assert-InstallerPayload $stage -AllowedPaths $paths
            throw "Expected the payload check to reject '$relative'."
        }
        catch {
            if ($_.Exception.Message -notlike "*$expected*") {
                throw
            }
        }

        # Delete only the fixture and its now-empty parents.
        [IO.File]::Delete($path)
        $parent = [IO.Path]::GetDirectoryName($path)
        while ($parent -ne $stage) {
            [IO.Directory]::Delete($parent)
            $parent = [IO.Path]::GetDirectoryName($parent)
        }
    }

    $empty = Join-Path $stage 'images'
    [void][IO.Directory]::CreateDirectory($empty)
    try {
        $null = Assert-InstallerPayload $stage
        throw 'Expected the payload check to reject the empty images directory.'
    }
    catch {
        if ($_.Exception.Message -notlike 'Prohibited installer payload path: images') {
            throw
        }
    }

    Write-Host 'Installer payload tests passed.'
}
finally {
    if (Test-Path -LiteralPath $stage) {
        [IO.Directory]::Delete($stage, $true)
    }
}
