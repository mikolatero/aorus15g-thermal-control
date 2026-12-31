#define MyAppName "AORUS 15G Thermal Control"
#define MyAppVersion "1.5.0"
#define MyAppPublisher "Proyecto independiente"
#define MyAppExeName "Aorus15GThermal.exe"
#define MyAppGuid "{{7FA25B98-1DED-4021-8937-536AF36C43B2}"

#ifdef TestBuild
  #define MyGroupName "AORUS 15G Thermal Control (prueba)"
  #define MyAppId "{{7FA25B98-1DED-4021-8937-536AF36C43B3}"
  #define MyPrivileges "lowest"
  #define MyDefaultDir "{localappdata}\Programs\Aorus15GThermal-Test"
  #define MyOutputDir "..\analysis\installer-test"
  #define MyOutputBaseFilename "Aorus15GThermal-Setup-TEST"
  #define MyMutex "Aorus15GThermal_InstallerTest"
#else
  #define MyGroupName MyAppName
  #define MyAppId MyAppGuid
  #define MyPrivileges "admin"
  #define MyDefaultDir "{autopf}\Aorus15GThermal"
  #define MyOutputDir "..\dist"
  #define MyOutputBaseFilename "Aorus15GThermal-Setup-1.5.0"
  #define MyMutex "Local\Aorus15GThermal_SingleInstance"
#endif

[Setup]
AppId={#MyAppId}
AppName={#MyGroupName}
AppVersion={#MyAppVersion}
AppVerName={#MyGroupName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={#MyDefaultDir}
DefaultGroupName={#MyGroupName}
DisableProgramGroupPage=yes
PrivilegesRequired={#MyPrivileges}
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0
OutputDir={#MyOutputDir}
OutputBaseFilename={#MyOutputBaseFilename}
SetupIconFile=..\src\Aorus15GThermal\Assets\app.ico
UninstallDisplayIcon={app}\Aorus15GThermal.exe
UninstallDisplayName={#MyGroupName}
LicenseFile=..\LICENSE.txt
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UsePreviousAppDir=yes
CloseApplications=yes
RestartApplications=no
AppMutex={#MyMutex}
SetupLogging=yes
VersionInfoVersion=1.5.0.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Instalador de AORUS 15G Thermal Control
VersionInfoProductName={#MyGroupName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoTextVersion={#MyAppVersion}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\Aorus15GThermal\Aorus15GThermal.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\LEEME.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\AVISOS-TERCEROS.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\Diagnostico-WMI.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\SHA256SUMS.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\Aorus15GThermal.Updater.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\Aorus15GThermal\docs\*"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\dist\Aorus15GThermal\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\AORUS 15G Thermal Control"; Filename: "{app}\Aorus15GThermal.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Aorus15GThermal.exe"; Comment: "Monitorizacion y control termico para AORUS 15G"
Name: "{group}\Leeme"; Filename: "{app}\LEEME.txt"; Comment: "Guia rapida"
Name: "{group}\Documentacion"; Filename: "{app}\docs"; Comment: "Manual, verificacion y capturas"
Name: "{group}\Desinstalar AORUS 15G Thermal Control"; Filename: "{uninstallexe}"
Name: "{autodesktop}\AORUS 15G Thermal Control"; Filename: "{app}\Aorus15GThermal.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Aorus15GThermal.exe"; Tasks: desktopicon; Comment: "Monitorizacion y control termico para AORUS 15G"

[Run]
Filename: "{app}\Aorus15GThermal.exe"; Description: "{cm:LaunchProgram,AORUS 15G Thermal Control}"; Flags: nowait postinstall skipifsilent

#ifndef TestBuild
[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""Aorus15GThermal"" /F"; Flags: runhidden; RunOnceId: "RemoveStartupTask"

[UninstallDelete]
Type: filesandordirs; Name: "{commonappdata}\Aorus15GThermal\Updates"
#endif
