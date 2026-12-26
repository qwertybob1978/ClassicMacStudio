#include <conio.h>
#include <ctype.h>
#include <dos.h>
#include <i86.h>
#include <stddef.h>
#if defined(FREERTOSX86_SMOKE)
#include <stdio.h>
#endif

#include "lvgl.h"
#include "gui.h"
#include "hgc_asm.h"
#include "dos_mouse.h"
#if defined(FREERTOSX86_RUNTIME_VIDEO)
/* The DOS desktop picks its display when it starts: size and routines come from its driver. */
#include "dwm_video.h"
#define GUI_BUFFER_WIDTH DWM_VIDEO_MAX_WIDTH
#else
#define GUI_BUFFER_WIDTH GUI_WIDTH
#endif

static DosMouse xMouse;
static short sMouseX;
static short sMouseY;
static unsigned short usMouseAvailable;
static unsigned short usMouseRawX;
static unsigned short usMouseRawY;
static unsigned char ucMouseEmulator;
static unsigned short usMouseLastX;
static unsigned short usMouseLastY;
static unsigned short usFormDrawn;
static unsigned short usFirstFlushComplete;
static unsigned short usInitializationStage;
static unsigned short usVisiblePage;
static unsigned short usDrawPage;
static unsigned short usDamageValid;
static unsigned short usDamageX1;
static unsigned short usDamageY1;
static unsigned short usDamageX2;
static unsigned short usDamageY2;
static lv_disp_draw_buf_t xDisplayDrawBuffer;
static lv_color_t xDisplayPixels[GUI_BUFFER_WIDTH * 8U];
static lv_disp_drv_t xDisplayDriver;
static lv_indev_drv_t xMouseDriver;
static lv_indev_t * pxMouseDevice;

#if defined(FREERTOSX86_SMOKE)
static void prvWriteInitializationStage(unsigned short stage)
{
    FILE * stageFile = fopen("GUISTAGE.TXT", "w");
    if (stageFile != NULL)
    {
        fprintf(stageFile, "%u\n", stage);
        fclose(stageFile);
    }
}
#endif

static const unsigned char ucFont5x7[36][7] =
{
    { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 }, /* A */
    { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E }, /* B */
    { 0x0F, 0x10, 0x10, 0x10, 0x10, 0x10, 0x0F }, /* C */
    { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E }, /* D */
    { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F }, /* E */
    { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 }, /* F */
    { 0x0F, 0x10, 0x10, 0x17, 0x11, 0x11, 0x0F }, /* G */
    { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 }, /* H */
    { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E }, /* I */
    { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C }, /* J */
    { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 }, /* K */
    { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F }, /* L */
    { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 }, /* M */
    { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 }, /* N */
    { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E }, /* O */
    { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 }, /* P */
    { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D }, /* Q */
    { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 }, /* R */
    { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E }, /* S */
    { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 }, /* T */
    { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E }, /* U */
    { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 }, /* V */
    { 0x11, 0x11, 0x11, 0x15, 0x15, 0x15, 0x0A }, /* W */
    { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 }, /* X */
    { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 }, /* Y */
    { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F }, /* Z */
    { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E }, /* 0 */
    { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E }, /* 1 */
    { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F }, /* 2 */
    { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E }, /* 3 */
    { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 }, /* 4 */
    { 0x1F, 0x10, 0x10, 0x1E, 0x01, 0x01, 0x1E }, /* 5 */
    { 0x0E, 0x10, 0x10, 0x1E, 0x11, 0x11, 0x0E }, /* 6 */
    { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 }, /* 7 */
    { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E }, /* 8 */
    { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x01, 0x0E }  /* 9 */
};

static void prvRecordDamage(
    unsigned short x1,
    unsigned short y1,
    unsigned short x2,
    unsigned short y2)
{
    if (usDamageValid == 0U)
    {
        usDamageX1 = x1;
        usDamageY1 = y1;
        usDamageX2 = x2;
        usDamageY2 = y2;
        usDamageValid = 1U;
        return;
    }

    if (x1 < usDamageX1)
    {
        usDamageX1 = x1;
    }
    if (y1 < usDamageY1)
    {
        usDamageY1 = y1;
    }
    if (x2 > usDamageX2)
    {
        usDamageX2 = x2;
    }
    if (y2 > usDamageY2)
    {
        usDamageY2 = y2;
    }
}

static void prvCompleteDisplayRefresh(void)
{
    unsigned short previousVisiblePage;

    if (usDamageValid == 0U)
    {
        return;
    }

    previousVisiblePage = usVisiblePage;
    usVisiblePage = usDrawPage;
    usDrawPage = previousVisiblePage;
    hgc_asm_wait_vsync();
    hgc_asm_set_page(usVisiblePage);
    hgc_asm_copy_rect(
        usVisiblePage,
        usDrawPage,
        usDamageX1,
        usDamageY1,
        usDamageX2,
        usDamageY2);
    usDamageValid = 0U;
    usFirstFlushComplete = 1U;
}

static void prvFlushDisplay(
    lv_disp_drv_t * driver,
    const lv_area_t * area,
    lv_color_t * colors)
{
    int clippedX1 = (area->x1 < 0) ? 0 : area->x1;
    int clippedY1 = (area->y1 < 0) ? 0 : area->y1;
    int clippedX2 = (area->x2 > (int)(GUI_WIDTH - 1U)) ? (int)(GUI_WIDTH - 1U) : area->x2;
    int clippedY2 = (area->y2 > (int)(GUI_HEIGHT - 1U)) ? (int)(GUI_HEIGHT - 1U) : area->y2;
    long areaWidthValue = (long)area->x2 - (long)area->x1 + 1L;
    unsigned short areaWidth;
    int y;

    if ((areaWidthValue <= 0L) || (areaWidthValue > (long)GUI_WIDTH) ||
        (clippedX1 > clippedX2) || (clippedY1 > clippedY2))
    {
        if (lv_disp_flush_is_last(driver))
        {
            prvCompleteDisplayRefresh();
        }
        lv_disp_flush_ready(driver);
        return;
    }

    areaWidth = (unsigned short)areaWidthValue;
    prvRecordDamage(
        (unsigned short)clippedX1,
        (unsigned short)clippedY1,
        (unsigned short)clippedX2,
        (unsigned short)clippedY2);
    for (y = clippedY1; y <= clippedY2; y++)
    {
        hgc_asm_flush_row(
            FP_SEG(colors),
            FP_OFF(colors),
            areaWidth,
            (unsigned short)(y - area->y1),
            (unsigned short)(clippedX1 - area->x1),
            (unsigned short)clippedX1,
            (unsigned short)clippedX2,
            (unsigned short)y,
            usDrawPage);
    }

    if (lv_disp_flush_is_last(driver))
    {
        prvCompleteDisplayRefresh();
    }
    lv_disp_flush_ready(driver);
}

static void prvReadMouse(lv_indev_drv_t * driver, lv_indev_data_t * data)
{
    GuiMouseState state;

    (void)driver;
    data->continue_reading = false;
    data->state = LV_INDEV_STATE_RELEASED;
    if (gui_mouse_poll(&state) == GUI_OK)
    {
        data->point.x = (lv_coord_t)state.x;
        data->point.y = (lv_coord_t)state.y;
        if ((state.buttons & GUI_MOUSE_LEFT) != 0U)
        {
            data->state = LV_INDEV_STATE_PRESSED;
        }
    }
}

static unsigned short prvInitializeMouse(void)
{
    if (dosmouse_reset(&xMouse) == 0)
    {
        return 0U;
    }

    /* Real hardware: the driver takes the Hercules page for text mode and reports its 640 x 200 text space, which is
     * mapped by the fixed table (dos_mouse.h). Only in an emulator (CSEMU=1) are the motion counters followed. */
    ucMouseEmulator = (unsigned char)dosmouse_emulator();
    if (ucMouseEmulator != 0U)
    {
        dosmouse_set_ratio(&xMouse, 8U, 8U);
    }
    usMouseRawX = (unsigned short)(GUI_WIDTH - 1U);
    usMouseRawY = (unsigned short)(GUI_HEIGHT - 1U);
#if defined(FREERTOSX86_RUNTIME_VIDEO)
    if (GUI_WIDTH == 720U)
    {
        usMouseRawX = 639U;   /* Hercules graphics is text mode to the driver: it keeps its 640 x 200 text space */
        usMouseRawY = 199U;
    }
    else
    {
        dosmouse_set_range(&xMouse, usMouseRawX, usMouseRawY);   /* modes the driver may not know */
    }
#elif !defined(FREERTOSX86_CGA640)
    usMouseRawX = 639U;   /* Hercules graphics is text mode to the driver: it keeps its 640 x 200 text space */
    usMouseRawY = 199U;
#endif
    sMouseX = (short)(GUI_WIDTH / 2U);
    sMouseY = (short)(GUI_HEIGHT / 2U);
    return 1U;
}

unsigned short gui_initialize(void)
{
    lv_disp_t * display;

    usInitializationStage = 1U;
#if defined(FREERTOSX86_SMOKE)
    prvWriteInitializationStage(usInitializationStage);
#endif
    hgc_asm_set_mode();
    usVisiblePage = 0U;
    usDrawPage = 1U;
    usDamageValid = 0U;
    hgc_asm_set_page(usVisiblePage);
    hgc_asm_clear(0U);
    hgc_asm_clear(1U);
    usInitializationStage = 2U;
#if defined(FREERTOSX86_SMOKE)
    prvWriteInitializationStage(usInitializationStage);
#endif
    usMouseAvailable = prvInitializeMouse();
    usFormDrawn = 0U;
    usFirstFlushComplete = 0U;

    lv_init();
    usInitializationStage = 3U;
#if defined(FREERTOSX86_SMOKE)
    prvWriteInitializationStage(usInitializationStage);
#endif
    lv_disp_draw_buf_init(
        &xDisplayDrawBuffer,
        xDisplayPixels,
        NULL,
        (uint32_t)(GUI_WIDTH * 8U));
    lv_disp_drv_init(&xDisplayDriver);
    xDisplayDriver.hor_res = (lv_coord_t)GUI_WIDTH;
    xDisplayDriver.ver_res = (lv_coord_t)GUI_HEIGHT;
    xDisplayDriver.draw_buf = &xDisplayDrawBuffer;
    xDisplayDriver.flush_cb = prvFlushDisplay;
#if defined(FREERTOSX86_RUNTIME_VIDEO)
    xDisplayDriver.antialiasing = 0;   /* colour values are palette indices: they must not be mixed */
#endif
    display = lv_disp_drv_register(&xDisplayDriver);
    if (display == NULL)
    {
        usInitializationStage = 2U;
        return GUI_ERROR;
    }

    usInitializationStage = 3U;
    lv_indev_drv_init(&xMouseDriver);
    xMouseDriver.type = LV_INDEV_TYPE_POINTER;
    xMouseDriver.read_cb = prvReadMouse;
    pxMouseDevice = lv_indev_drv_register(&xMouseDriver);
    if (pxMouseDevice == NULL)
    {
        usInitializationStage = 4U;
        return GUI_ERROR;
    }
    if (usMouseAvailable != 0U)
    {
        /* A small arrow-like block on the system layer follows the pointer (no driver, no cursor). */
        lv_obj_t * pxCursor = lv_obj_create(lv_layer_sys());
        lv_obj_remove_style_all(pxCursor);
        lv_obj_set_size(pxCursor, 7, 11);
        lv_obj_set_style_bg_opa(pxCursor, LV_OPA_COVER, 0);
        lv_obj_set_style_bg_color(pxCursor, lv_color_white(), 0);
        lv_obj_set_style_border_width(pxCursor, 1, 0);
        lv_obj_set_style_border_color(pxCursor, lv_color_black(), 0);
        lv_obj_clear_flag(pxCursor, LV_OBJ_FLAG_CLICKABLE);
        lv_indev_set_cursor(pxMouseDevice, pxCursor);
    }
    usInitializationStage = 5U;
#if defined(FREERTOSX86_SMOKE)
    prvWriteInitializationStage(usInitializationStage);
#endif
    return GUI_OK;
}

unsigned short gui_initialization_stage(void)
{
    return usInitializationStage;
}

void gui_mark_form_drawn(void)
{
    usFormDrawn = 1U;
}

unsigned short gui_form_was_drawn(void)
{
    return (unsigned short)(usFormDrawn != 0U && usFirstFlushComplete != 0U);
}

void gui_shutdown(void)
{
    union REGS registers;

    hgc_asm_shutdown();
#if !defined(FREERTOSX86_RUNTIME_VIDEO)
    registers.h.ah = 0U;
    registers.h.al = 7U;
    int86(0x10, &registers, &registers);
#else
    (void)registers;
#endif
}

void gui_clear(void)
{
    usVisiblePage = 0U;
    usDrawPage = 1U;
    usDamageValid = 0U;
    hgc_asm_set_page(usVisiblePage);
    hgc_asm_clear(0U);
    hgc_asm_clear(1U);
    lv_obj_clean(lv_scr_act());
}

#if defined(FREERTOSX86_SMOKE)
unsigned short gui_hgc_pages_match(void)
{
#if defined(FREERTOSX86_CGA640)
    return 1U;
#else
    const unsigned char __far * pageZero =
        (const unsigned char __far *)MK_FP(0xB000U, 0U);
    const unsigned char __far * pageOne =
        (const unsigned char __far *)MK_FP(0xB800U, 0U);
    unsigned short offset;

    for (offset = 0U; offset < 0x8000U; offset++)
    {
        if (pageZero[offset] != pageOne[offset])
        {
            return 0U;
        }
    }
    return 1U;
#endif
}
#endif

void gui_process(void)
{
    lv_tick_inc((uint32_t)(1000U / 18U));
    lv_timer_handler();
}

void gui_pixel(unsigned short x, unsigned short y, unsigned char color)
{
    hgc_asm_pixel(x, y, (unsigned short)(color != 0U), 0U);
}

void gui_line(unsigned short x1, unsigned short y1,
              unsigned short x2, unsigned short y2)
{
    hgc_asm_line(x1, y1, x2, y2);
}

void gui_rectangle(unsigned short x, unsigned short y,
                   unsigned short width, unsigned short height,
                   unsigned char filled)
{
    hgc_asm_rectangle(x, y, width, height, (unsigned short)(filled != 0U));
}

void gui_circle(unsigned short centerX, unsigned short centerY,
                unsigned short radius, unsigned char filled)
{
    hgc_asm_circle(
        centerX,
        centerY,
        radius,
        (unsigned short)(filled != 0U));
}

static unsigned short prvGlyphIndex(unsigned char character)
{
    character = (unsigned char)toupper(character);
    if ((character >= 'A') && (character <= 'Z'))
    {
        return (unsigned short)(character - 'A');
    }
    if ((character >= '0') && (character <= '9'))
    {
        return (unsigned short)(26U + character - '0');
    }
    return 36U;
}

static unsigned char prvGlyphRow(unsigned char character, unsigned short row)
{
    if (character == ' ')
    {
        return 0U;
    }
    if (character == '.')
    {
        return (row == 6U) ? 0x04U : 0U;
    }
    if (character == ':')
    {
        return ((row == 2U) || (row == 5U)) ? 0x04U : 0U;
    }
    if (character == '-')
    {
        return (row == 3U) ? 0x0EU : 0U;
    }
    if (character == '_')
    {
        return (row == 6U) ? 0x1FU : 0U;
    }
    if (character == '?')
    {
        static const unsigned char question[7] =
            { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x00, 0x04 };
        return question[row];
    }
    {
        unsigned short index = prvGlyphIndex(character);
        return (index < 36U) ? ucFont5x7[index][row] : 0U;
    }
}

void gui_text(unsigned short x, unsigned short y, const char * text)
{
    unsigned short characterIndex = 0U;

    if (text == NULL)
    {
        return;
    }

    while ((text[characterIndex] != '\0') && (characterIndex < 80U))
    {
        unsigned short row;
        unsigned char character = (unsigned char)text[characterIndex];
        for (row = 0U; row < 7U; row++)
        {
            unsigned char rowBits = prvGlyphRow(character, row);
            unsigned short column;
            for (column = 0U; column < 5U; column++)
            {
                unsigned short pixelX =
                    (unsigned short)(x + characterIndex * 6U + column);
                unsigned short pixelY = (unsigned short)(y + row);
                if (((rowBits & (unsigned char)(0x10U >> column)) != 0U) &&
                    (pixelX < GUI_WIDTH) &&
                    (pixelY < GUI_HEIGHT))
                {
                    gui_pixel(pixelX, pixelY, 1U);
                }
            }
        }
        characterIndex++;
    }
}

void gui_button(unsigned short x, unsigned short y,
                unsigned short width, unsigned short height,
                const char * text)
{
    hgc_asm_rectangle(x, y, width, height, 0U);
    gui_text(
        (unsigned short)(x + 4U),
        (unsigned short)(y + (height > 7U ? (height - 7U) / 2U : 0U)),
        text);
}

void gui_checkbox(unsigned short x, unsigned short y,
                  const char * text, unsigned char checked)
{
    hgc_asm_rectangle(x, (unsigned short)(y + 1U), 10U, 10U, 0U);
    if (checked != 0U)
    {
        hgc_asm_line(
            (unsigned short)(x + 2U),
            (unsigned short)(y + 6U),
            (unsigned short)(x + 4U),
            (unsigned short)(y + 8U));
        hgc_asm_line(
            (unsigned short)(x + 4U),
            (unsigned short)(y + 8U),
            (unsigned short)(x + 8U),
            (unsigned short)(y + 3U));
    }
    gui_text((unsigned short)(x + 15U), y + 2U, text);
}

static unsigned short usMouseInjected;
static GuiMouseState xInjectedMouse;

void gui_mouse_inject(const GuiMouseState * state)
{
    usMouseInjected = (unsigned short)(state != NULL);
    if (state != NULL)
    {
        xInjectedMouse = *state;
        sMouseX = (short)state->x;
        sMouseY = (short)state->y;
    }
}

unsigned short gui_visible_page(void)
{
    return usVisiblePage;
}

unsigned short gui_mouse_poll(GuiMouseState * state)
{
    if ((usMouseInjected != 0U) && (state != NULL))
    {
        *state = xInjectedMouse;
        return GUI_OK;
    }
    if ((usMouseAvailable == 0U) || (state == NULL))
    {
        return GUI_MOUSE_UNAVAILABLE;
    }

    short dx;
    short dy;

    dosmouse_poll(&xMouse);
    if (ucMouseEmulator != 0U)
    {
        dosmouse_motion(&xMouse, &dx, &dy);
        dosmouse_follow(&sMouseX, &sMouseY, dx, dy, dosmouse_scale(xMouse.x, usMouseRawX, GUI_WIDTH - 1U),
                        dosmouse_scale(xMouse.y, usMouseRawY, GUI_HEIGHT - 1U), &usMouseLastX, &usMouseLastY,
                        (short)(GUI_WIDTH - 1U), (short)(GUI_HEIGHT - 1U));
    }
    else
    {
        sMouseX = (short)dosmouse_scale(xMouse.x, usMouseRawX, GUI_WIDTH - 1U);
        sMouseY = (short)dosmouse_scale(xMouse.y, usMouseRawY, GUI_HEIGHT - 1U);
    }
    state->x = (unsigned short)sMouseX;
    state->y = (unsigned short)sMouseY;
    state->buttons = (unsigned char)(xMouse.state & 0x03U);
    return GUI_OK;
}

static unsigned short usKeyRing[16];
static unsigned short usKeyHead;
static unsigned short usKeyTail;
static unsigned short usEscapeExits = 1U;

void gui_set_escape_exits(unsigned short enabled)
{
    usEscapeExits = enabled;
}

unsigned short gui_read_key(void)
{
    unsigned short key;

    if (usKeyHead == usKeyTail)
    {
        return 0U;
    }
    key = usKeyRing[usKeyTail];
    usKeyTail = (unsigned short)((usKeyTail + 1U) & 15U);
    return key;
}

unsigned short gui_should_exit(void)
{
    while (kbhit() != 0)
    {
        int key = getch();
        unsigned short code = (unsigned short)key;

        if ((key == 0) || (key == 0xE0))
        {
            code = (unsigned short)(0x100U | (unsigned short)getch());
        }
        else if ((key == 27) && (usEscapeExits != 0U))
        {
            return 1U;
        }

        if (((usKeyHead + 1U) & 15U) != usKeyTail)
        {
            usKeyRing[usKeyHead] = code;
            usKeyHead = (unsigned short)((usKeyHead + 1U) & 15U);
        }
    }
    return 0U;
}
