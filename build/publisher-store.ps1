#requires -Version 7.0
# 2026/12/28 10:44:53  Xy9peng  只选择本机拥有私钥且匹配内嵌白名单的唯一签名证书。
# 凭据只通过 Windows 当前用户的 DPAPI 存储。私有配置仓库中也不出现密钥。
function Get-ClearBarPublisherHome {
    if(!$IsWindows){throw 'Publishing requires Windows.'}
    $local=[Environment]::GetFolderPath('LocalApplicationData')
    if(!$local -or ![IO.Path]::IsPathFullyQualified($local)){throw 'LocalAppData unavailable.'}
    $dir=Join-Path $local 'ClearBarPublisher'
    if([IO.Directory]::Exists($dir) -and ([IO.File]::GetAttributes($dir) -band [IO.FileAttributes]::ReparsePoint)){
        throw 'Publisher folder must be a local directory.'
    }
    return $dir
}

function Save-ClearBarProtectedFile([string]$Name,[byte[]]$Bytes) {
    $sealed=[Security.Cryptography.ProtectedData]::Protect($Bytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    Write-ClearBarPublisherFile $Name $sealed
}

function Read-ClearBarProtectedFile([string]$Name) {
    if($Name -cnotin 'signing-password.dpapi','cloud.dpapi'){throw 'Unknown credential file.'}
    $file=Join-Path (Get-ClearBarPublisherHome) $Name
    $item=Get-Item -LiteralPath $file -Force -ErrorAction Stop
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint -or $item.Length -gt 16KB){throw 'Invalid local data.'}
    return ,([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($file),$null,
              [Security.Cryptography.DataProtectionScope]::CurrentUser))
}

function Write-ClearBarPublisherFile([string]$Name,[byte[]]$Bytes) {
    $dir=Get-ClearBarPublisherHome
    if($Name -cnotin 'signing.pfx','signing-password.dpapi','cloud.dpapi'){throw 'Unknown publisher file.'}
    [void][IO.Directory]::CreateDirectory($dir)
    $output=[IO.File]::Open((Join-Path $dir $Name),[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try {$output.Write($Bytes,0,$Bytes.Length);$output.Flush($true)} finally {$output.Dispose()}
}

function Set-ClearBarCloudCredential([string]$Origin,[pscredential]$Credential) {
    Assert-ClearBarCloudOrigin $Origin
    $plain=$Credential.GetNetworkCredential().Password
    if($Credential.UserName -cnotmatch '\A[A-Za-z0-9_.-]{12,128}\z' -or $plain -cnotmatch '\A[\x21-\x7e]{16,256}\z'){
        throw 'Invalid API credential format.'
    }
    $packet=[Text.Encoding]::UTF8.GetBytes(($Origin,$Credential.UserName,$plain -join [char]10))
    try {Save-ClearBarProtectedFile 'cloud.dpapi' $packet}
    finally {[Array]::Clear($packet,0,$packet.Length)}
}

function Get-ClearBarCloudCredential([string]$Origin) {
    Assert-ClearBarCloudOrigin $Origin
    $packet=$null
    try {
        $packet=Read-ClearBarProtectedFile 'cloud.dpapi'
        $items=[Text.Encoding]::UTF8.GetString($packet).Split([char]10)
        if($items.Count -ne 3 -or $items[0] -cne $Origin){throw 'Unexpected binding.'}
        return [pscredential]::new($items[1],(ConvertTo-SecureString $items[2] -AsPlainText -Force))
    } catch {throw 'Missing, unreadable or mismatched local cloud credential.'}
    finally {if($packet){[Array]::Clear($packet,0,$packet.Length)}}
}

function Get-ClearBarPublicModulus($Certificate,[int]$Days=0) {
    if(!$Certificate -or !$Certificate.HasPrivateKey -or $Certificate.NotBefore -gt [DateTime]::Now -or
       $Certificate.NotAfter -le [DateTime]::Now.AddDays($Days)){throw 'Certificate missing or expires too soon.'}
    $rsa=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($Certificate)
    try {
        if(!$rsa -or $rsa.KeySize -ne 3072){throw 'Expected an RSA-3072 signing key.'}
        $key=$rsa.ExportParameters($false)
        if([Convert]::ToBase64String($key.Exponent) -cne 'AQAB'){throw 'Unexpected public exponent.'}
        $nonce=[Guid]::NewGuid().ToByteArray()
        $proof=$rsa.SignData($nonce,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        if(!$rsa.VerifyData($nonce,$proof,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)){
            throw 'Signing proof failed.'
        }
        return [Convert]::ToBase64String($key.Modulus)
    } finally {if($rsa){$rsa.Dispose()}}
}

function Find-ClearBarSigner([string]$Modulus,[int]$Days,[string]$Thumbprint) {
    if($Thumbprint -and $Thumbprint -cnotmatch '\A[0-9a-fA-F]{40}\z'){throw 'Invalid certificate identifier.'}
    $pins=$Modulus.Split(',')
    $matchesFound=@()
    foreach($c in (Get-ChildItem Cert:\CurrentUser\My)){
        if(($Thumbprint -and $c.Thumbprint -ne $Thumbprint) -or !$c.HasPrivateKey){continue}
        # 匹配公钥后才使用私钥，避免唤醒无关的智能卡或弹出签名确认框。
        $pub=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPublicKey($c)
        try {
            if($pub -and $pub.KeySize -eq 3072 -and
               $pins -ccontains [Convert]::ToBase64String($pub.ExportParameters($false).Modulus)){$matchesFound+=$c}
        } finally {if($pub){$pub.Dispose()}}
    }
    if($matchesFound.Count -ne 1){throw 'Exactly one matching signing certificate is required.'}
    if($pins -cnotcontains (Get-ClearBarPublicModulus $matchesFound[0] $Days)){throw 'Signing key mismatch.'}
    return $matchesFound[0]
}
