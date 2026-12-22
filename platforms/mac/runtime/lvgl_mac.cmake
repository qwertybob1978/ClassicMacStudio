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
    set(${out} ${lvgl_sources} "${CLASSICMAC_RUNTIME_DIR}/mac_gui.c" PARENT_SCOPE)
endfunction()
