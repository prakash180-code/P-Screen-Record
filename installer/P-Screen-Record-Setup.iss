; P-Screen Record - Windows installer (Inno Setup 6)
; Builds a Setup.exe that registers the app in Windows "Apps & features" and
; installs a proper uninstaller. The app intentionally stays on the E: drive.

#define MyAppName "P-Screen Record"
#define MyAppVersion "1.0.2"
#define MyAppPublisher "P-Screen Record"
#define MyAppExeName "PScreenRecord.App.exe"
#define InstallRoot "E:\P-Screen Record"

[Setup]
AppId={{3F7C2A1E-9B4D-4E6A-8F21-5C6D7E8F9A0B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion={#MyAppVersion}
DefaultDirName={#InstallRoot}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=.
OutputBaseFilename=P-Screen-Record-Setup
SetupIconFile=..\assets\app.ico
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\Application\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
AllowNoIcons=yes
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
Name: "{app}\Application"
Name: "{app}\Dependencies\FFmpeg"
Name: "{app}\Cache\VideoCache"
Name: "{app}\Cache\AudioCache"
Name: "{app}\Cache\ProcessingCache"
Name: "{app}\Temp\Temporary Recording Files"
Name: "{app}\Recordings"
Name: "{app}\Logs"
Name: "{app}\Settings"
Name: "{app}\Thumbnails"
Name: "{app}\Backups"

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}\Application"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,ffmpeg.exe"
Source: "..\publish\win-x64\ffmpeg.exe"; DestDir: "{app}\Dependencies\FFmpeg"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\Application\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\Application\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Application\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\Application"
Type: filesandordirs; Name: "{app}\Dependencies"
Type: filesandordirs; Name: "{app}\Cache"
