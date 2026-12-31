#requires -Version 7.0
# .23 到 .24 的独立回放，仅复制产品文件，禁止启动应用。用 InstallerHandoff.ps1 的隔离宿主。
param([Parameter(Mandatory)][string]$OldBin,[Parameter(Mandatory)][string]$TestRoot,
      [Parameter(Mandatory)][string]$FixtureDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$bin=Join-Path $root 'artifacts\github\bin'
$old=@{'ClearBar.exe'='FF07583822401343ED608396F14A3C0CEA691016BAA841C990C469B63B4E0DC7'
       '特殊情况日志上传反馈点这个.exe'='9FFF1D6AAF82BF2B9BEAC94735E0810036D7A5487D72ABEA22BDF6DC20BF4DBE'}
$new=@{}
foreach($name in $old.Keys){
    if((Get-FileHash -LiteralPath (Join-Path $OldBin $name)).Hash -ne $old[$name]){throw 'Expected the original .23 pair'}
    $new[$name]=(Get-FileHash -LiteralPath (Join-Path $bin $name)).Hash
}
$work=(New-Item -ItemType Directory -Path (Join-Path $TestRoot ('cb-cross-'+[guid]::NewGuid().ToString('N')))).FullName
if($work.Contains('"') -or $work.Contains('{') -or $work.StartsWith('\\')){throw 'Need local test directory'}
"test="+(Split-Path -Leaf $work)
# 固定提交的事务、校验和恢复代码。模拟注册、应用重启和日志出口。
$u=git -c "safe.directory=$($root.Replace('\','/'))" -C $root show 'cfce3fd314a52891f4096ab74569f1d645c04fad:src/Updates/Upgrade.cs'
if($LASTEXITCODE -or ($u[481..487] -join '') -notmatch 'string rollback' -or $u[553] -notmatch 'Process.Start'){throw 'Version anchor'}
$src=($u[5..25] -join [Environment]::NewLine) + @'

    static class TaskbarGuard { internal static void Log(string stage,Exception e){Console.WriteLine(stage+" "+e.GetType().Name);} }
    sealed class Upgrade {
        static string DirectoryName, Program, setup, folder;
        static bool Installed=true,wasInstalled=true,portable=false,reject;
        const string version="1.0.20261231.24";
        FileStream verified;
        static int Main(string[] args) {
            folder=AppDomain.CurrentDomain.BaseDirectory;
            DirectoryName=Path.Combine(folder,"target");
            Program=Path.Combine(DirectoryName,"ClearBar.exe");
            setup=Path.Combine(folder,"Host.exe");
            reject=args[0]=="reject";
            var item=new ReleaseFile{Size=long.Parse(args[1]),Digest="sha256:"+args[2]};
            using(var handle=Verify(setup,item,version)){
                var app=new Upgrade{verified=handle};
                return app.Apply()?0:1;
            }
        }
'@
$src+=[Environment]::NewLine+($u[39..40]+$u[181..211]+$u[388..552] -join [Environment]::NewLine)
$src+=[Environment]::NewLine+'                return changed!=reject;'+[Environment]::NewLine+($u[558..565] -join [Environment]::NewLine)+[Environment]::NewLine+'    } }'
$src=$src.Replace('Forms.Application.ProductVersion','"1.0.20261231.23"').Replace('/SILENT ','/VERYSILENT /LOG=probe.log ')
$src=$src.Replace('typeof(Upgrade).Assembly.GetManifestResourceStream','System.Reflection.Assembly.Load(File.ReadAllBytes(Program)).GetManifestResourceStream')
$src=$src.Replace('changed=Product(check,version);','changed=Product(check,version) && !reject;')
if($src -match 'Process.Start\(new ProcessStartInfo\(Program' -or $src -notmatch 'changed=Product\(check,version\) && !reject'){throw 'Unsafe relaunch'}
[IO.File]::WriteAllText("$work\Outer.cs",$src)
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll "/out:$work\Outer.exe" "$work\Outer.cs"
if($LASTEXITCODE){throw 'host compiler'}
foreach($case in 'direct','absent','rollback','outer','reject'){
    $base=Join-Path $work $case
    $dest=(New-Item -ItemType Directory -Path "$base\target").FullName
    $outer=$case -in 'outer','reject'
    $failed=$case -in 'rollback','reject'
    $flavor=if($case -eq 'rollback'){'sample'}else{'test'}
    $iss=Get-Content "$FixtureDirectory\$flavor.iss" -Raw
    if($iss -match '\[(Icons|Run|UninstallRun)\]|15C09FD6|BD54A542|(?m)^(CreateUninstallRegKey|Uninstallable)=(?!no)' -or $iss -notmatch 'CBI1' -or $iss -notmatch 'CreateUninstallRegKey=no'){throw 'Non-isolated script'}
    $image=if($flavor -eq 'test'){'TestSetup.exe'}else{'Sample.exe'}
    $hostFile="$base\Host.exe"
    [IO.File]::Copy("$FixtureDirectory\$image",$hostFile)
    if($case -ne 'absent'){foreach($name in $old.Keys){[IO.File]::Copy((Join-Path $OldBin $name),(Join-Path $dest $name))}}
    $log="$base\probe.log"
    if($outer){
        [IO.File]::Copy("$work\Outer.exe","$base\Outer.exe")
        & "$base\Outer.exe" $case (Get-Item $hostFile).Length (Get-FileHash $hostFile).Hash
        if($LASTEXITCODE){throw "Outer transaction failed $case"}
    }else{
        $opts='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /ClearBarMode=installed /DIR="'+$dest+'" /LOG="'+$log+'" /Fixture=access-denied'
        $child=Start-Process -FilePath $hostFile -ArgumentList $opts -WorkingDirectory $base -WindowStyle Hidden -PassThru
        if(!$child.WaitForExit(60000) -or $child.ExitCode -ne $(if($failed){7}else{0})){throw "fixture failed $case"}
    }
    foreach($name in $old.Keys){
        $expect=if($failed){$old[$name]}else{$new[$name]}
        if((Get-FileHash -LiteralPath (Join-Path $dest $name)).Hash -ne $expect){throw "pair mismatch $case"}
    }
    $lines=Get-Content -LiteralPath $log
    $mode=if($case -in 'direct','rollback'){'existing'}else{'absent'}
    if(!($lines -match "CBI1 main replaceMode $mode ")){throw 'wrong mode'}
    if($case -eq 'rollback' -and !($lines -match 'CBI1 reporter rollback ok ')){throw 'no rollback'}
    $lines|Where-Object {$_ -match 'CBI1 main (access |replaceCall (ok|failed))'}|ForEach-Object {$_ -replace '^.*CBI1 ','  '}
    "OK $case main=$mode verified=both"
}
