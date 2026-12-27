#requires -Version 7.0
param([string]$InstallerSample)
# 仅读取现有候选程序。所有样本在 artifacts 下生成，私钥只在生成样本的进程内存在。
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $fixture=& .\build\delivery.ps1 -Kind Fixture
    foreach($channel in 'github','store'){
        $candidate=".\artifacts\$channel\bin\ClearBar.exe"
        $tests=".\artifacts\$channel\obj\Tests.exe"
        if(!(Test-Path $tests) -or !(Test-Path $candidate)){throw "Build $channel before testing."}
        & $tests --delivery-fixtures $fixture $candidate
        if($LASTEXITCODE){throw "$channel did not verify the signed samples."}
    }
} finally {Pop-Location}

# 用本地构建和内存响应走一遍正式生成逻辑。不读取发行配置、调用证书库或连接远端。
& {
    $null=. "$root\build\delivery.ps1" -Kind Fixture
    $signer=[Security.Cryptography.RSA]::Create(3072)
    $copied=$false
    try {
        $origin='https://test-00000.cos.ap-shanghai.myqcloud.com'
        $feeds='rnp'
        $testDir=Join-Path $root ('obj\feed-test-'+[guid]::NewGuid().ToString('N').Substring(0,10))
        [void][IO.Directory]::CreateDirectory($testDir)
        $exe=Get-Item -LiteralPath "$root\artifacts\github\bin\ClearBar.exe"
        $tag=$exe.VersionInfo.ProductVersion.Trim()
        if($InstallerSample){$exe=Get-Item -LiteralPath $InstallerSample}
        $name="ClearBar-$tag-win-x64-Setup.exe"
        $Installer=Join-Path $testDir $name
        [IO.File]::Copy($exe.FullName,$Installer,$false)
        $copied=$true
        $package=[IO.File]::ReadAllBytes($Installer)
        $asset=@{name=$name;size=$package.Length;digest='sha256:'+(Get-ClearBarDigest $package);state='uploaded'
            browser_download_url="https://github.com/$repo/releases/download/$tag/$name"}
        $entry=@{tag_name=$tag;body='Test';draft=$false;prerelease=$false;assets=@($asset)}
        $sha='a'*40
        $text=$encoding.GetBytes('Example')
        $fake=@{}
        $fake["$origin/v1/desktop/$tag/$name"]=$package
        $fake["https://raw.githubusercontent.com/$repo/$sha/NOTICE.txt"]=$text
        function Set-ClearBarFixtureData([string]$Path,$Value){
            $fake["$api/$Path"]=$encoding.GetBytes((ConvertTo-Json -InputObject $Value -Depth 10 -Compress))
        }
        function Read-ClearBarObject([string]$Url,[long]$Limit){
            if(!$fake.ContainsKey($Url) -or $fake[$Url].Length -gt $Limit){throw 'Unexpected request.'}
            return ,$fake[$Url]
        }
        function Assert-ClearBarRejected([scriptblock]$Run,[string]$Reason){
            $rejected=$false
            try {& $Run} catch {if($_.Exception.Message -notlike "*$Reason*"){throw};$rejected=$true}
            if(!$rejected -or $files.Count){throw 'Producer did not stop before signing.'}
            Write-Output "OK producer rejected $Reason"
        }
        Set-ClearBarFixtureData 'releases/latest' $entry
        $page='releases?per_page=50&page=1'
        $older=@{tag_name='1.0.20261223.01';assets=@();draft=$false;prerelease=$false}
        Set-ClearBarFixtureData $page @($entry,$older)
        $files=[ordered]@{}
        New-ClearBarReleaseSnapshot
        $envJson=ConvertFrom-Json -InputObject $encoding.GetString($files['v1/desktop/releases.json'])
        $verified=ConvertFrom-Json -InputObject $encoding.GetString([Convert]::FromBase64String($envJson.payload))
        if($files.Count -ne 2 -or $verified.releases.Count -ne 2 -or $verified.releases[1].bytes -ne 0){throw 'Incomplete release snapshot.'}
        Write-Output 'OK producer validates latest, package read-back and unavailable historical release'
        $files=[ordered]@{}
        $different=$package.Clone()
        $different[0]=$different[0] -bxor 1
        $fake["$origin/v1/desktop/$tag/$name"]=$different
        Assert-ClearBarRejected {New-ClearBarReleaseSnapshot} 'mirror read-back'
        $fake["$origin/v1/desktop/$tag/$name"]=$package
        Set-ClearBarFixtureData $page @($entry,$entry)
        Assert-ClearBarRejected {New-ClearBarReleaseSnapshot} 'Ambiguous release'
        $entry.prerelease=$true
        Set-ClearBarFixtureData 'releases/latest' $entry
        Assert-ClearBarRejected {New-ClearBarReleaseSnapshot} 'stable ClearBar release'
        $IncludeHistory=$true
        $stamp=[DateTimeOffset]::FromUnixTimeSeconds($serial-300).ToString('o')
        Set-ClearBarFixtureData 'commits?sha=main&path=NOTICE.txt&per_page=30' @(@{sha=$sha;commit=@{committer=@{date=$stamp}}})
        Set-ClearBarFixtureData 'contents/NOTICE.txt?ref=main' @{encoding='base64';content=[Convert]::ToBase64String($text);size=$text.Length}
        New-ClearBarNoticeSnapshot
        if(!$files.Contains('v1/notices/current.json') -or !$files.Contains("v1/notices/$serial/$sha/page-1.json") -or $files.Count -ne 2){
            throw 'Notice generation failed.'
        }
        Write-Output 'OK producer verifies notice and history independently of desktop releases'
        $files=[ordered]@{}
        $fake["https://raw.githubusercontent.com/$repo/$sha/NOTICE.txt"]=[byte[]]@()
        Assert-ClearBarRejected {New-ClearBarNoticeSnapshot} 'current notice changed'
        Set-ClearBarFixtureData 'contents/NOTICE.txt?ref=main' @{encoding='base64';content='';size=0}
        New-ClearBarNoticeSnapshot
        if(!$files.Contains('v1/notices/current.json') -or $files.Count -ne 1){throw 'Withdrawal generation failed.'}
        Write-Output 'OK producer signs withdrawal after two matching empty responses'
    } finally {
        $signer.Dispose()
        if($copied -and (Test-Path -LiteralPath $Installer -PathType Leaf)){
            [IO.File]::Delete($Installer)
        }
    }
}
