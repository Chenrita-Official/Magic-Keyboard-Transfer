#define Name "Magic Keyboard Transfer"
[Setup]
AppId=MagicKeyboardTransfer.90BF7204
AppName={#Name}
AppVersion=1.2.0
VersionInfoVersion=1.2.0.0
DefaultDirName={localappdata}\Programs\{#Name}
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
AllowNoIcons=yes
DefaultGroupName={#Name}
OutputDir=..\dist
OutputBaseFilename=MagicKeyboardTransfer-1.2.0-Setup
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
[Icons]
Name: "{group}\{#Name}"; Filename: "{app}\{#Name}.exe"
[Registry]
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "LastUpdateCheckUtc"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "AutoUpdate"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "UpdateStatus"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "RemindAtUtc"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Magic Keyboard Transfer"; ValueType: none; ValueName: "DynamicIcon"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#Name}"; ValueData: """{app}\{#Name}.exe"""; Tasks: startup
[Run]
Filename: "{app}\{#Name}.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: postinstall nowait skipifsilent
[Code]
procedure ClearStartup;
var v: String;
begin
if RegQueryStringValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','{#Name}',v) then
if CompareText(v,ExpandConstant('"{app}\{#Name}.exe"'))=0 then
RegDeleteValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','{#Name}');
end;
procedure CurStepChanged(S: TSetupStep);
begin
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












