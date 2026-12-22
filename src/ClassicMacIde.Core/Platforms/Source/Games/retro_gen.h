
#ifndef CMS_RETRO_GEN_H
#define CMS_RETRO_GEN_H

typedef struct RetroGenStep { unsigned char op, a, b, c, d, e, f; } RetroGenStep;
typedef struct RetroGenCheck { unsigned char op, a, b; } RetroGenCheck;
typedef struct RetroGenObject { unsigned char type, x, y; } RetroGenObject;

typedef struct RetroGenDoc {
    unsigned char width, height, wall, floor, door, stairs, water, hill;
    unsigned char step_count, check_count;
    const RetroGenStep *steps;
    const RetroGenCheck *checks;
} RetroGenDoc;

void retro_gen_seed(unsigned int seed);
int retro_gen_run(const RetroGenDoc *doc, unsigned char *tiles, RetroGenObject *objects, unsigned char max_objects);
int retro_gen_start(const RetroGenDoc *doc, const unsigned char *tiles);
unsigned char retro_gen_object_count(void);
unsigned short retro_gen_last_seed(void);

#endif
