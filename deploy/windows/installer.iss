; Inno Setup script for SELYTRIX Desktop (spec PART 2.3).
; Build: publish the desktop app self-contained, then compile this script with ISCC.

#define AppName "SELYTRIX"
#define AppVersion "1.0.1"
#define AppPublisher "SELYTRIX"
#define AppExeName "Selytrix.exe"

[Setup]
AppId={{8E1A0C6D-5D6A-4F4B-9C2A-3E1F2A4B5C6D}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://selytrix.local
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
; Per-user installation as default (spec: no admin rights required)
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputBaseFilename=SELYTRIX-Setup-x64
OutputDir=..\..\dist
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#AppExeName}
; Preserve user settings on updates:
UninstallFilesDir={app}\uninst

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Files]
; Self-contained publish output (single folder):
Source: "..\..\src\Selytrix.Desktop\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "Start SELYTRIX automatically at login"; Flags: checkedonce

[Registry]
; Autostart per user (spec PART 2.3):
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "SELYTRIX"; ValueData: """{app}\{#AppExeName}"" --minimized"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; nothing external to clean up; registry value removed via uninsdeletevalue

[UninstallDelete]
; Keep %APPDATA%\Selytrix settings on uninstall only if the user chooses to keep them;
; Inno always removes {app}. Client settings live outside {app} and are documented in docs.
