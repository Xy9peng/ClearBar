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

[Languages]
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
Source: "{#Program}"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\澄栏 ClearBar"; Filename: "{app}\ClearBar.exe"

[Run]
Filename: "{app}\ClearBar.exe"; Description: "启动澄栏 ClearBar"; Flags: nowait postinstall skipifsilent

[Code]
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
        SuppressibleMsgBox('请先在系统托盘中选择「退出澄栏」，还原任务栏后再试。', mbInformation, MB_OK, IDOK);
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
