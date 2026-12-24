@echo off
setlocal

if "%~1"=="" (
    echo Usage: build.bat ^<project directory^>
    exit /b 2
)

for %%I in ("%~1") do set "PROJECT=%%~fI"
set "REPOSITORY_ROOT=%~dp0..\..\.."
for %%I in ("%REPOSITORY_ROOT%") do set "REPOSITORY_ROOT=%%~fI"
set "KERNEL=%FREERTOS_KERNEL%"
if not defined KERNEL set "KERNEL=%REPOSITORY_ROOT%\.local-tools\FreeRTOS-LTS\FreeRTOS\FreeRTOS-Kernel"
set "LVGL=%~dp0third_party\lvgl-v8.3"
set "OUTPUT=%PROJECT%\build"
set "SMOKE_DEFINE="
if /I "%~2"=="SMOKE" set "SMOKE_DEFINE=-dFREERTOSX86_SMOKE=1"
set "SOURCE_DIR=%PROJECT%\generated"
if not exist "%SOURCE_DIR%\." if exist "%PROJECT%\src\." set "SOURCE_DIR=%PROJECT%\src"
if exist "%PROJECT%\src\retro_game.h" set "SOURCE_DIR=%PROJECT%\src"
if exist "%PROJECT%\src\retro_gfx.h" set "SOURCE_DIR=%PROJECT%\src"
set "USER_APP_DEFINE="
set "USER_LIST="
if exist "%PROJECT%\user_sources.txt" set "USER_LIST=%PROJECT%\user_sources.txt"
if not defined USER_LIST if exist "%SOURCE_DIR%\user_sources.txt" set "USER_LIST=%SOURCE_DIR%\user_sources.txt"
if defined USER_LIST set "USER_APP_DEFINE=-dFREERTOSX86_USER_APP=1"

if not defined WATCOM set "WATCOM=C:\WATCOM"
if not exist "%WATCOM%\binnt64\wcl.exe" (
    echo Open Watcom 16-bit compiler not found at "%WATCOM%\binnt64\wcl.exe".
    exit /b 2
)
rem Processor and math coprocessor of this project (Run menu in the IDE): dos-compiler.cfg, lines cpu= and fpu=.
set "DOS_CPU=8086"
set "DOS_FPU=auto"
rem A Hercules build is standard for a NEC V20 with an 8087. Ridgefall (386) and the VGA spreadsheet are not Hercules builds.
set "HERCULES=1"
for %%D in (cga640 cga320 vga) do if /I "%FREERTOSX86_DISPLAY%"=="%%D" set "HERCULES="
if exist "%SOURCE_DIR%\ridge_engine.h" set "HERCULES="
if exist "%SOURCE_DIR%\ss_dos.c" set "HERCULES="
if defined HERCULES set "DOS_CPU=v20"
if defined HERCULES set "DOS_FPU=8087"
if exist "%PROJECT%\dos-compiler.cfg" for /f "usebackq tokens=1,2 delims==" %%A in ("%PROJECT%\dos-compiler.cfg") do (
    if /i "%%A"=="cpu" set "DOS_CPU=%%B"
    if /i "%%A"=="fpu" set "DOS_FPU=%%B"
)
rem The NEC V20 runs 80186 code; its own instructions come from v20\nec_v20.h.
set "CPU_ARGS=-0"
if /i "%DOS_CPU%"=="v20" set "CPU_ARGS=-1 -dRETRO_CPU_V20=1 -i="%~dp0v20""
if /i "%DOS_CPU%"=="286" set "CPU_ARGS=-2"
set "FPU_ARGS="
if /i "%DOS_FPU%"=="none" set "FPU_ARGS=-fpc"
if /i "%DOS_FPU%"=="8087" set "FPU_ARGS=-fpi87"
if /i "%DOS_FPU%"=="287" set "FPU_ARGS=-fpi87 -fp2"
if /i "%DOS_FPU%"=="387" set "FPU_ARGS=-fpi87 -fp3"
rem Opt-in "Extended PC" package (PicoMEM and EMS): the sources in the project's extended folder are linked in.
set "XPC_ARGS="
set "XPC_OBJECTS="
if exist "%PROJECT%\extended\xpc.h" set "XPC_ARGS=-dXPC_ENABLED -i="%PROJECT%\extended""
if exist "%SOURCE_DIR%\dosplayer.c" goto :BuildTracker
if exist "%SOURCE_DIR%\ridge_engine.h" goto :BuildRidge
set "GFX_SOURCE="
for %%F in ("%SOURCE_DIR%\retro_gfx_*.c") do set "GFX_SOURCE=%%~fF"
if exist "%SOURCE_DIR%\ss_dos.c" goto :BuildSheet
if defined GFX_SOURCE goto :BuildRetroGraphics
if exist "%SOURCE_DIR%\retro_game_dos.c" goto :BuildRetroGame
if exist "%SOURCE_DIR%\wp_dos_text.c" goto :BuildTextProgram
if not exist "%KERNEL%\tasks.c" (
    echo FreeRTOS kernel not found at "%KERNEL%".
    echo Clone FreeRTOS-LTS tag 202604-LTS into .local-tools\FreeRTOS-LTS or set FREERTOS_KERNEL.
    exit /b 2
)
if not exist "%LVGL%\lvgl.h" (
    echo Bundled LVGL v8.3 source is missing from "%LVGL%".
    exit /b 2
)
if not exist "%SOURCE_DIR%\gui_task.c" (
    echo Generate and save the project before building.
    exit /b 2
)
if not exist "%SOURCE_DIR%\user_events.c" (
    echo The generated user_events.c file is missing.
    exit /b 2
)
if not exist "%SOURCE_DIR%\lvgl_widget_config.h" (
    echo Generate and save the project to create its LVGL widget configuration.
    exit /b 2
)
if not exist "%SOURCE_DIR%\lvgl_widget_sources.txt" (
    echo Generate and save the project to create its LVGL source manifest.
    exit /b 2
)
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2

call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2

pushd "%OUTPUT%"
copy /y "%SOURCE_DIR%\gui_task.c" "%OUTPUT%\gui_task.c" >nul
if errorlevel 1 (
    popd
    exit /b 2
)
copy /y "%SOURCE_DIR%\gui_task.h" "%OUTPUT%\gui_task.h" >nul
if errorlevel 1 (
    popd
    exit /b 2
)
copy /y "%SOURCE_DIR%\user_events.c" "%OUTPUT%\user_events.c" >nul
if errorlevel 1 (
    popd
    exit /b 2
)
copy /y "%SOURCE_DIR%\user_events.h" "%OUTPUT%\user_events.h" >nul
if errorlevel 1 (
    popd
    exit /b 2
)
copy /y "%SOURCE_DIR%\lvgl_widget_config.h" "%OUTPUT%\lvgl_widget_config.h" >nul
if errorlevel 1 (
    popd
    exit /b 2
)
copy /y "%SOURCE_DIR%\lvgl_widget_sources.txt" "%OUTPUT%\lvgl_widget_sources.txt" >nul
if errorlevel 1 (
    popd
    exit /b 2
)
set "DISPLAY_OBJECT=hgc.obj"
set "DISPLAY_DEFINE="
if /I "%FREERTOSX86_DISPLAY%"=="cga640" (
    set "DISPLAY_OBJECT="%~dp0cga640.c""
    set "DISPLAY_DEFINE=-dFREERTOSX86_CGA640=1"
) else (
    wasm -q -0 -fo=hgc.obj "%~dp0hgc.asm"
    if errorlevel 1 (
        popd
        exit /b 1
    )
)
if exist lvgl_objects.rsp del /q lvgl_objects.rsp
if exist lvgl_sources.rsp del /q lvgl_sources.rsp
if exist user_objects.rsp del /q user_objects.rsp
type nul > lvgl_objects.rsp
type nul > user_objects.rsp
for /R "%LVGL%\src\core" %%F in (*.c) do (
    call :CompileLvgl "%%~fF"
    if errorlevel 1 goto :BuildFailed
)
for /R "%LVGL%\src\hal" %%F in (*.c) do (
    call :CompileLvgl "%%~fF"
    if errorlevel 1 goto :BuildFailed
)
for /R "%LVGL%\src\draw" %%F in (*.c) do (
    call :CompileLvgl "%%~fF"
    if errorlevel 1 goto :BuildFailed
)
for /R "%LVGL%\src\font" %%F in (*.c) do (
    call :CompileLvgl "%%~fF"
    if errorlevel 1 goto :BuildFailed
)
for /R "%LVGL%\src\misc" %%F in (*.c) do (
    if /I not "%%~nxF"=="lv_tlsf.c" (
        call :CompileLvgl "%%~fF"
        if errorlevel 1 goto :BuildFailed
    )
)
for /f "usebackq delims=" %%F in ("lvgl_widget_sources.txt") do (
    call :CompileLvgl "%LVGL%\src\%%F"
    if errorlevel 1 goto :BuildFailed
)
call :CompileLvgl "%LVGL%\src\extra\lv_extra.c"
if errorlevel 1 goto :BuildFailed
call :ExtendedSources
if errorlevel 1 goto :BuildFailed
if defined USER_LIST (
    for /f "usebackq eol=# delims=" %%S in ("%USER_LIST%") do (
        if not exist "%PROJECT%\%%S" (
            echo Project source "%PROJECT%\%%S" was not found.
            goto :BuildFailed
        )
        call :CompileUser "%PROJECT%\%%S"
        if errorlevel 1 goto :BuildFailed
    )
)
rem Keep string literals in CODE to reduce pressure on the 8088 DGROUP.
wcl -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os -s -zc -k4096 %SMOKE_DEFINE% %USER_APP_DEFINE% %DISPLAY_DEFINE% ^
    -dLV_CONF_INCLUDE_SIMPLE -fi=%~dp0FreeRTOSConfig.h ^
    -i=%OUTPUT% -i=%~dp0lvgl -i=%~dp0 -i=%LVGL% -i=%LVGL%\src -i=%KERNEL%\include ^
    -i="%PROJECT%\include" -i="%PROJECT%\src" -i="%PROJECT%\generated" ^
    -i=%KERNEL%\portable\oWatcom\16BitDOS\PC ^
    -i=%KERNEL%\portable\oWatcom\16BitDOS\common ^
    -fe=FRTOSGUI.EXE ^
    "%~dp0main.c" "%~dp0gui.c" gui_task.c user_events.c %DISPLAY_OBJECT% ^
    "%~dp0dos_agent.c" ^
    "%KERNEL%\list.c" "%KERNEL%\queue.c" "%KERNEL%\tasks.c" ^
    "%KERNEL%\portable\oWatcom\16BitDOS\PC\port.c" ^
    "%KERNEL%\portable\oWatcom\16BitDOS\common\portcomn.c" ^
    %XPC_ARGS% %XPC_OBJECTS% @lvgl_objects.rsp @user_objects.rsp
if errorlevel 1 (
    popd
    exit /b 1
)
popd

echo Built "%OUTPUT%\FRTOSGUI.EXE" for DOS (cpu=%DOS_CPU%, fpu=%DOS_FPU%).
exit /b 0

:BuildFailed
popd
exit /b 1

:CompileLvgl
for %%I in ("%~1") do set "LVGL_OBJECT=lvgl_%%~nI.obj"
wcc -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os -s -zc %SMOKE_DEFINE% %DISPLAY_DEFINE% ^
    -dLV_CONF_INCLUDE_SIMPLE -fi=%~dp0FreeRTOSConfig.h ^
    -i=%OUTPUT% -i=%~dp0lvgl -i=%~dp0 -i=%LVGL% -i=%LVGL%\src -i=%KERNEL%\include ^
    -i=%KERNEL%\portable\oWatcom\16BitDOS\PC ^
    -i=%KERNEL%\portable\oWatcom\16BitDOS\common ^
    -fo=%LVGL_OBJECT% "%~1"
if errorlevel 1 exit /b 1
echo file %LVGL_OBJECT%>>lvgl_objects.rsp
exit /b 0

:CompileUser
for %%I in ("%~1") do set "USER_OBJECT=user_%%~nI.obj"
wcc -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os -s -zc %SMOKE_DEFINE% %USER_APP_DEFINE% %DISPLAY_DEFINE% %XPC_ARGS% ^
    -dLV_CONF_INCLUDE_SIMPLE -fi=%~dp0FreeRTOSConfig.h ^
    -i=%OUTPUT% -i=%~dp0lvgl -i=%~dp0 -i=%LVGL% -i=%LVGL%\src -i=%KERNEL%\include ^
    -i="%PROJECT%\include" -i="%PROJECT%\src" -i="%PROJECT%\generated" ^
    -i=%KERNEL%\portable\oWatcom\16BitDOS\PC ^
    -i=%KERNEL%\portable\oWatcom\16BitDOS\common ^
    -fo=%USER_OBJECT% "%~1"
if errorlevel 1 exit /b 1
echo file %USER_OBJECT%>>user_objects.rsp
exit /b 0

:BuildRidge
rem Ridgefall: a 386 game (VGA mode 13h; the display setting selects the 1-bit editions). A project's cpu= line wins.
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2
call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2
pushd "%OUTPUT%"
if errorlevel 1 exit /b 2
if /i "%DOS_CPU%"=="8086" set "CPU_ARGS=-3"
set "RIDGE_DEFINE="
if /I "%FREERTOSX86_DISPLAY%"=="hercules" set "RIDGE_DEFINE=-dGFX_HERC"
if /I "%FREERTOSX86_DISPLAY%"=="cga640" set "RIDGE_DEFINE=-dGFX_CGA2"
wcl -q -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -ox -s -k8192 %RIDGE_DEFINE% -i="%SOURCE_DIR%" -fe=RIDGE.EXE "%SOURCE_DIR%\main.c" "%SOURCE_DIR%\retro_terrain.c"
if errorlevel 1 goto :BuildFailed
popd
echo Built "%OUTPUT%\RIDGE.EXE".
exit /b 0

:BuildTracker
rem DOS tracker (sound project): the player and its sound card drivers, no kernel and no LVGL.
if /I "%~2"=="SMOKE" (
    echo Use Build and Run for the tracker. It has no LVGL smoke mailbox.
    exit /b 2
)
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2
call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2
pushd "%OUTPUT%"
if errorlevel 1 exit /b 2
rem Projects made before the song files have no dossongs.c.
set "SONG_LOADER="
if exist "%SOURCE_DIR%\dossongs.c" set SONG_LOADER="%SOURCE_DIR%\dossongs.c"
rem -s: the interrupt handlers run on the interrupted stack. 8086 code; 386 instructions only behind a CPU check.
rem The graphics screens are linked when the project has them (an older tracker project may not).
set "SCREENS="
if exist "%SOURCE_DIR%\dosherc.c" set SCREENS="%SOURCE_DIR%\dosherc.c"
if exist "%SOURCE_DIR%\dosvga.c" set SCREENS=%SCREENS% "%SOURCE_DIR%\dosvga.c"
wcl -q -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -ox -s -k8192 -i="%SOURCE_DIR%" -fe=TRACKER.EXE "%SOURCE_DIR%\main.c" "%SOURCE_DIR%\dosplayer.c" "%SOURCE_DIR%\dossynth.c" "%SOURCE_DIR%\dospcm.c" %SCREENS% "%SOURCE_DIR%\song_data.c" %SONG_LOADER%
if errorlevel 1 goto :BuildFailed
popd
echo Built "%OUTPUT%\TRACKER.EXE" for DOS (cpu=%DOS_CPU%, fpu=%DOS_FPU%).
exit /b 0

:BuildSheet
rem Spreadsheet application: native 640x480 VGA program (sheet.c engine plus ss_dos.c), no kernel and no LVGL.
if /I "%~2"=="SMOKE" (
    echo Use Build and Run for the spreadsheet. It has no LVGL smoke mailbox.
    exit /b 2
)
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2
call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2
pushd "%OUTPUT%"
if errorlevel 1 exit /b 2
call :ExtendedSources
if errorlevel 1 goto :BuildFailed
wcl -q -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os %XPC_ARGS% %XPC_OBJECTS% -i="%SOURCE_DIR%" -i="%~dp0." -fe=FRTOSGUI.EXE "%SOURCE_DIR%\sheet.c" "%SOURCE_DIR%\ss_dos.c"
if errorlevel 1 goto :BuildFailed
popd
echo Built "%OUTPUT%\FRTOSGUI.EXE" (spreadsheet, VGA 640x480).
exit /b 0

:BuildRetroGraphics
rem Graphical portable game: main.c plus the retro_gfx_<card>.c backend of the selected display, built with RETRO_GRAPHICS=1.
if /I "%~2"=="SMOKE" (
    echo Use Build and Run for the standalone game. This standalone game has no LVGL smoke mailbox.
    exit /b 2
)
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2
call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2
pushd "%OUTPUT%"
if errorlevel 1 exit /b 2
set "GFX_DEFINE=-dGFX_HERC"
if /I "%FREERTOSX86_DISPLAY%"=="cga640" set "GFX_DEFINE=-dGFX_CGA2"
if /I "%FREERTOSX86_DISPLAY%"=="cga320" set "GFX_DEFINE=-dGFX_CGA4"
if /I "%FREERTOSX86_DISPLAY%"=="vga" set "GFX_DEFINE=-dGFX_VGA"
rem Keep 8086 code generation unless the caller selects the experimental VGA copy.
set "GFX_CPU=%CPU_ARGS% %FPU_ARGS%"
set "GFX_SPEED="
if /I "%FREERTOSX86_DISPLAY%"=="vga" if "%RETRO_DOS_VGA386%"=="1" (
    set "GFX_CPU=-3 %FPU_ARGS%"
    set "GFX_SPEED=-dRETRO_ASM_DOS_VGA386=1"
)
if /I not "%FREERTOSX86_DISPLAY%"=="vga" if "%RETRO_DOS_PACKED%"=="1" set "GFX_SPEED=-dRETRO_DOS_PACKED=1"
if "%RETRO_FPS%"=="1" set "GFX_SPEED=%GFX_SPEED% -dRETRO_FPS=1"
for %%F in ("%GFX_SOURCE%") do set "GFX_NAME=%%~nxF"
call :PortableAssetSources -dRETRO_GRAPHICS=1 %GFX_DEFINE%
if errorlevel 1 goto :BuildFailed
call :ExtendedSources
if errorlevel 1 goto :BuildFailed
wcl -q -za99 -bt=dos %XPC_ARGS% %XPC_OBJECTS% %GFX_CPU% -ml -ox -oh -oi -ol+ %GFX_SPEED% -dRETRO_GFX_CELL_DIFF=1 -dRETRO_GRAPHICS=1 %GFX_DEFINE% -i="%~dp0." -i="%SOURCE_DIR%" -fe=FRTOSGUI.EXE ^
    "%SOURCE_DIR%\main.c" "%GFX_SOURCE%" %GAME_ASSETS%
if errorlevel 1 goto :BuildFailed
popd
echo Built "%OUTPUT%\FRTOSGUI.EXE" with the graphics backend %GFX_NAME% (cpu=%DOS_CPU%, fpu=%DOS_FPU%).
exit /b 0

:BuildTextProgram
rem Text-mode applications (word processor): one program plus its portable core, no display driver, no LVGL.
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2
call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2
pushd "%OUTPUT%"
if errorlevel 1 exit /b 2
call :ExtendedSources
if errorlevel 1 goto :BuildFailed
wcl -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os %XPC_ARGS% %XPC_OBJECTS% -i="%SOURCE_DIR%" -i="%~dp0." -fe=FRTOSGUI.EXE ^
    "%SOURCE_DIR%\wp_dos_text.c" "%SOURCE_DIR%\wp_core.c"
if errorlevel 1 goto :BuildFailed
popd
echo Built "%OUTPUT%\FRTOSGUI.EXE" for DOS (cpu=%DOS_CPU%, fpu=%DOS_FPU%).
exit /b 0

:BuildRetroGame
if /I "%~2"=="SMOKE" (
    echo Use Build and Run for the standalone game. This standalone game has no LVGL smoke mailbox.
    exit /b 2
)
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if errorlevel 1 exit /b 2
call "%WATCOM%\owsetenv.bat" >nul
if errorlevel 1 exit /b 2
pushd "%OUTPUT%"
if errorlevel 1 exit /b 2
call :PortableAssetSources
if errorlevel 1 goto :BuildFailed
call :ExtendedSources
if errorlevel 1 goto :BuildFailed
if /I "%FREERTOSX86_DISPLAY%"=="cga640" (
    set "GAME_DISPLAY=cga640.c"
) else (
    wasm -q -0 -fo=hgc.obj "%~dp0hgc.asm"
    if errorlevel 1 goto :BuildFailed
    set "GAME_DISPLAY=hgc.obj"
)
if /I "%GAME_DISPLAY%"=="cga640.c" (
    wcl -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os %XPC_ARGS% %XPC_OBJECTS% -i="%~dp0." -fe=FRTOSGUI.EXE ^
        "%SOURCE_DIR%\main.c" "%SOURCE_DIR%\retro_game_dos.c" "%~dp0cga640.c" %GAME_ASSETS%
) else (
    wcl -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os %XPC_ARGS% %XPC_OBJECTS% -i="%~dp0." -fe=FRTOSGUI.EXE ^
        "%SOURCE_DIR%\main.c" "%SOURCE_DIR%\retro_game_dos.c" hgc.obj %GAME_ASSETS%
)
if errorlevel 1 goto :BuildFailed
popd
echo Built "%OUTPUT%\FRTOSGUI.EXE" for 8086-compatible DOS.
exit /b 0

:PortableAssetSources
set "GAME_ASSETS="
type nul >game_assets.rsp
for %%F in ("%SOURCE_DIR%\retro_mesh.c" "%SOURCE_DIR%\retro_mesh_tables.c" "%SOURCE_DIR%\retro_gen.c" "%SOURCE_DIR%\retro_input.c" "%SOURCE_DIR%\retro_options.c" "%SOURCE_DIR%\flight_mono.c" "%SOURCE_DIR%\mesh_*.c" "%SOURCE_DIR%\gen_*.c" "%SOURCE_DIR%\cfg_*.c") do (
    if exist "%%~fF" (
        wcc -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os %* -i="%~dp0." -i="%SOURCE_DIR%" -fo="%%~nF.obj" "%%~fF"
        if errorlevel 1 exit /b 1
        echo file %%~nF.obj>>game_assets.rsp
        set "GAME_ASSETS=@game_assets.rsp"
    )
)
exit /b 0

:ExtendedSources
rem Compiles the extended PC package when the project has it (run from the output folder).
if not defined XPC_ARGS exit /b 0
type nul >xpc_objects.rsp
for %%F in ("%PROJECT%\extended\*.c") do (
    wcc -q -za99 -bt=dos %CPU_ARGS% %FPU_ARGS% -ml -os -s -zc %XPC_ARGS% -fo="%%~nF.obj" "%%~fF"
    if errorlevel 1 exit /b 1
    echo file %%~nF.obj>>xpc_objects.rsp
    set "XPC_OBJECTS=@xpc_objects.rsp"
)
exit /b 0
