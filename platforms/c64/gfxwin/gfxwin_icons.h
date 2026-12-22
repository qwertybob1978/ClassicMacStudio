/*
 * gfxwin icons: 16 x 16 one-bit pictures drawn from ASCII art ('X' = ink). Icon widgets pick one by number.
 * The designer (C#) reads this file too, so the preview shows the same pictures.
 */
#ifndef GFXWIN_ICONS_H
#define GFXWIN_ICONS_H

#define GW_ICON_COUNT 4
#define GW_ICON_DOCUMENT 0
#define GW_ICON_FOLDER 1
#define GW_ICON_DISK 2
#define GW_ICON_TRASH 3

static const char *const gw_icon_art[GW_ICON_COUNT][16] = {
    { /* document */
        "..XXXXXXXXX.....",
        "..X.......XX....",
        "..X.......X.X...",
        "..X.......XXXX..",
        "..X..........X..",
        "..X.XXXXXXX..X..",
        "..X..........X..",
        "..X.XXXXXXXX.X..",
        "..X..........X..",
        "..X.XXXXXXX..X..",
        "..X..........X..",
        "..X.XXXXXXXX.X..",
        "..X..........X..",
        "..X..........X..",
        "..XXXXXXXXXXXX..",
        "................"
    },
    { /* folder */
        "................",
        "..XXXXX.........",
        ".X.....X........",
        ".X.....XXXXXXXX.",
        ".X............X.",
        ".XXXXXXXXXXXXXX.",
        ".X............X.",
        ".X............X.",
        ".X............X.",
        ".X............X.",
        ".X............X.",
        ".X............X.",
        ".X............X.",
        ".XXXXXXXXXXXXXX.",
        "................",
        "................"
    },
    { /* disk */
        "................",
        ".XXXXXXXXXXXXX..",
        ".X.XXXXXXXXX.XX.",
        ".X.X.......X..X.",
        ".X.X.......X..X.",
        ".X.XXXXXXXXX..X.",
        ".X............X.",
        ".X............X.",
        ".X..XXXXXXXX..X.",
        ".X..X......X..X.",
        ".X..X..XX..X..X.",
        ".X..X..XX..X..X.",
        ".X..X......X..X.",
        ".XXXXXXXXXXXXXX.",
        "................",
        "................"
    },
    { /* trash can */
        "................",
        "......XXXX......",
        "...XXXXXXXXXX...",
        "................",
        "...XXXXXXXXXX...",
        "...X.X.X.X..X...",
        "...X.X.X.X..X...",
        "...X.X.X.X..X...",
        "...X.X.X.X..X...",
        "...X.X.X.X..X...",
        "...X.X.X.X..X...",
        "...X.X.X.X..X...",
        "....XXXXXXXX....",
        "................",
        "................",
        "................"
    }
};

#endif
