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
$iss=$iss -replace '(?m)^DefaultDirName=.*$',"DefaultDirName=$work\blocked"
$iss=$iss -replace '(?m)^(Uninstallable|CreateUninstallRegKey)=.*$','$1=no'
$iss=$iss -replace '(?s)\[Icons\].*?(?=\[UninstallDelete\])',''
if($iss -match '\[(Icons|Run|UninstallRun)\]|15C09FD6|BD54A542-56A1-4A5E-AFA1-C192FF39A684|(?m)^(CreateUninstallRegKey|Uninstallable)=(?!no)'){throw 'Unsafe test script'}
$script=Join-Path $work 'test.iss'
[IO.File]::WriteAllText($script,$iss,[Text.UTF8Encoding]::new($true))
& $Compiler "/O$work" '/FTestSetup' $script *> "$work\compile.log"
if($LASTEXITCODE -ne 0){Get-Content "$work\compile.log" -Tail 10;throw 'Inno compile failed'}

# 锁定目标允许读取但禁止替换，短占用在安装器触及文件后释放，长占用保持到它安全退出。
function Test-ClearBarInstall([string]$Case,[string]$Lock='', [switch]$Transient,[switch]$Identical,[switch]$Fresh,[switch]$Portable,[switch]$Exclusive,[switch]$Unknown,[switch]$NoReporter) {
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
    $held=$null
    try{
        $share=if($Exclusive){'None'}else{'Read'}
        if($Lock){$held=[IO.File]::Open((Join-Path $dest $Lock),'Open','Read',$share)}
        $proc=Start-Process -FilePath $setup -ArgumentList $argsList -WindowStyle Hidden -PassThru
        if($Transient){
            for($i=0;$i -lt 400 -and !$proc.HasExited;$i++){
                if((Test-Path $log) -and (Select-String -LiteralPath $log -Pattern 'ClearBar retry|appears to be in use' -Quiet)){break}
                Start-Sleep -Milliseconds 40
            }
            $held.Dispose()
        }
        if(!$proc.WaitForExit(90000)){throw "Timeout $Case"}
    }finally{if($held){$held.Dispose()}}
    $succeed=(!$Lock -or $Transient -or $Identical) -and !$Unknown
    if(($proc.ExitCode -eq 0) -ne $succeed){throw "Unexpected exit $($proc.ExitCode) in $Case. See $log"}
    foreach($file in $targets){
        $path=Join-Path $dest $file
        $hash=if(!$succeed -or ($Portable -and $file -eq $reporter)){$before[$file]}else{$expected[$file]}
        if(!$hash){if(Test-Path -LiteralPath $path){throw "Unexpected $file in $Case"};continue}
        if(!(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path).Hash -cne $hash){throw "Missing or changed $file in $Case. See $log"}
    }
    if([IO.File]::ReadAllText((Join-Path $dest 'user.txt')) -cne 'keep'){throw 'User file changed'}
    if(Get-ChildItem -LiteralPath $dest -Force -Filter '.ClearBar.install-*'){throw "Staging left in $Case"}
    if($Case -eq 'identical' -and @(Select-String -LiteralPath $log -Pattern 'ClearBar identical').Count -ne 2){throw 'Unchanged pair was rewritten'}
    if($Case -eq 'late-failure' -and !(Select-String -LiteralPath $log -Pattern 'Rolling back changes' -Quiet)){throw 'Late failure was not reached'}
    if($Transient -and !(Select-String -LiteralPath $log -Pattern 'ClearBar retry' -Quiet)){throw 'Transient lock not exercised'}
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
