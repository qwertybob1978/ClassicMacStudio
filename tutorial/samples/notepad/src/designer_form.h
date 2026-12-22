/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicMacStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

#ifndef MACSTUDIO_DESIGNER_FORM_H
#define MACSTUDIO_DESIGNER_FORM_H

#include <Dialogs.h>
#include <Quickdraw.h>

typedef DialogPtr NotepadForm;

/** Runs the generated form event loop and returns its result. */
int MacStudioRunForm(void);
/** Sends a bounded printable debug record to the running MacStudio Agent. */
OSErr MacStudioDebugLog(unsigned char severity, const char *message);
/** Called after the form and all designer widgets are initialized. */
void MacStudioFormDidLoad(NotepadForm form);

/** Reads Pascal text from a text-bearing control by stable ID. */
short MacStudioGetControlText(DialogPtr dialog, const char *controlId, unsigned char *text);
/** Updates Pascal text on a text-bearing control by stable ID. */
short MacStudioSetControlText(DialogPtr dialog, const char *controlId, const unsigned char *text);
/** Gets a checkbox/radio state, popup/list selection, or scrollbar value. */
short MacStudioGetControlValue(DialogPtr dialog, const char *controlId, short *value);
/** Sets a checkbox/radio state, popup/list selection, or scrollbar value. */
short MacStudioSetControlValue(DialogPtr dialog, const char *controlId, short value);
/** Gets control bounds relative to the form's content area. */
short MacStudioGetControlBounds(DialogPtr dialog, const char *controlId, Rect *bounds);
/** Sets control bounds relative to the form's content area. */
short MacStudioSetControlBounds(DialogPtr dialog, const char *controlId, const Rect *bounds);

#define MACSTUDIO_ID_CONTROLINSTRUCTIONS "Instructions"
/** Stable-ID accessor set for the Static Text instance 'Instructions'. */
short MacStudioGetControlInstructionsBounds(DialogPtr dialog, Rect *bounds);
short MacStudioSetControlInstructionsBounds(DialogPtr dialog, const Rect *bounds);
short MacStudioGetControlInstructionsText(DialogPtr dialog, unsigned char *text);
short MacStudioSetControlInstructionsText(DialogPtr dialog, const unsigned char *text);

#define MACSTUDIO_ID_CONTROLNOTETEXT "NoteText"
/** Stable-ID accessor set for the Editable Text instance 'NoteText'. */
short MacStudioGetControlNoteTextBounds(DialogPtr dialog, Rect *bounds);
short MacStudioSetControlNoteTextBounds(DialogPtr dialog, const Rect *bounds);
short MacStudioGetControlNoteTextText(DialogPtr dialog, unsigned char *text);
short MacStudioSetControlNoteTextText(DialogPtr dialog, const unsigned char *text);

#define MACSTUDIO_ID_CONTROLSAVEBUTTON "SaveButton"
/** Stable-ID accessor set for the Push Button instance 'SaveButton'. */
short MacStudioGetControlSaveButtonBounds(DialogPtr dialog, Rect *bounds);
short MacStudioSetControlSaveButtonBounds(DialogPtr dialog, const Rect *bounds);
short MacStudioGetControlSaveButtonText(DialogPtr dialog, unsigned char *text);
short MacStudioSetControlSaveButtonText(DialogPtr dialog, const unsigned char *text);

#define MACSTUDIO_ID_CONTROLLOADBUTTON "LoadButton"
/** Stable-ID accessor set for the Push Button instance 'LoadButton'. */
short MacStudioGetControlLoadButtonBounds(DialogPtr dialog, Rect *bounds);
short MacStudioSetControlLoadButtonBounds(DialogPtr dialog, const Rect *bounds);
short MacStudioGetControlLoadButtonText(DialogPtr dialog, unsigned char *text);
short MacStudioSetControlLoadButtonText(DialogPtr dialog, const unsigned char *text);

#define MACSTUDIO_ID_CONTROLCLEARBUTTON "ClearButton"
/** Stable-ID accessor set for the Push Button instance 'ClearButton'. */
short MacStudioGetControlClearButtonBounds(DialogPtr dialog, Rect *bounds);
short MacStudioSetControlClearButtonBounds(DialogPtr dialog, const Rect *bounds);
short MacStudioGetControlClearButtonText(DialogPtr dialog, unsigned char *text);
short MacStudioSetControlClearButtonText(DialogPtr dialog, const unsigned char *text);

#define MACSTUDIO_ID_CONTROLSTATUSTEXT "StatusText"
/** Stable-ID accessor set for the Static Text instance 'StatusText'. */
short MacStudioGetControlStatusTextBounds(DialogPtr dialog, Rect *bounds);
short MacStudioSetControlStatusTextBounds(DialogPtr dialog, const Rect *bounds);
short MacStudioGetControlStatusTextText(DialogPtr dialog, unsigned char *text);
short MacStudioSetControlStatusTextText(DialogPtr dialog, const unsigned char *text);

void NotepadSaveClick(NotepadForm form, short item);
void NotepadLoadClick(NotepadForm form, short item);
void NotepadClearClick(NotepadForm form, short item);

void MacStudioUserControlClicked(NotepadForm form, const char *controlId, short item);

#endif
