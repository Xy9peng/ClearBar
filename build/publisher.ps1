#requires -Version 7.5
using namespace System.Security.Cryptography
using namespace System.Security.Cryptography.X509Certificates
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Prepare','VerifyBackup','Install','Restore','ShowRecovery','RegisterCloud')][string]$Action,
    [string]$BackupFile,[string]$ExpectedThumbprint,[string]$Origin
)
# 准备、激活和换机分开。没有注册信任根、云端操作或上传。
$ErrorActionPreference='Stop'
. "$PSScriptRoot\release-config.ps1"
. "$PSScriptRoot\publisher-store.ps1"
$dir=Get-ClearBarPublisherHome
$pfxPath=Join-Path $dir signing.pfx
$utf8=[Text.Encoding]::UTF8
if($BackupFile -and $Action -ne 'Restore'){throw 'Unexpected backup argument.'}
if($Action -in 'Install','Restore' -and $ExpectedThumbprint -cnotmatch '\A[0-9a-fA-F]{40}\z'){
    throw 'Verify the expected certificate thumbprint before importing.'
}
if($Action -eq 'RegisterCloud'){
    if(!$Origin){
        $desktop=Get-ClearBarReleaseConfig -UseLocalConfig
        $storeProfile=Get-ClearBarReleaseConfig -UseLocalConfig -Msix
        if(!$desktop.delivery -or !$storeProfile.delivery){throw 'Both delivery profiles are required.'}
        $Origin,$modulus,$feeds=$desktop.delivery.Split('|')
        if($storeProfile.delivery -cne "$Origin|$modulus|n"){throw 'Delivery profile mismatch.'}
    }
    Assert-ClearBarCloudOrigin $Origin
    $id=Read-Host -Prompt '请输入本机专用的子用户 SecretId' -AsSecureString
    $secret=Read-Host -Prompt '请输入该设备专用的 SecretKey' -AsSecureString
    try {
        $user=[Net.NetworkCredential]::new('',$id).Password
        Set-ClearBarCloudCredential $Origin ([pscredential]::new($user,$secret))
        $null=Get-ClearBarCloudCredential $Origin
        Write-Output 'Device credential protected. No upload performed.'
    } catch {throw 'Check the two credential fields and whether this device is already registered.'}
    finally {$id.Dispose();$secret.Dispose()}
    return
}
if($Action -eq 'ShowRecovery' -and ([Console]::IsOutputRedirected -or [Console]::IsInputRedirected -or
   $Host.Name -ne 'ConsoleHost' -or ![Environment]::UserInteractive)){throw 'Use an interactive local console.'}
if($Action -eq 'Prepare'){
    if((Test-Path -LiteralPath $pfxPath) -or (Test-Path -LiteralPath (Join-Path $dir signing-password.dpapi)) -or
       (Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq 'CN=ClearBar Delivery')){
        throw 'Existing delivery material. Verify it instead of creating a second identity.'
    }
    $rsa=[RSA]::Create(3072)
    $random=[RandomNumberGenerator]::GetBytes(32)
    try {
        $request=[CertificateRequest]::new('CN=ClearBar Delivery',$rsa,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add([X509BasicConstraintsExtension]::new($false,$false,0,$true))
        $request.CertificateExtensions.Add([X509KeyUsageExtension]::new([X509KeyUsageFlags]::DigitalSignature,$true))
        $cert=$request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddMinutes(-5),[DateTimeOffset]::UtcNow.AddYears(5))
        $password=[Convert]::ToBase64String($random)
        $blob=$cert.ExportPkcs12([Pkcs12ExportPbeParameters]::Pbes2Aes256Sha256,$password)
        $copy=[X509CertificateLoader]::LoadPkcs12($blob,$password,[X509KeyStorageFlags]::EphemeralKeySet,$null)
        if((Get-ClearBarPublicModulus $copy 31) -cne (Get-ClearBarPublicModulus $cert 31)){throw 'Backup mismatch.'}
        Save-ClearBarProtectedFile 'signing-password.dpapi' $random
        Write-ClearBarPublisherFile 'signing.pfx' $blob
    } finally {
        if($copy){$copy.Dispose()}
        if($cert){$cert.Dispose()}
        $rsa.Dispose()
        [Array]::Clear($random,0,$random.Length)
        $password=$null
    }
}
try {
    if($Action -eq 'Restore'){
        if(!$BackupFile){throw 'Backup required.'}
        $pfxPath=(Get-Item -LiteralPath $BackupFile -ErrorAction Stop).FullName
        $secure=Read-Host -Prompt '请只在此电脑上输入自行保管的备份口令' -AsSecureString
        $password=[Net.NetworkCredential]::new('',$secure).Password
        $secure.Dispose()
    } else {
        $random=Read-ClearBarProtectedFile 'signing-password.dpapi'
        try {$password=[Convert]::ToBase64String($random)}
        finally {[Array]::Clear($random,0,$random.Length)}
    }
    $item=Get-Item -LiteralPath $pfxPath -ErrorAction Stop
    if($item.Length -gt 64KB -or $item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid PFX file.'}
    $blob=[IO.File]::ReadAllBytes($pfxPath)
    $cert=[X509CertificateLoader]::LoadPkcs12($blob,$password,[X509KeyStorageFlags]::EphemeralKeySet,$null)
    if($cert.Subject -cne 'CN=ClearBar Delivery' -or ($ExpectedThumbprint -and $cert.Thumbprint -ne $ExpectedThumbprint)){
        throw 'Certificate mismatch.'
    }
    $pub=Get-ClearBarPublicModulus $cert 31
    if($Action -eq 'ShowRecovery'){
        [Console]::WriteLine('仅在本人可信终端查看。请单独保管到密码管理器中，按任意键清除显示。')
        try {[Console]::WriteLine($password); [void][Console]::ReadKey($true)}
        finally {[Console]::Clear()}
        return
    }
    if($Action -in 'Install','Restore'){
        $existing=Get-ChildItem Cert:\CurrentUser\My | Where-Object {
            $_.Subject -eq 'CN=ClearBar Delivery' -and $_.Thumbprint -ne $cert.Thumbprint
        }
        if($existing){throw 'A different delivery identity exists.'}
        if(!(Test-Path -LiteralPath ('Cert:\CurrentUser\My\'+$cert.Thumbprint))){
            $flags=[X509KeyStorageFlags]::UserKeySet -bor [X509KeyStorageFlags]::PersistKeySet
            $persisted=[X509CertificateLoader]::LoadPkcs12($blob,$password,$flags,$null)
            $store=[X509Store]::new([StoreName]::My,[StoreLocation]::CurrentUser)
            try {$store.Open([OpenFlags]::ReadWrite);$store.Add($persisted)}
            finally {$store.Dispose();$persisted.Dispose()}
        }
        $installed=Find-ClearBarSigner $pub 31 $ExpectedThumbprint
        $installed.Dispose()
    }
    [pscustomobject]@{Identity=$cert.Thumbprint;ExpiresUTC=$cert.NotAfter.ToUniversalTime().ToString('yyyy-MM-dd')
        BackupSHA256=[Convert]::ToHexString([SHA256]::HashData($blob))
        PublicSHA256=[Convert]::ToHexString([SHA256]::HashData([Convert]::FromBase64String($pub)))
        Installed=(Test-Path -LiteralPath ('Cert:\CurrentUser\My\'+$cert.Thumbprint))}
} catch {throw 'Could not verify or import this backup. Check the Windows profile, PFX, password and expected identity.'}
finally {
    $password=$null
    if($cert){$cert.Dispose()}
}
