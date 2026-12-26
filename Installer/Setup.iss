#define Product "星间驿站 Next"
#define VersionName "Alpha" + Str(Number)
#define ProgramFile "AstralStation.Next.exe"

[Setup]
AppId=AstralStation.Next
AppName={#Product}
AppVersion={#VersionName}
AppVerName={#Product} {#VersionName}
SetupIconFile=..\App\Assets\App.ico
VersionInfoVersion=0.0.{#Number}.0
DefaultDirName={localappdata}\Programs\AstralStation Next
UsePreviousAppDir=no
DisableWelcomePage=no
DisableDirPage=no
DisableReadyPage=no
DisableFinishedPage=no
DisableProgramGroupPage=yes
DirExistsWarning=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
AllowRootDirectory=no
AllowUNCPath=no
OutputDir=..\.build
OutputBaseFilename=AstralStation-Next-{#VersionName}-Setup
UninstallDisplayIcon={app}\{#ProgramFile}
UninstallLogMode=append
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=no
CloseApplications=yes
RestartApplications=no
SetupMutex=Local\AstralStation.Next.Setup

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Messages]
SetupWindowTitle=%1
SelectDirDesc=选择程序目录
SelectDirLabel3=星间驿站 Next 将安装到以下目录。
SelectDirBrowseLabel=请选择空目录。
SelectTasksLabel2=选择快捷方式。
ReadyLabel1=请确认以下信息。
ReadyLabel2a=
ReadyLabel2b=
InstallingLabel=正在处理程序文件…
StatusExtractFiles=正在写入文件…

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; Flags: unchecked

[Files]
#include FileList

[Icons]
Name: "{userprograms}\{#Product}"; Filename: "{app}\{#ProgramFile}"; IconFilename: "{app}\Assets\App.ico"
Name: "{userdesktop}\{#Product}"; Filename: "{app}\{#ProgramFile}"; IconFilename: "{app}\Assets\App.ico"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\AstralStation.Next"; ValueType: string; ValueName: "Path"; ValueData: "{app}"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\AstralStation.Next"; ValueType: string; ValueName: "Version"; ValueData: "{#VersionName}"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "AstralStation.Next"; ValueType: none; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "AstralStation.Next.Monitor"; ValueType: none; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#ProgramFile}"; Parameters: "--monitor"; Check: ResumeMonitor; Flags: nowait
Filename: "{app}\{#ProgramFile}"; Description: "启动{#Product}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
#include "Detection.iss"
#include "Maintenance.iss"
#include "Wizard.iss"
