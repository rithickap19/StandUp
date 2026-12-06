# 04 — Installer Specification (Inno Setup 6)

Related: [PRD](01-PRD.md) FR-40…46 · [Architecture](02-ARCHITECTURE.md) §5.3 · [Tests](07-TEST-PLAN.md)

Goal: **one `StandUp-Setup-<version>.exe`**, per-user, no UAC prompt, with one custom wizard page for **interval**, **break length**, **optional sound file** and **Start with Windows**. The app, not the installer, is the single validator of settings (the installer only seeds them).

Inno Setup's Pascal Script is the only non-C# language allowed in the repo besides PowerShell build scripts (AGENTS.md §4). Keep the script small and boring.

---

## 1. Wizard flow

```
Welcome → (License: none) → Select Destination → [Reminder settings] → Ready → Installing → Finish
                                                    │
                          skipped on upgrade and on silent installs (values come from /Interval= etc.)
```

Finish page: **"Launch StandUp"** checked by default (`postinstall nowait skipifsilent`).

## 2. `[Setup]` essentials

```ini
[Setup]
AppId={{REPLACE-WITH-NEW-GUID}
AppName=StandUp
AppVersion={#AppVersion}
AppPublisher=REPLACE
DefaultDirName={autopf}\StandUp          ; per-user => %LOCALAPPDATA%\Programs\StandUp
DisableProgramGroupPage=yes
PrivilegesRequired=lowest                 ; no UAC
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=StandUp-Setup-{#AppVersion}
SetupIconFile=..\src\StandUp.App\Resources\app.ico
UninstallDisplayIcon={app}\StandUp.exe
AppMutex=StandUp.Mutex                    ; must equal the mutex name in the app
CloseApplications=yes
RestartApplications=no
; SignTool=standup $f                     ; enable when a certificate exists (see §9)
```

## 3. Files, icons, registry, run

```ini
[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\StandUp"; Filename: "{app}\StandUp.exe"

[Registry]
; Start with Windows (same value name the app uses when the setting is toggled)
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
  ValueName: "StandUp"; ValueData: """{app}\StandUp.exe"" --autostart"; \
  Flags: uninsdeletevalue; Check: WantsAutostart

[Run]
Filename: "{app}\StandUp.exe"; Description: "Launch StandUp"; Flags: nowait postinstall skipifsilent
```

## 4. Custom page "Reminder settings"

| Field | Default | Validation (message) |
|-------|---------|----------------------|
| Remind me every (minutes) | `{param:Interval\|60}` | Integer 1–480 — "Enter a reminder interval between 1 and 480 minutes." |
| Break length (minutes) | `{param:Break\|5}` | Integer 1–60 and < interval — "Enter a break length between 1 and 60 minutes, shorter than the interval." |
| Alert sound (optional) | `{param:Sound\|}` (blank) | If set: file exists, extension `.mp3` or `.wav`, size ≤ 10 MB — "Choose an existing .mp3 or .wav file up to 10 MB, or leave this blank." |
| Start StandUp when I sign in to Windows | checked (`{param:Autostart\|1}`) | — |

Page title: **"Reminder settings"** · subtitle: **"Choose how often StandUp reminds you. You can change this later in Settings."** Show a hint under the sound field: "Leave blank to use the built-in chime."

Skip the page when the app already has settings or an unconsumed installer seed, or when the install is silent.

## 5. What the installer writes (after files are installed, `ssPostInstall`)

Only when the page was not skipped due to upgrade:

1. `%LOCALAPPDATA%\StandUp\` created if missing.
2. If a sound file was chosen: copy it to `%LOCALAPPDATA%\StandUp\sounds\custom-alert.<ext>` (`<ext>` lower-cased `.mp3` or `.wav`). **Fixed file name** → no path escaping, no unicode in JSON.
3. `%LOCALAPPDATA%\StandUp\install-seed.json` (ASCII only), schema below.
4. The installer **never** writes `settings.json` itself and never overwrites an existing one.

## 6. Seed file (frozen contract)

```json
{
  "schemaVersion": 1,
  "intervalMinutes": 45,
  "breakMinutes": 10,
  "soundFile": "custom-alert.mp3",
  "startWithWindows": true
}
```

`soundFile` is omitted or `null` when no sound was chosen. On first run, the app preserves valid seed fields and defaults invalid fields. A valid sound file name selects the custom sound. The app validates the resulting interval and break pair, writes `settings.json`, and deletes the seed after a successful write. Malformed JSON and unsupported seed schema versions use all defaults. The app then reconciles `StartWithWindows` with the actual `Run` value.

## 6a. Pascal Script sketch (`[Code]`) — adapt, compile, test

```pascal
[Code]
var
  SettingsPage: TWizardPage;
  IntervalEdit, BreakEdit, SoundEdit: TNewEdit;
  AutostartCheck: TNewCheckBox;
  BrowseButton: TNewButton;
  Upgrade: Boolean;
  IntervalVal, BreakVal: Integer;

function WantsAutostart: Boolean;
begin
  if Assigned(AutostartCheck) then Result := AutostartCheck.Checked
  else Result := ExpandConstant('{param:Autostart|1}') <> '0';
end;

procedure BrowseClick(Sender: TObject);
var FileName: String;
begin
  FileName := SoundEdit.Text;
  if GetOpenFileName('Choose alert sound', FileName, '',
       'Audio files (*.mp3;*.wav)|*.mp3;*.wav', 'mp3') then
    SoundEdit.Text := FileName;
end;

procedure AddLabel(const Caption: String; Top: Integer);
var L: TNewStaticText;
begin
  L := TNewStaticText.Create(SettingsPage);
  L.Parent := SettingsPage.Surface;
  L.Caption := Caption;
  L.Top := Top;
end;

procedure InitializeWizard;
begin
  Upgrade := FileExists(ExpandConstant('{localappdata}\StandUp\settings.json'));
  SettingsPage := CreateCustomPage(wpSelectDir, 'Reminder settings',
    'Choose how often StandUp reminds you. You can change this later in Settings.');

  AddLabel('Remind me every (minutes):', 0);
  IntervalEdit := TNewEdit.Create(SettingsPage);
  IntervalEdit.Parent := SettingsPage.Surface;
  IntervalEdit.Top := 18; IntervalEdit.Width := ScaleX(60);
  IntervalEdit.Text := ExpandConstant('{param:Interval|60}');

  AddLabel('Break length (minutes):', 52);
  BreakEdit := TNewEdit.Create(SettingsPage);
  BreakEdit.Parent := SettingsPage.Surface;
  BreakEdit.Top := 70; BreakEdit.Width := ScaleX(60);
  BreakEdit.Text := ExpandConstant('{param:Break|5}');

  AddLabel('Alert sound (optional, .mp3 or .wav). Leave blank for the built-in chime:', 104);
  SoundEdit := TNewEdit.Create(SettingsPage);
  SoundEdit.Parent := SettingsPage.Surface;
  SoundEdit.Top := 122; SoundEdit.Width := SettingsPage.SurfaceWidth - ScaleX(90);
  SoundEdit.Text := ExpandConstant('{param:Sound|}');
  BrowseButton := TNewButton.Create(SettingsPage);
  BrowseButton.Parent := SettingsPage.Surface;
  BrowseButton.Caption := 'Browse...';
  BrowseButton.Top := 120; BrowseButton.Left := SoundEdit.Width + ScaleX(8);
  BrowseButton.Width := ScaleX(80);
  BrowseButton.OnClick := @BrowseClick;

  AutostartCheck := TNewCheckBox.Create(SettingsPage);
  AutostartCheck.Parent := SettingsPage.Surface;
  AutostartCheck.Top := 164; AutostartCheck.Width := SettingsPage.SurfaceWidth;
  AutostartCheck.Caption := 'Start StandUp when I sign in to Windows';
  AutostartCheck.Checked := ExpandConstant('{param:Autostart|1}') <> '0';
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = SettingsPage.ID) and (Upgrade or WizardSilent);
end;

function InRange(const S: String; Lo, Hi: Integer; var V: Integer): Boolean;
begin
  V := StrToIntDef(Trim(S), -1);
  Result := (V >= Lo) and (V <= Hi);
end;

function ValidSound(const Path: String): Boolean;
var Ext: String; Size: Int64;
begin
  Result := True;
  if Trim(Path) = '' then Exit;
  Ext := Lowercase(ExtractFileExt(Path));
  Result := FileExists(Path) and ((Ext = '.mp3') or (Ext = '.wav'))
            and FileSize64(Path, Size) and (Size <= 10485760);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID <> SettingsPage.ID then Exit;
  if not InRange(IntervalEdit.Text, 1, 480, IntervalVal) then begin
    MsgBox('Enter a reminder interval between 1 and 480 minutes.', mbError, MB_OK);
    Result := False; Exit;
  end;
  if (not InRange(BreakEdit.Text, 1, 60, BreakVal)) or (BreakVal >= IntervalVal) then begin
    MsgBox('Enter a break length between 1 and 60 minutes, shorter than the interval.', mbError, MB_OK);
    Result := False; Exit;
  end;
  if not ValidSound(SoundEdit.Text) then begin
    MsgBox('Choose an existing .mp3 or .wav file up to 10 MB, or leave this blank.', mbError, MB_OK);
    Result := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Dir, SoundFile, SoundJson, Auto, Json, Ext: String;
begin
  if (CurStep <> ssPostInstall) or Upgrade then Exit;
  { Silent installs skip the page: read values from parameters }
  if WizardSilent then begin
    IntervalVal := StrToIntDef(ExpandConstant('{param:Interval|60}'), 60);
    BreakVal := StrToIntDef(ExpandConstant('{param:Break|5}'), 5);
  end;
  Dir := ExpandConstant('{localappdata}\StandUp');
  ForceDirectories(Dir + '\sounds');
  SoundJson := 'null';
  SoundFile := Trim(SoundEdit.Text);
  if (SoundFile <> '') and ValidSound(SoundFile) then begin
    Ext := Lowercase(ExtractFileExt(SoundFile));
    if FileCopy(SoundFile, Dir + '\sounds\custom-alert' + Ext, False) then
      SoundJson := '"custom-alert' + Ext + '"';
  end;
  if WantsAutostart then Auto := 'true' else Auto := 'false';
  Json := '{"schemaVersion":1,"intervalMinutes":' + IntToStr(IntervalVal) +
          ',"breakMinutes":' + IntToStr(BreakVal) +
          ',"soundFile":' + SoundJson + ',"startWithWindows":' + Auto + '}';
  SaveStringToFile(Dir + '\install-seed.json', Json, False);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and (not UninstallSilent) then
    if MsgBox('Also delete your StandUp settings and custom sound?',
              mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{localappdata}\StandUp'), True, True, True);
end;
```

Known sketch caveats the agent must resolve: in silent mode the page edits exist but are never shown (still read from `{param:}` defaults — confirm `Trim(SoundEdit.Text)` works for silent runs); confirm `FileSize64` availability in the installed Inno version; confirm `{param:}` accepts quoted values with spaces (`/Sound="C:\My Sounds\a.mp3"`); verify control layout at 100–200% DPI using `ScaleX/ScaleY`.

## 7. Upgrade, repair, uninstall

| Scenario | Expected result |
|----------|-----------------|
| Fresh install | Wizard page shown; app files in `%LOCALAPPDATA%\Programs\StandUp`; Start Menu shortcut; seed written; app launched from Finish page |
| Upgrade (same `AppId`) | Page skipped and settings and sound preserved. Setup asks the running app to quit through its hidden message window before Inno checks the mutex. Restart Manager handles any remaining file locks. Finish offers to launch the app. |
| Re-run same version | Treated as upgrade/repair; no data loss |
| Uninstall | Files, shortcut and `Run` value removed (`uninsdeletevalue`); prompt (default **No**) to delete `%LOCALAPPDATA%\StandUp`; silent uninstall keeps data |
| Silent install | `StandUp-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /Interval=45 /Break=10 /Sound="C:\a.mp3" /Autostart=0` (FR-46, Could) |

## 8. Build pipeline

```powershell
dotnet publish src/StandUp.App -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o publish
iscc installer\StandUp.iss /DAppVersion=1.0.0        # -> dist\StandUp-Setup-1.0.0.exe
Get-FileHash dist\StandUp-Setup-1.0.0.exe -Algorithm SHA256
```

`installer/README.md` documents: required Inno Setup version, how to build locally, how CI installs it (`choco install innosetup` if not preinstalled on the runner), and how to bump `AppVersion`.

## 9. Code signing (release gate for public v1.0)

Sign `publish\StandUp.exe` and the final setup exe (Inno `SignTool` directive + `signtool.exe`, SHA-256, timestamped). Unsigned builds trigger SmartScreen; acceptable for internal alpha/beta only. Never commit certificates or passwords; use CI secrets.

## 10. Decision gate (end of M7)

The one-page wizard is the target. If native controls prove brittle at high DPI within the M7 timebox, split into the standard Inno pages instead — `CreateInputQueryPage` (interval, break) + `CreateInputFilePage` (sound, optional) + a `[Tasks]` entry for autostart — behavior and seed file stay identical. Record the decision in the PR.

## 11. Installer acceptance checklist

- [ ] No UAC prompt on Win 10 22H2 and Win 11 standard user accounts
- [ ] Default path accepted → 60 / 5 / default chime / autostart on
- [ ] Invalid inputs blocked with the exact messages in §4
- [ ] Chosen sound copied; originals can be deleted afterwards and the sound still plays
- [ ] Paths with spaces and non-ASCII characters in the *source* sound path work
- [ ] Upgrade preserves modified settings; page not shown
- [ ] Uninstall removes startup entry and shortcut; data-delete prompt works
- [ ] `/VERYSILENT` with and without parameters works
- [ ] Installer ≤ 80 MB (NFR-03)
