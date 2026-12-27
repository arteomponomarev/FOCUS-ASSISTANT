#ifndef Version
  #error Release version is required
#endif
#ifndef Package
  #error Portable package directory is required
#endif
#define Product "Focus Assistant"
[Setup]
AppId={{8F9E67E1-5648-44BF-A33F-230C95B0708C}
AppName={#Product}
AppPublisher=Focus Assistant
AppVersion={#Version}
VersionInfoVersion={#Version}.0
DefaultDirName={localappdata}\Programs\Focus Assistant
DisableDirPage=yes
DefaultGroupName=Focus Assistant
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
SetupIconFile=..\Focus.Desktop\Focus.ico
UninstallDisplayIcon={app}\Focus.Desktop.exe
OutputBaseFilename=FocusAssistantSetup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
DisableWelcomePage=no
CloseApplications=no
RestartApplications=no
SetupLogging=no
Uninstallable=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Package}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,*.log,*.tmp,*.pyc,__pycache__,*.env,*.pfx,*.pem,*.key,calibration.local.json"

[Icons]
Name: "{autoprograms}\Focus Assistant"; Filename: "{app}\Focus.Desktop.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Focus Assistant"; Filename: "{app}\Focus.Desktop.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Focus.Desktop.exe"; Description: "{cm:LaunchProgram,Focus Assistant}"; Flags: nowait postinstall skipifsilent

[CustomMessages]
english.ClosePrompt=Save your work first. This will close Focus Assistant and stop local collection. Your server session will remain open. Continue?
russian.ClosePrompt=Сначала сохраните работу. Focus Assistant закроется, локальный сбор остановится. Сессия на сервере останется открытой. Продолжить?
english.CloseFailed=Exit Focus Assistant from the notification area and close any running Avatar or Agent before continuing.
russian.CloseFailed=Завершите Focus Assistant через системный трей и закройте запущенные Avatar и Agent перед продолжением.
english.DataNotice=Local preferences and account history are retained during updates and uninstall.
russian.DataNotice=При обновлении и удалении сохраняются локальные настройки и история аккаунта.

[Code]
const
  Running = 'Local\FocusAssistant.Installation';

function StopDesktop(Silent: Boolean): Boolean;
var
  Code: Integer;
  Exe: String;
begin
  Result := not CheckForMutexes(Running);
  if Result then exit;
  if Silent then exit;
  if MsgBox(CustomMessage('ClosePrompt'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES then exit;
  Exe := ExpandConstant('{app}\Focus.Desktop.exe');
  if not FileExists(Exe) then exit;
  if not Exec(Exe, '--prepare-update', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code) then exit;
  Result := (Code = 0) and not CheckForMutexes(Running);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not StopDesktop(WizardSilent) then Result := CustomMessage('CloseFailed');
end;

function InitializeUninstall(): Boolean;
begin
  Result := StopDesktop(UninstallSilent);
  if not Result and not UninstallSilent then MsgBox(CustomMessage('CloseFailed'), mbError, MB_OK);
end;

procedure InitializeWizard();
begin
  WizardForm.WelcomeLabel2.Caption := WizardForm.WelcomeLabel2.Caption + #13#10#13#10 + CustomMessage('DataNotice');
end;
