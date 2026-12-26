var
  Compared, Changed: TStringList;
  Written: Integer;
  MonitorStopped: Boolean;

function OpenEvent(Access: Cardinal; Inherit: Boolean; Name: String): NativeInt;
  external 'OpenEventW@kernel32.dll stdcall';
function SignalEvent(Handle: NativeInt): Boolean;
  external 'SetEvent@kernel32.dll stdcall';
function ReleaseHandle(Handle: NativeInt): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function RequestExit(Role: String; var Requested: Boolean): Boolean;
var
  Name: String;
  Handle: NativeInt;
  I: Integer;
begin
  Result := True;
  Name := Normal(ExpandConstant('{app}\Runtime'));
  StringChangeEx(Name, '\', '|', True);
  Name := 'Local\AstralStation.Next.Stop.' + Role + '.' + Name;
  Handle := OpenEvent(2, False, Name);
  if Handle = 0 then Exit;
  Requested := SignalEvent(Handle);
  ReleaseHandle(Handle);
  Result := False;
  if not Requested then Exit;
  for I := 1 to 60 do begin
    Sleep(100);
    Handle := OpenEvent(2, False, Name);
    if Handle = 0 then begin
      Result := True;
      Exit;
    end;
    ReleaseHandle(Handle);
  end;
end;

function StopForMaintenance: String;
var
  Requested: Boolean;
begin
  Result := '';
  if not RequestExit('App', Requested) then
    Result := '请先完成当前任务或关闭对话框，再重试。'
  else if not RequestExit('Monitor', MonitorStopped) then
    Result := '后台正在保存记录，请稍后重试。'
  else if CheckForMutexes('Local\AstralStation.Next.Monitor') then
    Result := '监测进程尚未退出，请稍后重试。';
end;

function NeedsFile(Relative, Expected: String): Boolean;
var
  Filename: String;
begin
  Result := True;
  if (Installed = 0) or (Compared = nil) then Exit;
  Filename := AddBackslash(InstalledPath) + Relative;
  if Compared.IndexOf(Relative) >= 0 then begin
    Result := Changed.IndexOf(Relative) >= 0;
    Exit;
  end;
  if FileExists(Filename) then
    try
      Result := CompareText(GetSHA256OfFile(Filename), Expected) <> 0;
    except
      Log('Unable to compare ' + Relative);
    end;
  Compared.Add(Relative);
  if Result then Changed.Add(Relative);
end;

procedure CountWrite;
begin
  Written := Written + 1;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  CurrentPath: String;
  CurrentVersion: Integer;
begin
  Result := Detect(CurrentPath, CurrentVersion);
  if Result <> '' then Exit;
  if (CompareText(CurrentPath, InstalledPath) <> 0) or (CurrentVersion <> Installed) then begin
    Result := '安装状态已变化，请重新打开安装包。';
    Exit;
  end;
  Result := CheckDestination(WizardDirValue);
  if Result <> '' then Exit;
  if Installed > 0 then Result := StopForMaintenance;
  Compared.Clear;
  Changed.Clear;
  Written := 0;
end;

function InitializeUninstall: Boolean;
var
  Error: String;
begin
  Error := StopForMaintenance;
  Result := Error = '';
  if not Result then SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
end;

function ResumeMonitor: Boolean;
begin
  Result := MonitorStopped and RegValueExists(HKCU,
    'Software\Microsoft\Windows\CurrentVersion\Run', 'AstralStation.Next.Monitor');
end;


function SetFileAttributes(Name: String; Attributes: Cardinal): Boolean;
  external 'SetFileAttributesW@kernel32.dll stdcall';

procedure CurStepChanged(Step: TSetupStep);
var
  DataFile: String;
begin
  if Step <> ssDone then Exit;
  DataFile := ChangeFileExt(ExpandConstant('{uninstallexe}'), '.dat');
  if not SetFileAttributes(DataFile, 2) then Log('无法隐藏卸载记录 ' + DataFile);
end;
