/* A small program written against SGDK's own library (genesis.h, libmd): a sprite from a rescomp resource that walks with
 * the pad, and a tune and an effect on the PSG.
 *
 * res/resources.res names the resources; res/hero.png is made by the build from assets/sprites/hero.cmsprites (Sprites
 * editor) with the colours of assets/data/md.cmdata (Data editor). tune.h is made from assets/sound/tune.cmsound (Sound
 * editor). Add your own PNG, WAV or VGM files to res/ and name them in resources.res. */
#include <genesis.h>
#include "resources.h"
#include "tune.h"

typedef struct
{
    const u16 *at;
    u16 wait;
    u8 channel;
    u8 loop;
    const u16 *start;
} Track;

static Track tune = {tune_song, 0, 0, 1, tune_song};
static Track effect = {NULL, 0, 1, 0, NULL};

/* One step per video frame: a track is pairs of { frequency in Hz (0 is a rest), frames }, ended by TUNE_END. */
static void step(Track *track)
{
    if (!track->at) return;
    if (track->wait)
    {
        --track->wait;
        return;
    }
    if (track->at[0] == TUNE_END)
    {
        track->at = track->loop ? track->start : NULL;
        if (!track->at || track->at[0] == TUNE_END)
        {
            PSG_setEnvelope(track->channel, PSG_ENVELOPE_MIN);
            track->at = NULL;
            return;
        }
    }
    if (track->at[0])
    {
        PSG_setFrequency(track->channel, track->at[0]);
        PSG_setEnvelope(track->channel, 4);
    }
    else
    {
        PSG_setEnvelope(track->channel, PSG_ENVELOPE_MIN);
    }
    track->wait = track->at[1] ? track->at[1] - 1 : 0;
    track->at += 2;
}

int main(bool hardReset)
{
    s16 x = 152;
    s16 y = 104;
    u16 before = 0;
    Sprite *walker;
    (void)hardReset;

    SPR_init();
    PSG_reset();
    PAL_setPalette(PAL1, hero.palette->data, DMA);
    VDP_drawText("SGDK PROGRAM", 14, 3);
    VDP_drawText("PAD WALKS   A BLIP   START MUSIC", 4, 24);
    walker = SPR_addSprite(&hero, x, y, TILE_ATTR(PAL1, TRUE, FALSE, FALSE));

    while (TRUE)
    {
        const u16 pad = JOY_readJoypad(JOY_1);
        const u16 pressed = pad & ~before;
        bool moving = FALSE;
        before = pad;

        if ((pad & BUTTON_LEFT) && x > 0) { --x; moving = TRUE; SPR_setHFlip(walker, TRUE); }
        if ((pad & BUTTON_RIGHT) && x < 304) { ++x; moving = TRUE; SPR_setHFlip(walker, FALSE); }
        if ((pad & BUTTON_UP) && y > 40) { --y; moving = TRUE; }
        if ((pad & BUTTON_DOWN) && y < 168) { ++y; moving = TRUE; }

        if (pressed & BUTTON_A)
        {
            effect.start = effect.at = tune_effect;
            effect.wait = 0;
        }
        if (pressed & BUTTON_START)
        {
            tune.at = tune.at ? NULL : tune_song;
            tune.wait = 0;
            PSG_setEnvelope(tune.channel, PSG_ENVELOPE_MIN);
        }

        SPR_setPosition(walker, x, y);
        SPR_setAnimAndFrame(walker, 0, moving ? (vtimer >> 3) & 1 : 0);
        step(&tune);
        step(&effect);
        SPR_update();
        SYS_doVBlankProcess();
    }
    return 0;
}
