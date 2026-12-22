; VPVIP Windows Installer Script (Inno Setup 6)
; Compiles to ..\publish\VPVIP-Setup.exe

#define MyAppName "VPVIP"
#define MyAppVersion "1.1.0"
#define MyAppPublisher "VPVIP"
#define MyAppExeName "VPVIP.exe"

[Setup]
AppId={{8F4C7E2D-5A3B-4E19-9D2A-7B6E3C1F4A80}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\src\VPVIP\Assets\vpvip.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
OutputDir=..\publish
OutputBaseFilename=VPVIP-Setup
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "assocvip"; Description: "Associate .vip playlist files with {#MyAppName}"; GroupDescription: "File Associations:"
Name: "registervideo"; Description: "Register {#MyAppName} in Windows 'Open with' for video files"; GroupDescription: "File Associations:"

[Files]
Source: "..\publish\VPVIP-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; .vip playlist association
Root: HKCR; Subkey: ".vip"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Playlist"; Flags: uninsdeletevalue; Tasks: assocvip
Root: HKCR; Subkey: "VPVIP.Playlist"; ValueType: string; ValueName: ""; ValueData: "VPVIP Very Important Playlist"; Flags: uninsdeletekey; Tasks: assocvip
Root: HKCR; Subkey: "VPVIP.Playlist\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Tasks: assocvip
Root: HKCR; Subkey: "VPVIP.Playlist\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: assocvip

; Windows Default Apps / Open With registration for video files
Root: HKLM; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: "Software\{#MyAppName}\Capabilities"; Flags: uninsdeletevalue; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "{#MyAppName}"; Flags: uninsdeletekey; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "VPVIP Video Player & Very Important Playlists"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mkv"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mp4"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".avi"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mov"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wmv"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".webm"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".flv"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".m4v"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".ts"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mpg"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mpeg"; ValueData: "VPVIP.Video"; Tasks: registervideo
Root: HKCR; Subkey: "VPVIP.Video"; ValueType: string; ValueName: ""; ValueData: "VPVIP Video File"; Flags: uninsdeletekey; Tasks: registervideo
Root: HKCR; Subkey: "VPVIP.Video\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Tasks: registervideo
Root: HKCR; Subkey: "VPVIP.Video\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: registervideo

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
