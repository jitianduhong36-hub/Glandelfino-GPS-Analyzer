#define MyAppName "Formula GNSS Tools"
#define MyAppVersion "1.0.7"
#define MyAppPublisher "Formula SAE GNSS Team"
#define MyAppExeName "FormulaPpk.exe"

[Setup]
AppId={{A04796C2-E47B-4C2B-B9C7-1D3D4E13E488}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Formula GNSS Tools
UsePreviousAppDir=yes
UsePreviousGroup=no
DefaultGroupName={#MyAppName}
OutputDir=..\release
OutputBaseFilename=FormulaGNSSSetup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayName={#MyAppName}

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Tasks]
Name: "desktopicon"; Description: "デスクトップにPPKのショートカットを作成"; GroupDescription: "ショートカット:"; Flags: unchecked

[Files]
Source: "..\package\FormulaPpk\*"; DestDir: "{app}\PPK"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\package\TelemetryStudio\*"; DestDir: "{app}\Telemetry Studio"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Formula PPK"; Filename: "{app}\PPK\{#MyAppExeName}"
Name: "{group}\Telemetry Studio"; Filename: "{app}\Telemetry Studio\Start.cmd"
Name: "{group}\README"; Filename: "{app}\README.md"
Name: "{userprograms}\Formula GNSS Tools\Telemetry Studio"; Filename: "{app}\Telemetry Studio\Start.cmd"; WorkingDir: "{app}\Telemetry Studio"; Check: IsAdminInstallMode
Name: "{userprograms}\Formula GNSS Tools\Formula PPK"; Filename: "{app}\PPK\{#MyAppExeName}"; WorkingDir: "{app}\PPK"; Check: IsAdminInstallMode
Name: "{autodesktop}\Formula PPK"; Filename: "{app}\PPK\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\PPK\{#MyAppExeName}"; Description: "Formula PPKを起動する"; Flags: nowait postinstall skipifsilent runasoriginaluser


