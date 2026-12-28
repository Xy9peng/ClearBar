#requires -Version 7.0
# 2026/12/28 10:44:53  Xy9peng  指定证书离线生成清单时接受任一已配置信任公钥。
# 本地生成签名清单。没有上传、开权限、创建发布或替换用户程序的操作。
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Fixture','Release','Notice')][string]$Kind,
    [string]$CertificateThumbprint,
    [string]$Installer,
    [switch]$IncludeHistory,
    [switch]$Msix,
    [ValidateRange(1,31)][int]$ValidDays=14
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\release-config.ps1"
. "$PSScriptRoot\delivery-content.ps1"

function New-ClearBarFixture {
    $testOrigin='https://test-00000.cos.ap-shanghai.myqcloud.com'
    $files.Add('Delivery.public',$encoding.GetBytes("$testOrigin|$modulus|rnp"))
    $sample=$encoding.GetBytes('ClearBar offline verification only')
    $index=@()
    foreach($tag in '1.0.20261228.14','1.0.20261227.13'){
        $name="ClearBar-$tag-win-x64-Setup.exe"
        $asset=@{name=$name;state='uploaded';size=$sample.Length;digest='sha256:'+(Get-ClearBarDigest $sample)
            browser_download_url="https://github.com/$repo/releases/download/$tag/$name"}
        $release=@{draft=$false;prerelease=$false;tag_name=$tag;assets=@($asset);body='离线验证 · Test'}
        if(!$index.Count){$latest=Get-ClearBarPackage $release -Latest}
        $index+=Get-ClearBarPackage $release
    }
    Add-ClearBarReleases $latest $index
    $history=@(1..12 | ForEach-Object {@{time=$serial-$_;text="离线历史 $_"}})
    Add-ClearBarNotices ('a'*40) $serial '离线验证' $history
    $files.Add('fixture.bin',$sample)
    Add-ClearBarFeed 'withdrawal.json' 'current' @{commit=('b'*40);changed=$serial;text='';withdrawn=$true;pages=0}
}

try {
    if($Kind -eq 'Fixture'){
        if($CertificateThumbprint -or $Installer -or $Msix -or $IncludeHistory){throw 'Fixture mode is isolated.'}
        $signer=[Security.Cryptography.RSA]::Create(3072)
    } else {
        if($CertificateThumbprint -cnotmatch '\A[0-9A-Fa-f]{40}\z' -or
            ($Kind -eq 'Release' -and (!$Installer -or $Msix -or $IncludeHistory)) -or ($Kind -eq 'Notice' -and $Installer)){
            throw 'Provide the appropriate signing options.'
        }
        $settings=Get-ClearBarReleaseConfig -Msix:$Msix -UseLocalConfig
        if(!$settings.ContainsKey('delivery')){throw 'No trusted delivery profile configured.'}
        $origin,$pinned,$feeds=$settings.delivery.Split('|')
        if(($Kind -eq 'Release' -and !$feeds.Contains('r')) -or ($Kind -eq 'Notice' -and !$feeds.Contains('n'))){
            throw 'This feed is not enabled in the profile.'
        }
        $certificate=Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint" -ErrorAction SilentlyContinue
        if(!$certificate -or !$certificate.HasPrivateKey -or $certificate.NotBefore -gt [DateTime]::Now -or
            $certificate.NotAfter.ToUniversalTime() -lt [DateTimeOffset]::FromUnixTimeSeconds($expires).UtcDateTime){
            throw 'A valid signing certificate covering the feed lifetime is required.'
        }
        $signer=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($certificate)
    }
    if(!$signer -or $signer.KeySize -ne 3072){throw 'RSA-3072 is required.'}
    $public=$signer.ExportParameters($false)
    $modulus=[Convert]::ToBase64String($public.Modulus)
    if([Convert]::ToBase64String($public.Exponent) -cne 'AQAB' -or ($Kind -ne 'Fixture' -and $pinned.Split(',') -cnotcontains $modulus)){
        throw 'Signing key does not match the trusted profile.'
    }
    if($Kind -eq 'Fixture'){New-ClearBarFixture}
    else {
        $handler=[Net.Http.HttpClientHandler]::new()
        $handler.AllowAutoRedirect=$false
        $handler.UseCookies=$false
        $client=[Net.Http.HttpClient]::new($handler)
        $client.DefaultRequestHeaders.UserAgent.ParseAdd('ClearBar-Delivery')
        if($Kind -eq 'Release'){New-ClearBarReleaseSnapshot}else{New-ClearBarNoticeSnapshot}
    }
    $output=Join-Path (Split-Path -Parent $PSScriptRoot) ("artifacts\delivery\$Kind-$serial-"+[guid]::NewGuid().ToString('N').Substring(0,8))
    foreach($file in $files.GetEnumerator()){
        $target=Join-Path $output $file.Key
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        $stream=[IO.File]::Open($target,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try {$stream.Write($file.Value,0,$file.Value.Length)} finally {$stream.Dispose()}
    }
    [IO.Path]::GetRelativePath((Split-Path -Parent $PSScriptRoot),$output)
} catch {
    if($Kind -eq 'Fixture'){throw}
    throw 'Delivery preparation stopped. Check the profile, signing key, approved source and signed-object limits.'
} finally {
    if($signer){$signer.Dispose()}
    if($certificate){$certificate.Dispose()}
    if($client){$client.Dispose()}
}
