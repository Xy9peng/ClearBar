; 2026/12/31 10:50:00  Xy9peng  同卷准备和校验，原位覆盖失败时配对还原主程序与反馈工具。
; 2026/12/25 10:21:02  Xy9peng  卸载前说明影响并再次确认。只在实际卸载期间授权清理偏好，安装目录为空时才移除。
; 2026/12/25 09:43:43  Xy9peng  按安装脚本所在目录定位候选文件、图标和发行许可。
; 2026/12/24 14:26:06  Xy9peng  安装版补桌面入口，首次交互安装提供可取消的普通及快速启动。
; 2026/12/24 11:58:33  Xy9peng  便携更新不创建卸载项和快捷方式，不改动所在目录的许可证文件。
; 2026/12/23 18:18:21  Xy9peng  安装向导复用编译器提供的本地语言，程序内可独立切换十二种界面。
; 2026/12/23 15:00:08  Xy9peng  澄栏首发安装包，仅安装到当前用户，沿用主程序版本和图标。
#define Program AddBackslash(SourcePath) + "..\artifacts\github\bin\ClearBar.exe"
#define ReporterName "特殊情况日志上传反馈点这个.exe"
#define Reporter AddBackslash(SourcePath) + "..\artifacts\github\bin\" + ReporterName
#define MainHash GetSHA256OfFile(Program)
#define ReportHash GetSHA256OfFile(Reporter)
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
SetupMutex=Local\ClearBar.Setup.BD54A542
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

en.InstallBusy=ClearBar could not replace its files. Close ClearBar and its log uploader, check folder permissions, then retry.
zhcn.InstallBusy=无法替换澄栏文件。请关闭澄栏和日志上传工具，确认安装目录可写后重试。
zht.InstallBusy=無法替換澄欄檔案。請關閉澄欄和記錄上傳工具，確認安裝目錄可寫入後重試。
ja.InstallBusy=ファイルを更新できません。澄欄とログ送信ツールを閉じ、フォルダーの書き込み権限を確認して再試行してください。
ko.InstallBusy=파일을 교체할 수 없습니다. ClearBar와 로그 업로드 도구를 닫고 폴더 쓰기 권한을 확인한 후 다시 시도하세요.
ru.InstallBusy=Не удалось заменить файлы. Закройте ClearBar и отправку журналов, проверьте права записи и повторите попытку.
de.InstallBusy=Schließen Sie ClearBar und den Protokollversand, prüfen Sie die Schreibrechte und versuchen Sie es erneut.
pl.InstallBusy=Nie można zastąpić plików. Zamknij ClearBar i narzędzie przesyłania dzienników, sprawdź prawa zapisu i spróbuj ponownie.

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
; 由 PrepareToInstall 统一提交，避免 Inno 先删除同名旧文件。
Source: "{#Program}"; Flags: dontcopy noencryption
Source: "{#Reporter}"; Flags: dontcopy noencryption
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
Type: files; Name: "{app}\ClearBar.exe"
Type: files; Name: "{app}\{#ReporterName}"
Type: dirifempty; Name: "{app}"

[Code]
type
    TInstallFile = record
        Dest, Staged, Backup, BeforeHash, AfterHash: String;
        Changed: Boolean;
    end;

var
    NewProfile: Boolean;
    RemovalEvent: THandle;
    InstallStarted, ProgramWritten, InstallDone, CancelledByUser: Boolean;
    Staging: String;
    MainFile, ReportFile: TInstallFile;

function PortableUpdate: Boolean; forward;
function ClearBarStopped: Boolean; forward;

function FileAttributes(Path: String): Cardinal;
    external 'GetFileAttributesW@kernel32.dll stdcall';
function MoveLocal(FromPath, ToPath: String; Flags: Cardinal): Boolean;
    external 'MoveFileExW@kernel32.dll stdcall';
function TickCount: Int64;
    external 'GetTickCount64@kernel32.dll stdcall';

// 若扫描或解压程序短暂独占文件，等待其可读。拒绝目录、重解析点和超出发行上限的文件。
function ReadDigest(Path: String; var Digest: String): Boolean;
var
    Info: TFindRec;
    Started: Int64;
    Delay: Integer;
begin
    Result := False;
    Delay := 100;
    Started := TickCount;
    repeat
        if not FindFirst(Path, Info) then Exit;
        try
            if ((Info.Attributes and $410) <> 0) or (Info.SizeHigh <> 0) or (Info.SizeLow > 33554432) then Exit;
        finally
            FindClose(Info);
        end;
        try
            Digest := GetSHA256OfFile(Path);
            Result := Length(Digest) = 64;
            Exit;
        except
            if TickCount - Started >= 3000 then Exit;
            Log('ClearBar retry reading ' + ExtractFileName(Path));
            Sleep(Delay);
            if Delay < 800 then Delay := Delay * 2;
        end;
    until False;
end;

function Matches(Path, Digest: String): Boolean;
var
    Actual: String;
begin
    Result := (Digest <> '') and ReadDigest(Path, Actual) and (CompareText(Actual, Digest) = 0);
end;

// 只在本目录内提交。已有目标一次替换，目标原先不存在时绝不覆盖新出现的文件。
function PublishFile(Source, Dest, Previous: String): Boolean;
var
    Started: Int64;
    Flags, Delay: Cardinal;
    Code: Integer;
begin
    Flags := 8;  // MOVEFILE_WRITE_THROUGH，不允许跨卷复制后删除
    if Previous <> '' then Flags := Flags or 1;
    Started := TickCount;
    Delay := 100;
    repeat
        if (Previous <> '') and not Matches(Dest, Previous) then
        begin
            Result := False;
            Exit;
        end;
        Result := MoveLocal(Source, Dest, Flags);
        if Result then Exit;
        Code := DLLGetLastError;
        Log(Format('ClearBar move %s error=%d', [ExtractFileName(Dest), Code]));
        if ((Code <> 5) and (Code <> 32) and (Code <> 33)) or
            (TickCount - Started >= 3000) then Exit;
        Log('ClearBar retry');
        Sleep(Delay);
        if Delay < 800 then Delay := Delay * 2;
    until False;
end;

// 备份和待安装文件都位于目标卷。两份新文件及原件副本全部通过校验后才提交。
function StageFile(var Item: TInstallFile; Name, Digest: String): Boolean;
var
    Source, Version: String;
begin
    Result := False;
    Item.Dest := ExpandConstant('{app}\') + Name;
    Item.Staged := Staging + '\' + Name + '.new';
    Item.Backup := Staging + '\' + Name + '.bak';
    Item.AfterHash := Digest;
    Item.BeforeHash := '';
    Item.Changed := False;
    if FileExists(Item.Dest) then
    begin
        if not ReadDigest(Item.Dest, Item.BeforeHash) then Exit;
        if not GetVersionNumbersString(Item.Dest, Version) then Exit;
        if CompareText(Item.BeforeHash, Digest) = 0 then
        begin
            Log('ClearBar identical ' + Name);
            Result := True;
            Exit;
        end;
        if not CopyFile(Item.Dest, Item.Backup, True) or not Matches(Item.Backup, Item.BeforeHash) then Exit;
    end;
    Source := ExpandConstant('{tmp}\') + Name;
    if not FileExists(Source) then ExtractTemporaryFile(Name);
    Result := CopyFile(Source, Item.Staged, True) and Matches(Item.Staged, Digest);
end;

// 对已登记的路径再核对一次。即使写后校验失败，也保留本次变更标志以便恢复。
function CommitFile(var Item: TInstallFile): Boolean;
begin
    Result := True;
    if Item.Dest = '' then Exit;
    Result := False;
    if CompareText(Item.BeforeHash, Item.AfterHash) <> 0 then
    begin
        if not Matches(Item.Staged, Item.AfterHash) then Exit;
        if not PublishFile(Item.Staged, Item.Dest, Item.BeforeHash) then Exit;
        Item.Changed := True;
    end;
    Result := Matches(Item.Dest, Item.AfterHash);
end;

// 失败时只撤销本事务写出的内容。回退也受阻时留下经过校验的备份，绝不强删。
procedure FinishFile(var Item: TInstallFile; Committed: Boolean);
var
    Safe: Boolean;
    Expected: String;
begin
    if Item.Dest = '' then Exit;
    Safe := Committed or not Item.Changed;
    if not Safe then
    begin
        if Item.BeforeHash = '' then
            Safe := Matches(Item.Dest, Item.AfterHash) and DeleteFile(Item.Dest)
        else if Matches(Item.Backup, Item.BeforeHash) then
        begin
            Expected := '';
            if FileExists(Item.Dest) then Expected := Item.AfterHash;
            Safe := PublishFile(Item.Backup, Item.Dest, Expected) and Matches(Item.Dest, Item.BeforeHash);
        end;
        if not Safe then Log('ClearBar recovery pending: ' + Item.Backup);
    end;
    if Safe and Matches(Item.Backup, Item.BeforeHash) then DeleteFile(Item.Backup);
    if Matches(Item.Staged, Item.AfterHash) then DeleteFile(Item.Staged);
    Item.Dest := '';
end;

procedure FinishFiles(Committed: Boolean);
begin
    if Staging = '' then Exit;
    FinishFile(MainFile, Committed);
    FinishFile(ReportFile, Committed);
    RemoveDir(Staging);
    Staging := '';
end;

// 在写入卸载登记或快捷方式之前处理两项程序。准备失败可直接重试，不启动其他程序。
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
    Folder, Work: String;
begin
    Result := CustomMessage('InstallBusy');
    if not ClearBarStopped then Exit;
    Folder := ExpandConstant('{app}');
    if not ForceDirectories(Folder) or ((FileAttributes(Folder) and $400) <> 0) then Exit;
    Work := Folder + '\.ClearBar.install-' + ExtractFileName(ExpandConstant('{tmp}'));
    if not CreateDir(Work) then Exit;
    Staging := Work;
    InstallStarted := True;
    try
        try
            if not StageFile(MainFile, 'ClearBar.exe', '{#MainHash}') then Exit;
            if not PortableUpdate then
                if not StageFile(ReportFile, '{#ReporterName}', '{#ReportHash}') then Exit;
            if not ClearBarStopped then Exit;
            if not CommitFile(ReportFile) or not CommitFile(MainFile) then Exit;
            ProgramWritten := True;
            Result := '';
        except
            Log('ClearBar preparation failed: ' + GetExceptionMessage);
        end;
    finally
        if Result <> '' then FinishFiles(False);
    end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
    if CurStep = ssPostInstall then FinishFiles(True);  // 已完成实际安装并写入卸载登记。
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
    FinishFiles(False);
    if (not InstallStarted) or InstallDone or CancelledByUser or WizardSilent then Exit;
    if ProgramWritten then Stage := 'InstallFinish' else Stage := 'InstallFiles';
    try
        if not FileExists(ExpandConstant('{tmp}\ClearBar.exe')) then ExtractTemporaryFile('ClearBar.exe');
        if not Matches(ExpandConstant('{tmp}\ClearBar.exe'), '{#MainHash}') then Exit;
        if not Exec(ExpandConstant('{tmp}\ClearBar.exe'), '--failure-report ' + Stage + ' 00000000',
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
