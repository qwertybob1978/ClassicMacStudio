/*
 * File Manager: the drives, their directories, and copy, paste and delete of files and whole directories.
 *
 * Mouse: click selects, a second click opens a directory; the buttons do the rest. Keys: Up, Down, PgUp, PgDn, Home,
 * End select; Enter opens; Backspace goes up; Ctrl+C copies, Ctrl+V pastes, Del deletes, F5 reads again; Esc stops a
 * copy that is running.
 *
 * DOS is not re-entrant, so every DOS call is made with the scheduler suspended; a long copy does so block by block and
 * keeps the desktop alive in between.
 */
#include <ctype.h>
#include <direct.h>
#include <dos.h>
#include <i86.h>
#include <io.h>
#include <stdio.h>
#include <string.h>
#include "FreeRTOS.h"
#include "task.h"
#include "../dwm_internal.h"
#include "../dwm_icon.h"

#define MAX_ENTRIES 400
#define MAX_PATH_LENGTH 128
#define BLOCK 4096U
#define ROW_H 10
#define LIST_Y 34
#define WIDTH 336
#define ALL_FILES (_A_NORMAL | _A_RDONLY | _A_HIDDEN | _A_SYSTEM | _A_SUBDIR)

#define KEY_HOME 0x147
#define KEY_PGUP 0x149
#define KEY_END 0x14F
#define KEY_PGDN 0x151
#define KEY_DEL 0x153
#define KEY_F5 0x13F

enum { CMD_UP = 1, CMD_DRIVES, CMD_COPY, CMD_PASTE, CMD_DELETE, CMD_YES, CMD_NO, CMD_PREVIOUS, CMD_NEXT };

typedef struct Entry {
    char name[13];
    unsigned char attribute;          /* a drive is a subdirectory */
    unsigned long size;
    unsigned short date;
} Entry;

static DwmWindow *window;
static Entry __far *entries;
static char __far *block;
static int count, selected, top, rows_shown, rows_made;
static char directory[MAX_PATH_LENGTH];             /* "C:\" or "C:\GAMES"; empty: the list of drives */
static char clipboard[MAX_PATH_LENGTH];
static char source[MAX_PATH_LENGTH + 16], target[MAX_PATH_LENGTH + 16];
static char status[80], shown_status[80];
static int asking, stopped;                          /* the Yes/No question, and a copy the user gave up */
static void *row_label[64], *row_icon[64], *path_label, *status_label, *yes_button, *no_button;

/* ---- DOS --------------------------------------------------------------------------------------------------- */

#define DOS_BEGIN vTaskSuspendAll()
#define DOS_END (void)xTaskResumeAll()

static int drive_exists(int drive)                    /* 1 = A: */
{
    union REGS r;
    r.w.ax = 0x4409;                                  /* is the device remote: fails for a drive there is not */
    r.h.bl = (unsigned char)drive;
    DOS_BEGIN;
    intdos(&r, &r);
    DOS_END;
    return !r.w.cflag;
}

/* The canonical form of a path, so that two spellings of one file compare equal (DOS 3). */
static void canonical(const char *path, char *out)
{
#if defined(__386__)
    strcpy(out, path);                               /* the extender does not pass int 21h 60h on */
#else
    union REGS r;
    struct SREGS s;
    const char __far *from = path;
    char __far *to = out;
    segread(&s);
    s.ds = FP_SEG(from);
    r.w.si = FP_OFF(from);
    s.es = FP_SEG(to);
    r.w.di = FP_OFF(to);
    r.h.ah = 0x60;
    DOS_BEGIN;
    intdosx(&r, &r, &s);
    DOS_END;
    if (r.w.cflag) strcpy(out, path);
#endif
}

static int find_first(const char *pattern, struct find_t *found)
{
    unsigned error;
    DOS_BEGIN;
    error = _dos_findfirst(pattern, ALL_FILES, found);
    DOS_END;
    return error == 0;
}

static int find_next(struct find_t *found)
{
    unsigned error;
    DOS_BEGIN;
    error = _dos_findnext(found);
    DOS_END;
    return error == 0;
}

/* 1: the path is there; *attribute tells what it is. */
static int exists(const char *path, unsigned *attribute)
{
    unsigned error;
    DOS_BEGIN;
    error = _dos_getfileattr(path, attribute);
    DOS_END;
    return error == 0;
}

/* ---- paths ------------------------------------------------------------------------------------------------- */

static int join(char *path, const char *folder, const char *name)
{
    size_t length = strlen(folder);
    if (length + strlen(name) + 2 > MAX_PATH_LENGTH) return 0;
    if (path != folder) strcpy(path, folder);
    if (length > 0 && path[length - 1] != '\\') strcat(path, "\\");
    strcat(path, name);
    return 1;
}

static const char *name_of(const char *path)
{
    const char *slash = strrchr(path, '\\');
    return slash != NULL ? slash + 1 : path;
}

static void go_up(void)
{
    char *slash;
    if (strlen(directory) <= 3) { directory[0] = 0; return; }
    slash = strrchr(directory, '\\');
    if (slash == directory + 2) slash[1] = 0;
    else if (slash != NULL) *slash = 0;
}

/* ---- the list ---------------------------------------------------------------------------------------------- */

static int before(const Entry *a, const Entry *b)
{
    int a_dir = (a->attribute & _A_SUBDIR) != 0, b_dir = (b->attribute & _A_SUBDIR) != 0;
    if (a_dir != b_dir) return a_dir;
    return strcmp(a->name, b->name) < 0;
}

static void add(const char *name, unsigned char attribute, unsigned long size, unsigned short date)
{
    Entry entry, other;
    int at = count;
    if (count >= MAX_ENTRIES) return;
    memset(&entry, 0, sizeof entry);
    strncpy(entry.name, name, sizeof entry.name - 1);
    entry.attribute = attribute;
    entry.size = size;
    entry.date = date;
    while (at > 0) {
        _fmemcpy(&other, &entries[at - 1], sizeof other);
        if (!before(&entry, &other)) break;
        _fmemcpy(&entries[at], &other, sizeof other);
        --at;
    }
    _fmemcpy(&entries[at], &entry, sizeof entry);
    ++count;
}

static void read_directory(void)
{
    struct find_t found;
    char pattern[MAX_PATH_LENGTH];
    int drive, more;

    count = 0;
    if (!directory[0]) {
        for (drive = 1; drive <= 26; ++drive)
            if (drive_exists(drive)) {
                char name[3];
                name[0] = (char)('A' + drive - 1);
                name[1] = ':';
                name[2] = 0;
                add(name, _A_SUBDIR, 0, 0);
            }
        strcpy(status, "Drives");
    } else {
        unsigned attribute;
        (void)join(pattern, directory, "*.*");
        more = find_first(pattern, &found);
        while (more) {
            if (strcmp(found.name, ".") != 0 && strcmp(found.name, "..") != 0 && !(found.attrib & _A_VOLID))
                add(found.name, (unsigned char)found.attrib, found.size, found.wr_date);
            more = find_next(&found);
        }
        if (count == 0 && strlen(directory) <= 3 && !exists(directory, &attribute)) {
            strcpy(status, "The drive is not ready");
        } else {
            sprintf(status, "%d item%s%s", count, count == 1 ? "" : "s", count >= MAX_ENTRIES ? " (more not shown)" : "");
        }
    }
    if (selected >= count) selected = count - 1;
    if (selected < 0) selected = 0;
}

static void set_row(int row, const char *text, int highlight)
{
    lv_obj_t *label = (lv_obj_t *)row_label[row];
    lv_color_t back, ink;
    back.full = dwm_theme[highlight ? DWM_C_SELECT : DWM_C_FACE];
    ink.full = dwm_theme[highlight ? DWM_C_SELECTTEXT : DWM_C_TEXT];
    lv_obj_set_style_bg_color(label, back, 0);
    lv_obj_set_style_bg_opa(label, LV_OPA_COVER, 0);
    lv_obj_set_style_text_color(label, ink, 0);
    dwm_set_text(label, text);
}

static void show(void)
{
    Entry entry;
    char text[64];
    int row;

    if (selected < top) top = selected;
    if (selected >= top + rows_shown) top = selected - rows_shown + 1;
    if (top > count - rows_shown) top = count - rows_shown;
    if (top < 0) top = 0;
    dwm_lock();
    dwm_set_text(path_label, directory[0] ? directory : "Drives");
    for (row = 0; row < rows_shown; ++row) {
        text[0] = 0;
        if (top + row < count) {
            _fmemcpy(&entry, &entries[top + row], sizeof entry);
            if (!directory[0]) sprintf(text, "Drive %s", entry.name);
            else if (entry.attribute & _A_SUBDIR) sprintf(text, "%-12s      <folder>", entry.name);
            else
                sprintf(text, "%-12s %10lu  %02u-%02u-%02u", entry.name, entry.size, entry.date & 31,
                        (entry.date >> 5) & 15, (80 + (entry.date >> 9)) % 100);
        }
        set_row(row, text, top + row == selected && count > 0);
        if (top + row < count && row < rows_shown) {
            dwm_icon_change((lv_obj_t *)row_icon[row], !directory[0] ? DWM_ICON_DRIVE
                            : entry.attribute & _A_SUBDIR ? DWM_ICON_FOLDER : DWM_ICON_FILE);
            lv_obj_clear_flag((lv_obj_t *)row_icon[row], LV_OBJ_FLAG_HIDDEN);
        } else {
            lv_obj_add_flag((lv_obj_t *)row_icon[row], LV_OBJ_FLAG_HIDDEN);
        }
    }
    if (strcmp(status, shown_status) != 0) {
        strcpy(shown_status, status);
        dwm_set_text(status_label, status);
    }
    if (asking) {
        lv_obj_clear_flag((lv_obj_t *)yes_button, LV_OBJ_FLAG_HIDDEN);
        lv_obj_clear_flag((lv_obj_t *)no_button, LV_OBJ_FLAG_HIDDEN);
    } else {
        lv_obj_add_flag((lv_obj_t *)yes_button, LV_OBJ_FLAG_HIDDEN);
        lv_obj_add_flag((lv_obj_t *)no_button, LV_OBJ_FLAG_HIDDEN);
    }
    dwm_unlock();
}

/* The window was opened or resized: how many rows fit, and where the lines below the list go. */
static void lay_out(int width, int height)
{
    int row;
    rows_shown = (height - LIST_Y - 16) / ROW_H;
    if (rows_shown > rows_made) rows_shown = rows_made;
    if (rows_shown < 1) rows_shown = 1;
    dwm_lock();
    for (row = 0; row < rows_made; ++row) {
        lv_obj_set_width((lv_obj_t *)row_label[row], (lv_coord_t)(width - 22));
        if (row < rows_shown) lv_obj_clear_flag((lv_obj_t *)row_label[row], LV_OBJ_FLAG_HIDDEN);
        else lv_obj_add_flag((lv_obj_t *)row_label[row], LV_OBJ_FLAG_HIDDEN);
        if (row >= rows_shown) lv_obj_add_flag((lv_obj_t *)row_icon[row], LV_OBJ_FLAG_HIDDEN);   /* show() does the rest */
    }
    lv_obj_set_y((lv_obj_t *)status_label, (lv_coord_t)(height - 12));
    lv_obj_set_pos((lv_obj_t *)yes_button, (lv_coord_t)(width - 76), (lv_coord_t)(height - 15));
    lv_obj_set_pos((lv_obj_t *)no_button, (lv_coord_t)(width - 38), (lv_coord_t)(height - 15));
    dwm_unlock();
}

/* ---- questions --------------------------------------------------------------------------------------------- */

static int question(const char *text)
{
    DwmEvent event;
    int answer = -1;
    strncpy(status, text, sizeof status - 1);
    asking = 1;
    show();
    while (answer < 0) {
        dwm_wait(window, &event, -1);
        if (event.type == DWM_EV_CLOSE) answer = 0;
        else if (event.type == DWM_EV_COMMAND && (event.code == CMD_YES || event.code == CMD_NO))
            answer = event.code == CMD_YES;
        else if (event.type == DWM_EV_KEY && (event.code == 'y' || event.code == 'Y')) answer = 1;
        else if (event.type == DWM_EV_KEY && (event.code == 'n' || event.code == 'N' || event.code == 27)) answer = 0;
        else if (event.type == DWM_EV_RESIZE) { lay_out(event.x, event.y); show(); }
    }
    asking = 0;
    return answer;
}

/* ---- delete ------------------------------------------------------------------------------------------------ */

/* Removes the file or the directory with everything in it. path is a buffer it may extend. */
static int remove_tree(char *path, unsigned attribute, int depth)
{
    struct find_t found;
    size_t length = strlen(path);
    unsigned error;
    int more;

    if (!(attribute & _A_SUBDIR)) {
        if (attribute & _A_RDONLY) return 0;
        DOS_BEGIN;
        error = unlink(path);
        DOS_END;
        return error == 0;
    }
    if (depth > 16) return 0;
    for (;;) {
        /* Start again after every removal: the directory has changed under the search. */
        if (!join(path, path, "*.*")) return 0;
        more = find_first(path, &found);
        path[length] = 0;
        while (more && (strcmp(found.name, ".") == 0 || strcmp(found.name, "..") == 0)) more = find_next(&found);
        if (!more) break;
        if (!join(path, path, found.name)) return 0;
        more = remove_tree(path, (unsigned)found.attrib, depth + 1);
        path[length] = 0;
        if (!more) return 0;
    }
    DOS_BEGIN;
    error = rmdir(path);
    DOS_END;
    return error == 0;
}

/* ---- copy -------------------------------------------------------------------------------------------------- */

static int give_up(void)
{
    DwmEvent event;
    dwm_wait(window, &event, 0);
    if (event.type == DWM_EV_CLOSE || (event.type == DWM_EV_KEY && event.code == 27)) stopped = 1;
    if (event.type == DWM_EV_RESIZE) lay_out(event.x, event.y);
    return stopped;
}

static int copy_file(void)
{
    int in, out, ok = 1;
    unsigned got = 0, put = 0, date, time, error;

    DOS_BEGIN;
    error = _dos_open(source, 0, &in);
    DOS_END;
    if (error) return 0;
    DOS_BEGIN;
    error = _dos_creat(target, _A_NORMAL, &out);
    DOS_END;
    if (error) {
        DOS_BEGIN;
        _dos_close(in);
        DOS_END;
        return 0;
    }
    sprintf(status, "Copying %s (Esc stops)", name_of(source));
    show();
    do {
        DOS_BEGIN;
        error = _dos_read(in, block, BLOCK, &got);
        if (!error && got) error = _dos_write(out, block, got, &put);
        DOS_END;
        if (error || (got && put != got)) ok = 0;                  /* a full disk writes less than asked */
    } while (ok && got == BLOCK && !give_up());
    if (stopped) ok = 0;
    DOS_BEGIN;
    if (!_dos_getftime(in, &date, &time)) (void)_dos_setftime(out, date, time);
    _dos_close(in);
    if (_dos_close(out) != 0) ok = 0;
    if (!ok) (void)unlink(target);                                 /* half a file is worse than none */
    DOS_END;
    return ok;
}

/* Copies source to target; both buffers are extended while a directory is walked. */
static int copy_tree(unsigned attribute, int depth)
{
    struct find_t found;
    size_t from = strlen(source), to = strlen(target);
    unsigned other;
    int more, ok = 1;

    if (!(attribute & _A_SUBDIR)) return copy_file();
    if (depth > 16) return 0;
    if (!exists(target, &other)) {
        DOS_BEGIN;
        ok = mkdir(target) == 0;
        DOS_END;
    } else if (!(other & _A_SUBDIR)) {
        ok = 0;
    }
    if (!ok || !join(source, source, "*.*")) return 0;
    more = find_first(source, &found);
    source[from] = 0;
    while (more && ok && !stopped) {
        if (strcmp(found.name, ".") != 0 && strcmp(found.name, "..") != 0 && !(found.attrib & _A_VOLID)) {
            ok = join(source, source, found.name) && join(target, target, found.name) &&
                 copy_tree((unsigned)found.attrib, depth + 1);
            source[from] = 0;
            target[to] = 0;
        }
        more = find_next(&found);
    }
    return ok && !stopped;
}

static void paste(void)
{
    char from_name[MAX_PATH_LENGTH], to_name[MAX_PATH_LENGTH], text[80];
    unsigned attribute, other;
    size_t length;
    int ok;

    if (!clipboard[0]) { strcpy(status, "Copy something first"); return; }
    if (!directory[0]) { strcpy(status, "Open a drive or folder to paste into"); return; }
    if (!exists(clipboard, &attribute)) { strcpy(status, "What was copied is not there any more"); return; }
    strcpy(source, clipboard);
    if (!join(target, directory, name_of(clipboard))) { strcpy(status, "The path would be too long"); return; }
    canonical(source, from_name);
    canonical(target, to_name);
    length = strlen(from_name);
    if (strnicmp(from_name, to_name, length) == 0 && (to_name[length] == 0 || to_name[length] == '\\')) {
        strcpy(status, to_name[length] == 0 ? "It is in this folder already" : "A folder cannot go into itself");
        return;
    }
    if (exists(target, &other)) {
        if ((other & _A_SUBDIR) != (attribute & _A_SUBDIR)) { strcpy(status, "Something else has that name here"); return; }
        sprintf(text, attribute & _A_SUBDIR ? "Replace files in %s?" : "Replace %s?", name_of(target));
        if (!question(text)) { strcpy(status, "Nothing pasted"); return; }
    }
    stopped = 0;
    ok = copy_tree(attribute, 0);
    read_directory();
    strcpy(status, ok ? "Pasted" : stopped ? "Stopped" : "Not copied: disk full, read-only or not readable");
}

/* ---- the program ------------------------------------------------------------------------------------------- */

static void open_selected(void)
{
    Entry entry;
    if (selected >= count) return;
    _fmemcpy(&entry, &entries[selected], sizeof entry);
    if (!directory[0]) sprintf(directory, "%s\\", entry.name);
    else if (entry.attribute & _A_SUBDIR) {
        if (!join(directory, directory, entry.name)) { strcpy(status, "The path is too long"); return; }
    } else return;
    selected = top = 0;
    read_directory();
}

/* The path of the selected file or folder, or 0 for none. */
static int selected_path(char *path)
{
    Entry entry;
    if (!directory[0] || selected >= count) return 0;
    _fmemcpy(&entry, &entries[selected], sizeof entry);
    return join(path, directory, entry.name);
}

static void command(int which)
{
    char path[MAX_PATH_LENGTH + 16], text[80];
    unsigned attribute;

    switch (which) {
    case CMD_UP:
        go_up();
        selected = top = 0;
        read_directory();
        break;
    case CMD_DRIVES:
        directory[0] = 0;
        selected = top = 0;
        read_directory();
        break;
    case CMD_COPY:
        if (!selected_path(path)) { strcpy(status, "Select a file or folder"); break; }
        strcpy(clipboard, path);
        sprintf(status, "Copied %s: open a folder and Paste", name_of(clipboard));
        break;
    case CMD_PASTE:
        paste();
        break;
    case CMD_DELETE:
        if (!selected_path(path) || !exists(path, &attribute)) { strcpy(status, "Select a file or folder"); break; }
        sprintf(text, attribute & _A_SUBDIR ? "Delete %s and all in it?" : "Delete %s?", name_of(path));
        if (!question(text)) { strcpy(status, "Nothing deleted"); break; }
        {
            int ok = remove_tree(path, attribute, 0);
            read_directory();
            strcpy(status, ok ? "Deleted" : "Not all deleted: read-only or in use");
        }
        break;
    case CMD_PREVIOUS:
        selected = selected > rows_shown ? selected - rows_shown : 0;
        break;
    case CMD_NEXT:
        selected += rows_shown;
        if (selected >= count) selected = count ? count - 1 : 0;
        break;
    default:
        break;
    }
}

void app_files(void)
{
    static const struct { int icon, id; } tools[] = {
        { DWM_ICON_UP, CMD_UP }, { DWM_ICON_DRIVE, CMD_DRIVES }, { DWM_ICON_COPY, CMD_COPY },
        { DWM_ICON_PASTE, CMD_PASTE }, { DWM_ICON_DELETE, CMD_DELETE }, { DWM_ICON_PAGE_UP, CMD_PREVIOUS },
        { DWM_ICON_PAGE_DOWN, CMD_NEXT }
    };
    const DwmScreen *screen = dwm_screen();
    DwmEvent event;
    TickType_t clicked = 0;
    int i, x, height, width = WIDTH;
    unsigned current;

    height = screen->height - screen->menu_height - 40;
    if (height > 260) height = 260;
    window = dwm_open("File Manager", width, height);
    if (window == NULL) return;
    entries = (Entry __far *)dwm_alloc(MAX_ENTRIES * sizeof(Entry));
    block = (char __far *)dwm_alloc(BLOCK);
    if (entries == NULL || block == NULL) { dwm_message("Not enough memory for the File Manager."); return; }
    asking = count = selected = top = 0;
    clipboard[0] = shown_status[0] = 0;
    _dos_getdrive(&current);
    sprintf(directory, "%c:\\", 'A' + current - 1);
    DOS_BEGIN;
    (void)getcwd(directory, sizeof directory);
    DOS_END;

    dwm_lock();
    for (i = 0, x = 2; i < (int)(sizeof tools / sizeof tools[0]); ++i) {
        dwm_icon_button(window, x, 1, 24, 19, tools[i].icon, tools[i].id);
        x += i == 1 || i == 4 ? 30 : 25;
    }
    path_label = dwm_label(window, 4, 23, "");
    rows_made = (screen->height - screen->menu_height - LIST_Y - 16) / ROW_H;
    if (rows_made > 64) rows_made = 64;
    for (i = 0; i < rows_made; ++i) {
        row_label[i] = dwm_label(window, 18, LIST_Y + i * ROW_H, "");
        row_icon[i] = dwm_icon_label(window, 3, LIST_Y + i * ROW_H - 1, DWM_ICON_FILE, DWM_ICON_SMALL);
        lv_label_set_long_mode((lv_obj_t *)row_label[i], LV_LABEL_LONG_CLIP);
        lv_obj_set_height((lv_obj_t *)row_label[i], ROW_H);
    }
    status_label = dwm_label(window, 4, 0, "");
    yes_button = dwm_button(window, 0, 0, 34, 14, "Yes", CMD_YES);
    no_button = dwm_button(window, 0, 0, 34, 14, "No", CMD_NO);
    dwm_unlock();
    lay_out(width, height);
    read_directory();
    show();

    while (dwm_wait(window, &event, -1) != DWM_EV_CLOSE) {
        if (event.type == DWM_EV_COMMAND) {
            command(event.code);
        } else if (event.type == DWM_EV_RESIZE) {
            lay_out(event.x, event.y);
        } else if (event.type == DWM_EV_CLICK) {
            int row = (event.y - LIST_Y) / ROW_H;
            if (event.y >= LIST_Y && row < rows_shown && top + row < count) {
                int again = selected == top + row && (TickType_t)(xTaskGetTickCount() - clicked) < 3 * configTICK_RATE_HZ;
                selected = top + row;
                clicked = xTaskGetTickCount();
                if (again) open_selected();
            }
        } else if (event.type == DWM_EV_KEY) {
            switch (event.code) {
            case DWM_KEY_UP: if (selected > 0) --selected; break;
            case DWM_KEY_DOWN: if (selected + 1 < count) ++selected; break;
            case KEY_HOME: selected = 0; break;
            case KEY_END: selected = count ? count - 1 : 0; break;
            case KEY_PGUP: command(CMD_PREVIOUS); break;
            case KEY_PGDN: command(CMD_NEXT); break;
            case KEY_DEL: command(CMD_DELETE); break;
            case KEY_F5: read_directory(); break;
            case 13: open_selected(); break;
            case 8: command(CMD_UP); break;
            case 3: command(CMD_COPY); break;
            case 22: command(CMD_PASTE); break;
            default: break;
            }
        }
        show();
    }
}
