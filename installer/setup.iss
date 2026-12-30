#define Name "Magic Tray Tool"
[Setup]
AppId=MagicKeyboardTransfer.90BF7204
AppName={#Name}
AppVersion=1.3.5
VersionInfoVersion=1.3.5.0
DefaultDirName={localappdata}\Programs\{#Name}
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
AllowNoIcons=yes
DefaultGroupName={#Name}
UsePreviousGroup=no
OutputDir=..\dist
OutputBaseFilename=MagicTrayTool-1.3.5-Setup
SetupIconFile=..\assets\keyboard.ico
UninstallDisplayIcon={app}\{#Name}.exe
WizardStyle=modern
MinVersion=10.0
Compression=lzma2
[Languages]
Name: en; MessagesFile: compiler:Default.isl
Name: zh; MessagesFile: zh.isl
Name: ja; MessagesFile: compiler:Languages\Japanese.isl
Name: ko; MessagesFile: compiler:Languages\Korean.isl
[CustomMessages]
en.Auto=Start at sign-in
zh.Auto=登录 Windows 时自动启动
ja.Auto=ログイン時に起動
ko.Auto=로그인 시 자동 실행
[Tasks]
Name: startup; Description: "{cm:Auto}"
[Files]
Source: "..\dist\{#Name}.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\{#Name}.exe.sig"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Magic Keyboard Transfer.exe"; DestDir: "{app}"; Flags: ignoreversion; Check: LegacyUpgrade
Source: "..\dist\Magic Keyboard Transfer.exe.sig"; DestDir: "{app}"; Flags: ignoreversion; Check: LegacyUpgrade
[InstallDelete]
Type: files; Name: "{userprograms}\Magic Keyboard Transfer\Magic Keyboard Transfer.lnk"; Check: LegacyUpgrade
Type: dirifempty; Name: "{userprograms}\Magic Keyboard Transfer"; Check: LegacyUpgrade
[Icons]
Name: "{group}\{#Name}"; Filename: "{app}\{#Name}.exe"
[Registry]
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "LastUpdateCheckUtc"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "AutoUpdate"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "KeyRemapping"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "MenuLanguage"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "UpdateStatus"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "RemindAtUtc"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "DynamicIcon"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#Name}"; ValueData: """{app}\{#Name}.exe"""; Tasks: startup
[Run]
Filename: "{app}\{#Name}.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: postinstall nowait skipifsilent
[Code]
function LegacyUpgrade: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\Magic Keyboard Transfer.exe')) and
            FileExists(ExpandConstant('{app}\Magic Keyboard Transfer.exe.sig'));
end;

procedure MigrateStartup;
var v: String;
begin
  if RegQueryStringValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','Magic Keyboard Transfer',v) then
    if CompareText(v,ExpandConstant('"{app}\Magic Keyboard Transfer.exe"'))=0 then
      RegDeleteValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','Magic Keyboard Transfer');
end;

procedure CurPageChanged(CurPageID: Integer);
var v: String;
begin
  if (CurPageID = wpSelectTasks) and not WizardSilent and LegacyUpgrade then
    WizardForm.TasksList.Checked[0] :=
      RegQueryStringValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','Magic Keyboard Transfer',v) or
      RegQueryStringValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','{#Name}',v);
end;
procedure ClearStartup;
var v: String;
begin
if RegQueryStringValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','{#Name}',v) then
if CompareText(v,ExpandConstant('"{app}\{#Name}.exe"'))=0 then
RegDeleteValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','{#Name}');
end;
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectDir then
    if (CompareText(ExtractFileName(RemoveBackslashUnlessRoot(WizardDirValue)), '{#Name}') <> 0) and
       (CompareText(ExtractFileName(RemoveBackslashUnlessRoot(WizardDirValue)), 'Magic Keyboard Transfer') <> 0) then
      WizardForm.DirEdit.Text := AddBackslash(WizardDirValue) + '{#Name}';
end;

procedure CurStepChanged(S: TSetupStep);
var Code: Integer;
begin
if S=ssPostInstall then begin
  MigrateStartup;
  if not Exec(ExpandConstant('{app}\{#Name}.exe'), '--secure-install', '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then
    Log('Security check failed. Verify program integrity and dedicated directory permissions.');
end;
if S=ssPostInstall then if not WizardIsTaskSelected('startup') then ClearStartup;
end;
procedure CurUninstallStepChanged(S: TUninstallStep);
var r: Integer;
begin
if S=usUninstall then begin
ClearStartup;
if FileExists(ExpandConstant('{app}\{#Name}.exe')) then
Exec(ExpandConstant('{app}\{#Name}.exe'),'stop','',SW_HIDE,ewWaitUntilTerminated,r);
Sleep(600);
end;
end;













