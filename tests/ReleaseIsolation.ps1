#requires -Version 7.0
# 2026/12/28 10:46:51  Xy9peng  双渠道嵌入验证，桌面工作流和本机发行配置相互隔离。
# 2026/12/27 16:06:16  Xy9peng  在独立副本中交替构建两种候选程序，只使用虚构的发布配置。
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$root=Split-Path -Parent $PSScriptRoot
# 回滚测试的备份文件名带有完整摘要，避免嵌套测试目录耗尽 .NET Framework 的路径长度。
$base=Join-Path $root ('obj\iso-'+[guid]::NewGuid().ToString('N').Substring(0,12))
$work=Join-Path $base 'ClearBar'
$configDir=Join-Path $base 'ClearBar-config'
$saved=@{}
$marker='TestOnly_'+[guid]::NewGuid().ToString('N').Substring(0,8)
$urls=@{}
foreach($id in 'gitFeedback','gitCount','storeFeedback','localFeedback','localCount','localStore') {
    $urls[$id]='https://'+'script.google.com/macros/s/'+$marker+'_'+$id+'/exec'
}

foreach($id in 'gitCN','storeCN','localCN') {
    $urls[$id]='https://'+$id+'.example.invalid/v1/feedback'
}

function Test-ClearBarRelease([string]$Channel,[string[]]$Expected,[hashtable]$Config,[switch]$Reject) {
    [string[]]$flags=if($Channel -eq 'github') { '-CandidateOnly','-CompositeOnly' } else { '-Msix' }
    $other=if($Channel -eq 'github') { 'store' } else { 'github' }
    $exe=Join-Path $work "artifacts\$Channel\bin\ClearBar.exe"
    $sibling=Join-Path $work "artifacts\$other\bin\ClearBar.exe"
    $before=if(Test-Path -LiteralPath $sibling) { (Get-FileHash -LiteralPath $sibling).Hash }
    if($Config) {
        $Config | ConvertTo-Json -Compress | Set-Content -LiteralPath "$configDir\$Channel.release.json" -Encoding utf8
        $flags=@($flags)+'-UseLocalConfig'
    }
    $log=& "$PSHOME\pwsh.exe" -NoProfile -NonInteractive -WorkingDirectory $work -File "$work\build.ps1" @flags 2>&1 | Out-String
    $code=$LASTEXITCODE
    if($log.Contains($marker)) { throw "$Channel exposed a test credential in build output." }
    if(Get-ChildItem -LiteralPath $work -Filter '*.url' -Recurse -File -Force) { throw "$Channel left a plaintext URL file." }
    if(Get-ChildItem -LiteralPath $work -Filter 'Delivery.public' -Recurse -File -Force) { throw "$Channel left a delivery resource." }
    $after=if(Test-Path -LiteralPath $sibling) { (Get-FileHash -LiteralPath $sibling).Hash }
    if($before -ne $after) { throw "$Channel modified the $other executable." }
    if($Reject) {
        $reason=if($Config){'Invalid (github|store)\.release\.json|Feedback and count endpoints must differ|Invalid domestic feedback endpoint'}
                else{'Invalid desktop delivery variable'}
        if(!$code -or $log -notmatch $reason) {
            throw "$Channel did not reject the invalid settings as expected."
        }
        return
    }
    if($code -or !(Test-Path -LiteralPath $exe -PathType Leaf)) {
        $checks=([regex]::Matches($log,'(?m)^OK ')).Count
        throw "$Channel $flags failed ($code) after $checks checks in $work."
    }
    $bytes=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($exe))
    $tool=Join-Path (Split-Path -Parent $exe) '特殊情况日志上传反馈点这个.exe'
    if($Channel -eq 'github') {
        if(!(Test-Path -LiteralPath $tool) -or (Get-Item -LiteralPath $tool).VersionInfo.ProductVersion -cne
            (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion) {throw 'Missing or mismatched quick reporter.'}
        $toolBytes=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($tool))
        foreach($id in $urls.Keys) {
            $wanted=($id -in $Expected -and $id -match 'Feedback$|CN$')
            if($toolBytes.Contains($urls[$id]) -ne $wanted) {throw "Incorrect quick report endpoint ($id)."}
        }
    } elseif(Test-Path -LiteralPath $tool){throw 'Unexpected Store reporter.'}
    $d=$Config.delivery
    if(!$Config -and $env:CLEARBAR_DELIVERY_JSON -and $Channel -eq 'github'){
        $d=$env:CLEARBAR_DELIVERY_JSON|ConvertFrom-Json
    }
    if($d) {
        $pins=$d.modulus
        if($d.secondaryModulus){$pins+=','+$d.secondaryModulus}
        if(!$bytes.Contains(($d.origin,$pins,$d.feeds -join '|'))){throw 'Incorrect embedded delivery profile.'}
        $verify=& "$work\artifacts\$Channel\obj\Tests.exe" --delivery-embedded $fixture $exe 2>&1 | Out-String
        if($LASTEXITCODE -or $verify -notmatch 'OK embedded delivery profile'){throw "Invalid signed feed in $Channel."}
    }
    foreach($id in $urls.Keys) {
        if($bytes.Contains($urls[$id]) -ne ($id -in $Expected)) { throw "$Channel embedded the wrong endpoints ($id)." }
    }
}

try {
    foreach($name in 'CLEARBAR_FEEDBACK_URL','CLEARBAR_COUNT_URL','CLEARBAR_STORE_FEEDBACK_URL','CLEARBAR_CONFIG_DIR','CLEARBAR_DELIVERY_JSON','CLEARBAR_FEEDBACK_CN_URL','CLEARBAR_STORE_FEEDBACK_CN_URL') {
        $saved[$name]=[Environment]::GetEnvironmentVariable($name)
        Set-Item -LiteralPath "Env:$name" -Value $null
    }
    # 仅复制构建输入。排除本地配置、生成物和任何发布目录。
    $files=@('build.ps1','LICENSE','build\Icon.cs','build\installer.iss','build\native.ps1','build\package.ps1',
        'build\release-config.ps1','src\app.manifest','src\UI\Languages.txt','src\UI\Panel.xaml',
        'src\UI\Fonts\Medium.ttf','src\UI\Fonts\Bold.ttf','src\UI\Fonts\OFL.txt')
    $files+=Get-ChildItem -LiteralPath "$root\src","$root\tests" -File -Recurse |
        Where-Object { $_.Extension -in '.cs','.cpp','.def','.h' -and $_.Name -notlike '*.local.*' } |
        ForEach-Object { [IO.Path]::GetRelativePath($root,$_.FullName) }
    foreach($file in $files) {
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$work\$file"))
        Copy-Item -LiteralPath "$root\$file" -Destination "$work\$file"
    }

    Test-ClearBarRelease github @()
    Test-ClearBarRelease store @()
    $env:CLEARBAR_FEEDBACK_URL=$urls.gitFeedback
    $env:CLEARBAR_COUNT_URL=$urls.gitCount
    $env:CLEARBAR_FEEDBACK_CN_URL=$urls.gitCN
    Test-ClearBarRelease github gitFeedback,gitCount,gitCN
    Test-ClearBarRelease store @()
    $env:CLEARBAR_STORE_FEEDBACK_URL=$urls.storeFeedback
    $env:CLEARBAR_STORE_FEEDBACK_CN_URL=$urls.storeCN
    Test-ClearBarRelease store storeFeedback,storeCN

    # 本地配置应整体替代环境参数，不能混用两套来源。
    [void][IO.Directory]::CreateDirectory($configDir)
    Test-ClearBarRelease github -Config @{channel='github';feedbackUrl='';countUrl=''} -Reject
    $github=@{channel='github';feedbackUrl=$urls.localFeedback;countUrl=$urls.localCount}
    $store=@{channel='store';identity='Example.ClearBar';publisher='CN=00000000-0000-0000-0000-000000000001';
        publisherDisplayName='Example';feedbackUrl=$urls.localStore}
    Test-ClearBarRelease github -Config ($github+@{feedbackChinaUrl='http://relay.example.org/v1/feedback'}) -Reject
    Test-ClearBarRelease store -Config ($store+@{feedbackChinaUrl=($urls.localCN+'?key='+$marker)}) -Reject
    $github.feedbackChinaUrl=$urls.localCN
    Test-ClearBarRelease github localFeedback,localCount,localCN $github
    Test-ClearBarRelease store localStore $store
    Test-ClearBarRelease github -Config @{channel='store';feedbackUrl=$urls.localStore} -Reject
    Test-ClearBarRelease store -Config $github -Reject
    Test-ClearBarRelease github -Config ($github+@{extra=$marker}) -Reject
    Test-ClearBarRelease store -Config ($store+@{countUrl=$urls.localCount}) -Reject
    Test-ClearBarRelease github -Config @{channel='github';feedbackUrl=$urls.localCount;countUrl=$urls.localCount} -Reject
    Test-ClearBarRelease store -Config ($store+@{extra=$marker}) -Reject
    # 临时 RSA 公钥只存在于本轮虚构配置。两种程序分别限制可选分流项。
    $fixture=Join-Path $root (& "$root\build\delivery.ps1" -Kind Fixture)
    $modulus=[IO.File]::ReadAllText("$fixture\Delivery.public").Split('|')[1]
    $urls.gitOrigin='https://github-test-00000.cos.ap-shanghai.myqcloud.com'
    $urls.storeOrigin='https://store-test-00000.cos.ap-shanghai.myqcloud.com'
    $public=@{origin=$urls.gitOrigin;modulus=$modulus;feeds='rnp'}
    $notice=@{origin=$urls.storeOrigin;modulus=$modulus;feeds='n'}
    Test-ClearBarRelease github localFeedback,localCount,localCN,gitOrigin ($github+@{delivery=$public})
    Test-ClearBarRelease store localStore,storeOrigin ($store+@{delivery=$notice})
    Test-ClearBarRelease github gitFeedback,gitCount,gitCN
    # 主公钥放第二位，确保能用候选程序的真实内嵌资源回验，且商店版忽略桌面变量。
    $extra=& "$root\build\delivery.ps1" -Kind Fixture
    $second=[IO.File]::ReadAllText((Join-Path $root "$extra\Delivery.public")).Split('|')[1]
    $pair=@{origin=$urls.gitOrigin;modulus=$second;secondaryModulus=$modulus;feeds='rnp'}
    $env:CLEARBAR_DELIVERY_JSON=$pair|ConvertTo-Json -Compress
    Test-ClearBarRelease github gitFeedback,gitCount,gitCN,gitOrigin
    Test-ClearBarRelease store storeFeedback,storeCN
    Test-ClearBarRelease store localStore,storeOrigin ($store+@{delivery=($notice+@{secondaryModulus=$second})})
    $env:CLEARBAR_DELIVERY_JSON='{"unexpected":"'+$marker+'"}'
    Test-ClearBarRelease github -Reject
    Test-ClearBarRelease github localFeedback,localCount,localCN,gitOrigin ($github+@{delivery=$pair})
    $env:CLEARBAR_DELIVERY_JSON=$null
    foreach($invalid in $modulus,'', 'invalid'){
        Test-ClearBarRelease github -Config ($github+@{delivery=($public+@{secondaryModulus=$invalid})}) -Reject
    }
    $notice.feeds='rnp'
    Test-ClearBarRelease store -Config ($store+@{delivery=$notice}) -Reject
    Test-ClearBarRelease github -Config ($github+@{delivery=($public+@{secret=$marker})}) -Reject
    $public.origin+='?token='+$marker
    Test-ClearBarRelease github -Config ($github+@{delivery=$public}) -Reject
    Write-Output "Release isolation checks passed. Test outputs retained in $work"
} finally {
    foreach($name in $saved.Keys) { Set-Item -LiteralPath "Env:$name" -Value $saved[$name] }
}
