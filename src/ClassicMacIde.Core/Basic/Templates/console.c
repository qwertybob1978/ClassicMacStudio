/* {name}: a portable text program on retro_console.h. The same source builds for every machine with a backend. */
#include "retro_console.h"
#include "retro_random.h"

int main(void)
{
    static char name[24];
    static int die;

    rcon_open();
    rcon_clear();
    rcon_write("Hello from {name}!\n\nWhat is your name? ");
    rcon_read_line(name, sizeof(name));
    rrnd_seed(rcon_entropy());
    die = rrnd_below(6) + 1;
    rcon_write("Nice to meet you, ");
    rcon_write(name);
    rcon_write(".\nThe die shows ");
    rcon_put((char)('0' + die));
    rcon_write(".\nPress a key.\n");
    rcon_wait_key();
    rcon_close();
    return 0;
}
