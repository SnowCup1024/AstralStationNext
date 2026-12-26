procedure InitializeWizard;
begin
  Compared := TStringList.Create;
  Compared.Sorted := True;
  Changed := TStringList.Create;
  Changed.Sorted := True;
  if Installed > 0 then WizardForm.DirEdit.Text := InstalledPath;
  WizardForm.Caption := '{#Product}  ·  ' + ModeName;
  WizardForm.WelcomeLabel1.Caption := ModeName + '{#Product}';
  WizardForm.WelcomeLabel2.Caption := Description;
  if Installed > 0 then
    WizardForm.WelcomeLabel2.Caption := Description + #13#10#13#10 + InstalledPath + #13#10#13#10 +
      '保留任务、设置和运行记录。';
end;

procedure DeinitializeSetup;
begin
  if Compared <> nil then Compared.Free;
  if Changed <> nil then Changed.Free;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpSelectDir) and (Installed > 0);
end;

function NextButtonClick(PageID: Integer): Boolean;
var
  Error: String;
begin
  Result := True;
  if PageID <> wpSelectDir then Exit;
  Error := CheckDestination(WizardDirValue);
  Result := Error = '';
  if not Result then MsgBox(Error, mbError, MB_OK);
end;

function UpdateReadyMemo(Space, NewLine, UserInfo, DirInfo, TypeInfo, Components, GroupInfo, Tasks: String): String;
begin
  Result := ModeName + NewLine + Space + Description + NewLine + NewLine + DirInfo;
  if Tasks <> '' then Result := Result + NewLine + NewLine + Tasks;
  if Installed > 0 then
    Result := Result + NewLine + NewLine + '仅写入缺失或内容不同的程序文件。';
end;

procedure CurPageChanged(PageID: Integer);
begin
  case PageID of
    wpReady: begin
      WizardForm.PageNameLabel.Caption := '确认' + Verb;
      WizardForm.PageDescriptionLabel.Caption := '{#Product}  ·  {#VersionName}';
      WizardForm.NextButton.Caption := Verb + '(&I)';
    end;
    wpPreparing: begin
      WizardForm.PageNameLabel.Caption := '准备' + Verb;
      WizardForm.PageDescriptionLabel.Caption := '{#Product}  ·  {#VersionName}';
    end;
    wpInstalling: begin
      WizardForm.PageNameLabel.Caption := '正在' + Verb;
      WizardForm.PageDescriptionLabel.Caption := '{#Product}  ·  {#VersionName}';
    end;
    wpFinished: begin
      WizardForm.FinishedHeadingLabel.Caption := Verb + '完成';
      if Installed = 0 then
        WizardForm.FinishedLabel.Caption := '{#Product} {#VersionName} 已安装。'
      else if Written = 0 then
        WizardForm.FinishedLabel.Caption := '程序文件完整。已刷新快捷方式和安装登记。'
      else
        WizardForm.FinishedLabel.Caption := Format('{#Product} {#VersionName}  ·  已写入 %d 个程序文件。', [Written]);
    end;
  end;
end;
