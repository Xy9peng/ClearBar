; 2026/12/24 11:58:33  Xy9peng  便携更新不创建卸载项和快捷方式，不改动所在目录的许可证文件。
; 2026/12/23 18:18:21  Xy9peng  安装向导复用编译器提供的本地语言，程序内可独立切换十二种界面。
; 2026/12/23 15:00:08  Xy9peng  澄栏首发安装包，仅安装到当前用户，沿用主程序版本和图标。
#define Program "bin\ClearBar.exe"
#define ReleaseVersion GetStringFileInfo(Program, "ProductVersion")
#define BuildVersion GetVersionNumbersString(Program)

[Setup]
AppId={{BD54A542-56A1-4A5E-AFA1-C192FF39A684}
AppName=澄栏 ClearBar
AppVersion={#ReleaseVersion}
AppPublisher=Xy9peng
AppPublisherURL=https://github.com/Xy9peng/ClearBar
AppSupportURL=https://github.com/Xy9peng/ClearBar/issues
AppUpdatesURL=https://github.com/Xy9peng/ClearBar/releases
DefaultDirName={localappdata}\Programs\ClearBar
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.22000
DisableProgramGroupPage=yes
WizardStyle=modern dynamic
SetupIconFile=ClearBar.ico
UninstallDisplayIcon={app}\ClearBar.exe
UninstallDisplayName=澄栏 ClearBar {#ReleaseVersion}
VersionInfoVersion={#BuildVersion}
VersionInfoTextVersion={#ReleaseVersion}
VersionInfoProductTextVersion={#ReleaseVersion}
VersionInfoDescription=澄栏 ClearBar 安装程序
OutputDir=bin
OutputBaseFilename=ClearBar-{#ReleaseVersion}-win-x64-Setup
CloseApplications=no
RestartApplications=no
Uninstallable=not PortableUpdate
CreateUninstallRegKey=not PortableUpdate

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "zht"; MessagesFile: "compiler:Languages\ChineseTraditional.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"

[CustomMessages]
en.StopClearBar=Please exit ClearBar from the system tray and try again.
zhcn.StopClearBar=请先在系统托盘中选择「退出澄栏」，还原任务栏后再试。
zht.StopClearBar=請先從系統匣結束澄欄，還原工作列後再試。
ja.StopClearBar=システムトレイから ClearBar を終了し、もう一度お試しください。
ko.StopClearBar=시스템 트레이에서 ClearBar를 종료한 후 다시 시도하세요.
ru.StopClearBar=Закройте ClearBar в области уведомлений и повторите попытку.
de.StopClearBar=Beenden Sie ClearBar im Infobereich und versuchen Sie es erneut.
pl.StopClearBar=Zamknij ClearBar w zasobniku systemowym i spróbuj ponownie.

[Files]
Source: "{#Program}"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion; Check: not KeepFolderLicense
Source: "LICENSE"; DestDir: "{app}"; DestName: "ClearBar.LICENSE.txt"; Flags: ignoreversion; Check: KeepFolderLicense

[Icons]
Name: "{userprograms}\澄栏 ClearBar"; Filename: "{app}\ClearBar.exe"; Check: not PortableUpdate

[Run]
Filename: "{app}\ClearBar.exe"; Description: "{cm:LaunchProgram,ClearBar}"; Flags: nowait postinstall skipifsilent

[Code]
// 只供原位便携更新使用，返回是否免注册安装。无参数及副作用。
function PortableUpdate: Boolean;
begin
    Result := ExpandConstant('{param:ClearBarMode|}') = 'portable';
end;

// 便携程序可能与其他内容共用目录。使用专属许可文件名，转安装版后继续沿用。无参数及副作用。
function KeepFolderLicense: Boolean;
begin
    Result := PortableUpdate or (ExpandConstant('{param:ClearBarMode|}') = 'convert') or
        FileExists(ExpandConstant('{app}\ClearBar.LICENSE.txt'));
end;

// 只读打开主程序的单实例事件。Access 是访问权限，Inherit 为继承标志，Name 为事件名。返回需关闭的句柄，失败为零。
function OpenEvent(Access: Cardinal; Inherit: Boolean; Name: String): THandle;
    external 'OpenEventW@kernel32.dll stdcall';

// 释放 Handle 对应的事件句柄，成功时返回真。
function CloseHandle(Handle: THandle): Boolean;
    external 'CloseHandle@kernel32.dll stdcall';

// 检查主程序是否已退出。无参数，运行时给出提示并返回假，不发送唤醒事件或强制结束进程。
function ClearBarStopped: Boolean;
var
    Handle: THandle;
begin
    Handle := OpenEvent($00100000, False, 'Local\ClearBar.Show.15C09FD6');
    Result := Handle = 0;
    if not Result then
    begin
        CloseHandle(Handle);
        SuppressibleMsgBox(CustomMessage('StopClearBar'), mbInformation, MB_OK, IDOK);
    end;
end;

// 安装入口，无参数。仅在主程序退出后允许写入文件。
function InitializeSetup: Boolean;
begin
    Result := ClearBarStopped;
end;

// 卸载入口，无参数。仅在主程序退出后允许移除文件，保留用户偏好。
function InitializeUninstall: Boolean;
begin
    Result := ClearBarStopped;
end;
