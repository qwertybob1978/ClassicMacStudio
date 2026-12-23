
#ifndef CMS_RETRO_MESH_H
#define CMS_RETRO_MESH_H

#ifndef RETRO_MESH_MAX_VERTS
#if defined(__C64__) || defined(__C128__) || defined(__APPLE2__) || defined(__APPLE2ENH__)
#define RETRO_MESH_MAX_VERTS 64
#else
#define RETRO_MESH_MAX_VERTS 256
#endif
#endif

enum { RETRO_MESH_WIRE, RETRO_MESH_HIDDEN, RETRO_MESH_FLAT };

typedef struct RetroMeshCamera {
    short width, height, focal, near_z, far_z;
} RetroMeshCamera;

typedef struct RetroMesh {
    unsigned short vertices, edges, faces;
    const signed short (*v)[3];
    const unsigned char (*e)[3];
    const unsigned char *f;
} RetroMesh;

typedef struct RetroMeshInstance {
    const RetroMesh *mesh;
    short x, y, z;
    unsigned char ax, ay, az;
} RetroMeshInstance;

extern const signed short retro_mesh_sine[256];
#ifdef RETRO_MESH_QS_TABLE
extern const unsigned short retro_mesh_quarter_square[511];
#endif
#ifdef RETRO_MESH_RECIP_TABLE
extern const unsigned short retro_mesh_recip[256];
#endif
void retro_mesh_set_camera(const RetroMeshCamera *camera);
int retro_mesh_project(const signed short vertex[3], short x, short y, short z,
                       unsigned char ax, unsigned char ay, unsigned char az, short *sx, short *sy);
int retro_mesh_draw(const RetroMesh *mesh, short x, short y, short z,
                    unsigned char ax, unsigned char ay, unsigned char az, unsigned char mode);

#endif
