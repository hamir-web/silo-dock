#define MyAppName "HamirDock"
#define MyAppVersion "0.4.5"
#define MyAppPublisher "HamirWeb"
#define MyAppExeName "HamirDock.exe"

[Setup]
AppId={{28D47E3F-FA2D-4F52-BB31-21C7FC091E17}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
MinVersion=10.0
DefaultDirName={localappdata}\Programs\HamirDock
DefaultGroupName=HamirDock
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\release
OutputBaseFilename=HamirDock-0.4.5-Setup
SetupIconFile=..\src\Assets\hamirdock.ico
WizardImageFile=..\src\Assets\setup-large.bmp
WizardSmallImageFile=..\src\Assets\setup-small.bmp
UninstallDisplayIcon={app}\HamirDock.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
DisableWelcomePage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "autostart"; Description: "Start HamirDock when I sign in to Windows"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
Source: "..\dist\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\HamirDock"; Filename: "{app}\HamirDock.exe"; IconFilename: "{app}\HamirDock.exe"
Name: "{userdesktop}\HamirDock"; Filename: "{app}\HamirDock.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HamirDock"; ValueData: """{app}\HamirDock.exe"" --background"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\HamirDock.exe"; Description: "Launch HamirDock"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  Existing: String;
begin
  if CurStep = ssPostInstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'HamirDock', Existing) then
      RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'HamirDock',
        '"' + ExpandConstant('{app}\HamirDock.exe') + '" --background');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'HamirDock');
end;
