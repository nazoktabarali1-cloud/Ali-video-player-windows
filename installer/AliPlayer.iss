#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{8E5F7B2C-3D4A-4C9E-9F1B-2A6D8E4C7A10}
AppName=Ali Player
AppVersion={#AppVersion}
AppPublisher=Ali Player
DefaultDirName={autopf}\Ali Player
DefaultGroupName=Ali Player
AllowNoIcons=yes
OutputDir=..\installer-output
OutputBaseFilename=AliPlayer-Setup-x64-v{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\AliPlayer.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Ali Player"; Filename: "{app}\AliPlayer.exe"
Name: "{group}\Uninstall Ali Player"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Ali Player"; Filename: "{app}\AliPlayer.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\AliPlayer.exe"; Description: "{cm:LaunchProgram,Ali Player}"; Flags: nowait postinstall skipifsilent
