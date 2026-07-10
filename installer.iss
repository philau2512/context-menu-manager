; Inno Setup configuration for ContextHub
; Packages the self-contained WinUI 3 application and the ElevatedHelper.

[Setup]
AppId={{8F7D21AD-2342-4DFA-B8E5-7A8E7A0D0DFD}}
AppName=ContextHub
AppVersion=1.0.0
AppPublisher=ContextHub Team
AppSupportURL=https://github.com/contexthub/context-menu-manager
AppUpdatesURL=https://github.com/contexthub/context-menu-manager
DefaultDirName={autopf}\ContextHub
DefaultGroupName=ContextHub
DisableProgramGroupPage=yes
LicenseFile=README.md
; Place setup installer in a separate folder
OutputDir=publish\Installer
OutputBaseFilename=ContextHubSetup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
SetupIconFile=app_icon.ico

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "publish\ContextHub\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{group}\ContextHub"; Filename: "{app}\ContextHub.App.exe"
Name: "{autodesktop}\ContextHub"; Filename: "{app}\ContextHub.App.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ContextHub.App.exe"; Description: "{cm:LaunchProgram,ContextHub}"; Flags: nowait postinstall skipifsilent
