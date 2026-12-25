namespace ClassicMacIde.Core.CodeAssist;

/// <summary>
/// Curated names and signatures of the libraries a ClassicStudio project can use, written for this IDE (names and
/// signatures of public APIs plus short descriptions in our own words). Each section applies to some platforms; the
/// platform id is the one of <see cref="Platforms.RetroPlatform"/> (mac, dos-x86, amiga, c64, c64u, apple2, cpm-z80, c128).
/// To support a new platform or library, add a section here (see the developer manual, "Code assistance").
/// </summary>
public static class SymbolCatalog
{
    /// <summary>One header or library: where it applies, how it is included and its entries ("prototype | description").</summary>
    public sealed record Section(string Id, string Header, string[] Platforms, bool IsGameLibrary, string[] Entries, string[] Macros);

    private static readonly string[] AllPlatforms = [];
    private static readonly string[] Commodore = ["c64", "c64u", "c128"];
    private static readonly string[] PetwinPlatforms = ["c64", "c64u", "c128", "atari8", "zx-spectrum", "vic20"];
    private static readonly string[] Cc65 = ["c64", "c64u", "c128", "apple2", "atari8", "vic20", "pet", "plus4", "oric"];

    public static IReadOnlyList<Section> Sections { get; } =
    [
        new("libc-stdio", "stdio.h", AllPlatforms, false,
        [
            "int printf(const char *format, ...) | Print formatted text to the console.",
            "int sprintf(char *buffer, const char *format, ...) | Format text into a buffer (no size limit: keep the buffer big enough).",
            "int snprintf(char *buffer, size_t size, const char *format, ...) | Format text into a buffer of a given size where the library has it.",
            "int puts(const char *text) | Print a string and a newline.",
            "int putchar(int c) | Print one character.",
            "int getchar(void) | Read one character from the keyboard.",
            "FILE *fopen(const char *path, const char *mode) | Open a file; returns NULL on failure.",
            "int fclose(FILE *file) | Close a file.",
            "size_t fread(void *buffer, size_t size, size_t count, FILE *file) | Read items from a file.",
            "size_t fwrite(const void *buffer, size_t size, size_t count, FILE *file) | Write items to a file.",
            "int fprintf(FILE *file, const char *format, ...) | Print formatted text to a file.",
            "char *fgets(char *buffer, int size, FILE *file) | Read a line from a file.",
        ],
        ["NULL", "EOF"]),
        new("libc-stdlib", "stdlib.h", AllPlatforms, false,
        [
            "void *malloc(size_t size) | Allocate memory; returns NULL when the heap is exhausted. Heaps are tiny on 8-bit targets.",
            "void *calloc(size_t count, size_t size) | Allocate zeroed memory.",
            "void *realloc(void *pointer, size_t size) | Resize an allocation.",
            "void free(void *pointer) | Release an allocation.",
            "int abs(int value) | Absolute value.",
            "int rand(void) | Pseudo-random number; seed it with srand.",
            "void srand(unsigned seed) | Seed the random generator.",
            "int atoi(const char *text) | Convert text to an int.",
            "long atol(const char *text) | Convert text to a long.",
            "void exit(int status) | End the program.",
        ],
        ["EXIT_SUCCESS", "EXIT_FAILURE", "RAND_MAX"]),
        new("libc-string", "string.h", AllPlatforms, false,
        [
            "size_t strlen(const char *text) | Length of a string.",
            "char *strcpy(char *to, const char *from) | Copy a string (no bounds check).",
            "char *strncpy(char *to, const char *from, size_t count) | Copy at most count characters.",
            "char *strcat(char *to, const char *from) | Append a string.",
            "int strcmp(const char *a, const char *b) | Compare two strings; 0 means equal.",
            "int strncmp(const char *a, const char *b, size_t count) | Compare the first count characters.",
            "char *strchr(const char *text, int c) | Find a character in a string.",
            "char *strstr(const char *text, const char *part) | Find a substring.",
            "void *memcpy(void *to, const void *from, size_t count) | Copy bytes (areas must not overlap).",
            "void *memmove(void *to, const void *from, size_t count) | Copy bytes, overlap allowed.",
            "void *memset(void *area, int value, size_t count) | Fill bytes with a value.",
            "int memcmp(const void *a, const void *b, size_t count) | Compare bytes.",
        ],
        []),
        new("libc-ctype", "ctype.h", AllPlatforms, false,
        [
            "int isdigit(int c) | True for 0-9.",
            "int isalpha(int c) | True for letters.",
            "int isalnum(int c) | True for letters and digits.",
            "int isspace(int c) | True for white space.",
            "int toupper(int c) | Upper-case letter.",
            "int tolower(int c) | Lower-case letter.",
        ],
        []),
        new("libc-stdint", "stdint.h", AllPlatforms, false, [], ["uint8_t", "uint16_t", "uint32_t", "int8_t", "int16_t", "int32_t"]),

        // Game libraries shipped with ClassicStudio.
        new("retro-gfx", "retro_gfx.h", AllPlatforms, true,
        [
            "int retro_gfx_open(const char *title) | Enter the graphics mode or open the window; 0 means success.",
            "void retro_gfx_close(void) | Leave the graphics mode.",
            "void retro_gfx_get_info(RetroGfxInfo *info) | Fill in the native resolution, colours and sprite kind of this target.",
            "void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64]) | Define an 8x8 tile from 64 colour values.",
            "void retro_gfx_clear(unsigned char color) | Clear the logical screen to one colour.",
            "void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id) | Put a tile in a cell of the 32x24 grid.",
            "void retro_gfx_fill(short x, short y, short w, short h, unsigned char color) | Fill a rectangle in logical pixels.",
            "void retro_gfx_frame(short x, short y, short w, short h, unsigned char color) | Draw a rectangle outline.",
            "void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color) | Draw a line.",
            "void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text) | Draw text in 8x8 cells; pad with spaces to erase old text.",
            "void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id) | Place a sprite; id 255 hides the slot.",
            "void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles) | Place a sprite made of several tiles.",
            "void retro_gfx_present(void) | Show the frame; waits for the next refresh where the target has one.",
            "void retro_gfx_beep(void) | Make a short beep.",
            "void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise) | Start a tone (MIDI note) on a voice; note 0 silences it.",
            "int retro_gfx_poll_key(void) | Next key press, or 0 when none is waiting.",
            "int retro_gfx_input_key(void) | Next key press for game input (honours physical key state where available).",
            "int retro_gfx_mouse(RetroGfxMouse *mouse) | Read the mouse; returns 1 when a mouse is present.",
            "void retro_gfx_mouse_show(int visible) | Show or hide the pointer arrow.",
        ],
        ["RETRO_GFX_WIDTH", "RETRO_GFX_HEIGHT", "RETRO_GFX_COLS", "RETRO_GFX_ROWS", "RETRO_GFX_MAX_TILES", "RETRO_GFX_MAX_SPRITES", "RETRO_GFX_VOICES", "RETRO_TRANSPARENT"]),
        new("retro-game", "retro_game.h", AllPlatforms, true,
        [
            "int retro_open(const char *title) | Open the simple text-cell screen of the portable game layer.",
            "void retro_close(void) | Close the portable screen.",
            "void retro_clear(void) | Clear the text-cell screen.",
            "void retro_text(unsigned char x, unsigned char y, const char *text) | Draw text at a cell.",
            "void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback) | Draw an 8x8 tile; fallback is the character used on text-only targets.",
            "void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback) | Draw a sprite image at a cell.",
            "void retro_wait_frame(void) | Wait for the next frame.",
            "void retro_beep(void) | Make a short beep.",
            "int retro_poll_key(void) | Next key press, or 0 when none is waiting.",
            "int retro_mouse_click(unsigned char *x, unsigned char *y) | Read a mouse click as a cell position; returns 1 on a click.",
        ],
        []),
        new("retro-input", "retro_input.h", AllPlatforms, true,
        [
            "void retro_input_init(const RetroCfg *cfg) | Set up key bindings from the game's Config asset.",
            "void retro_input_poll(void) | Read the keys once per frame.",
            "unsigned int retro_input_actions(unsigned char player) | Bit mask of the actions held by a player.",
            "int retro_input_quit(void) | Nonzero when the player asked to quit.",
            "int retro_input_pause(void) | Nonzero when the player asked to pause.",
            "int retro_input_key(void) | Last key press as a key code.",
            "int retro_options_run(const RetroCfg *cfg) | Show the options screen of the Config asset.",
            "int retro_options_load(const RetroCfg *cfg, const char *path) | Load saved options.",
            "int retro_options_save(const RetroCfg *cfg, const char *path) | Save the options.",
        ],
        []),
        new("retro-gen", "retro_gen.h", AllPlatforms, true,
        [
            "void retro_gen_seed(unsigned int seed) | Seed the level generator.",
            "int retro_gen_run(const RetroGenDoc *doc, unsigned char *tiles, RetroGenObject *objects, unsigned char max_objects) | Run a Generator asset into a tile buffer.",
            "unsigned char retro_gen_object_count(void) | Objects placed by the last run.",
            "unsigned short retro_gen_last_seed(void) | Seed used by the last run.",
        ],
        []),
        new("retro-mesh", "retro_mesh.h", AllPlatforms, true,
        [
            "void retro_mesh_set_camera(const RetroMeshCamera *camera) | Set the camera of the wireframe renderer.",
        ],
        []),

        // Commodore 64 window libraries.
        new("gfxwin", "gfxwin.h", Commodore, true,
        [
            "int gw_init(void) | Enter the graphics mode of the window toolkit; 0 means success.",
            "void gw_done(void) | Leave the graphics mode.",
            "unsigned gw_text_width(const char *s) | Pixels a text needs.",
            "void gw_clip(unsigned x, unsigned y, unsigned w, unsigned h) | Limit drawing to a rectangle.",
            "void gw_unclip(void) | Remove the clip rectangle.",
            "void gw_win_show(gw_win *win) | Show a window and paint it.",
            "void gw_win_hide(gw_win *win) | Hide a window and repaint what was under it.",
            "void gw_win_raise(gw_win *win) | Bring a window to the front.",
            "void gw_repaint(unsigned x, unsigned y, unsigned w, unsigned h) | Repaint a screen rectangle.",
            "gw_win *gw_top(void) | The window on top.",
            "void gw_widget_draw(gw_widget *w) | Redraw one widget.",
            "void gw_set_text(gw_widget *w, const char *text) | Change a widget's text and redraw it.",
            "void gw_set_value(gw_widget *w, int value) | Set a slider, progress bar or list value.",
            "int gw_get_value(const gw_widget *w) | Read a widget's value.",
            "void gw_set_checked(gw_widget *w, unsigned char checked) | Check or uncheck a check box or radio button.",
            "unsigned char gw_is_checked(const gw_widget *w) | 1 when checked.",
            "void gw_set_enabled(gw_widget *w, unsigned char enabled) | Enable or disable a widget.",
            "void gw_set_sel(gw_widget *w, unsigned char sel) | Select an item of a list or drop-down.",
            "void gw_focus(gw_widget *w) | Give a widget the keyboard focus.",
            "void gw_run(void) | Run the event loop until gw_quit().",
            "void gw_quit(void) | Leave the event loop.",
            "void gw_msgbox(const char *title, const char *message) | Show a message box and wait.",
            "unsigned char gw_confirm(const char *title, const char *message) | Ask a yes/no question; 1 means yes.",
        ],
        ["gw_idle", "gw_screen_w", "gw_screen_h"]),
        new("petwin", "petwin.h", PetwinPlatforms, true,
        [
            "void pw_init(unsigned char mode, unsigned char charset) | Start the text-mode window toolkit.",
            "void pw_done(void) | Leave the toolkit.",
            "void pw_theme_default(void) | Use the default colours.",
            "void pw_theme_mono(unsigned char fg) | Use a one-colour theme.",
            "void pw_put(unsigned char x, unsigned char y, unsigned char sc, unsigned char role) | Put one screen-code character.",
            "void pw_fill(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char sc, unsigned char role) | Fill a rectangle with a character.",
            "void pw_text(unsigned char x, unsigned char y, const char *s, unsigned char maxw, unsigned char role) | Draw text, cut at maxw.",
            "void pw_frame(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char style, unsigned char role) | Draw a frame.",
            "unsigned char pw_sc(unsigned char petscii) | Convert a PETSCII code to a screen code.",
            "void pw_win_show(pw_win *win) | Show a window.",
            "void pw_win_hide(pw_win *win) | Hide a window.",
            "void pw_win_raise(pw_win *win) | Bring a window to the front.",
            "void pw_win_redraw(pw_win *win) | Redraw a window.",
            "pw_win *pw_top(void) | The window on top.",
            "void pw_widget_draw(pw_widget *w) | Redraw one widget.",
            "void pw_set_text(pw_widget *w, const char *text) | Change a widget's text.",
            "void pw_set_value(pw_widget *w, int value) | Set a widget value.",
            "int pw_get_value(const pw_widget *w) | Read a widget value.",
            "void pw_set_checked(pw_widget *w, unsigned char checked) | Check or uncheck a widget.",
            "unsigned char pw_is_checked(const pw_widget *w) | 1 when checked.",
            "void pw_set_enabled(pw_widget *w, unsigned char enabled) | Enable or disable a widget.",
            "void pw_set_sel(pw_widget *w, unsigned char sel) | Select a list item.",
            "void pw_focus(pw_widget *w) | Give a widget the keyboard focus.",
            "void pw_set_page(pw_win *win, unsigned char page) | Switch the page of a tabbed window.",
            "unsigned char pw_getkey(void) | Wait for a key (keyboard, joystick or mouse when enabled).",
            "void pw_run(void) | Run the event loop until pw_quit().",
            "void pw_quit(void) | Leave the event loop.",
            "void pw_dispatch_key(unsigned char key) | Hand a key to the toolkit.",
            "unsigned char pw_popup(unsigned char x, unsigned char y, unsigned char w, const char *const *items, unsigned char count, unsigned char sel) | Show a pop-up menu; returns the chosen item.",
            "void pw_msgbox(const char *title, const char *message) | Show a message box and wait.",
            "unsigned char pw_confirm(const char *title, const char *message) | Ask a yes/no question; 1 means yes.",
        ],
        ["pw_idle"]),

        // cc65 libraries.
        new("cc65-conio", "conio.h", Cc65, false,
        [
            "void clrscr(void) | Clear the screen.",
            "void gotoxy(unsigned char x, unsigned char y) | Move the cursor.",
            "unsigned char wherex(void) | Cursor column.",
            "unsigned char wherey(void) | Cursor row.",
            "int cprintf(const char *format, ...) | Formatted output through the console.",
            "void cputs(const char *text) | Write a string at the cursor.",
            "void cputc(char c) | Write one character at the cursor.",
            "void cputcxy(unsigned char x, unsigned char y, char c) | Write a character at a position.",
            "void cputsxy(unsigned char x, unsigned char y, const char *text) | Write a string at a position.",
            "char cgetc(void) | Wait for a key.",
            "unsigned char kbhit(void) | Nonzero when a key is waiting.",
            "unsigned char textcolor(unsigned char color) | Set the text colour; returns the old one.",
            "unsigned char bgcolor(unsigned char color) | Set the background colour; returns the old one.",
            "unsigned char bordercolor(unsigned char color) | Set the border colour; returns the old one.",
            "void screensize(unsigned char *x, unsigned char *y) | Get the screen size in characters.",
            "unsigned char cursor(unsigned char onoff) | Show or hide the cursor.",
            "void chline(unsigned char length) | Draw a horizontal line of characters.",
            "void cvline(unsigned char length) | Draw a vertical line of characters.",
        ],
        ["COLOR_BLACK", "COLOR_WHITE", "COLOR_RED", "COLOR_CYAN", "COLOR_GREEN", "COLOR_BLUE", "COLOR_YELLOW"]),
        new("cc65-c64", "c64.h", Commodore, false,
        [
            "unsigned char PEEK(unsigned addr) | Read one byte of memory (a macro in cc65).",
            "void POKE(unsigned addr, unsigned char value) | Write one byte of memory (a macro in cc65).",
            "unsigned char joy_read(unsigned char joystick) | Read a joystick (needs joystick.h and a loaded driver).",
            "unsigned char joy_load_driver(const char *name) | Load a joystick driver.",
            "unsigned char joy_install(const void *driver) | Install a statically linked joystick driver.",
            "void waitvblank(void) | Wait for the vertical blank (c64.h).",
        ],
        ["JOY_UP", "JOY_DOWN", "JOY_LEFT", "JOY_RIGHT", "JOY_FIRE"]),
        new("cc65-peekpoke", "peekpoke.h", Cc65, false,
        [
            "unsigned char PEEK(unsigned addr) | Read a byte.",
            "void POKE(unsigned addr, unsigned char value) | Write a byte.",
            "unsigned PEEKW(unsigned addr) | Read a 16-bit word.",
            "void POKEW(unsigned addr, unsigned value) | Write a 16-bit word.",
        ],
        []),

        // CP/M with Z88DK.
        new("z88dk-cpm", "cpm.h", ["cpm-z80", "osborne1"], false,
        [
            "int bdos(int func, int arg) | Call a CP/M BDOS function.",
            "int bios(int func, int arg) | Call a CP/M BIOS function.",
            "int getch(void) | Wait for a key without echo.",
            "int getk(void) | Read a key without waiting (0 when none).",
            "void clrscr(void) | Clear the screen (conio.h, terminal dependent).",
            "void gotoxy(unsigned char x, unsigned char y) | Move the cursor (conio.h, terminal dependent).",
        ],
        []),

        // MS-DOS with Open Watcom.
        new("watcom-dos", "dos.h", ["dos-x86"], false,
        [
            "int int86(int intno, const union REGS *in, union REGS *out) | Call a BIOS or DOS interrupt.",
            "void delay(unsigned milliseconds) | Wait for some milliseconds.",
            "unsigned char inp(unsigned port) | Read an I/O port.",
            "unsigned char outp(unsigned port, unsigned char value) | Write an I/O port.",
            "unsigned _dos_allocmem(unsigned size, unsigned *segment) | Allocate DOS memory in paragraphs.",
            "void _dos_setvect(unsigned intno, void (__interrupt __far *handler)()) | Install an interrupt handler.",
            "int kbhit(void) | Nonzero when a key is waiting (conio.h).",
            "int getch(void) | Wait for a key without echo (conio.h).",
            "void sound(unsigned frequency) | Start the PC speaker.",
            "void nosound(void) | Stop the PC speaker.",
            "short _setvideomode(short mode) | Set a video mode (graph.h).",
        ],
        ["MK_FP", "FP_SEG", "FP_OFF"]),

        // AmigaOS with amiga-gcc.
        new("amiga-exec", "proto/exec.h", ["amiga"], false,
        [
            "struct Library *OpenLibrary(CONST_STRPTR name, ULONG version) | Open a shared library.",
            "void CloseLibrary(struct Library *library) | Close a library.",
            "APTR AllocMem(ULONG size, ULONG flags) | Allocate memory; use MEMF_CHIP for graphics and sound data.",
            "void FreeMem(APTR block, ULONG size) | Free memory with the size it was allocated with.",
            "ULONG Wait(ULONG signalSet) | Sleep until a signal arrives.",
            "struct Message *GetMsg(struct MsgPort *port) | Get the next message from a port.",
            "void ReplyMsg(struct Message *message) | Answer a message.",
        ],
        ["MEMF_CHIP", "MEMF_FAST", "MEMF_PUBLIC", "MEMF_CLEAR"]),
        new("amiga-dos", "proto/dos.h", ["amiga"], false,
        [
            "BPTR Open(CONST_STRPTR name, LONG mode) | Open a file; 0 on failure.",
            "LONG Close(BPTR file) | Close a file.",
            "LONG Read(BPTR file, APTR buffer, LONG length) | Read bytes.",
            "LONG Write(BPTR file, CONST_APTR buffer, LONG length) | Write bytes.",
            "void Delay(LONG ticks) | Wait; 50 ticks make one second.",
            "LONG PutStr(CONST_STRPTR text) | Print a string to the output.",
            "LONG Printf(CONST_STRPTR format, ...) | Formatted output (DOS format codes).",
        ],
        ["MODE_OLDFILE", "MODE_NEWFILE"]),
        new("amiga-gfx", "proto/graphics.h", ["amiga"], false,
        [
            "void WaitTOF(void) | Wait for the top of the next frame.",
            "void SetAPen(struct RastPort *rp, ULONG pen) | Choose the foreground colour.",
            "void Move(struct RastPort *rp, LONG x, LONG y) | Move the drawing position.",
            "void Draw(struct RastPort *rp, LONG x, LONG y) | Draw a line from the current position.",
            "void RectFill(struct RastPort *rp, LONG x1, LONG y1, LONG x2, LONG y2) | Fill a rectangle.",
            "void LoadRGB4(struct ViewPort *vp, CONST UWORD *colors, LONG count) | Load colour registers (4 bits per gun).",
        ],
        []),

        // RISC OS with the runtime of the project (GCCSDK APCS-26 compiler).
        new("riscos", "riscos.h", ["archimedes"], false,
        [
            "void riscos_vdu(int byte) | Send a byte to the screen driver (OS_WriteC).",
            "void riscos_cli(const char *command) | Run a star command (OS_CLI).",
            "unsigned long riscos_time(void) | Centiseconds since start-up.",
            "int riscos_inkey(void) | A key code, or -1 when none is waiting.",
            "void riscos_wait_vsync(void) | Wait for the next frame.",
            "void riscos_plot(int code, int x, int y) | OS_Plot in OS units.",
            "void riscos_mouse(int *x, int *y, int *buttons) | Read the pointer.",
        ],
        []),
        new("riscos-wimp", "riscos_wimp.h", ["archimedes"], false,
        [
            "void wimp_start(const char *task_name) | Join the desktop as a task.",
            "int wimp_create_window(const char *title, int width, int height) | Create a window (size in OS units).",
            "void wimp_open_centred(int window, int width, int height) | Open the window in the middle of the screen.",
            "int wimp_iconbar(const char *sprite) | Put an icon on the icon bar.",
            "void wimp_menu(const char *title, const char *const *items, int count, int x, int y) | Show a menu.",
            "int wimp_poll(WimpBlock *block) | Wait for the next event.",
            "int wimp_redraw(WimpBlock *block, int *origin_x, int *origin_y) | Start redrawing a window.",
            "int wimp_next_rectangle(WimpBlock *block) | The next part to redraw.",
            "void wimp_stop(void) | Leave the desktop.",
        ],
        ["WIMP_REDRAW", "WIMP_OPEN", "WIMP_CLOSE", "WIMP_CLICK", "WIMP_KEY", "WIMP_MENU", "WIMP_MESSAGE"]),

        // Macintosh Toolbox through Retro68 (the full list comes from the toolchain's own headers when they are found).
        new("mac-toolbox", "Quickdraw.h", ["mac"], false,
        [
            "void InitGraf(void *globalPtr) | Start QuickDraw; pass &qd.thePort.",
            "void InitFonts(void) | Start the Font Manager.",
            "void InitWindows(void) | Start the Window Manager.",
            "void InitMenus(void) | Start the Menu Manager.",
            "void TEInit(void) | Start TextEdit.",
            "void InitDialogs(ResumeProcPtr resume) | Start the Dialog Manager.",
            "void InitCursor(void) | Show the arrow cursor.",
            "WindowPtr NewWindow(void *storage, const Rect *bounds, ConstStr255Param title, Boolean visible, short procID, WindowPtr behind, Boolean goAway, long refCon) | Create a window.",
            "void DisposeWindow(WindowPtr window) | Dispose of a window.",
            "void SetPort(GrafPtr port) | Choose the drawing port.",
            "void MoveTo(short h, short v) | Move the pen.",
            "void LineTo(short h, short v) | Draw a line from the pen.",
            "void PaintRect(const Rect *rect) | Fill a rectangle with the pen pattern.",
            "void FrameRect(const Rect *rect) | Outline a rectangle.",
            "void SetRect(Rect *rect, short left, short top, short right, short bottom) | Fill in a Rect.",
            "void DrawString(ConstStr255Param text) | Draw a Pascal string at the pen.",
            "Boolean WaitNextEvent(short mask, EventRecord *event, unsigned long sleep, RgnHandle mouseRgn) | Get the next event.",
            "short Alert(short alertID, ModalFilterUPP filter) | Show an alert resource.",
            "void SysBeep(short duration) | Beep.",
            "Handle NewHandle(Size size) | Allocate a relocatable block.",
            "void DisposeHandle(Handle handle) | Release a handle.",
            "Ptr NewPtr(Size size) | Allocate a non-relocatable block.",
            "void DisposePtr(Ptr pointer) | Release a pointer block.",
        ],
        ["noErr", "inContent", "inDrag", "inGoAway", "mouseDown", "keyDown", "updateEvt", "everyEvent"]),
    ];

    private static readonly Lazy<IReadOnlyList<(Section Section, IReadOnlyList<CodeSymbol> Symbols)>> Parsed = new(() =>
        Sections.Select(section => (section, (IReadOnlyList<CodeSymbol>)Parse(section))).ToArray());

    private static CodeSymbol[] Parse(Section section)
    {
        var symbols = new List<CodeSymbol>();
        foreach (var entry in section.Entries)
        {
            var split = entry.IndexOf(" | ", StringComparison.Ordinal);
            var prototype = split < 0 ? entry : entry[..split];
            var description = split < 0 ? string.Empty : entry[(split + 3)..];
            var symbol = CodeSymbol.FromPrototype(prototype, description, section.Header);
            if (symbol is not null)
            {
                symbols.Add(symbol);
            }
        }

        foreach (var macro in section.Macros)
        {
            symbols.Add(CodeSymbol.Simple(macro, CodeSymbolKind.Macro, $"Constant or macro of {section.Header}.", section.Header));
        }

        return [.. symbols];
    }

    /// <summary>True when the section applies to the platform (an empty platform list means all of them).</summary>
    public static bool Applies(Section section, string platformId) =>
        section.Platforms.Length == 0 || section.Platforms.Contains(platformId, StringComparer.OrdinalIgnoreCase) ||
        section.Platforms.Contains(Platforms.PlatformFamily.Base(platformId), StringComparer.OrdinalIgnoreCase);

    /// <summary>All symbols that apply to a platform (C library, game libraries, and the platform's own libraries).</summary>
    public static IReadOnlyList<CodeSymbol> For(string platformId) =>
        [.. Parsed.Value.Where(item => Applies(item.Section, platformId)).SelectMany(item => item.Symbols)];

    /// <summary>Symbols of the platform's native libraries only (not the portable C library or the game layer).</summary>
    public static IReadOnlyList<CodeSymbol> NativeFor(string platformId) =>
        [.. Parsed.Value.Where(item => Applies(item.Section, platformId) && item.Section.Platforms.Length > 0).SelectMany(item => item.Symbols)];

    /// <summary>Header names for <c>#include</c> completion on a platform.</summary>
    public static IReadOnlyList<string> Headers(string platformId) =>
        [.. Sections.Where(section => Applies(section, platformId)).Select(section => section.Header).Distinct(StringComparer.Ordinal)];

    /// <summary>Finds a symbol by exact name for a platform, or null.</summary>
    public static CodeSymbol? Find(string platformId, string name) =>
        For(platformId).FirstOrDefault(symbol => symbol.Name == name);

    /// <summary>The C types and members the game libraries define (member completion after "." and "->").</summary>
    public static IReadOnlyDictionary<string, string[]> KnownStructs { get; } = new Dictionary<string, string[]>
    {
        ["RetroGfxInfo"] = ["native_width", "native_height", "colors", "scale", "hardware_sprites", "dithered", "pixel_aspect_x100"],
        ["gw_widget"] = ["kind", "flags", "a", "b", "x", "y", "w", "h", "text", "value", "min", "max", "items", "nitems", "sel", "top", "buf", "maxlen", "menus", "on", "win"],
        ["gw_win"] = ["x", "y", "w", "h", "flags", "title", "widgets", "count", "focus", "shown"],
        ["EventRecord"] = ["what", "message", "when", "where", "modifiers"],
        ["Rect"] = ["top", "left", "bottom", "right"],
        ["Point"] = ["v", "h"],
    };
}
