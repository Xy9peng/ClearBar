# 2026/12/25 09:43:43  Xy9peng  从仓库根目录调用构建脚本，按原有清单打包 MSIX。
# 2026/12/23 12:37:48  Xy9peng  支持隔离的本地签名检查，禁止测试证书用于正式发布标识。
# 2026/12/23 10:20:09  Xy9peng  本地生成未签名的 Windows x64 包，不安装、不提交、不修改证书。
# MakeAppx 指向 Windows SDK 工具。传入正式标识时三项须同时来自 Partner Center。
param(
    [Parameter(Mandatory)][string]$MakeAppx,
    [string]$Identity,
    [string]$Publisher,
    [string]$PublisherDisplayName,
    [switch]$TestSignature,
    [switch]$UseLocalConfig
)
$ErrorActionPreference='Stop'
if($UseLocalConfig) {
    if($PSBoundParameters.ContainsKey('Identity') -or $PSBoundParameters.ContainsKey('Publisher') -or
       $PSBoundParameters.ContainsKey('PublisherDisplayName') -or $TestSignature) {
        throw 'Cannot mix the Store release profile with identity overrides or test signing.'
    }
    . "$PSScriptRoot\release-config.ps1"
    $store=Get-ClearBarReleaseConfig -Msix -UseLocalConfig
    $Identity=$store.identity
    $Publisher=$store.publisher
    $PublisherDisplayName=$store.publisherDisplayName
}
$tool=(Resolve-Path -LiteralPath $MakeAppx).Path
$signature=Get-AuthenticodeSignature -LiteralPath $tool
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,' -or
    [IO.Path]::GetFileName($tool) -ne 'makeappx.exe') {
    throw 'Use the Microsoft-signed MakeAppx.exe from Windows SDK.'
}
$local=!($Identity -or $Publisher -or $PublisherDisplayName)
if($local) {
    $Identity='Xy9peng.ClearBar.LocalTest'
    $Publisher='CN=ClearBar Local Test'
    $PublisherDisplayName='Xy9peng'
} elseif(!$Identity -or !$Publisher -or !$PublisherDisplayName) {
    throw 'All three Partner Center identity fields are required.'
}
if($TestSignature) {
    if(!$local) {
        throw 'A local test signature cannot be used with a Partner Center identity.'
    }
    $signTool=Join-Path (Split-Path -Parent $tool) 'signtool.exe'
    $signature=Get-AuthenticodeSignature -LiteralPath $signTool
    if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,') {
        throw 'Use the Microsoft-signed SignTool.exe beside MakeAppx.exe.'
    }
}

# 在 unsigned 指定的本地包副本上完成开发签名，使用 SDK 工具 signer 和清单主题 subject。
# 校验签名、公钥及包内容后输出测试包哈希。不写入信任库，发生错误则不发布本轮测试副本。
function Test-ClearBarPackageSignature([string]$unsigned,[string]$signer,[string]$subject) {
    $target=$unsigned.Replace('-LocalTest-unsigned.msix','-LocalTest-selfsigned.msix')
    if($target -eq $unsigned -or $subject -ne 'CN=ClearBar Local Test') {
        throw 'Expected a local test package.'
    }
    $id=[guid]::NewGuid().ToString('N')
    $folder=Split-Path -Parent $unsigned
    $pfx=Join-Path $folder "$id.pfx"
    $copy=Join-Path $folder "$id.msix"
    $key=[Security.Cryptography.RSA]::Create(3072)
    try {
        # 测试证书只授予代码签名用途，禁止作为 CA，不使用个人证书或联网时间戳。
        $request=[Security.Cryptography.X509Certificates.CertificateRequest]::new($subject,$key,
            [Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $eku=[Security.Cryptography.OidCollection]::new()
        [void]$eku.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.3'))
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($eku,$true))
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false,$false,0,$true))
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
            [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature,$true))
        $now=[DateTimeOffset]::UtcNow
        $cert=$request.CreateSelfSigned($now.AddMinutes(-5),$now.AddDays(7))
        try {
            [IO.File]::Copy($unsigned,$copy)
            $password=[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
            try {
                [IO.File]::WriteAllBytes($pfx,$cert.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx,$password))
                & $signer sign /fd SHA256 /f $pfx /p $password $copy
                if($LASTEXITCODE) {
                    throw 'Local MSIX signing failed.'
                }
            } finally {
                $password=$null
                [IO.File]::Delete($pfx)
            }

            # 仅验签名内容与本次证书。系统的证书链信任状态须单独报告。
            $result=Get-AuthenticodeSignature -LiteralPath $copy
            if($result.SignerCertificate.Thumbprint -ne $cert.Thumbprint -or $result.Status -eq 'HashMismatch') {
                throw 'Unexpected signer or content hash.'
            }
            $archive=[IO.Compression.ZipFile]::OpenRead($copy)
            try {
                $stream=$archive.GetEntry('AppxSignature.p7x').Open()
                $buffer=[IO.MemoryStream]::new()
                try {
                    $stream.CopyTo($buffer)
                    $bytes=$buffer.ToArray()
                } finally {
                    $stream.Dispose()
                    $buffer.Dispose()
                }
                if([Text.Encoding]::ASCII.GetString($bytes,0,4) -ne 'PKCX') {
                    throw 'Missing MSIX signature header.'
                }
                $cms=[Security.Cryptography.Pkcs.SignedCms]::new()
                $cms.Decode([byte[]]$bytes[4..($bytes.Length-1)])
                $cms.CheckSignature($true)
                if($cms.SignerInfos.Count -ne 1 -or $cms.SignerInfos[0].Certificate.Thumbprint -ne $cert.Thumbprint) {
                    throw 'Unexpected MSIX test certificate.'
                }
                # 确认签名中的文件块映射摘要对应当前安装包。
                $stream=$archive.GetEntry('AppxBlockMap.xml').Open()
                try {
                    $mapHash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                } finally {
                    $stream.Dispose()
                }
                if(![Convert]::ToHexString($cms.ContentInfo.Content).Contains('4158424D'+$mapHash)) {
                    throw 'Signed AXBM digest mismatch.'
                }
            } finally {
                $archive.Dispose()
            }
            [IO.File]::Move($copy,$target,$true)
            Write-Output "Local CMS signature and block map verified. Windows trust result: $($result.StatusMessage)"
            Get-FileHash -LiteralPath $target -Algorithm SHA256
        } finally {
            $cert.Dispose()
        }
    } finally {
        $key.Dispose()
        [IO.File]::Delete($copy)
    }
}

$root=Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    # 每次只打包显式列举的文件，避免带入测试程序、旧文件和用户配置。
    & .\build.ps1 -Msix -UseLocalConfig:$UseLocalConfig
    $bin="$root\artifacts\store\bin"
    $obj="$root\artifacts\store\obj"
    $version=[Reflection.AssemblyName]::GetAssemblyName("$bin\ClearBar.exe").Version.ToString()
    $stage=Join-Path $obj ('msix-'+[Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($stage)
    Copy-Item -LiteralPath "$bin\ClearBar.exe",.\LICENSE -Destination $stage
    & "$obj\Icon.exe" $stage
    if($LASTEXITCODE){throw 'Logo generation failed'}
    [xml]$manifest=@'
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap rescap">
  <Identity Name="" Publisher="" Version="" ProcessorArchitecture="x64"/>
  <Properties>
    <DisplayName>澄栏 ClearBar</DisplayName>
    <PublisherDisplayName>Xy9peng</PublisherDisplayName>
    <Logo>Logo50.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.22621.0" MaxVersionTested="10.0.26100.0"/>
  </Dependencies>
  <Resources><Resource Language="zh-CN"/></Resources>
  <Applications>
    <Application Id="ClearBar" Executable="ClearBar.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="澄栏 ClearBar" Description="任务栏外观与桌面材质试色"
        BackgroundColor="transparent" Square44x44Logo="Logo44.png" Square150x150Logo="Logo150.png"/>
    </Application>
  </Applications>
  <Capabilities><rescap:Capability Name="runFullTrust"/></Capabilities>
</Package>
'@
    $manifest.Package.Identity.SetAttribute('Name',$Identity)
    $manifest.Package.Identity.SetAttribute('Publisher',$Publisher)
    $manifest.Package.Identity.SetAttribute('Version',$version)
    $manifest.Package.Properties.PublisherDisplayName=$PublisherDisplayName
    $manifest.Save("$stage\AppxManifest.xml")
    $kind=if($local){'LocalTest'}else{'Partner'}
    $package="$bin\ClearBar-$version-$kind-unsigned.msix"
    & $tool pack /d $stage /p $package /o
    if($LASTEXITCODE){throw 'MSIX validation or packaging failed'}
    Get-FileHash -Algorithm SHA256 $package
    if($TestSignature) {
        Test-ClearBarPackageSignature $package $signTool $Publisher
    }
} finally { Pop-Location }
