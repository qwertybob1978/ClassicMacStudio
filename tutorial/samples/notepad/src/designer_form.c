/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicMacStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

#include <Dialogs.h>
#include <Events.h>
#include <AppleEvents.h>
#include <Files.h>
#include <Fonts.h>
#include <Menus.h>
#include <Multiverse.h>
#include <Processes.h>
#include <Quickdraw.h>
#include <TextEdit.h>
#include <Windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "designer_form.h"

static void DispatchUserControlEvent(DialogPtr dialog, short item);
static int HandleDesignerMenuChoice(DialogPtr dialog, short menuId, short menuItem, int *formRunning);
static void DispatchNonVisualComponentEvent(DialogPtr dialog, short componentIndex, short eventIndex);
static void BridgeFinish(void);
static int HandleDesignerControl(short item);
static void ApplyRadioGroupSelection(short item);
static void CleanupDesignerWidgets(DialogPtr dialog);
static Handle DesignerDialogItem(DialogPtr dialog, short item);
static void InvalidateDesignerDialogItem(DialogPtr dialog, short item);
static DialogPtr gDesignerDialog = NULL;
static short gTelemetryFile = -1;
static short gTelemetryVolumeRefNum = 0;
static int gTelemetryFailed = 0;
static int gTestFailed = 0;
static int gTestSession = 0;
static const unsigned char gMacStudioAgentName[] = {
    14, 'M', 'a', 'c', 'S', 't', 'u', 'd', 'i', 'o', 'A', 'g', 'e', 'n', 't'
};

static OSErr MacStudioFindAgent(ProcessSerialNumber *agentProcess)
{
    ProcessSerialNumber currentProcess;
    unsigned char processName[64];
    ProcessInfoRec processInfo;
    OSErr error;

    if (agentProcess == NULL)
        return paramErr;

    memset(&currentProcess, 0, sizeof(currentProcess));
    for (;;)
    {
        error = GetNextProcess(&currentProcess);
        if (error != noErr)
            return error;

        memset(processName, 0, sizeof(processName));
        memset(&processInfo, 0, sizeof(processInfo));
        processInfo.processInfoLength = sizeof(processInfo);
        processInfo.processName = (StringPtr)processName;
        error = GetProcessInformation(&currentProcess, &processInfo);
        if (error != noErr)
            return error;
        if (processName[0] == 14 &&
            memcmp(processName, gMacStudioAgentName, sizeof(gMacStudioAgentName)) == 0)
        {
            *agentProcess = currentProcess;
            return noErr;
        }
    }
}

OSErr MacStudioDebugLog(unsigned char severity, const char *message)
{
    unsigned char request[515];
    unsigned short length = 0;
    ProcessSerialNumber agentProcess;
    AEAddressDesc target;
    AppleEvent event;
    AppleEvent reply;
    OSErr error;
    OSErr disposeError;
    Boolean targetCreated = false;
    Boolean eventCreated = false;
    Boolean replyCreated = false;

    if (message == NULL)
        return paramErr;
    while (length <= 512 && message[length] != '\0')
        ++length;
    if (length > 512)
        return paramErr;
    for (unsigned short index = 0; index < length; ++index)
    {
        unsigned char value = (unsigned char)message[index];
        if (value != '\t' && (value < 0x20 || value > 0x7E))
            return paramErr;
    }

    error = MacStudioFindAgent(&agentProcess);
    if (error != noErr)
        return error;

    memset(&target, 0, sizeof(target));
    memset(&event, 0, sizeof(event));
    memset(&reply, 0, sizeof(reply));
    error = AECreateDesc(
        typeProcessSerialNumber,
        &agentProcess,
        sizeof(agentProcess),
        &target);
    if (error != noErr)
        goto cleanup;
    targetCreated = true;
    error = AECreateAppleEvent(
        'MSAG',
        'DBUG',
        &target,
        kAutoGenerateReturnID,
        kAnyTransactionID,
        &event);
    if (error != noErr)
        goto cleanup;
    eventCreated = true;

    request[0] = severity;
    request[1] = (unsigned char)(length >> 8);
    request[2] = (unsigned char)length;
    if (length != 0)
        memcpy(request + 3, message, length);
    error = AEPutParamPtr(
        &event,
        keyDirectObject,
        typeChar,
        request,
        3 + length);
    if (error != noErr)
        goto cleanup;
    error = AESend(
        &event,
        &reply,
        kAEWaitReply,
        kAENormalPriority,
        kAEDefaultTimeout,
        (IdleUPP)0,
        (EventFilterUPP)0);
    if (error == noErr)
        replyCreated = true;

cleanup:
    if (replyCreated)
    {
        disposeError = AEDisposeDesc((AEDesc *)&reply);
        if (error == noErr)
            error = disposeError;
    }
    if (eventCreated)
    {
        disposeError = AEDisposeDesc((AEDesc *)&event);
        if (error == noErr)
            error = disposeError;
    }
    if (targetCreated)
    {
        disposeError = AEDisposeDesc((AEDesc *)&target);
        if (error == noErr)
            error = disposeError;
    }
    return error;
}

static void DispatchUserControlEvent(DialogPtr dialog, short item)
{
    switch (item)
    {
        case 2:
            MacStudioUserControlClicked(dialog, MACSTUDIO_ID_CONTROLNOTETEXT, item);
            break;
        case 3:
            NotepadSaveClick((NotepadForm)dialog, item);
            break;
        case 4:
            NotepadLoadClick((NotepadForm)dialog, item);
            break;
        case 5:
            NotepadClearClick((NotepadForm)dialog, item);
            break;
        default:
            break;
    }
}
static void DispatchNonVisualComponentEvent(DialogPtr dialog, short componentIndex, short eventIndex)
{
    switch (componentIndex)
    {
        default:
            break;
    }
}


static int BridgeWriteRaw(const char *text)
{
    long count = (long)strlen(text);
    if (gTelemetryFile < 0 || gTelemetryFailed)
        return 0;
    if (FSWrite(gTelemetryFile, &count, text) != noErr ||
        count != (long)strlen(text))
    {
        gTelemetryFailed = 1;
        return 0;
    }
    return 1;
}

static void BridgeWriteField(const char *text)
{
    static const char hex[] = "0123456789ABCDEF";
    char encoded[256];
    short encodedLength = 0;
    while (*text != '\0')
    {
        unsigned char value = (unsigned char)*text++;
        short sequenceLength;
        if ((value >= 'A' && value <= 'Z') ||
            (value >= 'a' && value <= 'z') ||
            (value >= '0' && value <= '9') ||
            value == '.' || value == '_' || value == '-')
        {
            sequenceLength = 1;
        }
        else
        {
            sequenceLength = 3;
        }
        if (encodedLength + sequenceLength >= sizeof(encoded))
        {
            encoded[encodedLength] = '\0';
            if (!BridgeWriteRaw(encoded))
                return;
            encodedLength = 0;
        }
        if (sequenceLength == 1)
            encoded[encodedLength++] = (char)value;
        else
        {
            encoded[encodedLength++] = '%';
            encoded[encodedLength++] = hex[value >> 4];
            encoded[encodedLength++] = hex[value & 15];
        }
    }
    if (encodedLength > 0)
    {
        encoded[encodedLength] = '\0';
        BridgeWriteRaw(encoded);
    }
}

static void BridgeWriteNumber(int value)
{
    char digits[12];
    int cursor = 11;
    digits[cursor] = '\0';
    do
    {
        digits[--cursor] = (char)('0' + (value % 10));
        value /= 10;
    } while (value > 0 && cursor > 0);
    BridgeWriteRaw(&digits[cursor]);
}

static void BridgeWriteLine(void)
{
    BridgeWriteRaw("\r");
}

static void BridgeWriteError(const char *code, const char *message)
{
    BridgeWriteRaw("ERROR|");
    BridgeWriteField(code);
    BridgeWriteRaw("|");
    BridgeWriteField(message);
    BridgeWriteLine();
    gTestFailed = 1;
}

static void BridgeWriteEvent(const char *action, const char *id, const char *outcome)
{
    BridgeWriteRaw("EVENT|");
    BridgeWriteField(action);
    BridgeWriteRaw("|");
    BridgeWriteField(id);
    BridgeWriteRaw("|");
    BridgeWriteField(outcome);
    BridgeWriteLine();
    if (strcmp(outcome, "HANDLED") != 0)
        gTestFailed = 1;
}

static Handle DesignerDialogItem(DialogPtr dialog, short item)
{
    short itemType;
    Handle itemHandle;
    Rect itemBounds;
    GetDialogItem(dialog, item, &itemType, &itemHandle, &itemBounds);
    return itemHandle;
}

static short BridgeControlItem(const char *id)
{
    if (strcmp(id, "Instructions") == 0)
        return 1;
    if (strcmp(id, "NoteText") == 0)
        return 2;
    if (strcmp(id, "SaveButton") == 0)
        return 3;
    if (strcmp(id, "LoadButton") == 0)
        return 4;
    if (strcmp(id, "ClearButton") == 0)
        return 5;
    if (strcmp(id, "StatusText") == 0)
        return 6;
    return 0;
}

static const char *BridgeControlId(short item)
{
    switch (item)
    {
        case 1:
            return "Instructions";
        case 2:
            return "NoteText";
        case 3:
            return "SaveButton";
        case 4:
            return "LoadButton";
        case 5:
            return "ClearButton";
        case 6:
            return "StatusText";
        default:
            return "";
    }
}

static void InvalidateDesignerDialogItem(DialogPtr dialog, short item)
{
    short itemType;
    Handle itemHandle;
    Rect itemBounds;
    GrafPtr previousPort;
    GetDialogItem(dialog, item, &itemType, &itemHandle, &itemBounds);
    GetPort(&previousPort);
    SetPort((GrafPtr)dialog);
    InvalRect(&itemBounds);
    SetPort(previousPort);
}

short MacStudioGetControlText(DialogPtr dialog, const char *controlId, unsigned char *text)
{
    short item;
    short itemType;
    Handle itemHandle;
    Rect itemBounds;
    if (dialog == NULL || controlId == NULL || text == NULL)
        return paramErr;
    item = BridgeControlItem(controlId);
    if (item == 0)
        return paramErr;
    GetDialogItem(dialog, item, &itemType, &itemHandle, &itemBounds);
    if (itemHandle == NULL ||
        ((itemType & ctrlItem) == 0 && itemType != statText && itemType != editText))
        return paramErr;
    if ((itemType & ctrlItem) != 0)
        GetControlTitle((ControlHandle)itemHandle, text);
    else
        GetDialogItemText(itemHandle, text);
    return noErr;
}

short MacStudioSetControlText(DialogPtr dialog, const char *controlId, const unsigned char *text)
{
    short item;
    short itemType;
    Handle itemHandle;
    Rect itemBounds;
    if (dialog == NULL || controlId == NULL || text == NULL)
        return paramErr;
    item = BridgeControlItem(controlId);
    if (item == 0)
        return paramErr;
    GetDialogItem(dialog, item, &itemType, &itemHandle, &itemBounds);
    if (itemHandle == NULL ||
        ((itemType & ctrlItem) == 0 && itemType != statText && itemType != editText))
        return paramErr;
    if ((itemType & ctrlItem) != 0)
        SetControlTitle((ControlHandle)itemHandle, text);
    else
        SetDialogItemText(itemHandle, text);
    InvalidateDesignerDialogItem(dialog, item);
    return noErr;
}

short MacStudioGetControlValue(DialogPtr dialog, const char *controlId, short *value)
{
    short item;
    if (value == NULL)
        return paramErr;
    if (dialog == NULL || controlId == NULL)
        return paramErr;
    item = BridgeControlItem(controlId);
    if (item == 0)
        return paramErr;
    switch (item)
    {
        case 1:
        {
            break;
        }
        case 2:
        {
            break;
        }
        case 3:
        {
            break;
        }
        case 4:
        {
            break;
        }
        case 5:
        {
            break;
        }
        case 6:
        {
            break;
        }
        default:
            break;
    }
    return paramErr;
}

short MacStudioSetControlValue(DialogPtr dialog, const char *controlId, short value)
{
    short item;
    if (dialog == NULL || controlId == NULL)
        return paramErr;
    item = BridgeControlItem(controlId);
    if (item == 0)
        return paramErr;
    switch (item)
    {
        case 1:
        {
            break;
        }
        case 2:
        {
            break;
        }
        case 3:
        {
            break;
        }
        case 4:
        {
            break;
        }
        case 5:
        {
            break;
        }
        case 6:
        {
            break;
        }
        default:
            break;
    }
    return paramErr;
}

short MacStudioGetControlBounds(DialogPtr dialog, const char *controlId, Rect *bounds)
{
    short item;
    short itemType;
    Handle itemHandle;
    if (dialog == NULL || controlId == NULL || bounds == NULL)
        return paramErr;
    item = BridgeControlItem(controlId);
    if (item == 0)
        return paramErr;
    GetDialogItem(dialog, item, &itemType, &itemHandle, bounds);
    bounds->top -= 20;
    bounds->bottom -= 20;
    return noErr;
}

short MacStudioSetControlBounds(DialogPtr dialog, const char *controlId, const Rect *bounds)
{
    short item;
    short itemType;
    Handle itemHandle;
    Rect oldBounds;
    Rect itemBounds;
    GrafPtr previousPort;
    short result = noErr;
    if (dialog == NULL || controlId == NULL || bounds == NULL)
        return paramErr;
    if (bounds->left < 0 || bounds->top < 0 || bounds->right <= bounds->left || bounds->bottom <= bounds->top || bounds->right > 462 || bounds->bottom > 262)
        return paramErr;
    item = BridgeControlItem(controlId);
    if (item == 0)
        return paramErr;
    GetDialogItem(dialog, item, &itemType, &itemHandle, &oldBounds);
    if (itemHandle == NULL && (itemType & ctrlItem) != 0)
        return paramErr;
    itemBounds = *bounds;
    itemBounds.top += 20;
    itemBounds.bottom += 20;
    GetPort(&previousPort);
    SetPort((GrafPtr)dialog);
    if ((itemType & ctrlItem) != 0)
    {
        MoveControl((ControlHandle)itemHandle, itemBounds.left, itemBounds.top);
        SizeControl((ControlHandle)itemHandle, (short)(itemBounds.right - itemBounds.left), (short)(itemBounds.bottom - itemBounds.top));
        SetDialogItem(dialog, item, itemType, itemHandle, &itemBounds);
    }
    else
        SetDialogItem(dialog, item, itemType, itemHandle, &itemBounds);
    switch (item)
    {
        case 1:
            break;
        case 2:
            break;
        case 3:
            break;
        case 4:
            break;
        case 5:
            break;
        case 6:
            break;
        default:
            result = paramErr;
            break;
    }
    if (result == noErr)
    {
        InvalRect(&oldBounds);
        InvalRect(&itemBounds);
    }
    SetPort(previousPort);
    return result;
}

short MacStudioGetControlInstructionsBounds(DialogPtr dialog, Rect *bounds)
{
    return MacStudioGetControlBounds(dialog, MACSTUDIO_ID_CONTROLINSTRUCTIONS, bounds);
}

short MacStudioSetControlInstructionsBounds(DialogPtr dialog, const Rect *bounds)
{
    return MacStudioSetControlBounds(dialog, MACSTUDIO_ID_CONTROLINSTRUCTIONS, bounds);
}

short MacStudioGetControlInstructionsText(DialogPtr dialog, unsigned char *text)
{
    return MacStudioGetControlText(dialog, MACSTUDIO_ID_CONTROLINSTRUCTIONS, text);
}

short MacStudioSetControlInstructionsText(DialogPtr dialog, const unsigned char *text)
{
    return MacStudioSetControlText(dialog, MACSTUDIO_ID_CONTROLINSTRUCTIONS, text);
}

short MacStudioGetControlNoteTextBounds(DialogPtr dialog, Rect *bounds)
{
    return MacStudioGetControlBounds(dialog, MACSTUDIO_ID_CONTROLNOTETEXT, bounds);
}

short MacStudioSetControlNoteTextBounds(DialogPtr dialog, const Rect *bounds)
{
    return MacStudioSetControlBounds(dialog, MACSTUDIO_ID_CONTROLNOTETEXT, bounds);
}

short MacStudioGetControlNoteTextText(DialogPtr dialog, unsigned char *text)
{
    return MacStudioGetControlText(dialog, MACSTUDIO_ID_CONTROLNOTETEXT, text);
}

short MacStudioSetControlNoteTextText(DialogPtr dialog, const unsigned char *text)
{
    return MacStudioSetControlText(dialog, MACSTUDIO_ID_CONTROLNOTETEXT, text);
}

short MacStudioGetControlSaveButtonBounds(DialogPtr dialog, Rect *bounds)
{
    return MacStudioGetControlBounds(dialog, MACSTUDIO_ID_CONTROLSAVEBUTTON, bounds);
}

short MacStudioSetControlSaveButtonBounds(DialogPtr dialog, const Rect *bounds)
{
    return MacStudioSetControlBounds(dialog, MACSTUDIO_ID_CONTROLSAVEBUTTON, bounds);
}

short MacStudioGetControlSaveButtonText(DialogPtr dialog, unsigned char *text)
{
    return MacStudioGetControlText(dialog, MACSTUDIO_ID_CONTROLSAVEBUTTON, text);
}

short MacStudioSetControlSaveButtonText(DialogPtr dialog, const unsigned char *text)
{
    return MacStudioSetControlText(dialog, MACSTUDIO_ID_CONTROLSAVEBUTTON, text);
}

short MacStudioGetControlLoadButtonBounds(DialogPtr dialog, Rect *bounds)
{
    return MacStudioGetControlBounds(dialog, MACSTUDIO_ID_CONTROLLOADBUTTON, bounds);
}

short MacStudioSetControlLoadButtonBounds(DialogPtr dialog, const Rect *bounds)
{
    return MacStudioSetControlBounds(dialog, MACSTUDIO_ID_CONTROLLOADBUTTON, bounds);
}

short MacStudioGetControlLoadButtonText(DialogPtr dialog, unsigned char *text)
{
    return MacStudioGetControlText(dialog, MACSTUDIO_ID_CONTROLLOADBUTTON, text);
}

short MacStudioSetControlLoadButtonText(DialogPtr dialog, const unsigned char *text)
{
    return MacStudioSetControlText(dialog, MACSTUDIO_ID_CONTROLLOADBUTTON, text);
}

short MacStudioGetControlClearButtonBounds(DialogPtr dialog, Rect *bounds)
{
    return MacStudioGetControlBounds(dialog, MACSTUDIO_ID_CONTROLCLEARBUTTON, bounds);
}

short MacStudioSetControlClearButtonBounds(DialogPtr dialog, const Rect *bounds)
{
    return MacStudioSetControlBounds(dialog, MACSTUDIO_ID_CONTROLCLEARBUTTON, bounds);
}

short MacStudioGetControlClearButtonText(DialogPtr dialog, unsigned char *text)
{
    return MacStudioGetControlText(dialog, MACSTUDIO_ID_CONTROLCLEARBUTTON, text);
}

short MacStudioSetControlClearButtonText(DialogPtr dialog, const unsigned char *text)
{
    return MacStudioSetControlText(dialog, MACSTUDIO_ID_CONTROLCLEARBUTTON, text);
}

short MacStudioGetControlStatusTextBounds(DialogPtr dialog, Rect *bounds)
{
    return MacStudioGetControlBounds(dialog, MACSTUDIO_ID_CONTROLSTATUSTEXT, bounds);
}

short MacStudioSetControlStatusTextBounds(DialogPtr dialog, const Rect *bounds)
{
    return MacStudioSetControlBounds(dialog, MACSTUDIO_ID_CONTROLSTATUSTEXT, bounds);
}

short MacStudioGetControlStatusTextText(DialogPtr dialog, unsigned char *text)
{
    return MacStudioGetControlText(dialog, MACSTUDIO_ID_CONTROLSTATUSTEXT, text);
}

short MacStudioSetControlStatusTextText(DialogPtr dialog, const unsigned char *text)
{
    return MacStudioSetControlText(dialog, MACSTUDIO_ID_CONTROLSTATUSTEXT, text);
}

static int BridgeStart(void)
{
    ProcessSerialNumber processNumber;
    ProcessInfoRec processInfo;
    Str255 processName;
    FSSpec appSpec;
    FSSpec telemetrySpec;
    unsigned char telemetryName[256];
    const char *telemetryFileName = "MacStudio.out";
    OSErr error;
    error = GetCurrentProcess(&processNumber);
    if (error != noErr)
        return 0;
    memset(&processInfo, 0, sizeof(processInfo));
    processInfo.processInfoLength = sizeof(processInfo);
    processInfo.processName = processName;
    processInfo.processAppSpec = &appSpec;
    error = GetProcessInformation(&processNumber, &processInfo);
    if (error != noErr)
        return 0;
    telemetryName[0] = (unsigned char)strlen(telemetryFileName);
    memcpy(&telemetryName[1], telemetryFileName, telemetryName[0]);
    error = FSMakeFSSpec(appSpec.vRefNum, 2, (ConstStringPtr)telemetryName, &telemetrySpec);
    if (error == noErr)
    {
        error = FSpDelete(&telemetrySpec);
        if (error != noErr)
            return 0;
    }
    else if (error != fnfErr)
        return 0;
    error = FSpCreate(&telemetrySpec, 'MIDE', 'TEXT', smSystemScript);
    if (error != noErr)
        return 0;
    error = FSpOpenDF(&telemetrySpec, fsWrPerm, &gTelemetryFile);
    if (error != noErr)
        return 0;
    gTelemetryVolumeRefNum = telemetrySpec.vRefNum;
    BridgeWriteRaw("MACSTUDIO/2\rREADY\r");
    return !gTelemetryFailed;
}

static void BridgeWriteMetadata(void)
{
    Rect bounds;
    BridgeWriteRaw("FORM|");
    BridgeWriteField("Tiny Notepad");
    BridgeWriteLine();
    BridgeWriteRaw("CONTROL|");
    BridgeWriteField("Instructions");
    BridgeWriteRaw("|");
    BridgeWriteField("static-text");
    BridgeWriteRaw("|");
    BridgeWriteField("Write up to 255 characters. Save stores Note.txt beside the app.");
    BridgeWriteRaw("|");
    if (MacStudioGetControlBounds(gDesignerDialog, "Instructions", &bounds) != noErr)
    {
        BridgeWriteError("BOUNDS", "Could not read runtime control bounds");
        return;
    }
    BridgeWriteNumber(bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.top);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.right - bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.bottom - bounds.top);
    BridgeWriteLine();
    BridgeWriteRaw("CONTROL|");
    BridgeWriteField("NoteText");
    BridgeWriteRaw("|");
    BridgeWriteField("editable-text");
    BridgeWriteRaw("|");
    BridgeWriteField("");
    BridgeWriteRaw("|");
    if (MacStudioGetControlBounds(gDesignerDialog, "NoteText", &bounds) != noErr)
    {
        BridgeWriteError("BOUNDS", "Could not read runtime control bounds");
        return;
    }
    BridgeWriteNumber(bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.top);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.right - bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.bottom - bounds.top);
    BridgeWriteLine();
    BridgeWriteRaw("CONTROL|");
    BridgeWriteField("SaveButton");
    BridgeWriteRaw("|");
    BridgeWriteField("button");
    BridgeWriteRaw("|");
    BridgeWriteField("Save");
    BridgeWriteRaw("|");
    if (MacStudioGetControlBounds(gDesignerDialog, "SaveButton", &bounds) != noErr)
    {
        BridgeWriteError("BOUNDS", "Could not read runtime control bounds");
        return;
    }
    BridgeWriteNumber(bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.top);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.right - bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.bottom - bounds.top);
    BridgeWriteLine();
    BridgeWriteRaw("CONTROL|");
    BridgeWriteField("LoadButton");
    BridgeWriteRaw("|");
    BridgeWriteField("button");
    BridgeWriteRaw("|");
    BridgeWriteField("Load");
    BridgeWriteRaw("|");
    if (MacStudioGetControlBounds(gDesignerDialog, "LoadButton", &bounds) != noErr)
    {
        BridgeWriteError("BOUNDS", "Could not read runtime control bounds");
        return;
    }
    BridgeWriteNumber(bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.top);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.right - bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.bottom - bounds.top);
    BridgeWriteLine();
    BridgeWriteRaw("CONTROL|");
    BridgeWriteField("ClearButton");
    BridgeWriteRaw("|");
    BridgeWriteField("button");
    BridgeWriteRaw("|");
    BridgeWriteField("Clear");
    BridgeWriteRaw("|");
    if (MacStudioGetControlBounds(gDesignerDialog, "ClearButton", &bounds) != noErr)
    {
        BridgeWriteError("BOUNDS", "Could not read runtime control bounds");
        return;
    }
    BridgeWriteNumber(bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.top);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.right - bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.bottom - bounds.top);
    BridgeWriteLine();
    BridgeWriteRaw("CONTROL|");
    BridgeWriteField("StatusText");
    BridgeWriteRaw("|");
    BridgeWriteField("static-text");
    BridgeWriteRaw("|");
    BridgeWriteField("Ready.");
    BridgeWriteRaw("|");
    if (MacStudioGetControlBounds(gDesignerDialog, "StatusText", &bounds) != noErr)
    {
        BridgeWriteError("BOUNDS", "Could not read runtime control bounds");
        return;
    }
    BridgeWriteNumber(bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.top);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.right - bounds.left);
    BridgeWriteRaw("|");
    BridgeWriteNumber(bounds.bottom - bounds.top);
    BridgeWriteLine();
}

static int BridgeProcessRequest(void)
{
    ProcessSerialNumber processNumber;
    ProcessInfoRec processInfo;
    Str255 processName;
    FSSpec appSpec;
    FSSpec requestSpec;
    unsigned char requestName[256];
    const char *requestFileName = "MacStudio.in";
    OSErr error;
    short requestFile;
    long requestLength;
    long bytesRead;
    char request[4097];
    char *line;
    int quitSeen = 0;
    error = GetCurrentProcess(&processNumber);
    if (error != noErr)
    {
        BridgeWriteError("PROCESS_INFO", "Could not identify the application volume");
        return 1;
    }
    memset(&processInfo, 0, sizeof(processInfo));
    processInfo.processInfoLength = sizeof(processInfo);
    processInfo.processName = processName;
    processInfo.processAppSpec = &appSpec;
    error = GetProcessInformation(&processNumber, &processInfo);
    if (error != noErr)
    {
        BridgeWriteError("PROCESS_INFO", "Could not locate the application volume");
        return 1;
    }
    requestName[0] = (unsigned char)strlen(requestFileName);
    memcpy(&requestName[1], requestFileName, requestName[0]);
    error = FSMakeFSSpec(appSpec.vRefNum, 2, (ConstStringPtr)requestName, &requestSpec);
    if (error == fnfErr)
        return 0;
    if (error != noErr)
    {
        BridgeWriteError("REQUEST_FILE", "Could not locate the request file");
        return 1;
    }
    error = FSpOpenDF(&requestSpec, fsRdPerm, &requestFile);
    if (error != noErr)
    {
        BridgeWriteError("REQUEST_FILE", "Could not open the request file");
        return 1;
    }
    gTestSession = 1;
    error = GetEOF(requestFile, &requestLength);
    if (error != noErr || requestLength < 1 || requestLength > 4096)
    {
        FSClose(requestFile);
        BridgeWriteError("REQUEST_SIZE", "Request file must contain 1 to 4096 bytes");
        return 1;
    }
    bytesRead = requestLength;
    error = FSRead(requestFile, &bytesRead, request);
    FSClose(requestFile);
    if (error != noErr || bytesRead != requestLength)
    {
        BridgeWriteError("REQUEST_READ", "Could not read the complete request file");
        return 1;
    }
    request[requestLength] = '\0';
    line = strtok(request, "\r\n");
    if (line == NULL || strcmp(line, "MACSTUDIO/2") != 0)
    {
        BridgeWriteError("PROTOCOL", "Request protocol header is invalid");
        return 1;
    }
    while ((line = strtok(NULL, "\r\n")) != NULL)
    {
        if (strcmp(line, "QUERY_FORM") == 0)
            continue;
        if (strncmp(line, "CLICK|", 6) == 0)
        {
            const char *id = line + 6;
            short item = BridgeControlItem(id);
            int result;
            if (item == 0)
            {
                BridgeWriteError("UNKNOWN_CONTROL", id);
                continue;
            }
            result = HandleDesignerControl(item);
            if (result == 0)
                DispatchUserControlEvent(gDesignerDialog, item);
            ApplyRadioGroupSelection(item);
            switch (item)
            {
                case 1:
                    break;
                case 2:
                    break;
                case 3:
                    break;
                case 4:
                    break;
                case 5:
                    break;
                case 6:
                    break;
                default:
                    break;
            }
            BridgeWriteEvent("CLICK", id, result == 0 ? "HANDLED" : "UNHANDLED");
            continue;
        }
        if (strncmp(line, "GET_TEXT|", 9) == 0)
        {
            const char *id = line + 9;
            unsigned char value[256];
            char printable[256];
            if (MacStudioGetControlText(gDesignerDialog, id, value) != noErr)
            {
                BridgeWriteError("GET_TEXT", id);
                continue;
            }
            memcpy(printable, value + 1, value[0]);
            printable[value[0]] = '\0';
            BridgeWriteRaw("TEXT|");
            BridgeWriteField(id);
            BridgeWriteRaw("|");
            BridgeWriteField(printable);
            BridgeWriteLine();
            continue;
        }
        if (strncmp(line, "WAIT|", 5) == 0)
        {
            long waitTicks = atol(line + 5);
            unsigned long waitUntil;
            EventRecord waitEvent;
            DialogPtr dialog = gDesignerDialog;
            if (waitTicks < 1 || waitTicks > 3600)
            {
                BridgeWriteError("WAIT", "Tick count out of range");
                continue;
            }
            waitUntil = TickCount() + (unsigned long)waitTicks;
            while (TickCount() < waitUntil)
            {
                WaitNextEvent(everyEvent, &waitEvent, 1, NULL);
            }
            (void)dialog;
            continue;
        }
        if (strncmp(line, "MENU|", 5) == 0)
        {
            short menuId = (short)atol(line + 5);
            const char *separator = strchr(line + 5, '|');
            short menuItem = separator == NULL ? 0 : (short)atol(separator + 1);
            int stillRunning = 1;
            char menuName[32];
            sprintf(menuName, "Menu_%d_%d", (int)menuId, (int)menuItem);
            BridgeWriteEvent("MENU", menuName, HandleDesignerMenuChoice(gDesignerDialog, menuId, menuItem, &stillRunning) ? "HANDLED" : "UNHANDLED");
            if (!stillRunning)
                BridgeWriteEvent("QUIT", menuName, "HANDLED");
            continue;
        }
        if (strcmp(line, "QUIT") == 0)
        {
            quitSeen = 1;
            if (strtok(NULL, "\r\n") != NULL)
                BridgeWriteError("PROTOCOL", "QUIT must be the final request command");
            break;
        }
        BridgeWriteError("UNKNOWN_COMMAND", line);
    }
    if (!quitSeen)
        BridgeWriteError("PROTOCOL", "Request did not contain QUIT");
    return 1;
}

static int HandleDesignerControl(short item)
{
    switch (item)
    {
        case 1:
            return 0;
        case 2:
            return 0;
        case 3:
            return 0;
        case 4:
            return 0;
        case 5:
            return 0;
        case 6:
            return 0;
        default:
            return 1;
    }
}

static void ApplyRadioGroupSelection(short item)
{
}

static void CleanupDesignerWidgets(DialogPtr dialog)
{
}

static void DrawTestCompletionMarker(DialogPtr dialog)
{
    static const unsigned char marker[7][7] =
    {
        { 1, 1, 1, 1, 1, 1, 1 },
        { 1, 0, 0, 0, 0, 0, 1 },
        { 1, 0, 1, 1, 1, 0, 1 },
        { 1, 0, 1, 0, 1, 0, 1 },
        { 1, 0, 1, 1, 1, 0, 1 },
        { 1, 0, 0, 0, 0, 0, 1 },
        { 1, 1, 1, 1, 1, 1, 1 },
    };
    Rect cell;
    short row;
    short column;
    SetPort((GrafPtr)dialog);
    for (row = 0; row < 7; row++)
    {
        for (column = 0; column < 7; column++)
        {
            SetRect(&cell, 435 + column * 3, 235 + row * 3, 435 + (column + 1) * 3, 235 + (row + 1) * 3);
            ForeColor(marker[row][column] ? blackColor : whiteColor);
            PaintRect(&cell);
        }
    }
}

static int HandleDesignerMenuChoice(DialogPtr dialog, short menuId, short menuItem, int *formRunning)
{
    (void)dialog;
    (void)menuItem;
    (void)formRunning;
    switch (menuId)
    {
        default:
            return 0;
    }
}

int MacStudioRunForm(void)
{
    int formRunning = 1;
    int bridgeStarted = 0;
    InitGraf(&qd.thePort);
    InitFonts();
    InitWindows();
    InitMenus();
    TEInit();
    InitDialogs(NULL);
    InitCursor();

    DialogPtr dialog = GetNewDialog(128, NULL, (WindowPtr)-1);
    if (dialog == NULL)
    {
        BridgeWriteError("FORM_RESOURCE", "Could not create the form dialog");
        BridgeFinish();
        return 1;
    }
    gDesignerDialog = dialog;
    ShowWindow((WindowPtr)dialog);
    bridgeStarted = BridgeStart();

                    if (gTestSession)
                    {
                        Str255 testValue;
                        Handle textItem;
                        const char *testText = "Widget Test";
                        short textLength = (short)strlen(testText);
                        textItem = DesignerDialogItem(gDesignerDialog, 2);
                        testValue[0] = (unsigned char)textLength;
                        memcpy(&testValue[1], testText, (size_t)textLength);
                        SetDialogItemText(textItem, testValue);
                        GetDialogItemText(textItem, testValue);
                        if (testValue[0] != (unsigned char)textLength || memcmp(&testValue[1], testText, (size_t)textLength) != 0)
                            BridgeWriteError("EDIT_TEXT", "Edit field value did not round-trip");
                    }
    MacStudioFormDidLoad((NotepadForm)dialog);
    if (bridgeStarted)
        BridgeWriteMetadata();
    if (bridgeStarted && BridgeProcessRequest())
    {
        BridgeFinish();
        if (gTestSession)
        {
            DrawTestCompletionMarker(dialog);
            EventRecord event;
            while (1)
                WaitNextEvent(everyEvent, &event, 30, NULL);
        }
        CleanupDesignerWidgets(dialog);
        DisposeDialog(dialog);
        return (gTestFailed || gTelemetryFailed) ? 1 : 0;
    }

    EventRecord event;
    short item = 0;
    while (formRunning)
    {
        short clickedItemType;
        Handle clickedItemHandle;
        Rect clickedItemBounds;
        Boolean clickedControl = false;
        item = 0;
        WaitNextEvent(everyEvent, &event, 30, NULL);
        if (event.what == mouseDown)
        {
            WindowPtr clickedWindow = NULL;
            short windowPart = FindWindow(event.where, &clickedWindow);
            if (clickedWindow == (WindowPtr)dialog)
            {
                if (windowPart == inDrag)
                {
                    DragWindow((WindowPtr)dialog, event.where, &qd.screenBits.bounds);
                    continue;
                }
                if (windowPart == inGoAway)
                {
                    if (TrackGoAway((WindowPtr)dialog, event.where))
                        formRunning = 0;
                    continue;
                }
            }
        }
        if (IsDialogEvent(&event))
            DialogSelect(&event, &dialog, &item);
        if (item > 0)
        {
            GetDialogItem(dialog, item, &clickedItemType, &clickedItemHandle, &clickedItemBounds);
            clickedControl = (clickedItemType & ctrlItem) != 0;
        }
        if (item > 0)
            ApplyRadioGroupSelection(item);
        if (event.what == mouseDown && !clickedControl)
        {
            Point where = event.where;
            SetPort((GrafPtr)dialog);
            GlobalToLocal(&where);
        }
        if (item <= 0)
            continue;
        const char *controlId = BridgeControlId(item);
        int result = HandleDesignerControl(item);
        if (result == 0)
            DispatchUserControlEvent(dialog, item);
        ApplyRadioGroupSelection(item);
        if (*controlId != '\0')
        {
            BridgeWriteEvent("CLICK", controlId, result == 0 ? "HANDLED" : "UNHANDLED");
        }
        else
        {
            BridgeWriteError("UNKNOWN_CONTROL", "Dialog returned an unknown item number");
        }
        switch (item)
        {
            case 1:
                break;
            case 2:
                break;
            case 3:
                break;
            case 4:
                break;
            case 5:
                break;
            case 6:
                break;
            default:
                break;
        }
    }
    CleanupDesignerWidgets(dialog);
    DisposeDialog(dialog);
    BridgeFinish();
    return (gTestFailed || gTelemetryFailed || !bridgeStarted) ? 1 : 0;
}

static void BridgeFinish(void)
{
    if (gTelemetryFile >= 0)
    {
        BridgeWriteRaw("DONE\r");
        FSClose(gTelemetryFile);
        gTelemetryFile = -1;
        FlushVol(0, gTelemetryVolumeRefNum);
    }
}
