; Silo — installer script (Inno Setup 6)
#define MyAppName "Silo"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "HamirWeb"
#define MyAppExeName "Silo.exe"
#define MyAppUrl "https://hamirweb.ir"

[Setup]
AppId={{5B0E7A1C-6E5E-4B86-9E36-2C0B58D4E1A7}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}
MinVersion=10.0
DefaultDirName={localappdata}\Programs\Silo
DefaultGroupName=Silo
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\release
OutputBaseFilename=Silo-1.0.0-Setup
SetupIconFile=..\src\Assets\silo.ico
WizardImageFile=..\src\Assets\setup-large.bmp
WizardSmallImageFile=..\src\Assets\setup-small.bmp
WizardImageAlphaFormat=defined
WizardStyle=modern dark
UninstallDisplayName=Silo
UninstallDisplayIcon={app}\Silo.exe
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
DisableWelcomePage=no
DisableDirPage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "autostart"; Description: "Start Silo when I sign in to Windows"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
Source: "..\dist\win-x64\Silo.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Silo"; Filename: "{app}\Silo.exe"; IconFilename: "{app}\Silo.exe"
Name: "{userdesktop}\Silo"; Filename: "{app}\Silo.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Silo"; ValueData: """{app}\Silo.exe"" --background"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\Silo.exe"; Description: "Launch Silo"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  Existing: String;
begin
  if CurStep = ssPostInstall then
  begin
    // Drop the pre-rebrand autostart entry if it lingered.
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'HamirDock');
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Silo', Existing) then
      RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Silo',
        '"' + ExpandConstant('{app}\Silo.exe') + '" --background');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Silo');
end;
