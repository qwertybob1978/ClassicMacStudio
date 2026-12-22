/* Include after the game engine. A game supplies init, step and draw. */
int main(void)
{
    int redraw;
    unsigned int input;
    if (!OPEN(GAME_TITLE)) return 1;
#if RETRO_GRAPHICS
    define_art();
#endif
    retro_input_init(&cfg_controls);
    game_init();
    game_draw();
    PRESENT();
    while (ending < 0) {
        retro_input_poll();
#ifdef RETRO_TEST_HOOKS
        if (retro_input_key() == RETRO_QUIT) break;
#endif
        input = retro_input_actions(1);
        if (retro_input_quit() || HAS(quit)) {
            ending = GAME_QUIT;
            redraw = 1;
        } else {
            redraw = game_step(input);
        }
        if (redraw || retro_input_key() == RETRO_REDRAW) game_draw();
#ifdef WORKSHOP_UNTIMED
        if (input) SOUND_TICK();
#else
        SOUND_TICK();
#endif
        PRESENT();
    }
#ifndef RETRO_TEST_HOOKS
    if (ending == GAME_WIN || ending == GAME_LOSE) {
        int hold = 0;
        SFX(ending == GAME_WIN ? VICTORY : DEFEAT);
        while (hold < 45 || retro_input_key() == 0 || retro_input_key() == RETRO_REDRAW) {
            retro_input_poll();
            if (retro_input_quit()) break;
            SOUND_TICK();
            PRESENT();
            if (hold < 45) ++hold;
        }
    }
#endif
    CLOSE();
    return 0;
}
