#requires -Version 7.0
# 2026/12/31 10:48:00  Xy9peng  真实安装器的同版本覆盖、文件占用与成对恢复，只在新建的测试目录内运行。
param([string]$Compiler='ISCC.exe')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$bin=Join-Path $root 'artifacts\github\bin'
$reporter='特殊情况日志上传反馈点这个.exe'
$id=[guid]::NewGuid().ToString('N')
$work=Join-Path $root "obj\it-$($id.Substring(0,10))"
[void][IO.Directory]::CreateDirectory($work)
$setup=Join-Path $work 'TestSetup.exe'
$targets=@('ClearBar.exe',$reporter)
$expected=@{}
foreach($name in $targets){$expected[$name]=(Get-FileHash -LiteralPath (Join-Path $bin $name)).Hash}

# 只改测试副本的安装身份和系统集成入口。拒绝注册、创建快捷方式、启动应用或访问正在使用的安装目录。
$iss=Get-Content -LiteralPath "$root\build\installer.iss" -Raw
$iss=$iss.Replace('..\artifacts\','..\..\artifacts\').Replace('..\LICENSE','..\..\LICENSE')
$iss=$iss.Replace('BD54A542-56A1-4A5E-AFA1-C192FF39A684',$id).Replace('Local\ClearBar.Show.15C09FD6',"Local\ClearBar.Test.$id")
$iss=$iss.Replace('BD54A542',$id)
$iss=$iss -replace '(?m)^DefaultDirName=.*$',"DefaultDirName=$work\blocked"
$iss=$iss -replace '(?m)^(Uninstallable|CreateUninstallRegKey)=.*$','$1=no'
$iss=$iss -replace '(?s)\[Icons\].*?(?=\[UninstallDelete\])',''
if($iss -match '\[(Icons|Run|UninstallRun)\]|15C09FD6|BD54A542-56A1-4A5E-AFA1-C192FF39A684|(?m)^(CreateUninstallRegKey|Uninstallable)=(?!no)'){throw 'Unsafe test script'}
$script=Join-Path $work 'test.iss'
[IO.File]::WriteAllText($script,$iss,[Text.UTF8Encoding]::new($true))
& $Compiler "/O$work" '/FTestSetup' $script *> "$work\compile.log"
if($LASTEXITCODE -ne 0){Get-Content "$work\compile.log" -Tail 10;throw 'Inno compile failed'}

# 锁定目标允许读取但禁止替换，短占用在安装器触及文件后释放，长占用保持到它安全退出。
function Test-ClearBarInstall([string]$Case,[string]$Lock='', [switch]$Transient,[switch]$Identical,[switch]$Fresh,[switch]$Portable,[switch]$Exclusive,[switch]$Unknown,[switch]$NoReporter,[switch]$Fixture) {
    $dest=Join-Path $work $Case
    [void][IO.Directory]::CreateDirectory($dest)
    $log=Join-Path $work "$Case.log"
    $before=@{}
    if(!$Fresh){
        foreach($file in $targets){
            if($NoReporter -and $file -eq $reporter){continue}
            $path=Join-Path $dest $file
            [IO.File]::Copy((Join-Path $bin $file),$path)
            if(!$Identical){
                # 已编译的同版号样本，仅给副本尾部加测试标记。测试从不执行这些文件。
                if($Unknown -and $file -eq $reporter){[IO.File]::WriteAllText($path,'user file')}
                $stream=[IO.File]::Open($path,'Append','Write','None')
                try{$stream.WriteByte(17)}finally{$stream.Dispose()}
            }
            $before[$file]=(Get-FileHash -LiteralPath $path).Hash
        }
    }
    [IO.File]::WriteAllText((Join-Path $dest 'user.txt'),'keep')
    $mode=if($Portable){'portable'}else{'installed'}
    $argsList='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /ClearBarMode='+$mode+' /DIR="'+$dest+'" /LOG="'+$log+'"'
    if($Lock -eq 'LICENSE'){[IO.File]::WriteAllText((Join-Path $dest $Lock),'license fixture')}
    if($Fixture){$argsList+=" /Fixture=$Case"}
    $held=$null
    try{
        $share=if($Exclusive){'None'}else{'Read'}
        if($Lock){$held=[IO.File]::Open((Join-Path $dest $Lock),'Open','Read',$share)}
        $proc=Start-Process -FilePath $setup -ArgumentList $argsList -WindowStyle Hidden -PassThru
        if($Transient){
            for($i=0;$i -lt 400 -and !$proc.HasExited;$i++){
                if((Test-Path $log) -and (Select-String -LiteralPath $log -Pattern 'CBI1 .* (?:retry|readRetry) |appears to be in use' -Quiet)){break}
                Start-Sleep -Milliseconds 40
            }
            $held.Dispose()
        }
        if(!$proc.WaitForExit(90000)){throw "Timeout $Case"}
    }finally{if($held){$held.Dispose()}}
    $succeed=!$Fixture -and (!$Lock -or $Transient -or $Identical) -and !$Unknown
    if(($proc.ExitCode -eq 0) -ne $succeed){throw "Unexpected exit $($proc.ExitCode) in $Case. See $log"}
    foreach($file in $targets){
        $path=Join-Path $dest $file
        $hash=if(!$succeed -or ($Portable -and $file -eq $reporter)){$before[$file]}else{$expected[$file]}
        if($Case -eq 'pending' -and $file -eq $reporter){$hash=$expected[$file]}
        if(!$hash){if(Test-Path -LiteralPath $path){throw "Unexpected $file in $Case"};continue}
        if(!(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path).Hash -cne $hash){throw "Missing or changed $file in $Case. See $log"}
    }
    if([IO.File]::ReadAllText((Join-Path $dest 'user.txt')) -cne 'keep'){throw 'User file changed'}
    if($Case -eq 'pending'){
        $saved=@(Get-ChildItem -LiteralPath $dest -Force -Filter '.ClearBar.install-*')
        if($saved.Count -ne 1 -or (Get-FileHash -LiteralPath (Join-Path $saved[0].FullName ($reporter+'.bak'))).Hash -ne $before[$reporter]){throw 'Did not retain backup'}
    }elseif(Get-ChildItem -LiteralPath $dest -Force -Filter '.ClearBar.install-*'){throw "Staging left in $Case"}
    if($Case -eq 'identical' -and @(Select-String -LiteralPath $log -Pattern 'CBI1 .* stage identical ').Count -ne 2){throw 'Unchanged pair was rewritten'}
    if($Case -eq 'late-failure' -and !(Select-String -LiteralPath $log -Pattern 'Rolling back changes' -Quiet)){throw 'Late failure was not reached'}
    if($Transient -and !(Select-String -LiteralPath $log -Pattern 'CBI1 .* (?:retry|readRetry) ' -Quiet)){throw 'Transient lock not exercised'}
    $rows=@(Get-Content $log | Where-Object {$_ -match 'CBI1 '} | ForEach-Object {$_ -replace '^.*?CBI1 ','CBI1 '})
    if(!$rows.Count -or ($rows -cnotmatch '^CBI1 (?:pair|main|reporter) [A-Za-z]+ [A-Za-z]+ n=\d+ ms=\d+ win=-?\d+$')){throw "Invalid/private event in $Case"}
    $end=if($succeed){'ok'}else{'failed'}
    if(@($rows -match ' pair setup ').Count -ne 1 -or !($rows -match " pair setup $end ")){throw "Wrong setup result in $Case"}
    if($succeed -and !($rows -match ' pair files committed ')){throw "No commit in $Case"}
    if(!$succeed -and $Case -ne 'pending' -and !($rows -match ' pair files rolledBack ')){throw "No rollback in $Case"}
    if($Case -eq 'locked-main' -and (!($rows -match ' main access budget .*win=(32|33)$') -or ($rows -match ' replaceCall '))){throw 'Missing error/restore'}
    if($Case -eq 'short-lock' -and !($rows -match ' main access ok n=([2-9]|\d\d+) ')){throw 'Missing retry success'}
    if($Case -eq 'same-version'){foreach($stage in 'extract','stageHash','source','replaceTarget','replaceCall','installed'){
        if(!($rows -match " main $stage ok ")){throw "Missing $stage"}
    }}
    if($Fixture){
        if($proc.ExitCode -ne 7){throw 'Unexpected fixture exit'}
        switch($Case){
            'slow-target' {if(!($rows -match ' main replaceTarget ok n=1 ms=[3-9]\d{3,} ') -or !($rows -match ' main replaceCall failed n=1 ms=\d{1,3} win=32')){throw 'target timing'}}
            'slow-call' {if(!($rows -match ' main replaceCall failed n=1 ms=[3-9]\d{3,} win=32')){throw 'call timing'}}
            'policy' {if(!($rows -match ' main replace notRetryable n=1 .*win=1260')){throw 'policy result'}}
            'access-denied' {if(!($rows -match ' main replace notRetryable n=1 .*win=5') -or !($rows -match ' reporter rollback ok ')){throw 'denial result'}}
            'source-mismatch' {if(!($rows -match ' main source mismatch ') -or ($rows -match ' main replaceCall ')){throw 'source mismatch'}}
            'extract-exception' {if(!($rows -match ' main extract failed ') -or ($rows -match 'PRIVATE_PATH_BAIT')){throw 'extract failure'}}
            'pending' {if(!($rows -match ' reporter rollback pending ') -or !($rows -match ' pair files pending ')){throw 'lost recovery status'}}
        }
        if($Case -like 'slow-*' -and !($rows -match ' main replace budget n=1 .*win=32')){throw 'missing budget'}
    }
    "OK $Case exit=$($proc.ExitCode)"
}

Test-ClearBarInstall 'locked-main' 'ClearBar.exe'
Test-ClearBarInstall 'legacy-no-tool' 'ClearBar.exe' -NoReporter
Test-ClearBarInstall 'locked-reporter' $reporter
Test-ClearBarInstall 'short-lock' 'ClearBar.exe' -Transient
Test-ClearBarInstall 'identical' 'ClearBar.exe' -Identical
Test-ClearBarInstall 'exclusive-read' $reporter -Transient -Exclusive
Test-ClearBarInstall 'late-failure' 'LICENSE'
Test-ClearBarInstall 'unknown-file' -Unknown
Test-ClearBarInstall 'same-version'
Test-ClearBarInstall 'fresh' -Fresh
Test-ClearBarInstall 'portable' -Portable
Test-ClearBarInstall 'portable-fresh' -Portable -Fresh

# 故障仅由测试目录中的独立脚本模拟。发行脚本没有测试参数、延迟或强制错误入口。
$sample=$iss
$sample=$sample.Replace('    Result := (Digest <> ',@'
    if (Role = 'main') and (Phase = 'replaceTarget') and (ExpandConstant('{param:Fixture|}') = 'slow-target') then Sleep(3150);
    if (Role = 'main') and (Phase = 'source') and (ExpandConstant('{param:Fixture|}') = 'source-mismatch') then Digest := 'bad';
    Result := (Digest <>
'@ + ' ')
$sample=$sample.Replace('            ExtractTemporaryFile(Name);',@'
            if (Role = 'main') and (ExpandConstant('{param:Fixture|}') = 'extract-exception') then RaiseException('PRIVATE_PATH_BAIT');
            ExtractTemporaryFile(Name);
'@)
$sample=$sample -replace '(?s)Result := MoveLocal\(Source, Dest, Flags\);\s*if Result then Code := 0 else Code := DLLGetLastError;',@'
if (Role = 'main') or (Action = 'restore') and (ExpandConstant('{param:Fixture|}') = 'pending') then
            begin
                if ExpandConstant('{param:Fixture|}') = 'slow-call' then Sleep(3150);
                Result := False;
                Code := 5;
                if ExpandConstant('{param:Fixture|}') = 'policy' then Code := 1260;
                if (ExpandConstant('{param:Fixture|}') = 'slow-target') or
                    (ExpandConstant('{param:Fixture|}') = 'slow-call') then Code := 32;
            end else begin
                Result := MoveLocal(Source, Dest, Flags);
                if Result then Code := 0 else Code := DLLGetLastError;
            end;
'@
if(!$sample.Contains('PRIVATE_PATH_BAIT') -or !$sample.Contains("= 'slow-target') then Sleep") -or !$sample.Contains('Code := 1260')){throw 'Missing fixture anchor'}
[IO.File]::WriteAllText("$work\sample.iss",$sample,[Text.UTF8Encoding]::new($true))
& $Compiler "/O$work" '/FSample' "$work\sample.iss" *> "$work\sample-compile.log"
if($LASTEXITCODE){Get-Content "$work\sample-compile.log" -Tail 5;throw 'Fixture build failed'}
$setup="$work\Sample.exe"
foreach($case in 'slow-target','slow-call','access-denied','policy','source-mismatch','extract-exception','pending'){
    Test-ClearBarInstall $case -Fixture
}
