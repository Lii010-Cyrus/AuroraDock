#define AppName "AuroraDock"
#define AppVersion "1.4.0"
#define ProjectUrl "https://github.com/Lii010-Cyrus/AuroraDock"
#ifndef BuildDirectory
  #define BuildDirectory "..\build"
#endif

[Setup]
AppId=AuroraDock.AC86498E-C8DD-49A1-AC93-4A9F17D0CD68
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Lii010-Cyrus
AppPublisherURL={#ProjectUrl}
AppSupportURL={#ProjectUrl}/issues
AppUpdatesURL={#ProjectUrl}/releases/latest
AppMutex=Local\AuroraDock.Desktop.5FC60673,Local\AuroraDock.Taskbar.RegionLease
SetupMutex=Local\AuroraDock.Setup.AC86498E
DefaultDirName={localappdata}\Programs\AuroraDock
DisableProgramGroupPage=yes
AllowUNCPath=no
PrivilegesRequired=lowest
MinVersion=10.0.22000
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
CloseApplications=no
RestartApplications=no
UninstallDisplayIcon={app}\AuroraDock.exe
SetupIconFile=..\source\AuroraDock.ico
WizardStyle=modern
VersionInfoVersion={#AppVersion}
VersionInfoDescription=AuroraDock Setup
VersionInfoProductName=AuroraDock
OutputDir=..\dist
OutputBaseFilename=AuroraDock-{#AppVersion}-win-x64-Setup
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesetraditional"; MessagesFile: "compiler:Languages\ChineseTraditional.isl"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
english.StartAtSignIn=Start AuroraDock at Windows sign-in
chinesetraditional.StartAtSignIn=登入 Windows 時啟動 AuroraDock
chinesesimplified.StartAtSignIn=登录 Windows 时启动 AuroraDock
korean.StartAtSignIn=Windows 로그인 시 AuroraDock 시작
japanese.StartAtSignIn=Windows にサインインしたときに AuroraDock を起動

[Tasks]
Name: "startup"; Description: "{cm:StartAtSignIn}"; Flags: unchecked

[Files]
Source: "{#BuildDirectory}\AuroraDock.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDirectory}\AuroraDock.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDirectory}\AuroraDock.Guard.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\AuroraDock"; Filename: "{app}\AuroraDock.exe"; WorkingDir: "{app}"
Name: "{userstartup}\AuroraDock"; Filename: "{app}\AuroraDock.exe"; WorkingDir: "{app}"; Tasks: startup; Flags: uninsneveruninstall

[Run]
Filename: "{app}\AuroraDock.exe"; Description: "{cm:LaunchProgram,AuroraDock}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
procedure RemoveOwnedStartupShortcut;
var
  LinkPath, AppPath: String;
  Shell, Shortcut: Variant;
begin
  LinkPath := ExpandConstant('{userstartup}\AuroraDock.lnk');
  if not FileExists(LinkPath) then
    Exit;
  AppPath := ExpandConstant('{app}\AuroraDock.exe');
  try
    Shell := CreateOleObject('WScript.Shell');
    Shortcut := Shell.CreateShortcut(LinkPath);
    if CompareText(Shortcut.TargetPath, AppPath) = 0 then
      if not DeleteFile(LinkPath) then
        Log('Could not remove AuroraDock startup shortcut.');
  except
    Log('Could not check AuroraDock startup shortcut ownership.');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('startup') then
    RemoveOwnedStartupShortcut;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RemoveOwnedStartupShortcut;
end;
