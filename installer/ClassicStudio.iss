#ifndef AppVersion
  #error Run build-installer.ps1 to publish, validate and compile the installer.
#endif

[Setup]
AppId={{752BA281-BC69-4F85-9B9B-9F308F0E7A8F}
AppName=ClassicStudio
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\ClassicStudio
DefaultGroupName=ClassicStudio
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
ChangesAssociations=yes
UninstallDisplayIcon={app}\ClassicStudio.exe
SetupIconFile={#SourcePath}\..\src\ClassicMacIde.App\Assets\ClassicStudio.ico
SourceDir=..\build\installer
OutputDir=compiled
LicenseFile=License.txt
InfoAfterFile=..\..\installer\NextSteps.txt
Compression=lzma2
SolidCompression=yes
TimeStampsInUTC=yes
TouchDate=2020-01-01
TouchTime=00:00

[Messages]
WizardInfoAfter=Next steps
InfoAfterLabel=Set up the tools for your target platform.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
#include "..\build\installer\Payload.iss"

[Icons]
Name: "{group}\ClassicStudio"; Filename: "{app}\ClassicStudio.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\ClassicStudio"; Filename: "{app}\ClassicStudio.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Classes\.cmideproj\OpenWithProgids"; ValueType: string; ValueName: "ClassicStudio.Project"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKA; Subkey: "Software\Classes\ClassicStudio.Project"; ValueType: string; ValueData: "ClassicStudio Project"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\ClassicStudio.Project\DefaultIcon"; ValueType: string; ValueData: "{app}\ClassicStudio.exe,0"
Root: HKA; Subkey: "Software\Classes\ClassicStudio.Project\shell\open\command"; ValueType: string; ValueData: """{app}\ClassicStudio.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\Applications\ClassicStudio.exe\SupportedTypes"; ValueType: string; ValueName: ".cmideproj"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty
