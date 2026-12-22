/* Include after the game engine. A game supplies init, step and draw. */
int main(void)
{
    int key, redraw;
    unsigned int input;
    if (!OPEN(GAME_TITLE)) return 1;
#if RETRO_GRAPHICS
    define_art();
#endif
    retro_input_init(&cfg_controls);
    game_init();
    retro_music(1);
#ifdef RETRO_SOUND
    if (!cfg_controls_values[cfg_controls_setting_sound])
        retro_sound_key(RETRO_SOUND_MUTE_KEY);
#endif
    game_draw();
    PRESENT();
    while (ending < 0) {
        retro_input_poll();
#ifdef RETRO_TEST_HOOKS
        if (retro_input_key() == RETRO_QUIT) break;
#endif
        key = retro_input_key();
        input = retro_input_actions(1);
        if (key && !retro_sound_key(key)) input = 0;
        if (retro_input_quit() || HAS(quit)) {
            ending = GAME_QUIT;
            redraw = 1;
        } else {
            redraw = game_step(input);
        }
        if (redraw || retro_input_key() == RETRO_REDRAW) game_draw();
        PRESENT();
    }
#ifndef RETRO_TEST_HOOKS
    if (retro_input_key() != RETRO_QUIT) {
        int hold = 0;
        retro_music(0);
        if (ending == GAME_WIN) retro_sfx(SFX_JINGLE_VICTORY);
        else if (ending == GAME_LOSE) retro_sfx(SFX_JINGLE_DEFEAT);
        else retro_sfx(SFX_JINGLE_QUIT);
        for (;;) {
            retro_input_poll();
            key = retro_sound_key(retro_input_key());
            if (retro_input_quit() || (hold == 105 && (ending == GAME_QUIT || (key && key != RETRO_REDRAW)))) break;
            PRESENT();
            if (hold < 105) ++hold;
        }
    }
#endif
    CLOSE();
    return 0;
}
