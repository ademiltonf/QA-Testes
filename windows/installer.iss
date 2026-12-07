; Instalador do OXEIPTVPLAYER para Windows
[Setup]
AppId={{6B1E8D52-0C3A-4F7E-9A51-0E5C7A9D2F11}
AppName=OXEIPTVPLAYER
AppVersion=1.0
AppPublisher=AF TECH
DefaultDirName={autopf}\OXEIPTVPLAYER
DefaultGroupName=OXEIPTVPLAYER
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=Output
OutputBaseFilename=OXEIPTVPLAYER-Instalador
SetupIconFile=OxeIptv\Assets\app.ico
UninstallDisplayIcon={app}\OXEIPTVPLAYER.exe
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
WizardStyle=modern

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\out\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\OXEIPTVPLAYER"; Filename: "{app}\OXEIPTVPLAYER.exe"
Name: "{autodesktop}\OXEIPTVPLAYER"; Filename: "{app}\OXEIPTVPLAYER.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\OXEIPTVPLAYER.exe"; Description: "{cm:LaunchProgram,OXEIPTVPLAYER}"; Flags: nowait postinstall skipifsilent
