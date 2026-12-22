; VPVIP Windows Installer Script (Inno Setup 6)
; Compiles to ..\publish\VPVIP-Setup.exe

#define MyAppName "VPVIP"
#define MyAppVersion "1.2.1"
#define MyAppPublisher "VPVIP"
#define MyAppExeName "VPVIP.exe"

[Setup]
AppId={{8F4C7E2D-5A3B-4E19-9D2A-7B6E3C1F4A80}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableWelcomePage=no
DisableProgramGroupPage=yes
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
Name: "assocvideo"; Description: "Associate common video files (.mp4, .mkv, .avi, .mov, .webm, etc.) with {#MyAppName}"; GroupDescription: "File Associations:"
Name: "registervideo"; Description: "Register {#MyAppName} in Windows 'Open with' for video files"; GroupDescription: "File Associations:"

[Files]
Source: "..\src\VPVIP\Assets\vpvip-bg.png"; Flags: dontcopy
Source: "..\src\VPVIP\Assets\vpvip-triangle.png"; Flags: dontcopy
Source: "..\src\VPVIP\Assets\vpvip-v.png"; Flags: dontcopy
Source: "..\publish\VPVIP-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{code:GetStartMenuFolder}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Check: ShouldCreateStartMenuIcons
Name: "{autoprograms}\{code:GetStartMenuFolder}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"; Check: ShouldCreateStartMenuIcons
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; .vip playlist association
Root: HKCR; Subkey: ".vip"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Playlist"; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: assocvip
Root: HKCR; Subkey: "VPVIP.Playlist"; ValueType: string; ValueName: ""; ValueData: "VPVIP Very Important Playlist"; Flags: uninsdeletekey; Tasks: assocvip
Root: HKCR; Subkey: "VPVIP.Playlist\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Tasks: assocvip
Root: HKCR; Subkey: "VPVIP.Playlist\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: assocvip

; Windows Default Apps / Open With registration for video files
Root: HKLM; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: "Software\{#MyAppName}\Capabilities"; Flags: uninsdeletevalue; Tasks: registervideo
Root: HKLM; Subkey: "Software\{#MyAppName}"; Flags: uninsdeletekeyifempty; Tasks: registervideo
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
Root: HKCR; Subkey: "VPVIP.Video"; ValueType: string; ValueName: ""; ValueData: "VPVIP Video File"; Flags: uninsdeletekey; Tasks: registervideo or assocvideo
Root: HKCR; Subkey: "VPVIP.Video\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Tasks: registervideo or assocvideo
Root: HKCR; Subkey: "VPVIP.Video\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: registervideo or assocvideo

; Direct video file associations (when selected)
Root: HKCR; Subkey: ".mkv"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mp4"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".avi"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mov"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".wmv"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".webm"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".flv"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".m4v"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".ts"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mpg"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mpeg"; ValueType: string; ValueName: ""; ValueData: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo

Root: HKCR; Subkey: ".mkv\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mp4\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".avi\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mov\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".wmv\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".webm\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".flv\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".m4v\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".ts\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mpg\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo
Root: HKCR; Subkey: ".mpeg\OpenWithProgids"; ValueType: none; ValueName: "VPVIP.Video"; Flags: uninsdeletevalue; Tasks: assocvideo

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
type
  TGdiplusStartupInput = record
    GdiplusVersion: Cardinal;
    DebugEventCallback: Longint;
    SuppressBackgroundThread: BOOL;
    SuppressExternalCodecs: BOOL;
  end;

const
  LOGO_ANIM_TOTAL_FRAMES = 115; // ~1.85 seconds at ~60fps (16ms)

var
  StartMenuLabel: TNewStaticText;
  StartMenuEdit: TNewEdit;
  NoIconsCheck: TNewCheckBox;
  LogoPanel: TPanel;
  LogoImage: TBitmapImage;
  LogoTimerID: UINT_PTR;
  LogoAnimTick: Integer;
  LogoAnimPlayed: Boolean;
  LogoSize: Integer;
  GdipToken: DWORD;
  ImgBg: THandle;
  ImgTri: THandle;
  ImgV: THandle;

function SetTimer(hWnd: HWND; nIDEvent: UINT_PTR; uElapse: UINT; lpTimerFunc: NativeInt): UINT_PTR;
  external 'SetTimer@user32.dll stdcall';
function KillTimer(hWnd: HWND; uIDEvent: UINT_PTR): BOOL;
  external 'KillTimer@user32.dll stdcall';

function GdiplusStartup(var token: DWORD; var input: TGdiplusStartupInput; output: DWORD): Integer;
  external 'GdiplusStartup@gdiplus.dll stdcall';
procedure GdiplusShutdown(token: DWORD);
  external 'GdiplusShutdown@gdiplus.dll stdcall';
function GdipLoadImageFromFile(filename: string; var image: THandle): Integer;
  external 'GdipLoadImageFromFile@gdiplus.dll stdcall';
function GdipDisposeImage(image: THandle): Integer;
  external 'GdipDisposeImage@gdiplus.dll stdcall';
function GdipCreateFromHDC(hdc: HDC; var graphics: THandle): Integer;
  external 'GdipCreateFromHDC@gdiplus.dll stdcall';
function GdipDeleteGraphics(graphics: THandle): Integer;
  external 'GdipDeleteGraphics@gdiplus.dll stdcall';
function GdipGraphicsClear(graphics: THandle; color: DWORD): Integer;
  external 'GdipGraphicsClear@gdiplus.dll stdcall';
function GdipSetInterpolationMode(graphics: THandle; interpolationMode: Integer): Integer;
  external 'GdipSetInterpolationMode@gdiplus.dll stdcall';
function GdipSetSmoothingMode(graphics: THandle; smoothingMode: Integer): Integer;
  external 'GdipSetSmoothingMode@gdiplus.dll stdcall';
function GdipTranslateWorldTransform(graphics: THandle; dx, dy: Single; order: Integer): Integer;
  external 'GdipTranslateWorldTransform@gdiplus.dll stdcall';
function GdipRotateWorldTransform(graphics: THandle; angle: Single; order: Integer): Integer;
  external 'GdipRotateWorldTransform@gdiplus.dll stdcall';
function GdipScaleWorldTransform(graphics: THandle; sx, sy: Single; order: Integer): Integer;
  external 'GdipScaleWorldTransform@gdiplus.dll stdcall';
function GdipResetWorldTransform(graphics: THandle): Integer;
  external 'GdipResetWorldTransform@gdiplus.dll stdcall';
function GdipDrawImageRectI(graphics: THandle; image: THandle; x, y, width, height: Integer): Integer;
  external 'GdipDrawImageRectI@gdiplus.dll stdcall';

function EaseOutQuint(t: Extended): Extended;
var
  inv: Extended;
begin
  if t <= 0.0 then
    Result := 0.0
  else if t >= 1.0 then
    Result := 1.0
  else
  begin
    inv := 1.0 - t;
    Result := 1.0 - (inv * inv * inv * inv * inv);
  end;
end;

procedure RenderLogoFrame(Progress: Extended);
var
  Graphics: THandle;
  Ease, TriAngle, VAngle, ScaleVal: Extended;
  TriPivotX, TriPivotY, VPivotX, VPivotY: Single;
begin
  if not Assigned(LogoImage) or (GdipToken = 0) then
    Exit;

  Ease := EaseOutQuint(Progress);
  // Triangle rotates clockwise (+360 -> 0); V counter-rotates (-360 -> 0) with decreasing acceleration
  TriAngle := -360.0 * (1.0 - Ease);
  VAngle := 360.0 * (1.0 - Ease);
  ScaleVal := 0.78 + 0.22 * Ease;

  if GdipCreateFromHDC(LogoImage.Bitmap.Canvas.Handle, Graphics) <> 0 then
    Exit;

  try
    GdipSetInterpolationMode(Graphics, 7); // InterpolationModeHighQualityBicubic
    GdipSetSmoothingMode(Graphics, 4);     // SmoothingModeHighQuality
    GdipGraphicsClear(Graphics, $FF07080C); // #07080C Obsidian Spatial background

    // 1. Static rounded-square metallic frame + dark background
    if ImgBg <> 0 then
      GdipDrawImageRectI(Graphics, ImgBg, 0, 0, LogoSize, LogoSize);

    // 2. Rotating Triangle around its centroid (235, 255.5 in 512x512)
    if ImgTri <> 0 then
    begin
      TriPivotX := LogoSize * (235.0 / 512.0);
      TriPivotY := LogoSize * (255.5 / 512.0);
      GdipResetWorldTransform(Graphics);
      GdipTranslateWorldTransform(Graphics, TriPivotX, TriPivotY, 0);
      GdipRotateWorldTransform(Graphics, TriAngle, 0);
      GdipScaleWorldTransform(Graphics, ScaleVal, ScaleVal, 0);
      GdipTranslateWorldTransform(Graphics, -TriPivotX, -TriPivotY, 0);
      GdipDrawImageRectI(Graphics, ImgTri, 0, 0, LogoSize, LogoSize);
    end;

    // 3. Counter-rotating "V" around its center (223, 252 in 512x512)
    if ImgV <> 0 then
    begin
      VPivotX := LogoSize * (223.0 / 512.0);
      VPivotY := LogoSize * (252.0 / 512.0);
      GdipResetWorldTransform(Graphics);
      GdipTranslateWorldTransform(Graphics, VPivotX, VPivotY, 0);
      GdipRotateWorldTransform(Graphics, VAngle, 0);
      GdipScaleWorldTransform(Graphics, ScaleVal, ScaleVal, 0);
      GdipTranslateWorldTransform(Graphics, -VPivotX, -VPivotY, 0);
      GdipDrawImageRectI(Graphics, ImgV, 0, 0, LogoSize, LogoSize);
    end;

    GdipResetWorldTransform(Graphics);
  finally
    GdipDeleteGraphics(Graphics);
  end;

  LogoImage.Invalidate;
end;

procedure StopLogoAnimation;
begin
  if LogoTimerID <> 0 then
  begin
    KillTimer(0, LogoTimerID);
    LogoTimerID := 0;
  end;
end;

procedure LogoAnimTimerProc(hWnd: HWND; uMsg: UINT; idEvent: UINT_PTR; dwTime: DWORD);
var
  Progress: Extended;
begin
  if not Assigned(LogoImage) or not Assigned(LogoPanel) then
  begin
    StopLogoAnimation;
    Exit;
  end;

  LogoAnimTick := LogoAnimTick + 1;
  Progress := LogoAnimTick / (LOGO_ANIM_TOTAL_FRAMES * 1.0);

  if Progress >= 1.0 then
  begin
    RenderLogoFrame(1.0);
    LogoAnimPlayed := True;
    StopLogoAnimation;
  end
  else
  begin
    RenderLogoFrame(Progress);
  end;
end;

procedure StartLogoAnimation;
begin
  if LogoAnimPlayed then
  begin
    RenderLogoFrame(1.0);
    Exit;
  end;

  if LogoTimerID = 0 then
  begin
    LogoAnimTick := 0;
    RenderLogoFrame(0.0);
    LogoTimerID := SetTimer(0, 0, 16, CreateCallback(@LogoAnimTimerProc));
  end;
end;

procedure ShutdownGdiplus;
begin
  if ImgBg <> 0 then begin GdipDisposeImage(ImgBg); ImgBg := 0; end;
  if ImgTri <> 0 then begin GdipDisposeImage(ImgTri); ImgTri := 0; end;
  if ImgV <> 0 then begin GdipDisposeImage(ImgV); ImgV := 0; end;
  if GdipToken <> 0 then begin GdiplusShutdown(GdipToken); GdipToken := 0; end;
end;

procedure NoIconsCheckClick(Sender: TObject);
begin
  StartMenuEdit.Enabled := not NoIconsCheck.Checked;
end;

procedure InitializeWizard;
var
  TopPos: Integer;
  GdipInput: TGdiplusStartupInput;
begin
  // Welcome / Introduction page with animated VPVIP logo + feature groups overview
  WizardForm.WelcomeLabel1.Caption := 'Welcome to {#MyAppName} {#MyAppVersion}';
  WizardForm.WelcomeLabel2.Caption :=
    '{#MyAppName} is built to adapt to the way you watch.' + #13#10 + #13#10 +
    'Right after installation, take 2 minutes with "Take Control" to personalize the 4 feature groups:' + #13#10 +
    '  • Look & Experience — Skins, time display & playlist layout' + #13#10 +
    '  • Subtitles & Languages — Auto-fetch, language & readability' + #13#10 +
    '  • Playback & Resume — Resume memory, continuous play & seek step' + #13#10 +
    '  • Controls & Shortcuts — Mouse gestures & visual shortcut editor' + #13#10 + #13#10 +
    'Click Next to choose where to install {#MyAppName}.';
  WizardForm.WelcomeLabel2.Height := ScaleY(230);

  LogoPanel := TPanel.Create(WizardForm.WelcomePage);
  LogoPanel.Parent := WizardForm.WelcomePage;
  LogoPanel.Left := 0;
  LogoPanel.Top := 0;
  LogoPanel.Width := WizardForm.WizardBitmapImage.Width;
  LogoPanel.Height := WizardForm.WelcomePage.Height;
  LogoPanel.Color := $0C0807; // #07080C Obsidian Spatial background
  LogoPanel.BevelOuter := bvNone;
  LogoPanel.ParentBackground := False;
  WizardForm.WizardBitmapImage.Visible := False;

  GdipInput.GdiplusVersion := 1;
  GdipInput.DebugEventCallback := 0;
  GdipInput.SuppressBackgroundThread := False;
  GdipInput.SuppressExternalCodecs := False;
  GdiplusStartup(GdipToken, GdipInput, 0);

  ExtractTemporaryFile('vpvip-bg.png');
  ExtractTemporaryFile('vpvip-triangle.png');
  ExtractTemporaryFile('vpvip-v.png');
  GdipLoadImageFromFile(ExpandConstant('{tmp}\vpvip-bg.png'), ImgBg);
  GdipLoadImageFromFile(ExpandConstant('{tmp}\vpvip-triangle.png'), ImgTri);
  GdipLoadImageFromFile(ExpandConstant('{tmp}\vpvip-v.png'), ImgV);

  LogoSize := ScaleX(116);
  LogoImage := TBitmapImage.Create(LogoPanel);
  LogoImage.Parent := LogoPanel;
  LogoImage.AutoSize := False;
  LogoImage.Stretch := False;
  LogoImage.Width := LogoSize;
  LogoImage.Height := LogoSize;
  LogoImage.Bitmap.Width := LogoSize;
  LogoImage.Bitmap.Height := LogoSize;
  LogoImage.Left := (LogoPanel.Width - LogoSize) div 2;
  LogoImage.Top := (LogoPanel.Height - LogoSize) div 2;

  StartLogoAnimation;

  // Combined Destination & Start Menu page
  TopPos := WizardForm.DirEdit.Top + WizardForm.DirEdit.Height + ScaleY(24);

  StartMenuLabel := TNewStaticText.Create(WizardForm.SelectDirPage);
  StartMenuLabel.Parent := WizardForm.SelectDirPage;
  StartMenuLabel.Left := WizardForm.DirEdit.Left;
  StartMenuLabel.Top := TopPos;
  StartMenuLabel.Caption := 'Start Menu shortcuts folder:';

  StartMenuEdit := TNewEdit.Create(WizardForm.SelectDirPage);
  StartMenuEdit.Parent := WizardForm.SelectDirPage;
  StartMenuEdit.Left := WizardForm.DirEdit.Left;
  StartMenuEdit.Top := StartMenuLabel.Top + StartMenuLabel.Height + ScaleY(6);
  StartMenuEdit.Width := WizardForm.DirEdit.Width;
  StartMenuEdit.Text := '{#MyAppName}';

  NoIconsCheck := TNewCheckBox.Create(WizardForm.SelectDirPage);
  NoIconsCheck.Parent := WizardForm.SelectDirPage;
  NoIconsCheck.Left := WizardForm.DirEdit.Left;
  NoIconsCheck.Top := StartMenuEdit.Top + StartMenuEdit.Height + ScaleY(8);
  NoIconsCheck.Width := WizardForm.DirEdit.Width;
  NoIconsCheck.Caption := 'Don''t create a Start Menu folder';
  NoIconsCheck.OnClick := @NoIconsCheckClick;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpWelcome then
    StartLogoAnimation
  else
    StopLogoAnimation;

  if CurPageID = wpSelectDir then
  begin
    WizardForm.PageNameLabel.Caption := 'Select Destination & Start Menu';
    WizardForm.PageDescriptionLabel.Caption := 'Where should {#MyAppName} be installed and its shortcuts placed?';
  end;
end;

procedure DeinitializeSetup;
begin
  StopLogoAnimation;
  ShutdownGdiplus;
end;

function GetStartMenuFolder(Param: string): string;
begin
  if Assigned(StartMenuEdit) and (Trim(StartMenuEdit.Text) <> '') then
    Result := Trim(StartMenuEdit.Text)
  else
    Result := '{#MyAppName}';
end;

function ShouldCreateStartMenuIcons: Boolean;
begin
  Result := not (Assigned(NoIconsCheck) and NoIconsCheck.Checked);
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: string): string;
var
  S: string;
begin
  S := '';
  if MemoDirInfo <> '' then
    S := S + MemoDirInfo + NewLine + NewLine;
  if ShouldCreateStartMenuIcons then
    S := S + 'Start Menu folder:' + NewLine + Space + GetStartMenuFolder('') + NewLine + NewLine
  else
    S := S + 'Start Menu folder:' + NewLine + Space + '(Do not create a Start Menu folder)' + NewLine + NewLine;
  if MemoTasksInfo <> '' then
    S := S + MemoTasksInfo + NewLine;
  Result := S;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  TempDir: string;
  UserDataDir: string;
  PromptText: string;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;

  // Always remove temporary runtime files/logs (not user data).
  TempDir := AddBackslash(GetTempDir()) + '{#MyAppName}';
  if DirExists(TempDir) then
    DelTree(TempDir, True, True, True);

  // Ask the user whether to delete or keep personal settings and playback history.
  UserDataDir := ExpandConstant('{userappdata}\{#MyAppName}');
  if DirExists(UserDataDir) and (not UninstallSilent()) then
  begin
    PromptText :=
      '{#MyAppName} has been uninstalled from your computer.' + #13#10 + #13#10 +
      'Your personal data is stored locally in:' + #13#10 +
      UserDataDir + #13#10 + #13#10 +
      'This folder contains your preferences (theme, volume, keyboard shortcuts, subtitle settings) ' +
      'and your playback history (recent files and resume positions). {#MyAppName} never uploads this data.' + #13#10 + #13#10 +
      'Do you want to permanently delete this personal data?' + #13#10 +
      '  • Yes — Remove everything completely (clean uninstall).' + #13#10 +
      '  • No — Keep your settings and playback history in case you reinstall {#MyAppName} later.';

    if MsgBox(PromptText, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(UserDataDir, True, True, True);
  end;
end;
