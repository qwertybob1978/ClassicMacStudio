param(
    [Parameter(Mandatory = $true)]
    [string] $ProjectDirectory,
    [string] $AgentPort,
    [string] $LinkPort,
    [switch] $SmokeTest,
    # Build only: the caller starts another emulator (PCem).
    [switch] $NoLaunch
)

$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path -LiteralPath $ProjectDirectory).Path
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$buildScript = Join-Path $PSScriptRoot 'build.bat'
# DOSBox-X: DOSBOX_X env var, else a local copy under .local-tools, else the PATH.
$dosbox = $env:DOSBOX_X
if (-not $dosbox) {
    $local = Join-Path $repositoryRoot '.local-tools\dosbox-x\dosbox-x.exe'
    if (Test-Path -LiteralPath $local) { $dosbox = $local }
    else { $dosbox = (Get-Command dosbox-x.exe -ErrorAction SilentlyContinue).Source }
}
$outputDirectory = Join-Path $projectPath 'build'
# The DOS tracker (sound project) builds TRACKER.EXE and runs on a faster machine with a sound card.
$isTracker = Test-Path -LiteralPath (Join-Path $projectPath 'src\dosplayer.c') -PathType Leaf
$isRidge = Test-Path -LiteralPath (Join-Path $projectPath 'src\ridge_engine.h') -PathType Leaf
$programName = if ($isTracker) { 'TRACKER.EXE' } elseif ($isRidge) { 'RIDGE.EXE' } else { 'FRTOSGUI.EXE' }
$executable = Join-Path $outputDirectory $programName

if ($AgentPort -and $AgentPort -notmatch '^COM[1-9][0-9]*$') {
    throw "AgentPort must be a Windows COM port name such as COM2, not '$AgentPort'."
}

$linkPortFile = Join-Path $projectPath 'link-port.txt'
if (-not $LinkPort -and (Test-Path -LiteralPath $linkPortFile -PathType Leaf)) {
    $LinkPort = (Get-Content -LiteralPath $linkPortFile -Raw).Trim()
}
if ($LinkPort -and $LinkPort -notmatch '^COM[1-9][0-9]*$') {
    throw "LinkPort must be a Windows COM port name such as COM5, not '$LinkPort'."
}
if ($AgentPort -and $LinkPort -and $AgentPort -eq $LinkPort) {
    throw 'AgentPort and LinkPort must use separate Windows COM ports.'
}

# Windows PowerShell 5.1 turns compiler warnings on stderr into terminating errors; keep going.
$ErrorActionPreference = 'Continue'
if ($SmokeTest) {
    & $env:ComSpec /d /c "`"$buildScript`" `"$projectPath`" SMOKE"
}
else {
    & $env:ComSpec /d /c "`"$buildScript`" `"$projectPath`""
}
$ErrorActionPreference = 'Stop'
if ($LASTEXITCODE -ne 0) {
    throw "Open Watcom build failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "The build did not produce '$executable'."
}
if ($NoLaunch -and -not $SmokeTest) {
    Write-Output "Built '$executable'."
    return
}
if (-not $dosbox -or -not (Test-Path -LiteralPath $dosbox -PathType Leaf)) {
    if ($SmokeTest) { throw "DOSBox-X was not found at '$dosbox'." }
    Write-Output "Built '$executable'. Configure DOSBox-X to launch it from ClassicStudio."
    return
}

if ($isTracker) {
    # ClassicStudio writes the song's sound card here when it generates the sources.
    $soundPath = Join-Path $outputDirectory 'tracker-sound.conf'
    $sound = if (Test-Path -LiteralPath $soundPath) { Get-Content -LiteralPath $soundPath } else { @() }
    $trackerConfig = Join-Path $outputDirectory 'dosbox-tracker.conf'
    # A Hercules profile shows the tracker's own 720 x 348 screen.
    $machine = if ($env:FREERTOSX86_DISPLAY -in 'cga640', 'cga320') { 'cga' } elseif ($env:FREERTOSX86_DISPLAY -eq 'vga') { 'svga_s3' } else { 'hercules' }
    @('[sdl]', 'fullscreen = false', '', '[dosbox]', "machine = $machine", 'memsize = 4', 'startbanner = false', '',
      '[cpu]', 'cycles = 20000', '') + $sound +
    @('[autoexec]', 'mount c .', 'c:', 'cd BUILD', 'TRACKER.EXE', 'exit') |
        Set-Content -LiteralPath $trackerConfig -Encoding ASCII
    Push-Location -LiteralPath $projectPath
    try {
        Write-Output 'Starting DOSBox-X with the tracker. Press ESC in the guest to exit.'
        & $dosbox -nopromptfolder -conf $trackerConfig -fastlaunch -exit
    }
    finally {
        Pop-Location
    }
    return
}

if ($isRidge) {
    $machine = if ($env:FREERTOSX86_DISPLAY -eq 'hercules') { 'hercules' } elseif ($env:FREERTOSX86_DISPLAY -eq 'cga640') { 'cga' } else { 'svga_s3' }
    $ridgeConfig = Join-Path $outputDirectory 'dosbox-ridge.conf'
    @('[sdl]', 'fullscreen = false', '', '[dosbox]', "machine = $machine", 'memsize = 4', 'startbanner = false', '',
      '[cpu]', 'cycles = 20000', '', '[autoexec]', 'mount c .', 'c:', 'cd BUILD', 'RIDGE.EXE', 'exit') |
        Set-Content -LiteralPath $ridgeConfig -Encoding ASCII
    Push-Location -LiteralPath $projectPath
    try { & $dosbox -nopromptfolder -conf $ridgeConfig -fastlaunch -exit }
    finally { Pop-Location }
    return
}

$agentConfigPath = Join-Path $outputDirectory 'DOSAGENT.CFG'
if (-not (Test-Path -LiteralPath $agentConfigPath -PathType Leaf)) {
    @(
        'BASE=0x3F8',
        'IRQ=4'
    ) | Set-Content -LiteralPath $agentConfigPath -Encoding ASCII
}

$configPath = Join-Path $outputDirectory 'dosbox-hercules.conf'
$serialDevice = if ($AgentPort) {
    "directserial realport:$AgentPort rxdelay:1000"
}
else {
    'dummy'
}
$linkSerialDevice = if ($LinkPort) {
    "directserial realport:$LinkPort rxdelay:1000"
}
else {
    'dummy'
}
# The CPU the program was compiled for (see build.bat): a Hercules build is V20 code unless the project says otherwise.
$cpu = if ($env:FREERTOSX86_DISPLAY -in 'cga640', 'cga320', 'vga') { '8086' } else { 'v20' }
$compilerFile = Join-Path $projectPath 'dos-compiler.cfg'
if (Test-Path -LiteralPath $compilerFile) {
    $line = Get-Content -LiteralPath $compilerFile | Where-Object { $_ -match '^cpu=' } | Select-Object -Last 1
    if ($line) { $cpu = $line.Substring(4).Trim() }
}
$cputype = switch ($cpu) { 'v20' { '80186' } '286' { '286' } default { '8086' } }
$dosboxMachine = switch ($env:FREERTOSX86_DISPLAY) { 'cga640' { 'cga' } 'cga320' { 'cga' } 'vga' { 'vgaonly' } default { 'hercules' } }
$configuration = @(
    '[sdl]',
    'fullscreen = false',
    '',
    '[dosbox]',
    "machine = $dosboxMachine",
    'memsize = 1',
    'memsizekb = 640',
    'working directory option = noprompt',
    'startbanner = false',
    '',
    '[cpu]',
    'core = normal',
    "cputype = $cputype",
    'cycles = 3000',
    '',
    '[dos]',
    'xms = false',
    'ems = false',
    'umb = false',
    '',
    '[serial]',
    "serial1 = $serialDevice",
    "serial2 = $linkSerialDevice",
    '',
    '[autoexec]',
    'mount c .',
    'c:',
    'cd BUILD',
    'FRTOSGUI.EXE',
    'exit'
)
Set-Content -LiteralPath $configPath -Value $configuration -Encoding ASCII

Push-Location -LiteralPath $projectPath
try {
    if ($SmokeTest) {
        $resultPath = Join-Path $outputDirectory 'RESULT.TXT'
        if (Test-Path -LiteralPath $resultPath) {
            Remove-Item -LiteralPath $resultPath
        }
        Write-Output 'Running the 8088 / Hercules DOSBox-X smoke test.'
        & $dosbox -nopromptfolder -conf $configPath -fastlaunch -silent -exit -time-limit 60
    }
    else {
        Write-Output 'Starting DOSBox-X in 8088 / Hercules mode. Press ESC in the guest to exit.'
        & $dosbox -nopromptfolder -conf $configPath -fastlaunch -exit
    }
}
finally {
    Pop-Location
}
if ($LASTEXITCODE -ne 0) {
    throw "DOSBox-X exited with code $LASTEXITCODE."
}
if ($SmokeTest) {
    $resultPath = Join-Path $outputDirectory 'RESULT.TXT'
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    $passed = $false
    do {
        if (Test-Path -LiteralPath $resultPath) {
            $statusPassed = Select-String -LiteralPath $resultPath -Pattern '^status=PASS$' -Quiet
            $pagesMatch = Select-String -LiteralPath $resultPath -Pattern '^hgc_pages_match=1$' -Quiet
            $passed = $statusPassed -and $pagesMatch
        }
        if ($passed) {
            break
        }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $deadline)

    if (-not $passed) {
        $details = if (Test-Path -LiteralPath $resultPath) {
            (Get-Content -LiteralPath $resultPath) -join ', '
        }
        else {
            'DOSBox-X did not create RESULT.TXT.'
        }
        throw "The FreeRTOS GUI smoke test did not report status=PASS ($details)."
    }
    Write-Output 'FreeRTOS task startup, generated form drawing, and Hercules page synchronization passed.'
}
