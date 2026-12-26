@echo off
rem Builds one program of course 3 with the FreeRTOS kernel:  build.bat program.c [output folder]
setlocal
if "%~1"=="" (
    echo Usage: build.bat program.c [output folder]
    exit /b 2
)
if not defined WATCOM set "WATCOM=C:\WATCOM"
set "HERE=%~dp0"
if not defined FREERTOS_KERNEL set "FREERTOS_KERNEL=%HERE%..\..\..\..\.local-tools\FreeRTOS-LTS\FreeRTOS\FreeRTOS-Kernel"
set "K=%FREERTOS_KERNEL%"
if not exist "%K%\tasks.c" (
    echo FreeRTOS kernel not found. Set FREERTOS_KERNEL to the folder that holds tasks.c.
    exit /b 2
)
set "SOURCE=%~f1"
set "NAME=%~n1"
set "OUT=%~f2"
if "%~2"=="" set "OUT=%CD%"
if not exist "%OUT%" mkdir "%OUT%"
call "%WATCOM%\owsetenv.bat" >nul
pushd "%OUT%"
wcl -q -za99 -bt=dos -0 -ml -os -s -fi="%HERE%FreeRTOSConfig.h" -i="%HERE%." -i="%K%\include" -i="%HERE%..\..\..\..\platforms\dos\runtime" -i="%K%\portable\oWatcom\16BitDOS\PC" ^
    -i="%K%\portable\oWatcom\16BitDOS\common" -k4096 -fe="%NAME%.exe" ^
    "%SOURCE%" "%HERE%hooks.c" "%K%\tasks.c" "%K%\list.c" "%K%\queue.c" "%K%\timers.c" ^
    "%K%\portable\MemMang\heap_4.c" "%K%\portable\oWatcom\16BitDOS\PC\port.c" ^
    "%K%\portable\oWatcom\16BitDOS\common\portcomn.c"
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%
