; Brain Blocks - Inno Setup script
; Creates BrainBlocks-Setup.exe, a Windows desktop installer for the game.
;
; Prerequisites:
;   1. Build the game in Unity first:
;      Brain Blocks -> Build Windows EXE
;      (output: ..\Builds\Windows\BrainBlocks.exe + BrainBlocks_Data folder)
;   2. Install Inno Setup 6 (free): https://jrsoftware.org/isinfo.php
;   3. Open this file in Inno Setup and press Compile (F9),
;      or run:  ISCC.exe BrainBlocks.iss
;   4. Installer is created in ..\Builds\Installer\BrainBlocks-Setup.exe

#define MyAppName "Brain Blocks"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Ali Muzamil"
#define MyAppExeName "BrainBlocks.exe"
#define BuildDir "..\Builds\Windows"

[Setup]
; NOTE: keep this AppId GUID stable across versions so upgrades work.
AppId={{FB5AABFF-29B7-4692-8688-C7EDF042B3A7}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\Builds\Installer
OutputBaseFilename=BrainBlocks-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; 64-bit Windows desktop application
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Unity Windows build output: executable + data folder + runtime DLLs
Source: "{#BuildDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\BrainBlocks_Data\*"; DestDir: "{app}\BrainBlocks_Data"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#BuildDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#BuildDir}\MonoBleedingEdge\*"; DestDir: "{app}\MonoBleedingEdge"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
