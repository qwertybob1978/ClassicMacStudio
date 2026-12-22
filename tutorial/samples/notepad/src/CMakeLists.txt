# Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicMacStudio).
# Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.

cmake_minimum_required(VERSION 3.13)
project(DesignerForm C)

add_application(DesignerForm
    main.c
    designer_form.c
    designer_form.r
    user_events.c
)

set_target_properties(DesignerForm PROPERTIES
    COMPILE_OPTIONS -ffunction-sections
    LINK_FLAGS "-Wl,-gc-sections -Wl,--mac-single"
)