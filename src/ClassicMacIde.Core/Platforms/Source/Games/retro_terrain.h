/*
 * retro_terrain.h - height-field ("voxel") column renderer with baked bump shading, shared by every edition of
 * Ridgefall and mirrored in C# (Assets/TerrainRenderer.cs, the Terrain editor's 3D view). Integers only, no FPU.
 *
 * A map is two size*size tables: height (0-255) and surface (material << 5 | shade). The renderer writes colour
 * codes into a chunky buffer: 16 + (material - 1) * 32 + shade for ground, 208 + n for the sky; 0-15 are left to
 * the sprites. Each platform maps the codes to its screen.
 */
#ifndef RETRO_TERRAIN_H
#define RETRO_TERRAIN_H

#if defined(__WATCOMC__) && !defined(__386__)
#define RT_FAR __far
#else
#define RT_FAR
#endif

#define RT_ANGLES 1024          /* angle units in a full turn */
#define RT_MAX_COLUMNS 320
#define RT_MAX_DISTANCE 128
#define RT_BANDS 16             /* depth bands of the sprite clip table: z >> 3 */
#define RT_SKY 208
#define RT_SKY_SHADES 32

typedef struct rt_map {
    const unsigned char RT_FAR* height;
    const unsigned char RT_FAR* surface;
    int size;                   /* 64, 128 or 256 */
    int water;                  /* water level */
    int wade;                   /* deepest water that can be walked through */
} rt_map;

typedef struct rt_view {
    unsigned char RT_FAR* pixels;   /* width * height colour codes */
    int width, height;              /* columns up to RT_MAX_COLUMNS */
    int distance;                   /* draw distance in cells, up to RT_MAX_DISTANCE */
    int scale;                      /* rows for one height unit at one cell of distance */
} rt_view;

typedef struct rt_camera {
    unsigned short x, y;        /* cells in 8.8 fixed point; wraps with the map */
    int angle;                  /* 0..1023, 0 = +x, 256 = +y */
    int eye;                    /* camera height in height units */
    int horizon;                /* screen row of the horizon (look up and down) */
} rt_camera;

int rt_sin(int angle);          /* 256 = 1.0 */
int rt_cos(int angle);

/* Call once, and again when the width, scale or distance of the view changes. */
void rt_setup(const rt_view* view);
void rt_render(const rt_map* map, const rt_view* view, const rt_camera* camera);

/* Ground height at a position, the water surface over water. */
int rt_ground(const rt_map* map, unsigned short x, unsigned short y);
int rt_walkable(const rt_map* map, unsigned short from_x, unsigned short from_y, unsigned short x, unsigned short y);

/*
 * A billboard standing on the ground at (x, y), drawn after rt_render, far ones first: source is width * height
 * palette indices, key is transparent. tall = its height in height units. Hidden by hills nearer than itself.
 * Returns the screen column of its middle, or -1 when nothing of it can be seen.
 */
int rt_billboard(const rt_view* view, const rt_camera* camera, unsigned short x, unsigned short y, int base,
    const unsigned char* source, int width, int height, int tall, int key);
#endif
