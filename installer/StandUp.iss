#define PublishDir "..\publish"
#define ProductExe "StandUp.exe"
#define AppName GetStringFileInfo(PublishDir + "\" + ProductExe, "ProductName")
#ifndef AppVersion
  #define AppVersion GetFileVersion(PublishDir + "\" + ProductExe)
#endif

[Setup]
AppId={{4D45220A-1A62-4B3E-AFE5-9F34A95D61C4}
AppName={#AppName}
AppVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19045
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename={#AppName}-Setup-{#AppVersion}
SetupIconFile=..\src\StandUp.App\Resources\app.ico
UninstallDisplayIcon={app}\{#ProductExe}
AppMutex={#AppName}.Mutex
CloseApplications=yes
RestartApplications=no
#ifdef SignInstaller
SignTool=standup
SignedUninstaller=yes
#endif

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ProductExe}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
  ValueName: "{#AppName}"; ValueData: """{app}\{#ProductExe}"" --autostart"; \
  Flags: uninsdeletevalue; Check: AddStartupEntry

[Run]
Filename: "{app}\{#ProductExe}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
const
  AppMutexName = '{#AppName}.Mutex';
  DataFolder = '{localappdata}\{#AppName}';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  MaxSoundBytes = 10485760;

var
  SettingsPage: TWizardPage;
  IntervalEdit, BreakEdit, SoundEdit: TNewEdit;
  AutostartCheck: TNewCheckBox;
  Upgrade: Boolean;
  IntervalMinutes, BreakMinutes: Integer;

function RegisterWindowMessage(Name: String): Cardinal;
  external 'RegisterWindowMessageW@user32.dll stdcall';
function GetWindowThreadProcessId(Window: HWND; var ProcessId: Cardinal): Cardinal;
  external 'GetWindowThreadProcessId@user32.dll stdcall';
function OpenProcess(Access: Cardinal; Inherit: BOOL; ProcessId: Cardinal): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Milliseconds: Cardinal): Cardinal;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

procedure RequestAppExit;
var
  Window: HWND;
  ProcessId, QuitMessage: Cardinal;
  Process: THandle;
begin
  if not CheckForMutexes(AppMutexName) then Exit;
  Window := FindWindowByWindowName('{#AppName} message window');
  if Window = 0 then Exit;
  GetWindowThreadProcessId(Window, ProcessId);
  QuitMessage := RegisterWindowMessage('{#AppName}.InstallerClose');
  if (ProcessId = 0) or (QuitMessage = 0) then Exit;
  Process := OpenProcess($00100000, False, ProcessId);
  if Process = 0 then Exit;
  try
    if PostMessage(Window, QuitMessage, 0, 0) then
      WaitForSingleObject(Process, 5000);
  finally
    CloseHandle(Process);
  end;
end;

function InitializeSetup: Boolean;
begin
  RequestAppExit;
  Result := True;
end;

function InitializeUninstall: Boolean;
begin
  RequestAppExit;
  Result := True;
end;

function AddStartupEntry: Boolean;
begin
  Result := (not Upgrade) and AutostartCheck.Checked;
end;

procedure BrowseClick(Sender: TObject);
var
  Selected: String;
begin
  Selected := SoundEdit.Text;
  if GetOpenFileName('Choose alert sound', Selected, '',
    'Audio files (*.mp3;*.wav)|*.mp3;*.wav', 'mp3') then
    SoundEdit.Text := Selected;
end;

procedure AddLabel(Caption: String; Top: Integer);
var
  LabelControl: TNewStaticText;
begin
  LabelControl := TNewStaticText.Create(SettingsPage);
  LabelControl.Parent := SettingsPage.Surface;
  LabelControl.Caption := Caption;
  LabelControl.Top := ScaleY(Top);
end;

function AddEdit(Top, Width: Integer; Value: String): TNewEdit;
begin
  Result := TNewEdit.Create(SettingsPage);
  Result.Parent := SettingsPage.Surface;
  Result.Top := ScaleY(Top);
  Result.Width := Width;
  Result.Text := Value;
end;

procedure InitializeWizard;
var
  BrowseButton: TNewButton;
begin
  Upgrade := FileExists(ExpandConstant(DataFolder + '\settings.json')) or
    FileExists(ExpandConstant(DataFolder + '\install-seed.json'));
  SettingsPage := CreateCustomPage(wpSelectDir, 'Reminder settings',
    'Choose how often {#AppName} reminds you. You can change this later in Settings.');

  AddLabel('Remind me every (minutes)', 0);
  IntervalEdit := AddEdit(18, ScaleX(72), ExpandConstant('{param:Interval|60}'));
  AddLabel('Break length (minutes)', 52);
  BreakEdit := AddEdit(70, ScaleX(72), ExpandConstant('{param:Break|5}'));
  AddLabel('Alert sound (optional)', 104);
  SoundEdit := AddEdit(122, SettingsPage.SurfaceWidth - ScaleX(88), ExpandConstant('{param:Sound|}'));
  BrowseButton := TNewButton.Create(SettingsPage);
  BrowseButton.Parent := SettingsPage.Surface;
  BrowseButton.Caption := 'Browse...';
  BrowseButton.Left := SoundEdit.Width + ScaleX(8);
  BrowseButton.Top := SoundEdit.Top;
  BrowseButton.Width := ScaleX(80);
  BrowseButton.OnClick := @BrowseClick;
  AddLabel('Leave blank to use the built-in chime.', 149);

  AutostartCheck := TNewCheckBox.Create(SettingsPage);
  AutostartCheck.Parent := SettingsPage.Surface;
  AutostartCheck.Caption := 'Start {#AppName} when I sign in to Windows';
  AutostartCheck.Top := ScaleY(179);
  AutostartCheck.Width := SettingsPage.SurfaceWidth;
  AutostartCheck.Checked := ExpandConstant('{param:Autostart|1}') <> '0';
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = SettingsPage.ID) and (Upgrade or WizardSilent);
end;

function ValidSound(Path: String): Boolean;
var
  Size: Int64;
  Ext: String;
begin
  if Path = '' then
  begin
    Result := True;
    Exit;
  end;
  Ext := Lowercase(ExtractFileExt(Path));
  Result := ((Ext = '.mp3') or (Ext = '.wav')) and FileSize64(Path, Size) and
    (Size > 0) and (Size <= MaxSoundBytes);
end;

function ValidateInputs: String;
begin
  Result := '';
  IntervalMinutes := StrToIntDef(Trim(IntervalEdit.Text), 0);
  BreakMinutes := StrToIntDef(Trim(BreakEdit.Text), 0);
  if (IntervalMinutes < 1) or (IntervalMinutes > 480) then
    Result := 'Enter a reminder interval between 1 and 480 minutes.'
  else if (BreakMinutes < 1) or (BreakMinutes > 60) or (BreakMinutes >= IntervalMinutes) then
    Result := 'Enter a break length between 1 and 60 minutes, shorter than the interval.'
  else if not ValidSound(Trim(SoundEdit.Text)) then
    Result := 'Choose an existing .mp3 or .wav file up to 10 MB, or leave this blank.';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Validation: String;
begin
  Result := True;
  if CurPageID <> SettingsPage.ID then Exit;
  Validation := ValidateInputs;
  Result := Validation = '';
  if not Result then
    MsgBox(Validation, mbError, MB_OK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if Upgrade then
    Result := ''
  else
    Result := ValidateInputs;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Dir, SoundPath, SoundFile, SoundJson, Auto, Seed, TempPath: String;
begin
  if (CurStep <> ssPostInstall) or Upgrade then Exit;
  Dir := ExpandConstant(DataFolder);
  if not ForceDirectories(Dir) then
    RaiseException('Could not create the reminder settings folder.');

  SoundJson := 'null';
  SoundPath := Trim(SoundEdit.Text);
  if SoundPath <> '' then
  begin
    SoundFile := 'custom-alert' + Lowercase(ExtractFileExt(SoundPath));
    if not ForceDirectories(Dir + '\sounds') or
      not FileCopy(SoundPath, Dir + '\sounds\' + SoundFile, False) then
      RaiseException('Could not copy the custom alert sound.');
    SoundJson := '"' + SoundFile + '"';
  end;

  if AutostartCheck.Checked then Auto := 'true' else Auto := 'false';
  Seed := '{"schemaVersion":1,"intervalMinutes":' + IntToStr(IntervalMinutes) +
    ',"breakMinutes":' + IntToStr(BreakMinutes) + ',"soundFile":' + SoundJson +
    ',"startWithWindows":' + Auto + '}';
  TempPath := Dir + '\install-seed.json.tmp';
  if not SaveStringToFile(TempPath, Seed, False) then
    RaiseException('Could not save the reminder choices.');
  DeleteFile(Dir + '\install-seed.json');
  if not RenameFile(TempPath, Dir + '\install-seed.json') then
    RaiseException('Could not apply the reminder choices.');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep <> usPostUninstall then Exit;
  if RegValueExists(HKCU, RunKey, '{#AppName}') then
    RegDeleteValue(HKCU, RunKey, '{#AppName}');
  if (not UninstallSilent) and DirExists(ExpandConstant(DataFolder)) then
    if MsgBox('Also delete your {#AppName} settings and custom sound?',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      if not DelTree(ExpandConstant(DataFolder), True, True, True) then
        Log('Some files in the settings folder could not be removed.');
end;
