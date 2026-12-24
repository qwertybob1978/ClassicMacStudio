/* retro_terrain.c - see retro_terrain.h. Assets/TerrainRenderer.cs repeats this arithmetic exactly. */
#include "retro_terrain.h"

/* sin of the first quarter turn, 256 = 1.0 */
static const short quarter[257] = {
    0,2,3,5,6,8,9,11,13,14,16,17,19,20,22,24,25,27,28,30,31,33,34,36,38,39,41,42,44,45,47,48,
    50,51,53,55,56,58,59,61,62,64,65,67,68,70,71,73,74,76,77,79,80,82,83,85,86,88,89,91,92,94,95,97,
    98,99,101,102,104,105,107,108,109,111,112,114,115,117,118,119,121,122,123,125,126,128,129,130,132,133,134,136,137,138,140,141,
    142,144,145,146,147,149,150,151,152,154,155,156,157,159,160,161,162,164,165,166,167,168,170,171,172,173,174,175,177,178,179,180,
    181,182,183,184,185,186,188,189,190,191,192,193,194,195,196,197,198,199,200,201,202,203,204,205,206,207,207,208,209,210,211,212,
    213,214,215,215,216,217,218,219,220,220,221,222,223,224,224,225,226,227,227,228,229,229,230,231,231,232,233,233,234,235,235,236,
    237,237,238,238,239,239,240,241,241,242,242,243,243,244,244,245,245,245,246,246,247,247,248,248,248,249,249,249,250,250,250,251,
    251,251,252,252,252,252,253,253,253,253,254,254,254,254,254,255,255,255,255,255,255,255,256,256,256,256,256,256,256,256,256,256,
    256,
};

int rt_sin(int angle)
{
    int a = angle & (RT_ANGLES - 1), q = a >> 8, i = a & 255, v;
    if (q & 1) i = 256 - i;
    v = quarter[i];
    return q & 2 ? -v : v;
}

int rt_cos(int angle) { return rt_sin(angle + 256); }

static int column_angle[RT_MAX_COLUMNS];
static int column_stretch[RT_MAX_COLUMNS];          /* 1 / cos of the column's angle, 256 = 1: no fish eye */
static unsigned short proj[RT_MAX_DISTANCE + 1];    /* scale * 256 / z */
static int clip[RT_MAX_COLUMNS][RT_BANDS];          /* the lowest free row of a column before each depth band */

void rt_setup(const rt_view* view)
{
    int x, z, half = view->width;                   /* 2x + 1 - width runs over -width .. width */
    for (x = 0; x < view->width; ++x) {
        int k = 2 * x + 1 - view->width, size = k < 0 ? -k : k, a = 0;
        /* a sixty degree view: tan(angle) = tan(30) * k / width, tan(30) = 148 / 256 */
        while (a < 128 && (long)rt_sin(a) * 256 * half < (long)rt_cos(a) * 148 * size) ++a;
        column_angle[x] = k < 0 ? -a : a;
        column_stretch[x] = (int)(65536L / rt_cos(a));
    }
    proj[0] = 0;
    for (z = 1; z <= RT_MAX_DISTANCE; ++z) {
        long p = (long)view->scale * 256 / z;
        proj[z] = (unsigned short)(p > 32000L ? 32000L : p);
    }
}

static unsigned int cell(const rt_map* map, unsigned short x, unsigned short y)
{
    unsigned int mask = (unsigned int)map->size - 1;
    return ((unsigned int)(y >> 8) & mask) * (unsigned int)map->size + ((unsigned int)(x >> 8) & mask);
}

int rt_ground(const rt_map* map, unsigned short x, unsigned short y)
{
    int h = map->height[cell(map, x, y)];
    return h < map->water ? map->water : h;
}

int rt_walkable(const rt_map* map, unsigned short from_x, unsigned short from_y, unsigned short x, unsigned short y)
{
    int was = map->height[cell(map, from_x, from_y)], now = map->height[cell(map, x, y)];
    if (now < map->water - map->wade) return 0;
    return now - was <= 14;                         /* a cliff cannot be climbed; any drop is fine */
}

/* the two statements the frame rate hangs on, in assembler on the 16-bit DOS compiler */
#if defined(__WATCOMC__) && !defined(__386__)
static int rt_project(int drop, int scale);             /* (int)((long)drop * scale >> 8) */
#pragma aux rt_project = "imul dx" "mov al,ah" "mov ah,dl" parm [ax] [dx] value [ax] modify [dx];
static void rt_span(unsigned char __far* out, unsigned char colour, int stride, int count);
#pragma aux rt_span = "again: mov es:[di],al" "add di,bx" "loop again" parm [es di] [al] [bx] [cx] modify [di cx];
#else
#define rt_project(drop, scale) ((int)((long)(drop) * (long)(scale) >> 8))
static void rt_span(unsigned char RT_FAR* out, unsigned char colour, int stride, int count)
{
    for (; count; --count, out += stride) *out = colour;
}
#endif

void rt_render(const rt_map* map, const rt_view* view, const rt_camera* camera)
{
    int x, width = view->width, rows = view->height, far_end = view->distance;
    for (x = 0; x < width; ++x) {
        int a = camera->angle + column_angle[x];
        int dx = (int)((long)rt_cos(a) * column_stretch[x] >> 8), dy = (int)((long)rt_sin(a) * column_stretch[x] >> 8);
        unsigned short px = (unsigned short)(camera->x + dx), py = (unsigned short)(camera->y + dy);
        int step_x = dx, step_y = dy, z = 1, dz = 1, top = rows, band = 0, y;
        unsigned char RT_FAR* out;
        while (z <= far_end) {
            unsigned int at = cell(map, px, py);
            int h = map->height[at], sy;
            while (band < (z >> 3) && band < RT_BANDS) clip[x][band++] = top;
            if (h < map->water) h = map->water;
            sy = camera->horizon + rt_project(camera->eye - h, (int)proj[z]);
            if (sy < top) {
                unsigned char s = map->surface[at], colour;
                int shade = (s & 31) - (z >> 4);
                if (shade < 0) shade = 0;
                colour = (unsigned char)(16 + ((s >> 5) - 1) * 32 + shade);
                if (sy < 0) sy = 0;
                out = view->pixels + (unsigned int)sy * (unsigned int)width + x;
                rt_span(out, colour, width, top - sy);
                top = sy;
                if (!top) break;
            }
            while (dz < 1 + (z >> 5)) { ++dz; step_x += dx; step_y += dy; }
            z += dz;
            px = (unsigned short)(px + step_x);
            py = (unsigned short)(py + step_y);
        }
        while (band < RT_BANDS) clip[x][band++] = top;
        /* the sky, darkest at the top of the view, brightest at the horizon */
        out = view->pixels + x;
        for (y = 0; y < top; ++y, out += width) {
            int n = RT_SKY_SHADES - 1 - ((camera->horizon - y) >> 2);
            if (n < 0) n = 0;
            if (n >= RT_SKY_SHADES) n = RT_SKY_SHADES - 1;
            *out = (unsigned char)(RT_SKY + n);
        }
    }
}

int rt_billboard(const rt_view* view, const rt_camera* camera, unsigned short x, unsigned short y, int base,
    const unsigned char* source, int width, int height, int tall, int key)
{
    long rx = (short)(x - camera->x), ry = (short)(y - camera->y);        /* the short way round the map */
    int c = rt_cos(camera->angle), s = rt_sin(camera->angle);
    long depth = (rx * c + ry * s) >> 8, side = (ry * c - rx * s) >> 8;   /* 8.8 cells */
    int middle, rows, columns, left, top, column, band, z;
    long focal;
    if (depth < 192) return -1;                     /* behind or on top of the camera */
    z = (int)(depth >> 8);
    if (z < 1) z = 1;
    if (z > view->distance) return -1;
    focal = (long)view->width * 222 >> 8;           /* (width / 2) / tan(30) */
    middle = view->width / 2 + (int)(side * focal / depth);
    rows = (int)((long)tall * view->scale * 256 / depth);
    if (rows < 1) return -1;
    if (rows > view->height * 2) rows = view->height * 2;
    columns = (int)((long)rows * width / height * view->width / (view->height * 8 / 5));
    if (columns < 1) columns = 1;
    top = camera->horizon + (int)((long)(camera->eye - base) * view->scale * 256 / depth) - rows;
    left = middle - columns / 2;
    band = z >> 3;
    if (band >= RT_BANDS) band = RT_BANDS - 1;
    if (left + columns <= 0 || left >= view->width) return -1;
    for (column = left < 0 ? 0 : left; column < left + columns && column < view->width; ++column) {
        int sx = (int)((long)(column - left) * width / columns), row, limit = clip[column][band];
        for (row = top < 0 ? 0 : top; row < top + rows && row < limit; ++row) {
            unsigned char p = source[(int)((long)(row - top) * height / rows) * width + sx];
            if (p != key) view->pixels[(unsigned int)row * (unsigned int)view->width + column] = p;
        }
    }
    return middle;
}
