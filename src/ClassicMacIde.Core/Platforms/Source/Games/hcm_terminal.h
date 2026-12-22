/* Small exhibit pictograms for the character-cell editions. */
#define HCM_PICTURE_TITLE 3
#define HCM_PICTURE_MEDIA 4

static void hcm_illustrate(unsigned char picture)
{
    static const char *const exhibits[][3] = {
        { "      .-------.", "      | >_    |___", "      '-------'---'" },
        { "     .-----------.", "    / ::::::::::: /", "    '-----------'" },
        { "     .-----------.", "     |   >_      |", "     '-----^-----'" },
        { "     =============", "       =========", "         =====" },
    };
    unsigned char row;
    if (picture >= HCM_PICTURE_MEDIA) {
        retro_text(4, 6, "+--------+");
        retro_text(4, 7, "|  MEDIA |");
        retro_text(4, 8, "+--------+");
        return;
    }
#ifdef HCM_C128_80
    retro_text(41, 1, "+---- COLLECTION READING ROOM ----+");
    for (row = 0; row < 3; ++row) retro_text(44, 4 + row, exhibits[picture][row]);
    retro_text(41, 9, "   Consult the dossier before");
    retro_text(41, 10, "   taking media to the bench.");
#else
    for (row = 0; row < 3; ++row) retro_text(1, 3 + row, exhibits[picture][row]);
#endif
}
