/* Native designer preview host. It links the project's generated GUI code
   (gui_task.c) and the real LVGL against a host framebuffer, runs the form
   once and writes the pixels, so the IDE shows exactly what LVGL draws at the
   target's colour depth and size.

   Usage: preview_host <width> <height> <output file>
   Output: "CMSP", u16 width, u16 height, u16 depth bits (the LV_COLOR_DEPTH
   the host was built with: 1, 8, 16 or 32), then the pixels:
   - depth 1: width*height bytes, a non-zero byte is a lit pixel;
   - depth 8/16/32: width*height*4 bytes, R,G,B,A per pixel (LVGL's own colour
     converted to 32 bit, so RGB332/RGB565 quantisation is preserved). */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "lvgl.h"
#include "FreeRTOS.h"
#include "task.h"
#include "gui.h"

extern void vFreeRTOSx86GuiTask(void * pvParameters);

static unsigned short usWidth = 720U;
static unsigned short usHeight = 348U;
static const char * pcOutput = "preview.raw";
static unsigned char * pucFrame;

#if LV_COLOR_DEPTH == 1
#define FRAME_BYTES 1U
#else
#define FRAME_BYTES 4U
#endif
static lv_disp_draw_buf_t xDrawBuffer;
static lv_color_t * pxLines;
static lv_disp_drv_t xDriver;

static void prvFlush(lv_disp_drv_t * driver, const lv_area_t * area, lv_color_t * colors)
{
    int x;
    int y;

    for (y = area->y1; y <= area->y2; y++)
    {
        for (x = area->x1; x <= area->x2; x++, colors++)
        {
            if ((x >= 0) && (y >= 0) && (x < usWidth) && (y < usHeight))
            {
#if LV_COLOR_DEPTH == 1
                pucFrame[(size_t)y * usWidth + (size_t)x] = (unsigned char)(colors->full != 0);
#else
                {
                    lv_color32_t c32;
                    unsigned char * p = pucFrame + ((size_t)y * usWidth + (size_t)x) * 4U;

                    c32.full = lv_color_to32(*colors);
                    p[0] = c32.ch.red;
                    p[1] = c32.ch.green;
                    p[2] = c32.ch.blue;
                    p[3] = 255U;
                }
#endif
            }
        }
    }
    lv_disp_flush_ready(driver);
}

unsigned short gui_initialize(void)
{
    lv_init();
    pxLines = (lv_color_t *)malloc(sizeof(lv_color_t) * usWidth * 16U);
    lv_disp_draw_buf_init(&xDrawBuffer, pxLines, NULL, (uint32_t)usWidth * 16U);
    lv_disp_drv_init(&xDriver);
    xDriver.hor_res = usWidth;
    xDriver.ver_res = usHeight;
    xDriver.draw_buf = &xDrawBuffer;
    xDriver.flush_cb = prvFlush;
    return (lv_disp_drv_register(&xDriver) != NULL) ? GUI_OK : GUI_ERROR;
}

unsigned short gui_initialization_stage(void) { return 5U; }
void gui_process(void)
{
    int i;

    for (i = 0; i < 4; i++)
    {
        lv_tick_inc(100U);
        lv_timer_handler();
    }
}
void gui_mark_form_drawn(void) { }
unsigned short gui_form_was_drawn(void) { return 1U; }
void gui_shutdown(void) { }
void gui_clear(void) { memset(pucFrame, 0, (size_t)usWidth * usHeight * FRAME_BYTES); }
void gui_pixel(unsigned short x, unsigned short y, unsigned char color)
{
    if ((x < usWidth) && (y < usHeight))
    {
#if LV_COLOR_DEPTH == 1
        pucFrame[(size_t)y * usWidth + x] = (unsigned char)(color != 0U);
#else
        memset(pucFrame + ((size_t)y * usWidth + x) * 4U, color != 0U ? 255 : 0, 4U);
#endif
    }
}
void gui_line(unsigned short x1, unsigned short y1, unsigned short x2, unsigned short y2)
{
    int dx = abs((int)x2 - (int)x1);
    int dy = -abs((int)y2 - (int)y1);
    int sx = (x1 < x2) ? 1 : -1;
    int sy = (y1 < y2) ? 1 : -1;
    int e = dx + dy;
    int x = x1;
    int y = y1;

    for (;;)
    {
        int e2;
        gui_pixel((unsigned short)x, (unsigned short)y, 1U);
        if ((x == x2) && (y == y2)) { break; }
        e2 = 2 * e;
        if (e2 >= dy) { e += dy; x += sx; }
        if (e2 <= dx) { e += dx; y += sy; }
    }
}
void gui_rectangle(unsigned short x, unsigned short y, unsigned short w, unsigned short h, unsigned char filled)
{
    unsigned short i;
    unsigned short j;

    for (j = 0U; j < h; j++)
        for (i = 0U; i < w; i++)
            if (filled || (i == 0U) || (j == 0U) || (i == w - 1U) || (j == h - 1U))
                gui_pixel((unsigned short)(x + i), (unsigned short)(y + j), 1U);
}
void gui_circle(unsigned short cx, unsigned short cy, unsigned short r, unsigned char filled)
{
    int x;
    int y;

    for (y = -(int)r; y <= (int)r; y++)
        for (x = -(int)r; x <= (int)r; x++)
        {
            int d = x * x + y * y;
            int r2 = (int)r * (int)r;
            if (filled ? (d <= r2) : ((d <= r2) && (d >= (int)(r - 1U) * (int)(r - 1U))))
                gui_pixel((unsigned short)(cx + x), (unsigned short)(cy + y), 1U);
        }
}
void gui_text(unsigned short x, unsigned short y, const char * text) { (void)x; (void)y; (void)text; }
void gui_button(unsigned short x, unsigned short y, unsigned short w, unsigned short h, const char * text)
{
    gui_rectangle(x, y, w, h, 0U);
    gui_text(x, y, text);
}
void gui_checkbox(unsigned short x, unsigned short y, const char * text, unsigned char checked)
{
    gui_rectangle(x, y, 10U, 10U, checked);
    gui_text((unsigned short)(x + 14U), y, text);
}
unsigned short gui_mouse_poll(GuiMouseState * state) { (void)state; return 0U; }
unsigned short gui_should_exit(void) { return 1U; }
unsigned short dos_agent_log(unsigned char severity, const char * message) { (void)severity; (void)message; return 0U; }

void vTaskDelay(TickType_t ticks)
{
    FILE * out = fopen(pcOutput, "wb");
    unsigned short header[3];

    (void)ticks;
    if (out == NULL)
    {
        exit(3);
    }
    header[0] = usWidth;
    header[1] = usHeight;
    header[2] = LV_COLOR_DEPTH;
    fwrite("CMSP", 1, 4, out);
    fwrite(header, sizeof(header[0]), 3, out);
    fwrite(pucFrame, 1, (size_t)usWidth * usHeight * FRAME_BYTES, out);
    fclose(out);
    exit(0);
}

int main(int argc, char ** argv)
{
    if (argc < 4)
    {
        fprintf(stderr, "usage: preview_host <width> <height> <output>\n");
        return 2;
    }
    usWidth = (unsigned short)atoi(argv[1]);
    usHeight = (unsigned short)atoi(argv[2]);
    pcOutput = argv[3];
    pucFrame = (unsigned char *)calloc((size_t)usWidth * usHeight, FRAME_BYTES);
    if (pucFrame == NULL)
    {
        return 3;
    }
    vFreeRTOSx86GuiTask(NULL);
    return 1;
}
