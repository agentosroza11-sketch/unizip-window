#ifndef AppVersion
  #define AppVersion "1.4.0"
#endif
#ifndef Arch
  #define Arch "win-x64"
#endif
#ifndef SourceDir
  #define SourceDir "..\out\win-x64"
#endif
#ifndef SourceDirX64
  #define SourceDirX64 "..\out\win-x64"
#endif
#ifndef SourceDirArm64
  #define SourceDirArm64 "..\out\win-arm64"
#endif

[Setup]
AppId={{7E8B4C21-6A9D-4F1E-B231-9A0B1C2D3E4F}
AppName=UniZip
AppVersion={#AppVersion}
AppPublisher=agentech (developed by agentos)
AppCopyright=Copyright © by agentech — Developed by agentos
DefaultDirName={autopf}\UniZip
DefaultGroupName=UniZip
OutputDir=..\dist
OutputBaseFilename=UniZip-Setup-{#AppVersion}-{#Arch}
SetupIconFile=..\src\UniZip.App\Assets\UniZip.ico
UninstallDisplayIcon={app}\Assets\UniZip.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
#if Arch == "win-x64-arm64"
ArchitecturesAllowed=x64compatible or arm64
ArchitecturesInstallIn64BitMode=x64compatible or arm64
#elif Arch == "win-arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop icon"; GroupDescription: "Additional icons:"
Name: "contextmenu"; Description: "Register Windows 11 App Extension & File Explorer context menus"; GroupDescription: "Shell Integration:"

[Files]
#if Arch == "win-x64-arm64"
Source: "{#SourceDirArm64}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: IsTargetArm64
Source: "{#SourceDirX64}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: IsTargetX64
#else
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#endif
Source: "register-appx.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\UniZip"; Filename: "{app}\UniZip.App.exe"; IconFilename: "{app}\Assets\UniZip.ico"
Name: "{autodesktop}\UniZip"; Filename: "{app}\UniZip.App.exe"; IconFilename: "{app}\Assets\UniZip.ico"; Tasks: desktopicon

[Registry]
; Classic Cascading File Explorer Context Menu — Normal Files
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "UniZip"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip"; ValueType: string; ValueName: "SubCommands"; ValueData: ""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Assets\UniZip.ico"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\01_Add"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to archive..."; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\01_Add\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --compress ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\02_Add7z"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to 7z"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\02_Add7z\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --quick-7z ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\03_AddZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to ZIP"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\03_AddZip\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --quick-zip ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\04_Uzp"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Encrypt to .uzp..."; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\04_Uzp\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --compress-uzp ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\05_Exe"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Encrypt to EXE (PC-Binding)..."; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\UniZip\shell\05_Exe\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --encrypt-exe ""%1"""; Tasks: contextmenu

; Folders & Folder Background
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "UniZip"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip"; ValueType: string; ValueName: "SubCommands"; ValueData: ""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Assets\UniZip.ico"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\01_Add"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to archive..."; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\01_Add\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --compress ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\02_Add7z"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to 7z"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\02_Add7z\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --quick-7z ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\03_AddZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to ZIP"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\03_AddZip\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --quick-zip ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\04_Open"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Open in UniZip"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\UniZip\shell\04_Open\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --cwd ""%1"""; Tasks: contextmenu

Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\UniZipOpen"; ValueType: string; ValueData: "Open Folder in UniZip"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\UniZipOpen"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Assets\UniZip.ico"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\UniZipOpen\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" --cwd ""%V"""; Tasks: contextmenu

; .uzp File Association (Open with UniZip)
Root: HKCU; Subkey: "Software\Classes\.uzp"; ValueType: string; ValueData: "UniZip.EncryptedArchive"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\UniZip.EncryptedArchive"; ValueType: string; ValueData: "UniZip Encrypted Archive (.uzp)"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\UniZip.EncryptedArchive\DefaultIcon"; ValueType: string; ValueData: """{app}\Assets\UniZip.ico"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\UniZip.EncryptedArchive\shell\open\command"; ValueType: string; ValueData: """{app}\UniZip.App.exe"" ""%1"""; Flags: uninsdeletekey

[Run]
; 1. Grant ALL APPLICATION PACKAGES (RX) & trust signing cert in LocalMachine\Root & TrustedPeople (elevated)
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\register-appx.ps1"" -Mode TrustCert -InstallDir ""{app}"""; Flags: runhidden waituntilterminated; Tasks: contextmenu
; 2. Register Windows 11 Sparse Package for the logged-in user (App extensions & Win11 context menu)
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\register-appx.ps1"" -Mode Register -InstallDir ""{app}"""; Flags: runhidden waituntilterminated runasoriginaluser; Tasks: contextmenu
Filename: "{app}\UniZip.App.exe"; Description: "Launch UniZip"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\register-appx.ps1"" -Mode Unregister -InstallDir ""{app}"""; RunOnceId: "RemoveUniZipAppExtension"; Flags: runhidden waituntilterminated

#if Arch == "win-x64-arm64"
[Code]
function IsTargetArm64: Boolean;
begin
  Result := IsArm64;
end;

function IsTargetX64: Boolean;
begin
  Result := not IsArm64;
end;
#endif
