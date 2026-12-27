#requires -Version 7.5
# 默认只检查本机。Release/Notice 默认预览，写入需要 -Apply 及同一方案的 -ApprovedDigest。
[CmdletBinding()]
param(
    [ValidateSet('Check','Probe','Release','Notice')][string]$Action='Check',
    [string]$Installer,[switch]$IncludeHistory,[switch]$Withdraw,[switch]$Msix,
    [ValidateRange(1,31)][int]$ValidDays=14,
    [string]$ApprovedDigest,[switch]$Apply,[switch]$Online,[string]$Origin
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\mirror-engine.ps1"
$session=$credential=$null
$publishing=$Action -cin 'Release','Notice'
if($Action -cnotin 'Check','Release','Notice','Probe' -or
   ($Online -and $Action -cne 'Check') -or ($Origin -and $Action -cne 'Probe') -or
   ($Apply -and $Action -ceq 'Check') -or ($Action -ceq 'Probe' -and !$Apply) -or
   (!$publishing -and ($Installer -or $IncludeHistory -or $Withdraw -or $Msix -or $PSBoundParameters.ContainsKey('ValidDays'))) -or
   (($IncludeHistory -or $Withdraw -or $Msix) -and $Action -cne 'Notice') -or
   ($Installer -and $Action -cne 'Release') -or ($Action -ceq 'Release' -and !$Installer) -or
   ($ApprovedDigest -and (!$Apply -or !$publishing)) -or
   ($publishing -and $Apply -and $ApprovedDigest -cnotmatch '\A[a-f0-9]{64}\z')){
    throw 'Invalid options. Check is read-only. Probe requires -Apply. Preview a release or notice before applying its digest.'
}
try {
    if(!$Origin){
        $target=Get-ClearBarMirrorTarget -Msix:$Msix
        $Origin=$target.Origin
    }
    if($publishing){
        $handler=[Net.Http.HttpClientHandler]::new()
        $handler.AllowAutoRedirect=$false
        $handler.UseCookies=$false
        $client=[Net.Http.HttpClient]::new($handler)
        $client.DefaultRequestHeaders.UserAgent.ParseAdd('ClearBar-Delivery')
        $readPlan={New-ClearBarMirrorPlan $target $Action $ValidDays $Installer $IncludeHistory.IsPresent $Withdraw.IsPresent}
        if(!$Apply){
            $plan=& $readPlan
            if($Action -ceq 'Release'){
                $head=$plan.Data.releases[0]
                Write-Output "Desktop $($head.tag) / $($head.bytes) bytes / SHA256 $($head.sha256)"
                $copy=$head.notes
            } else {
                Write-Output "Notice $($plan.Data.commit) / pages $($plan.Data.pages) / withdraw $($plan.Data.withdrawn)"
                $copy=$plan.Data.text
            }
            Write-Output '--- Public text ---'
            Write-Output ($copy -replace '[\p{Cf}\x00-\x09\x0b-\x1f\x7f-\x9f]','')
            Write-Output '--- End public text ---'
            Write-Output "Preview only / $($plan.Objects.Count) objects / $ValidDays days / ApprovedDigest $($plan.Digest)"
            return
        }
    }
    if($Action -cne 'Probe'){
        $certificate=Find-ClearBarSigner $target.Modulus $ValidDays
        Write-Output 'OK matching profiles and local signing proof'
    }
    $credential=Get-ClearBarCloudCredential $Origin
    Write-Output 'OK device credential available locally'
    if($Action -ceq 'Check' -and !$Online){return}
    $session=New-ClearBarCloudSession $Origin $credential
    if($Action -ceq 'Probe'){
        Test-ClearBarCloudProbe $session
        Write-Output 'OK private listing and control, exclusive create, anonymous access before and after overwrite, test cleanup'
    } elseif($Action -ceq 'Check'){
        if((Invoke-ClearBarCos $session GET '' -Anonymous).Status -ne 403){throw 'Anonymous bucket listing must be forbidden.'}
        $entries=[ordered]@{current='v1/notices/current.json'}
        if($target.Feeds.Contains('r')){
            $entries.latest='v1/desktop/latest.json'
            $entries.releases='v1/desktop/releases.json'
        }
        foreach($item in $entries.GetEnumerator()){
            $data=Read-ClearBarCloudFeed $session $target $item.Value $item.Key
            if(!$data){Write-Warning "$($item.Key) missing. Fallback to GitHub.";continue}
            $until=[DateTimeOffset]::FromUnixTimeSeconds($data.expires)
            if($until -le [DateTimeOffset]::UtcNow.AddDays(3)){Write-Warning "$($item.Key) needs renewal."}
            Write-Output "$($item.Key) signed / expires UTC $($until.UtcDateTime.ToString('s'))"
        }
    } else {
        $signer=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($certificate)
        $stamp=Invoke-ClearBarMirrorPublish $session $target $signer $Action $ApprovedDigest $readPlan
        Write-Output "OK $Action uploaded and verified. Serial $stamp"
    }
} finally {
    if($signer){$signer.Dispose()}
    if($certificate){$certificate.Dispose()}
    if($client){$client.Dispose()}
    if($session){$session.Http.Dispose()}
    if($credential){$credential.Password.Dispose()}
}
