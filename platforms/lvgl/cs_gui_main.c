/* The main() of an LVGL form; see cs_gui.h. */
#include "cs_gui.h"

int main(void)
{
    int error = cs_gui_open();
    if (error) return error;
    form_create(cs_gui_screen());
    while (cs_gui_step()) {}
    cs_gui_close();
    return 0;
}
