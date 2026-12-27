#requires -Version 7.0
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
    $after=if(Test-Path -LiteralPath $sibling) { (Get-FileHash -LiteralPath $sibling).Hash }
    if($before -ne $after) { throw "$Channel modified the $other executable." }
    if($Reject) {
        if(!$code -or $log -notmatch 'Invalid (github|store)\.release\.json|Feedback and count endpoints must differ') {
            throw "$Channel did not reject the invalid settings as expected."
        }
        return
    }
    if($code -or !(Test-Path -LiteralPath $exe -PathType Leaf)) {
        $checks=([regex]::Matches($log,'(?m)^OK ')).Count
        throw "$Channel $flags failed ($code) after $checks checks in $work."
    }
    $bytes=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($exe))
    foreach($id in $urls.Keys) {
        if($bytes.Contains($urls[$id]) -ne ($id -in $Expected)) { throw "$Channel embedded the wrong endpoints ($id)." }
    }
}

try {
    foreach($name in 'CLEARBAR_FEEDBACK_URL','CLEARBAR_COUNT_URL','CLEARBAR_STORE_FEEDBACK_URL','CLEARBAR_CONFIG_DIR') {
        $saved[$name]=[Environment]::GetEnvironmentVariable($name)
        Set-Item -LiteralPath "Env:$name" -Value $null
    }
    # 仅复制构建输入。排除本地配置、生成物和任何发布目录。
    $files=@('build.ps1','LICENSE','build\Icon.cs','build\installer.iss','build\native.ps1','build\package.ps1',
        'build\release-config.ps1','src\app.manifest','src\UI\Languages.txt','src\UI\Panel.xaml')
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
    Test-ClearBarRelease github gitFeedback,gitCount
    Test-ClearBarRelease store @()
    $env:CLEARBAR_STORE_FEEDBACK_URL=$urls.storeFeedback
    Test-ClearBarRelease store storeFeedback

    # 本地配置应整体替代环境参数，不能混用两套来源。
    [void][IO.Directory]::CreateDirectory($configDir)
    Test-ClearBarRelease github -Config @{channel='github';feedbackUrl='';countUrl=''} -Reject
    $github=@{channel='github';feedbackUrl=$urls.localFeedback;countUrl=$urls.localCount}
    $store=@{channel='store';identity='Example.ClearBar';publisher='CN=00000000-0000-0000-0000-000000000001';
        publisherDisplayName='Example';feedbackUrl=$urls.localStore}
    Test-ClearBarRelease github localFeedback,localCount $github
    Test-ClearBarRelease store localStore $store
    Test-ClearBarRelease github -Config @{channel='store';feedbackUrl=$urls.localStore} -Reject
    Test-ClearBarRelease store -Config $github -Reject
    Test-ClearBarRelease github -Config ($github+@{extra=$marker}) -Reject
    Test-ClearBarRelease store -Config ($store+@{countUrl=$urls.localCount}) -Reject
    Test-ClearBarRelease github -Config @{channel='github';feedbackUrl=$urls.localCount;countUrl=$urls.localCount} -Reject
    Test-ClearBarRelease store -Config ($store+@{extra=$marker}) -Reject
    Write-Output "Release isolation checks passed. Test outputs retained in $work"
} finally {
    foreach($name in $saved.Keys) { Set-Item -LiteralPath "Env:$name" -Value $saved[$name] }
}
