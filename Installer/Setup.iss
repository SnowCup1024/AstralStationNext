[Setup]
AppId=AstralStation.Next
AppName=星间驿站 Next
SetupIconFile=..\App\Assets\App.ico
AppVersion=Alpha{#Number}
VersionInfoVersion=0.0.{#Number}.0
DefaultDirName={localappdata}\Programs\AstralStation Next
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
AllowRootDirectory=no
AllowUNCPath=no
OutputDir=..\.build
OutputBaseFilename=AstralStation-Next-Alpha{#Number}-Setup
UninstallDisplayIcon={app}\AstralStation.Next.exe
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
SetupMutex=Local\AstralStation.Next.Setup

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\星间驿站 Next"; Filename: "{app}\AstralStation.Next.exe"; IconFilename: "{app}\Assets\App.ico"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "AstralStation.Next"; ValueType: none; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "AstralStation.Next.Monitor"; ValueType: none; Flags: uninsdeletevalue

[Code]
function NextButtonClick(CurPageID: Integer): Boolean;
var
  Entry: TFindRec;
  Folder: String;
begin
  Result := True;
  if CurPageID <> wpSelectDir then Exit;
  Folder := AddBackslash(WizardDirValue);
  if FileExists(Folder + 'AstralStation.Next.exe') then Exit;
  if FindFirst(Folder + '*', Entry) then begin
    try
      repeat
        if (Entry.Name <> '.') and (Entry.Name <> '..') then begin
          MsgBox('请选择空目录。', mbError, MB_OK);
          Result := False;
          Exit;
        end;
      until not FindNext(Entry);
    finally
      FindClose(Entry);
    end;
  end;
end;
