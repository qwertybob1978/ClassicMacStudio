/* Calculator: integers, with the buttons or the keyboard (digits, + - * /, Enter, C). */
#include <stdio.h>
#include "dwm.h"

#define KEY_W 32
#define KEY_H 16

static const char layout[] = "789/456*123-C0=+";

void app_calc(void)
{
    DwmWindow *window = dwm_open("Calculator", 4 * KEY_W + 8, 4 * KEY_H + 20);
    DwmEvent event;
    void *display;
    long value = 0, entry = 0;
    char op = 0, fresh = 1, text[20], key[2];
    int i;

    if (window == NULL) return;
    dwm_lock();
    display = dwm_label(window, 8, 4, "0");
    key[1] = 0;
    for (i = 0; i < 16; ++i) {
        key[0] = layout[i];
        dwm_button(window, 4 + (i % 4) * KEY_W, 16 + (i / 4) * KEY_H, KEY_W - 2, KEY_H - 2, key, layout[i]);
    }
    dwm_unlock();
    while (dwm_wait(window, &event, -1) != DWM_EV_CLOSE) {
        int c = event.type == DWM_EV_COMMAND || event.type == DWM_EV_KEY ? event.code : 0;
        if (c == 13) c = '=';
        if (c == 'c') c = 'C';
        if (c >= '0' && c <= '9') {
            if (fresh) entry = 0;
            fresh = 0;
            if (entry < 100000000L) entry = entry * 10 + (c - '0');
            sprintf(text, "%ld", entry);
        } else if (c == '+' || c == '-' || c == '*' || c == '/' || c == '=') {
            if (!fresh || !op) {
                if (op == '+') value += entry;
                else if (op == '-') value -= entry;
                else if (op == '*') value *= entry;
                else if (op == '/') value = entry ? value / entry : 0;
                else value = entry;
            }
            fresh = 1;
            sprintf(text, "%ld", value);
            op = (char)(c == '=' ? 0 : c);
            entry = value;
        } else if (c == 'C') {
            value = entry = 0;
            op = 0;
            fresh = 1;
            sprintf(text, "0");
        } else continue;
        dwm_lock();
        dwm_set_text(display, text);
        dwm_unlock();
    }
}
