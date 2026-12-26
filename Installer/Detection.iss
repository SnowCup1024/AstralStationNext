const
  Registration = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\AstralStation.Next_is1';
  ProductKey = 'Software\AstralStation.Next';
  Target = {#Number};

var
  InstalledPath, ModeName, Verb, Description: String;
  Installed: Integer;

function Normal(Path: String): String;
begin
  Result := RemoveBackslashUnlessRoot(ExpandFileName(Trim(Path)));
end;

function Inside(Path, Parent: String): Boolean;
begin
  Parent := AddBackslash(Normal(Parent));
  Result := CompareText(Copy(AddBackslash(Normal(Path)), 1, Length(Parent)), Parent) = 0;
end;

function ParseVersion(Value: String): Integer;
var
  Digits: String;
begin
  Result := 0;
  if Copy(Value, 1, 5) <> 'Alpha' then Exit;
  Digits := Copy(Value, 6, Length(Value));
  Result := StrToIntDef(Digits, 0);
  if (Result < 1) or (IntToStr(Result) <> Digits) then Result := 0;
end;

function Detect(var Path: String; var Number: Integer): String;
var
  Version: String;
begin
  Result := '';
  Number := 0;
  Path := '';
  if not RegKeyExists(HKCU, ProductKey) and not RegKeyExists(HKCU, Registration) then Exit;
  if RegQueryStringValue(HKCU, ProductKey, 'RuntimePath', Path) and
     RegQueryStringValue(HKCU, ProductKey, 'Version', Version) then
    Number := ParseVersion(Version);
  if (Number = 0) or (Length(Path) < 4) or (Copy(Path, 2, 2) <> ':\') then begin
    Result := '安装登记无效，请先从 Windows 已安装的应用中卸载，再重新安装。';
    Exit;
  end;
  if CompareText(ExtractFileName(Path), 'Runtime') <> 0 then begin
    Result := '安装目录登记无效，请卸载后重新安装。';
    Exit;
  end;
  Path := Normal(ExtractFileDir(Path));
  if Number > Target then
    Result := Format('已安装 Alpha%d，无法降级到 {#VersionName}。', [Number]);
end;

function EmptyFolder(Path: String): Boolean;
var
  Entry: TFindRec;
begin
  Result := True;
  if not DirExists(Path) then Exit;
  if FindFirst(AddBackslash(Path) + '*', Entry) then begin
    try
      repeat
        if (Entry.Name <> '.') and (Entry.Name <> '..') then begin
          Result := False;
          Exit;
        end;
      until not FindNext(Entry);
    finally
      FindClose(Entry);
    end;
  end;
end;

function CheckDestination(Path: String): String;
var
  Data: String;
begin
  Result := '';
  Path := Normal(Path);
  Data := ExpandConstant('{localappdata}\AstralStationNext');
  if (Length(Path) < 4) or (Copy(Path, 2, 2) <> ':\') then
    Result := '请选择本地磁盘上的文件夹。'
  else if Inside(Path, Data) or Inside(Data, Path) then
    Result := '程序目录不能与本地数据目录重叠。'
  else if Installed > 0 then begin
    if CompareText(Path, InstalledPath) <> 0 then
      Result := '更新或修复时不能更换安装目录。';
  end else if not EmptyFolder(Path) then
    Result := '目录中已有文件，请选择空目录。';
end;

function InitializeSetup: Boolean;
var
  Error: String;
begin
  Error := Detect(InstalledPath, Installed);
  if (Error = '') and (Installed > 0) then Error := CheckDestination(InstalledPath);
  Result := Error = '';
  if not Result then begin
    SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
    Exit;
  end;
  if Installed = 0 then begin
    ModeName := '全新安装';
    Verb := '安装';
    Description := '安装 {#VersionName}';
  end else if Installed < Target then begin
    ModeName := '更新';
    Verb := '更新';
    Description := Format('Alpha%d  →  {#VersionName}', [Installed]);
  end else begin
    ModeName := '同版本修复';
    Verb := '修复';
    Description := '{#VersionName}  ·  校验并修复程序文件';
  end;
  Log(ModeName + ' ' + Description);
end;
