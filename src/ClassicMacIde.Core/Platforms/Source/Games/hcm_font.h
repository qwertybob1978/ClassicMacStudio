/* Original 3x5 glyphs for VIC-II multicolour text. The fourth pixel is spacing. */
static const unsigned char hcm_glyphs[][5] = {
    {2,5,7,5,5}, {6,5,6,5,6}, {3,4,4,4,3}, {6,5,5,5,6}, {7,4,6,4,7},
    {7,4,6,4,4}, {3,4,5,5,3}, {5,5,7,5,5}, {7,2,2,2,7}, {1,1,1,5,2},
    {5,5,6,5,5}, {4,4,4,4,7}, {5,7,7,5,5}, {5,7,7,7,5}, {2,5,5,5,2},
    {6,5,6,4,4}, {2,5,5,7,3}, {6,5,6,5,5}, {3,4,2,1,6}, {7,2,2,2,2},
    {5,5,5,5,7}, {5,5,5,5,2}, {5,5,7,7,5}, {5,5,2,5,5}, {5,5,2,2,2},
    {7,1,2,4,7},
    {7,5,5,5,7}, {2,6,2,2,7}, {6,1,2,4,7}, {6,1,2,1,6}, {5,5,7,1,1},
    {7,4,6,1,6}, {3,4,6,5,2}, {7,1,2,2,2}, {2,5,2,5,2}, {2,5,3,1,6},
};

static unsigned char hcm_glyph_row(unsigned char c, unsigned char row)
{
    unsigned char bits = 0;
    if (row < 1 || row > 5) return 0;
    --row;
    if (c >= 'A' && c <= 'Z') c += 'a' - 'A';
    if (c >= 'a' && c <= 'z') bits = hcm_glyphs[c - 'a'][row];
    else if (c >= '0' && c <= '9') bits = hcm_glyphs[26 + c - '0'][row];
    else {
        switch (c) {
        case '.': bits = row == 4 ? 2 : 0; break;
        case ':': bits = row == 1 || row == 3 ? 2 : 0; break;
        case ',': bits = row == 3 ? 2 : row == 4 ? 4 : 0; break;
        case '\'': bits = row == 0 ? 2 : 0; break;
        case '-': bits = row == 2 ? 7 : 0; break;
        case '/': bits = row < 2 ? 1 : row == 2 ? 2 : 4; break;
        case '[': bits = row == 0 || row == 4 ? 6 : 4; break;
        case ']': bits = row == 0 || row == 4 ? 3 : 1; break;
        case '?': {
            static const unsigned char question[] = {6,1,2,0,2};
            bits = question[row];
            break;
        }
        }
    }
    return ((bits & 4) << 4) | ((bits & 2) << 3) | ((bits & 1) << 2);
}
