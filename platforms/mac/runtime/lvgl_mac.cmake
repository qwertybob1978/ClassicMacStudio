# LVGL v8.3 plus the QuickDraw driver for Retro68. Included by a project's CMakeLists.txt after add_application():
#   include("${CLASSICMAC_RUNTIME_DIR}/lvgl_mac.cmake")
#   classicmac_lvgl_sources(OUT)           -> list of LVGL and driver sources
# CLASSICMAC_RUNTIME_DIR and LVGL_DIR are passed by scripts/wsl/build-hello-mac.sh.
function(classicmac_lvgl_sources out)
    file(GLOB_RECURSE lvgl_sources
        "${LVGL_DIR}/src/core/*.c" "${LVGL_DIR}/src/draw/*.c" "${LVGL_DIR}/src/font/*.c"
        "${LVGL_DIR}/src/hal/*.c" "${LVGL_DIR}/src/misc/*.c" "${LVGL_DIR}/src/widgets/*.c"
        "${LVGL_DIR}/src/extra/*.c")
    # The SDL, SWM, STM32, NXP... GPU back ends are not used and some need headers that do not exist here.
    list(FILTER lvgl_sources EXCLUDE REGEX "/draw/(sdl|swm341|stm32_dma2d|nxp|arm2d|renesas)/")
    set(common "${CLASSICMAC_RUNTIME_DIR}/../../lvgl")
    set(driver "${CLASSICMAC_RUNTIME_DIR}/mac_gui.c" "${common}/cs_gui_theme.c")
    # A program with its own main() keeps it; otherwise the usual loop of cs_gui_main.c.
    set(own_main FALSE)
    file(GLOB app_sources "${CMAKE_CURRENT_SOURCE_DIR}/*.c")
    foreach(source IN LISTS app_sources)
        file(READ "${source}" text)
        if(text MATCHES "int[ \t\r\n]+main[ \t\r\n]*\\([^;)]*\\)[ \t\r\n]*{")
            set(own_main TRUE)
        endif()
    endforeach()
    if(NOT own_main)
        list(APPEND driver "${common}/cs_gui_main.c")
    endif()
    set(${out} ${lvgl_sources} ${driver} PARENT_SCOPE)
endfunction()
