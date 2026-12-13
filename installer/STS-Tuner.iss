; STS Tuner installer (Inno Setup 6)
; Build: ISCC.exe STS-Tuner.iss   (requires Inno Setup 6; packages publish\STS Tuner.exe)

#define MyAppName "STS Tuner"
#define MyAppVersion "1.1.4"
#define MyAppPublisher "st.qr"
#define MyAppExeName "STS Tuner.exe"

[Setup]
; Keep this GUID stable across versions so upgrades replace the old install cleanly
AppId={{9F2C4A6E-1B3D-4E5F-A6B7-C8D9E0F1A2B3}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\STS Tuner
DefaultGroupName=STS Tuner
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=STS-Tuner-Setup-1.1.4
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\Assets\STS.ico
UninstallDisplayIcon={app}\STS Tuner.exe
LicenseFile=..\LICENSE

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\STS Tuner.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\STS Tuner"; Filename: "{app}\STS Tuner.exe"
Name: "{autodesktop}\STS Tuner"; Filename: "{app}\STS Tuner.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\STS Tuner.exe"; Description: "Launch STS Tuner"; Flags: nowait postinstall skipifdoesntexist
