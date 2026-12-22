
#ifndef CMS_RETRO_INPUT_H
#define CMS_RETRO_INPUT_H

enum { RETRO_CFG_KEYBOARD, RETRO_CFG_JOYSTICK1, RETRO_CFG_JOYSTICK2, RETRO_CFG_MOUSE, RETRO_CFG_PADDLE };
enum { RETRO_CFG_CHOICE, RETRO_CFG_NUMBER, RETRO_CFG_BOOL };
enum { RETRO_CFG_UP = 272, RETRO_CFG_DOWN, RETRO_CFG_LEFT, RETRO_CFG_RIGHT, RETRO_CFG_F1 };
enum { RETRO_CFG_BUTTON1 = 1, RETRO_CFG_BUTTON2, RETRO_CFG_BUTTON3, RETRO_CFG_STICK_UP = 5,
       RETRO_CFG_STICK_DOWN, RETRO_CFG_STICK_LEFT, RETRO_CFG_STICK_RIGHT };

typedef struct RetroCfgBinding {
    unsigned char player, device, action;
    unsigned short code;
} RetroCfgBinding;

typedef struct RetroCfgSetting {
    const char *label;
    const char *const *choices;
    unsigned short min, max, initial;
    unsigned char type;
} RetroCfgSetting;

typedef struct RetroCfg {
    const RetroCfgBinding *bindings;
    const RetroCfgSetting *settings;
    unsigned short *values;
    unsigned short binding_count;
    unsigned char setting_count, min_players, max_players, mode, serial_port;
    unsigned short baud;
} RetroCfg;

void retro_input_init(const RetroCfg *cfg);
void retro_input_poll(void);
unsigned int retro_input_actions(unsigned char player);
int retro_input_quit(void);
int retro_input_pause(void);
int retro_input_key(void);

void retro_options_defaults(const RetroCfg *cfg);
int retro_options_load(const RetroCfg *cfg, const char *path);
int retro_options_save(const RetroCfg *cfg, const char *path);
int retro_options_run(const RetroCfg *cfg);

#endif
