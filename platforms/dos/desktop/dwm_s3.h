#ifndef DWM_S3_H
#define DWM_S3_H

/*
 * The S3 drawing engine (dwm_s3.c), used by dwm_video.c to move rectangles of the screen on the card itself in the
 * 256 colour modes. PC only.
 */

/* After a 256 colour mode of the given width (640 or 800) is set. 0 when the card is not an S3. */
int dwm_s3_start(unsigned width);
/* Copies a rectangle that lies on the screen to a place on the screen; they may overlap. 0 when nothing was done. */
int dwm_s3_copy(int x, int y, int width, int height, int to_x, int to_y);

#endif
