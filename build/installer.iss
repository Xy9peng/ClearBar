; 2026/12/25 10:21:02  Xy9peng  卸载前说明影响并再次确认。只在实际卸载期间授权清理偏好，安装目录为空时才移除。
; 2026/12/25 09:43:43  Xy9peng  按安装脚本所在目录定位候选文件、图标和发行许可。
; 2026/12/24 14:26:06  Xy9peng  安装版补桌面入口，首次交互安装提供可取消的普通及快速启动。
; 2026/12/24 11:58:33  Xy9peng  便携更新不创建卸载项和快捷方式，不改动所在目录的许可证文件。
; 2026/12/23 18:18:21  Xy9peng  安装向导复用编译器提供的本地语言，程序内可独立切换十二种界面。
; 2026/12/23 15:00:08  Xy9peng  澄栏首发安装包，仅安装到当前用户，沿用主程序版本和图标。
#define Program AddBackslash(SourcePath) + "..\artifacts\github\bin\ClearBar.exe"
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
SetupIconFile=..\artifacts\github\obj\ClearBar.ico
UninstallDisplayIcon={app}\ClearBar.exe
UninstallDisplayName=澄栏 ClearBar {#ReleaseVersion}
VersionInfoVersion={#BuildVersion}
VersionInfoTextVersion={#ReleaseVersion}
VersionInfoProductTextVersion={#ReleaseVersion}
VersionInfoDescription=澄栏 ClearBar 安装程序
OutputDir=..\artifacts\github\bin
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

en.StartLogin=Start ClearBar when I sign in
en.TryQuick=Try fast start once (uses a logon task)
zhcn.StartLogin=登录 Windows 时自动启动澄栏
zhcn.TryQuick=尝试一次快速启动（使用登录计划任务）
zht.StartLogin=登入 Windows 時自動啟動澄欄
zht.TryQuick=嘗試一次快速啟動（使用登入排程工作）
ja.StartLogin=サインイン時に ClearBar を起動する
ja.TryQuick=高速起動を一度試す（ログオンタスク）
ko.StartLogin=로그인 시 ClearBar 시작
ko.TryQuick=빠른 시작 한 번 시도 (로그온 작업 사용)
ru.StartLogin=Запускать ClearBar при входе
ru.TryQuick=Попробовать быстрый запуск один раз (задача входа)
de.StartLogin=ClearBar bei der Anmeldung starten
de.TryQuick=Schnellstart einmal versuchen (Anmeldeaufgabe)
pl.StartLogin=Uruchamiaj ClearBar po zalogowaniu
pl.TryQuick=Wypróbuj szybki start (zadanie logowania)

en.Scope=Remove ClearBar, login entries, settings, logs and caches for this Windows user? Original media and unrelated files will be kept. This cannot be undone.
zhcn.Scope=将移除澄栏、快捷方式、登录启动项及卸载登记，并清空当前用户的澄栏设置、日志和缓存。保留个人素材和无关文件。此操作不可撤销，是否继续？
zht.Scope=將移除澄欄、捷徑、登入啟動項目及解除安裝登錄，清空本機設定、記錄和快取。保留個人素材與其他檔案。無法復原，是否繼續？
ja.Scope=ClearBar、ログイン項目、設定、ログ、キャッシュを削除します。元の画像や動画は残ります。元に戻せません。続行しますか？
ko.Scope=ClearBar, 시작 항목, 설정, 로그와 캐시를 삭제합니다. 원본 미디어는 유지됩니다. 되돌릴 수 없습니다. 계속할까요?
ru.Scope=Удалить ClearBar, автозапуск, настройки, журналы и кеш? Личные медиафайлы сохранятся. Действие необратимо.
de.Scope=ClearBar, Autostart, Einstellungen, Protokolle und Cache entfernen? Eigene Medien bleiben erhalten. Dies kann nicht rückgängig gemacht werden.
pl.Scope=Usunąć ClearBar, autostart, ustawienia, dzienniki i pamięć podręczną? Pliki multimedialne pozostaną. Tej operacji nie można cofnąć.

[Tasks]
; 取消快速启动时普通自启仍可独立保留。
Name: "login"; Description: "{cm:StartLogin}"; Flags: checkablealone; Check: FreshInstall
Name: "login\quick"; Description: "{cm:TryQuick}"; Check: FreshInstall

[Files]
; 交互安装失败时从本次安装包解出报告入口，不运行目标目录中的残留文件。
Source: "{#Program}"; DestName: "ClearBar.Failure.exe"; Flags: dontcopy
Source: "{#Program}"; DestDir: "{app}"; Flags: ignoreversion; AfterInstall: ProgramCopied
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion; Check: not KeepFolderLicense
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "ClearBar.LICENSE.txt"; Flags: ignoreversion; Check: KeepFolderLicense

[Icons]
Name: "{userprograms}\澄栏 ClearBar"; Filename: "{app}\ClearBar.exe"; Check: not PortableUpdate

Name: "{userdesktop}\澄栏 ClearBar"; Filename: "{app}\ClearBar.exe"; Check: NeedsDesktop

[Run]
Filename: "{app}\ClearBar.exe"; Parameters: "--setup-quick"; Tasks: login\quick; Check: FreshInstall; Flags: runhidden waituntilterminated skipifsilent
Filename: "{app}\ClearBar.exe"; Parameters: "--setup-normal"; Tasks: login and not login\quick; Check: FreshInstall; Flags: runhidden waituntilterminated skipifsilent
Filename: "{app}\ClearBar.exe"; Description: "{cm:LaunchProgram,ClearBar}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\ClearBar.exe"; Parameters: "--remove-login"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "ClearBarLogin"

[UninstallDelete]
Type: dirifempty; Name: "{app}"

[Code]
var
    NewProfile: Boolean;
    RemovalEvent: THandle;
    InstallStarted, ProgramWritten, InstallDone, CancelledByUser: Boolean;

procedure ProgramCopied;
begin
    ProgramWritten := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
    if CurStep = ssInstall then InstallStarted := True;
    if CurStep = ssDone then InstallDone := True;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
    if InstallStarted and Cancel and not WizardSilent then
    begin
        if Confirm then
        begin
            Confirm := False;
            Cancel := MsgBox(SetupMessage(msgExitSetupMessage), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
        end;
        CancelledByUser := Cancel;
    end;
end;

// 仅在实际进入安装步骤且未正常完成时尝试。绝不上传原始安装日志或用户目录。
procedure DeinitializeSetup;
var
    Stage: String;
    Status: Integer;
begin
    if (not InstallStarted) or InstallDone or CancelledByUser or WizardSilent then Exit;
    if ProgramWritten then Stage := 'InstallFinish' else Stage := 'InstallFiles';
    try
        ExtractTemporaryFile('ClearBar.Failure.exe');
        if not Exec(ExpandConstant('{tmp}\ClearBar.Failure.exe'), '--failure-report ' + Stage + ' 00000000',
            ExpandConstant('{tmp}'), SW_SHOWNORMAL, ewWaitUntilTerminated, Status) then
            Log('ClearBar feedback unavailable');
    except
        Log('ClearBar feedback unavailable');
    end;
end;

// 只供原位便携更新使用，返回是否免注册安装。无参数及副作用。
function PortableUpdate: Boolean;
begin
    Result := ExpandConstant('{param:ClearBarMode|}') = 'portable';
end;

// 安装开始前固定新用户状态。升级、转换、静默和便携路径均保留原启动选择，无参数或副作用。
function FreshInstall: Boolean;
begin
    Result := NewProfile and not WizardSilent and (ExpandConstant('{param:ClearBarMode|}') = '');
end;

// 只比较 Folder 中快捷方式的目标路径。返回是否已有该程序入口，不修改已有同名或改名的快捷方式。
function HasShortcut(Folder: String): Boolean;
var
    Item: TFindRec;
    Shell, Link: Variant;
    LinkPath, Target: String;
begin
    Result := False;
    if FindFirst(AddBackslash(Folder) + '*.lnk', Item) then
    begin
        try
            Shell := CreateOleObject('WScript.Shell');
            repeat
                LinkPath := AddBackslash(Folder) + Item.Name;
                try
                    Link := Shell.CreateShortcut(LinkPath);
                    Target := Link.TargetPath;
                    if CompareText(Target, ExpandConstant('{app}\ClearBar.exe')) = 0 then
                    begin
                        Result := True;
                        Exit;
                    end;
                except
                    // 无法读取的其他快捷方式不参与判断，不记录其内容。
                end;
            until not FindNext(Item);
        finally
            FindClose(Item);
        end;
    end;
end;

// 安装版首次或更新时补齐缺失入口。便携版提前返回，不枚举桌面。
function NeedsDesktop: Boolean;
begin
    Result := False;
    if PortableUpdate or FileExists(ExpandConstant('{userdesktop}\澄栏 ClearBar.lnk')) then Exit;
    try
        Result := not HasShortcut(ExpandConstant('{userdesktop}')) and
            not HasShortcut(ExpandConstant('{commondesktop}'));
    except
        Result := False;
    end;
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
    NewProfile := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{BD54A542-56A1-4A5E-AFA1-C192FF39A684}_is1') and
        not FileExists(ExpandConstant('{localappdata}\ClearBar\appearance.txt'));
    Result := ClearBarStopped;
end;

// 创建手动复位事件。安全属性用空指针，Manual、Initial 指定复位与初始状态，Name 为会话名。返回待关闭句柄。
function CreateEvent(Attributes: THandle; Manual, Initial: Boolean; Name: String): THandle;
    external 'CreateEventW@kernel32.dll stdcall';

// 控制面板入口先说明清理范围，应用内入口已确认一次。第二次由 Inno 的卸载确认框处理。
function InitializeUninstall: Boolean;
begin
    Result := ClearBarStopped;
    if not Result then Exit;
    if UninstallSilent or (ExpandConstant('{param:FromClearBar|}') <> '1') then
    begin
        Result := MsgBox(CustomMessage('Scope'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
        if Result and UninstallSilent then
            Result := MsgBox(FmtMessage(SetupMessage(msgConfirmUninstall), ['ClearBar']), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
    end;
end;

// Step 进入实际卸载后才开启本会话清理信号，取消确认不会执行任何清理。
procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
    if Step = usUninstall then
        RemovalEvent := CreateEvent(0, True, True, 'Local\ClearBar.Uninstall.BD54A542');
end;

// 释放本次卸载信号，无参数和返回值。
procedure DeinitializeUninstall;
begin
    if RemovalEvent <> 0 then CloseHandle(RemovalEvent);
end;
