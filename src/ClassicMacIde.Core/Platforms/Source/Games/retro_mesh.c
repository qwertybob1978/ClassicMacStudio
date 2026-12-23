
#include "retro_mesh.h"
#include "retro_gfx.h"
#include <limits.h>
#include <string.h>

typedef struct { long x, y, z; } Point;
typedef struct { short x, y; } Pixel;

static Point points[RETRO_MESH_MAX_VERTS];
static RetroMeshCamera camera = { 256, 192, 128, 16, 4000 };

void retro_mesh_set_camera(const RetroMeshCamera *value)
{
    camera = *value;
}

static long round_down(long value)
{
    return value < 0 ? -((-value + 255L) >> 8) : value >> 8;
}

#ifdef RETRO_MESH_QS_TABLE
static unsigned short multiply_bytes(unsigned char a, unsigned char b)
{
    /* floor((a+b)^2/4) - floor((a-b)^2/4); the sum and difference have the same parity. */
    unsigned char difference = a > b ? a - b : b - a;
    return retro_mesh_quarter_square[(unsigned)a + b] - retro_mesh_quarter_square[difference];
}
static long rotate_product(long value, long factor)
{
    unsigned long magnitude;
    unsigned char f;
    long product;
    if (factor == 0) return 0;
    if (factor == 256) return value * 256L;
    if (factor == -256) return -value * 256L;
    if (value >= -65535L && value <= 65535L && factor > -256 && factor < 256) {
        magnitude = (unsigned long)(value < 0 ? -value : value);
        f = (unsigned char)(factor < 0 ? -factor : factor);
        product = ((long)multiply_bytes((unsigned char)(magnitude >> 8), f) << 8) +
                  multiply_bytes((unsigned char)magnitude, f);
        return (value < 0) != (factor < 0) ? -product : product;
    }
    return value * factor;
}
#else
#define rotate_product(value, factor) ((value) * (factor))
#endif

static void rotate(long *a, long *b, unsigned char angle)
{
    long s = retro_mesh_sine[angle];
    long c = retro_mesh_sine[(unsigned char)(angle + 64)];
    long next = round_down(rotate_product(*a, c) - rotate_product(*b, s));
    *b = round_down(rotate_product(*a, s) + rotate_product(*b, c));
    *a = next;
}

static void transform(Point *p, const signed short v[3], short x, short y, short z,
                      unsigned char ax, unsigned char ay, unsigned char az)
{
    p->x = v[0]; p->y = v[1]; p->z = v[2];
    rotate(&p->z, &p->x, ay);
    rotate(&p->y, &p->z, ax);
    rotate(&p->x, &p->y, az);
    p->x += x; p->y += y; p->z += z;
}

static long mul_div(long delta, long offset, long range)
{
    unsigned long a = (unsigned long)(delta < 0 ? -delta : delta);
    unsigned long b = (unsigned long)(offset < 0 ? -offset : offset);
    unsigned long c = (unsigned long)(range < 0 ? -range : range);
    long result = (long)(a * b / c);
    return ((delta < 0) ^ (offset < 0) ^ (range < 0)) ? -result : result;
}

static long divide(long numerator, long depth)
{
#ifdef RETRO_MESH_RECIP_TABLE
    if (depth == 1) return numerator;
    if (depth > 1 && depth < 256) {
        unsigned long value = numerator < 0 ? 0UL - (unsigned long)numerator : (unsigned long)numerator;
        unsigned long quotient = 0, remainder = 0, q;
        int shift;
        /* A 16-bit numerator fits the reciprocal product in 32 bits. The floor reciprocal
         * underestimates the exact quotient by at most one for value < 65536. */
        if (value <= 65535UL) {
            q = (value * retro_mesh_recip[depth]) >> 16;
            if (value - q * (unsigned long)depth >= (unsigned long)depth) ++q;
            return numerator < 0 ? -(long)q : (long)q;
        }
#if ULONG_MAX > 0xffffffffUL
        if (value > 0xffffffffUL) return numerator / depth; /* wider host long */
#endif
        for (shift = 24; shift >= 0; shift -= 8) {
            remainder = (remainder << 8) | ((value >> shift) & 255UL);
            q = (remainder * retro_mesh_recip[depth]) >> 16;
            remainder -= q * (unsigned long)depth;
            if (remainder >= (unsigned long)depth) { ++q; remainder -= (unsigned long)depth; }
            quotient = (quotient << 8) | q;
        }
        return numerator < 0 ? -(long)quotient : (long)quotient;
    }
#endif
    return numerator / depth;
}

static short clamp_pixel(long value)
{
    if (value < -32767L) return -32767;
    if (value > 32767L) return 32767;
    return (short)value;
}

static void project(const Point *p, Pixel *pixel)
{
    pixel->x = clamp_pixel(camera.width / 2 + divide(p->x * camera.focal, p->z));
    pixel->y = clamp_pixel(camera.height / 2 - divide(p->y * camera.focal, p->z));
}

int retro_mesh_project(const signed short vertex[3], short x, short y, short z,
                       unsigned char ax, unsigned char ay, unsigned char az, short *sx, short *sy)
{
    Point p;
    Pixel pixel;
    transform(&p, vertex, x, y, z, ax, ay, az);
    if (p.z < camera.near_z || p.z > camera.far_z) return 0;
    project(&p, &pixel);
    *sx = pixel.x; *sy = pixel.y;
    return 1;
}

static void at_depth(const Point *a, const Point *b, long plane, Point *p)
{
    p->x = a->x + mul_div(b->x - a->x, plane - a->z, b->z - a->z);
    p->y = a->y + mul_div(b->y - a->y, plane - a->z, b->z - a->z);
    p->z = plane;
}

static int inside(const Point *p, long plane, int lower_plane)
{
    return lower_plane ? p->z >= plane : p->z <= plane;
}

static int clip_depth(Point *a, Point *b, long plane, int lower_plane)
{
    int ia = inside(a, plane, lower_plane);
    int ib = inside(b, plane, lower_plane);
    if (!ia && !ib) return 0;
    if (!ia) at_depth(a, b, plane, a);
    else if (!ib) at_depth(b, a, plane, b);
    return 1;
}

static int clip_code(const Pixel *p)
{
    return (p->x < 0 ? 1 : p->x >= camera.width ? 2 : 0) |
           (p->y < 0 ? 4 : p->y >= camera.height ? 8 : 0);
}

static int clip_screen(Pixel *a, Pixel *b)
{
    int ca, cb, code;
    Pixel p;
    for (;;) {
        ca = clip_code(a); cb = clip_code(b);
        if (!(ca | cb)) return 1;
        if (ca & cb) return 0;
        code = ca ? ca : cb;
        if (code & 12) {
            p.y = (short)(code & 4 ? 0 : camera.height - 1);
            p.x = (short)(a->x + mul_div((long)b->x - a->x, (long)p.y - a->y, (long)b->y - a->y));
        } else {
            p.x = (short)(code & 1 ? 0 : camera.width - 1);
            p.y = (short)(a->y + mul_div((long)b->y - a->y, (long)p.x - a->x, (long)b->x - a->x));
        }
        if (ca) *a = p; else *b = p;
    }
}

#if RETRO_MESH_MAX_VERTS > 64
#define POLY_MAX 18
static Point input[POLY_MAX], scratch[POLY_MAX];
static Pixel polygon[POLY_MAX];
static unsigned char edge_flags[512];
static long depths[256];
static const unsigned char *faces[256];

static int clip_polygon(const Point *from, Point *to, int count, long plane, int lower_plane)
{
    int i, writes = 0, previous_inside, current_inside;
    Point previous, current;
    if (!count) return 0;
    previous = from[count - 1]; previous_inside = inside(&previous, plane, lower_plane);
    for (i = 0; i < count; ++i) {
        current = from[i]; current_inside = inside(&current, plane, lower_plane);
        if (current_inside != previous_inside) at_depth(&previous, &current, plane, &to[writes++]);
        if (current_inside) to[writes++] = current;
        previous = current; previous_inside = current_inside;
    }
    return writes;
}

static int facing(int count)
{
    int i;
    long upper = 0, lower = 0, term;
    Pixel a, b;
    for (i = 0; i < count; ++i) {
        a = polygon[i]; b = polygon[(i + 1) % count];
        term = (long)a.x * b.y - (long)b.x * a.y;
        upper += term / 65536L;
        lower += term % 65536L;
    }
    upper += lower / 65536L;
    return upper > 0 || (upper == 0 && lower % 65536L > 0);
}

static void fill(int count, unsigned char color)
{
    short intersections[POLY_MAX], x, min_y, max_y, y, left, right;
    int i, j, n;
    Pixel a, b, swap;
    min_y = max_y = polygon[0].y;
    for (i = 1; i < count; ++i) {
        if (polygon[i].y < min_y) min_y = polygon[i].y;
        if (polygon[i].y > max_y) max_y = polygon[i].y;
    }
    if (min_y < 0) min_y = 0;
    if (max_y > camera.height) max_y = camera.height;
    for (y = min_y; y < max_y; ++y) {
        n = 0;
        for (i = 0; i < count; ++i) {
            a = polygon[i]; b = polygon[(i + 1) % count];
            if (a.y > b.y) { swap = a; a = b; b = swap; }
            if (a.y <= y && y < b.y) {
                x = (short)(a.x + mul_div((long)b.x - a.x, (long)y - a.y, (long)b.y - a.y));
                for (j = n; j > 0 && intersections[j - 1] > x; --j) intersections[j] = intersections[j - 1];
                intersections[j] = x;
                ++n;
            }
        }
        for (i = 0; i + 1 < n; i += 2) {
            left = intersections[i] < 0 ? 0 : intersections[i];
            right = intersections[i + 1] >= camera.width ? camera.width - 1 : intersections[i + 1];
            if (left <= right) retro_gfx_fill(left, y, (short)(right - left + 1), 1, color);
        }
    }
}

static void draw_faces(const RetroMesh *mesh, unsigned char mode)
{
    const unsigned char *face = mesh->f;
    unsigned int i, j, n, e, a, b;
    int count, front;
    long depth;
    memset(edge_flags, 0, mesh->edges);
    for (i = 0; i < mesh->faces; ++i) {
        n = face[0];
        depth = 0;
        for (j = 0; j < n; ++j) depth += points[face[j + 2]].z;
        depth = divide(depth, n);
        for (j = i; j > 0 && depths[j - 1] < depth; --j) {
            depths[j] = depths[j - 1]; faces[j] = faces[j - 1];
        }
        depths[j] = depth; faces[j] = face;
        face += n + 2;
    }
    for (i = 0; i < mesh->faces; ++i) {
        face = faces[i]; n = face[0];
        for (j = 0; j < n; ++j) input[j] = points[face[j + 2]];
        count = clip_polygon(input, scratch, n, camera.near_z, 1);
        count = clip_polygon(scratch, input, count, camera.far_z, 0);
        for (j = 0; j < (unsigned int)count; ++j) project(&input[j], &polygon[j]);
        front = count >= 3 && facing(count);
        if (front && mode == RETRO_MESH_FLAT) fill(count, face[1]);
        for (j = 0; j < n; ++j) {
            a = face[j + 2]; b = face[(j + 1) % n + 2];
            for (e = 0; e < mesh->edges; ++e)
                if ((mesh->e[e][0] == a && mesh->e[e][1] == b) || (mesh->e[e][0] == b && mesh->e[e][1] == a))
                    edge_flags[e] |= front ? 2 : 1;
        }
    }
}
#endif

int retro_mesh_draw(const RetroMesh *mesh, short x, short y, short z,
                    unsigned char ax, unsigned char ay, unsigned char az, unsigned char mode)
{
    unsigned int i;
    int lines = 0;
    Point a, b;
    Pixel pa, pb;
    if (mesh->vertices > RETRO_MESH_MAX_VERTS) return 0;
    for (i = 0; i < mesh->vertices; ++i) transform(&points[i], mesh->v[i], x, y, z, ax, ay, az);
#if RETRO_MESH_MAX_VERTS > 64
    if (mode != RETRO_MESH_WIRE) draw_faces(mesh, mode);
#else
    (void)mode;
#endif
    for (i = 0; i < mesh->edges; ++i) {
#if RETRO_MESH_MAX_VERTS > 64
        if (mode != RETRO_MESH_WIRE && edge_flags[i] == 1) continue;
#endif
        a = points[mesh->e[i][0]]; b = points[mesh->e[i][1]];
        if (!clip_depth(&a, &b, camera.near_z, 1) || !clip_depth(&a, &b, camera.far_z, 0)) continue;
        project(&a, &pa); project(&b, &pb);
        if (clip_screen(&pa, &pb)) {
            retro_gfx_line(pa.x, pa.y, pb.x, pb.y, mesh->e[i][2]);
            ++lines;
        }
    }
    return lines;
}
