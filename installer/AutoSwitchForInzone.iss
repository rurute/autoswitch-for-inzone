; AutoSwitch for INZONE のユーザー単位のインストーラ（Inno Setup 6）。
; 設計: docs/superpowers/specs/2026-12-09-installer-design.md
; scripts/New-ReleaseInstaller.ps1 から ISCC.exe で作る。次の 3 つを /D で渡す:
;   AppVersion        版（例: 0.3.0、0.3.0-rc1）。出力の名前と「アプリ」の一覧に出る
;   AppVersionNumeric 版の数字の部分（例: 0.3.0）。setup.exe のファイルの版に入れる
;   StageDir          入れる 4 つのファイルがあるフォルダの絶対パス（New-ReleaseZip.ps1 の stage）
; このファイルは UTF-8（BOM 付き）で保存する。

#ifndef AppVersion
  #error AppVersion を /DAppVersion=<版> で渡すこと
#endif
#ifndef AppVersionNumeric
  #error AppVersionNumeric を /DAppVersionNumeric=<数字の版> で渡すこと
#endif
#ifndef StageDir
  #error StageDir を /DStageDir=<フォルダ> で渡すこと
#endif

#define AppName "AutoSwitch for INZONE"
#define ExeName "AutoSwitch.App.exe"

[Setup]
; AppId は更新とアンインストールの識別に使われる。一度出したら変えない
AppId={{5CFFCD7A-A27D-494C-94D5-AA1A1B78F361}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=rurute
VersionInfoVersion={#AppVersionNumeric}
; 管理者権限を求めない。インストール先は %LOCALAPPDATA%\Programs\AutoSwitchForInzone
PrivilegesRequired=lowest
DefaultDirName={autopf}\AutoSwitchForInzone
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
LicenseFile={#StageDir}\LICENSE
; 起動中のアプリ（二重起動防止の Mutex）があれば、終了を求めて待つ。強制終了はしない
AppMutex=Local\AutoSwitchForInzone.SingleInstance
CloseApplications=no
; 自動起動のチェックの初期状態は [Code] で決める。言語は毎回、今の表示言語で選ぶ
UsePreviousTasks=no
UsePreviousLanguage=no
LanguageDetectionMethod=uilanguage
ShowLanguageDialog=no
; setup.exe 自身のアイコン（アプリと同じ app.ico。パスはこの .iss のフォルダから）
SetupIconFile=..\src\AutoSwitch.App\app.ico
UninstallDisplayIcon={app}\{#ExeName}
UninstallDisplayName={#AppName}
WizardStyle=modern
OutputBaseFilename=AutoSwitchForInzone-{#AppVersion}-win-x64-setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Messages]
english.SetupAppRunningError={#AppName} is running.%n%nRight-click its tray icon and choose "Exit", then click OK to continue, or Cancel to quit Setup.
japanese.SetupAppRunningError={#AppName} が起動しています。%n%nトレイアイコンを右クリックして「終了」を選んでから「OK」を押してください。中止するときは「キャンセル」を押してください。
english.UninstallAppRunningError={#AppName} is running.%n%nRight-click its tray icon and choose "Exit", then click OK to continue, or Cancel to quit.
japanese.UninstallAppRunningError={#AppName} が起動しています。%n%nトレイアイコンを右クリックして「終了」を選んでから「OK」を押してください。中止するときは「キャンセル」を押してください。

[CustomMessages]
english.AutoStartTask=Start at Windows logon
japanese.AutoStartTask=Windows ログオン時に自動起動する
; %1 には %LOCALAPPDATA%\AutoSwitchForInzone を [Code] から渡す（% を文言に直接書かないため）
english.DeleteUserData=Also delete the settings and logs (%1)?
japanese.DeleteUserData=設定とログ（%1）も削除しますか？

[Tasks]
Name: "autostart"; Description: "{cm:AutoStartTask}"

[Files]
Source: "{#StageDir}\{#ExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\dotnet-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\dotnet-THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"

[Registry]
; アプリの AutoStartRegistration と同じ値名・同じ形（引用符つきのパス、引数なし）。
; OFF のときの削除と、アンインストールでの削除は [Code] で行う
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AutoSwitchForInzone"; ValueData: """{app}\{#ExeName}"""; Tasks: autostart

[Run]
Filename: "{app}\{#ExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunValue = 'AutoSwitchForInzone';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{5CFFCD7A-A27D-494C-94D5-AA1A1B78F361}_is1';

var
  TasksPageInitialized: Boolean;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then
  begin
    // 初めて開いたときだけ: 更新で、いまの自動起動の登録が無ければチェックを外して始める
    // （トレイメニューで後から OFF にした状態を尊重する）。新規インストールは既定の ON のまま
    if not TasksPageInitialized then
    begin
      TasksPageInitialized := True;
      if RegKeyExists(HKCU, UninstallKey) and not RegValueExists(HKCU, RunKey, RunValue) then
        WizardSelectTasks('!autostart');
    end;
    // 準備完了のページを出さないので、このページのボタンが「インストール」になる
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  // AppMutex は起動したときにしか確かめない。ウィザードを開いている間にアプリが起動されると、
  // exe を置き換えられずに「中止・再試行・無視」が出て、「無視」で古い exe が残る。置き換える直前にもう一度確かめる
  while CheckForMutexes('Local\AutoSwitchForInzone.SingleInstance') do
  begin
    if SuppressibleMsgBox(SetupMessage(msgSetupAppRunningError), mbError, MB_OKCANCEL, IDCANCEL) = IDCANCEL then
    begin
      Result := SetupMessage(msgSetupAppRunningError);
      Exit;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // OFF で進めたら、古いパスを指したまま残さないよう値を消す
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('autostart') then
    RegDeleteValue(HKCU, RunKey, RunValue);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    // トレイメニューで後から ON にした値も消す
    RegDeleteValue(HKCU, RunKey, RunValue);
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    if UninstallSilent then
      Exit;
    if SuppressibleMsgBox(FmtMessage(CustomMessage('DeleteUserData'), ['%LOCALAPPDATA%\AutoSwitchForInzone']),
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
    begin
      // アプリが作るものだけを消す。bin\ など別のものがあればフォルダは残る（RemoveDir は空のときだけ消す）
      DataDir := ExpandConstant('{localappdata}\AutoSwitchForInzone');
      DeleteFile(DataDir + '\config.json');
      DeleteFile(DataDir + '\config.json.tmp');
      DelTree(DataDir + '\logs', True, True, True);
      RemoveDir(DataDir);
    end;
  end;
end;
