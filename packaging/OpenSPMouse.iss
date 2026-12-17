#ifndef AppVersion
  #error AppVersion must be supplied by build-installer.ps1.
#endif
#ifndef PublishDir
  #error PublishDir must be supplied by build-installer.ps1.
#endif
#ifndef DriverToolsDir
  #error DriverToolsDir must be supplied by build-installer.ps1.
#endif

[Setup]
AppId=OpenSPMouse.SpacePilotPro
AppName=OpenSPMouse
AppVersion={#AppVersion}
AppPublisher=OpenSPMouse contributors
AppMutex=Local\OpenSPMouse
DefaultDirName={localappdata}\Programs\OpenSPMouse
DefaultGroupName=OpenSPMouse
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0
OutputDir=..\artifacts\installer
OutputBaseFilename=OpenSPMouse-{#AppVersion}-win-x64
Compression=lzma2
SolidCompression=yes
SetupIconFile=..\assets\branding\openspmouse.ico
LicenseFile=..\LICENSE
InfoBeforeFile=LCD-install-step.txt
InfoAfterFile=LCD-setup.txt
UninstallDisplayIcon={app}\OpenSPMouse.App.exe

[Messages]
SetupAppRunningError=OpenSPMouse is still running in the notification area.%n%nRight-click its tray icon and choose Exit. Closing the window only hides it.%n%nClick OK after it exits, or Cancel to stop setup.
UninstallAppRunningError=OpenSPMouse is still running in the notification area.%n%nRight-click its tray icon and choose Exit. Closing the window only hides it.%n%nClick OK after it exits, or Cancel to stop uninstalling.

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "LCD-setup.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "SpacePilotPro-LcdSetup.ps1"; DestDir: "{app}\lcd-setup"; Flags: ignoreversion
Source: "WinUsbInboxBinding.cs"; DestDir: "{app}\lcd-setup"; Flags: ignoreversion
Source: "{#DriverToolsDir}\*"; DestDir: "{app}\lcd-setup"; Flags: ignoreversion

[Tasks]
Name: "startwithwindows"; Description: "Start OpenSPMouse when I sign in to Windows"; GroupDescription: "Launch preferences:"; Flags: unchecked
Name: "startintray"; Description: "Start directly in the system tray (no desktop window)"; GroupDescription: "Launch preferences:"; Flags: unchecked

[Icons]
Name: "{group}\OpenSPMouse"; Filename: "{app}\OpenSPMouse.App.exe"
Name: "{group}\Configure SpacePilot Pro LCD"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\lcd-setup\SpacePilotPro-LcdSetup.ps1"" -Action Guide"
Name: "{group}\LCD setup manual fallback"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\lcd-setup\SpacePilotPro-LcdSetup.ps1"" -Action ManualZadig"
Name: "{group}\Restore SpacePilot Pro LCD driver"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\lcd-setup\SpacePilotPro-LcdSetup.ps1"" -Action Remove"

[Run]
Filename: "{app}\OpenSPMouse.App.exe"; Parameters: "{code:InstallerLaunchSettingsParameters}"; StatusMsg: "Saving OpenSPMouse launch preferences..."; Flags: runasoriginaluser waituntilterminated; Check: ShouldApplyInstallerLaunchSettings
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\lcd-setup\SpacePilotPro-LcdSetup.ps1"" -Action Guide -FromInstaller"; StatusMsg: "Configuring the SpacePilot Pro LCD (MI_00)..."; Flags: runasoriginaluser skipifsilent waituntilterminated
Filename: "{app}\OpenSPMouse.App.exe"; Description: "Launch OpenSPMouse"; Flags: nowait postinstall skipifsilent

[Code]
var
  DeleteProfilesAfterUninstall: Boolean;
  LcdRemovalSucceeded: Boolean;
  FreshLaunchSettingsInstall: Boolean;

function InitializeSetup(): Boolean;
var
  CombinedUninstallKey, CoreUninstallKey: String;
begin
  CombinedUninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\OpenSPMouse.PersonalFusion_is1';
  CoreUninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\OpenSPMouse.SpacePilotPro_is1';
  // Existing installs and retained profile files keep their saved choices.
  FreshLaunchSettingsInstall := not (
    RegKeyExists(HKCU, CoreUninstallKey) or RegKeyExists(HKLM, CoreUninstallKey) or
    FileExists(ExpandConstant('{userappdata}\OpenSPMouse\profiles.json')));
  Result := not (RegKeyExists(HKCU, CombinedUninstallKey) or
                RegKeyExists(HKLM, CombinedUninstallKey));
  if not Result then
    MsgBox('OpenSPMouse Personal already includes the desktop app. Uninstall it before installing this separate core package, or keep using the combined package.', mbError, MB_OK);
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  // The current Tasks page contains only first-install launch preferences.
  Result := (PageID = wpSelectTasks) and not FreshLaunchSettingsInstall;
end;

function ShouldApplyInstallerLaunchSettings(): Boolean;
begin
  Result := FreshLaunchSettingsInstall;
end;

function InstallerLaunchSettingsParameters(Param: String): String;
begin
  Result := '--install-launch-settings=';
  if WizardIsTaskSelected('startwithwindows') then Result := Result + '1'
  else Result := Result + '0';
  if WizardIsTaskSelected('startintray') then Result := Result + '1'
  else Result := Result + '0';
end;

procedure DeleteDriverSnapshotPattern(DriverStateDir, FileMask: String);
var
  Found: TFindRec;
  Snapshot: String;
begin
  if not FindFirst(DriverStateDir + '\' + FileMask, Found) then Exit;
  try
    repeat
      // Restrict deletion to our ordinary snapshot files even when a Windows
      // wildcard also matches an 8.3 alias. Leave unrelated user files alone.
      if (Found.Attributes and (FILE_ATTRIBUTE_DIRECTORY or
          FILE_ATTRIBUTE_REPARSE_POINT) = 0) and
          WildcardMatch(Found.Name, FileMask) then
      begin
        Snapshot := DriverStateDir + '\' + Found.Name;
        if not DeleteFile(Snapshot) then
          Log('Could not remove OpenSPMouse driver snapshot: ' + Snapshot);
      end;
    until not FindNext(Found);
  finally
    FindClose(Found);
  end;
end;

function ShowLcdRemovalProgress(): TSetupForm;
var
  Heading, Detail: TNewStaticText;
  Progress: TNewProgressBar;
begin
  // InitializeUninstall runs before Inno creates UninstallProgressForm. Show
  // our own modeless window while the exact-MI_00 helper runs. Exec's wait
  // pumps messages, so the marquee and window remain responsive.
#if Ver >= EncodeVer(6, 6, 0)
  Result := CreateCustomForm(440, 132, False, False);
#else
  Result := CreateCustomForm;
  Result.ClientWidth := ScaleX(440);
  Result.ClientHeight := ScaleY(132);
#endif
  Result.Caption := 'OpenSPMouse LCD removal';
  Result.Position := poScreenCenter;
  Result.BorderIcons := [];

  Heading := TNewStaticText.Create(Result);
  Heading.Parent := Result;
  Heading.Left := ScaleX(18);
  Heading.Top := ScaleY(18);
  Heading.Width := Result.ClientWidth - ScaleX(36);
  Heading.Caption := 'Removing the SpacePilot Pro LCD binding (MI_00)...';
  Heading.Font.Style := [fsBold];

  Detail := TNewStaticText.Create(Result);
  Detail.Parent := Result;
  Detail.Left := Heading.Left;
  Detail.Top := Heading.Top + Heading.Height + ScaleY(9);
  Detail.Width := Heading.Width;
  Detail.Height := ScaleY(36);
  Detail.WordWrap := True;
  Detail.Caption := 'Please wait for the completion message. Approve the Windows administrator prompt if it appears.';

  Progress := TNewProgressBar.Create(Result);
  Progress.Parent := Result;
  Progress.Left := Heading.Left;
  Progress.Top := Detail.Top + Detail.Height + ScaleY(9);
  Progress.Width := Heading.Width;
  Progress.Height := ScaleY(17);
  Progress.Style := npbstMarquee;

  Result.Show;
  Result.Repaint;
end;

function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
  ScriptPath, Params: String;
  ProgressForm: TSetupForm;
  HelperStarted: Boolean;
begin
  Result := True;
  DeleteProfilesAfterUninstall := False;
  LcdRemovalSucceeded := False;
  // InitializeUninstall runs before Inno's AppMutex check. Keep the LCD
  // binding and profiles untouched until the tray process has fully exited.
  while CheckForMutexes('Local\OpenSPMouse') do
  begin
    if UninstallSilent then
    begin
      Result := False;
      Exit;
    end;
    if MsgBox('OpenSPMouse is still running in the notification area.' + #13#10 + #13#10 +
        'Right-click its tray icon and choose Exit. Closing the window only hides it.' + #13#10 + #13#10 +
        'Click Retry after OpenSPMouse exits, or Cancel to stop uninstalling without changing the LCD driver or profiles.',
        mbError, MB_RETRYCANCEL or MB_DEFBUTTON2) <> IDRETRY then
    begin
      Result := False;
      Exit;
    end;
  end;
  if UninstallSilent then Exit;
  if MsgBox('Remove the SpacePilot Pro LCD WinUSB binding before uninstalling? The helper handles an OpenSPMouse-owned inbox binding or a sole-use MI_00 Zadig package after exact-device checks. Choose No to keep the current binding.',
      mbConfirmation, MB_YESNO) = IDYES then
  begin
    ScriptPath := ExpandConstant('{app}\lcd-setup\SpacePilotPro-LcdSetup.ps1');
    Params := '-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + ScriptPath + '" -Action Remove -ConfirmedByUninstaller';
    ProgressForm := ShowLcdRemovalProgress();
    try
      HelperStarted := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
        Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    finally
      ProgressForm.Close;
      ProgressForm.Free;
    end;
    if not HelperStarted then
    begin
      if MsgBox('The LCD driver cleanup did not complete. Continue uninstalling the app? You can restore MI_00 later through Device Manager using LCD-setup.txt.',
          mbConfirmation, MB_YESNO) = IDNO then Result := False;
    end
    else if ResultCode = 3 then
    begin
      MsgBox('Windows accepted removal of the SpacePilot Pro LCD binding, but a restart is required. Restart Windows, then run this uninstaller again to finish and verify cleanup.', mbInformation, MB_OK);
      Result := False;
    end
    else if ResultCode <> 0 then
    begin
      if MsgBox('The LCD driver cleanup did not complete. Continue uninstalling the app? You can restore MI_00 later through Device Manager using LCD-setup.txt.',
          mbConfirmation, MB_YESNO) = IDNO then Result := False;
    end
    else
      LcdRemovalSucceeded := True;
  end;
  if Result then
    DeleteProfilesAfterUninstall := MsgBox('Keep your OpenSPMouse profiles and settings for a later reinstall? Choose No to delete profiles.json.',
      mbConfirmation, MB_YESNO) = IDNO;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  StartupCommand: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    if RegQueryStringValue(HKCU,
        'Software\Microsoft\Windows\CurrentVersion\Run',
        'OpenSPMouse.SpacePilotPro', StartupCommand) and
        (CompareText(StartupCommand,
          '"' + ExpandConstant('{app}\OpenSPMouse.App.exe') + '"') = 0) then
      RegDeleteValue(HKCU,
        'Software\Microsoft\Windows\CurrentVersion\Run',
        'OpenSPMouse.SpacePilotPro');
    if DeleteProfilesAfterUninstall then
    begin
      DeleteFile(ExpandConstant('{userappdata}\OpenSPMouse\profiles.json'));
      RemoveDir(ExpandConstant('{userappdata}\OpenSPMouse'));
    end;
    // [UninstallDelete] Check expressions run while Setup records the uninstall
    // log, before these runtime choices exist. Remove only our snapshot names
    // here, after the confirmed LCD rollback and profile-deletion choice.
    if LcdRemovalSucceeded and DeleteProfilesAfterUninstall then
    begin
      DeleteDriverSnapshotPattern(ExpandConstant('{localappdata}\OpenSPMouse\driver-state'),
        'before-zadig-*.json');
      DeleteDriverSnapshotPattern(ExpandConstant('{localappdata}\OpenSPMouse\driver-state'),
        'before-inbox-*.json');
      RemoveDir(ExpandConstant('{localappdata}\OpenSPMouse\driver-state'));
      RemoveDir(ExpandConstant('{localappdata}\OpenSPMouse'));
    end;
  end;
end;
