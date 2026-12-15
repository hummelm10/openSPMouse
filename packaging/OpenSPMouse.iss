#ifndef AppVersion
  #error AppVersion must be supplied by build-installer.ps1.
#endif
#ifndef PublishDir
  #error PublishDir must be supplied by build-installer.ps1.
#endif

[Setup]
AppId=OpenSPMouse.SpacePilotPro
AppName=OpenSPMouse
AppVersion={#AppVersion}
AppPublisher=OpenSPMouse contributors
DefaultDirName={localappdata}\Programs\OpenSPMouse
DefaultGroupName=OpenSPMouse
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0
OutputDir=..\artifacts\installer
OutputBaseFilename=OpenSPMouse-{#AppVersion}-win-x64
Compression=lzma2
SolidCompression=yes
SetupIconFile=..\assets\branding\openspmouse.ico
LicenseFile=..\LICENSE
InfoAfterFile=LCD-setup.txt
UninstallDisplayIcon={app}\OpenSPMouse.App.exe

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "LCD-setup.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\OpenSPMouse"; Filename: "{app}\OpenSPMouse.App.exe"

[Run]
Filename: "{app}\OpenSPMouse.App.exe"; Description: "Launch OpenSPMouse"; Flags: nowait postinstall skipifsilent
