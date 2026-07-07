; FanTuner Windows 安装包（Inno Setup 6）
; 由 scripts/build-installer.ps1 调用，通过 /D 传入版本与发布目录。

#ifndef MyAppVersion
  #define MyAppVersion "0.2.0"
#endif

#ifndef StagingDir
  #define StagingDir "staging"
#endif

#ifndef OutputDir
  #define OutputDir "output"
#endif

#ifndef OutputBaseName
  #define OutputBaseName "FanTuner_Setup"
#endif

#define MyAppName "FanTuner"
#define MyAppExe "FanTuner.Presentation.exe"
#define MyAppPublisher "FanTuner"

[Setup]
AppId={{8F3C2A91-4D5E-4B7C-9A12-6E8F0D2C1B45}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
AllowNoIcons=yes
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\assets\FanTuner.ico
UninstallDisplayIcon={app}\{#MyAppExe}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
ShowLanguageDialog=no
InfoBeforeFile=INSTALL_README.txt

[Languages]
Name: "chinesesimp"; MessagesFile: "languages\ChineseSimplified.isl"

[Messages]
chinesesimp.WelcomeLabel2=这将在您的计算机上安装 [name/ver]。%n%n建议在安装前关闭 FanTuner 与其他风扇控制软件，避免 PWM 写入冲突。%n%n用户配置默认保存在 %AppData%\FanTuner，卸载时可选择是否删除。

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加图标:"; Flags: unchecked
Name: "startup"; Description: "开机时自动启动 FanTuner（计划任务，最高权限，启动后最小化到托盘）"; GroupDescription: "其他选项:"; Flags: unchecked

[Files]
Source: "{#StagingDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\logs"

[Code]
procedure RegisterStartupTask(const ExePath: String);
var
  ResultCode: Integer;
begin
  Exec('schtasks.exe',
    '/Create /TN "FanTuner" /TR "' + ExePath + ' --minimized" /SC ONLOGON /RL HIGHEST /F',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure UnregisterStartupTask();
var
  ResultCode: Integer;
begin
  Exec('schtasks.exe', '/Delete /TN "FanTuner" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ExePath: String;
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('startup') then
    begin
      ExePath := ExpandConstant('{app}\{#MyAppExe}');
      RegisterStartupTask(ExePath);
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ConfigDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    ConfigDir := ExpandConstant('{userappdata}\FanTuner');
    if DirExists(ConfigDir) then
    begin
      if MsgBox('是否同时删除用户配置？' + #13#10 + #13#10 +
                '将删除 Profile、曲线与界面设置：' + #13#10 + ConfigDir + #13#10 + #13#10 +
                '选择「否」将保留配置，便于日后重装。',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(ConfigDir, True, True, True);
    end;
  end;

  if CurUninstallStep = usPostUninstall then
    UnregisterStartupTask();
end;

procedure DeinitializeSetup();
begin
end;
