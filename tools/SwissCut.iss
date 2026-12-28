[Setup]
AppId={{99FC7F21-86CC-4DD7-9C3D-C1AC63F17B82}
AppName=SwissCut
AppVersion=0.3.0-alpha.1
VersionInfoVersion=0.3.0.1
VersionInfoProductName=SwissCut
DefaultDirName={localappdata}\Programs\SwissCut Alpha
DefaultGroupName=SwissCut
UninstallDisplayIcon={app}\SwissCut.exe
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableDirPage=no
DisableProgramGroupPage=yes
WizardStyle=modern
SetupIconFile=..\Assets\SwissCut.ico
OutputDir=..\release\0.3.0-alpha.1
OutputBaseFilename=SwissCut-Setup
Compression=zip/3
SolidCompression=yes
CloseApplications=no
CreateUninstallRegKey=not IsVerification
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"
[Files]
Source: "..\release\0.3.0-alpha.1\SwissCut\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userprograms}\SwissCut Alpha"; Filename: "{app}\SwissCut.exe"; WorkingDir: "{app}"; Check: not IsVerification
Name: "{userdesktop}\SwissCut Alpha"; Filename: "{app}\SwissCut.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not IsVerification
Name: "{app}\Test shortcuts\Start\SwissCut Alpha"; Filename: "{app}\SwissCut.exe"; WorkingDir: "{app}"; Check: IsVerification
Name: "{app}\Test shortcuts\Desktop\SwissCut Alpha"; Filename: "{app}\SwissCut.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: IsVerification
[Run]
Filename: "{app}\SwissCut.exe"; Description: "Launch SwissCut"; Flags: postinstall nowait skipifsilent
[Code]
function IsVerification: Boolean;
begin
  Result := ExpandConstant('{param:VERIFY|0}') = '1';
end;
