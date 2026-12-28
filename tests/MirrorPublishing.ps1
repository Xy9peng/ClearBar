#requires -Version 7.5
# 2026/12/28 14:52:45  Xy9peng  在内存中复现入口缺失、过期、源站已更新及子文件不可访问。
# 2026/12/28 10:46:51  Xy9peng  模拟两把独立签名私钥交替发布与双向验签。
# 完全离线。两个临时身份共享内存中的对象桶。不读取发行配置、Windows 证书库或设备凭据。
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=Split-Path -Parent $PSScriptRoot
$ValidDays=14
. "$root\build\mirror-engine.ps1"

if(!('ClearBarMemoryObjects' -as [type])){
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

public sealed class ClearBarMemoryObjects : HttpMessageHandler
{
    public readonly Dictionary<string,byte[]> Files=new Dictionary<string,byte[]>();
    public readonly HashSet<string> Public=new HashSet<string>();
    public readonly List<string> Uploads=new List<string>();
    public bool IgnoreForbid,DropAcl,BadDate,PublicList,ReturnRedirect,SwapLock;
    public string FailUpload;
    public int Count;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage q,CancellationToken ct)
    {
        ++Count;
        if(q.RequestUri.Host!="test-00000.cos.ap-shanghai.myqcloud.com" || q.RequestUri.Query.Length!=0)
            throw new InvalidOperationException();
        var key=q.RequestUri.AbsolutePath.Substring(1);
        var res=new HttpResponseMessage();
        res.Headers.Date=DateTimeOffset.UtcNow.AddMinutes(BadDate?10:0);
        bool signed=q.Headers.Contains("Authorization");
        if(!signed && (q.Method!=HttpMethod.Get || q.Headers.Contains("x-cos-security-token")))
            throw new InvalidOperationException();
        if(ReturnRedirect){res.StatusCode=HttpStatusCode.Found;return res;}
        if(q.Method==HttpMethod.Get){
            if(key.Length==0){res.StatusCode=PublicList?HttpStatusCode.OK:HttpStatusCode.Forbidden;return res;}
            if(!signed && !Public.Contains(key)){res.StatusCode=HttpStatusCode.Forbidden;return res;}
            if(!Files.ContainsKey(key)){res.StatusCode=HttpStatusCode.NotFound;return res;}
            res.Content=new ByteArrayContent(Files[key]);
            return res;
        }
        if(q.Method==HttpMethod.Delete){
            if(!key.StartsWith("locks/") && !key.StartsWith("probes/")) throw new InvalidOperationException();
            Files.Remove(key);Public.Remove(key);res.StatusCode=HttpStatusCode.NoContent;return res;
        }
        var body=await q.Content.ReadAsByteArrayAsync(ct);
        var auth=q.Headers.GetValues("Authorization").Single();
        if(!auth.Contains("x-cos-acl") || !auth.Contains("content-md5") ||
           !q.Content.Headers.ContentMD5.SequenceEqual(MD5.HashData(body)) ||
           q.Headers.CacheControl==null || !q.Headers.CacheControl.NoStore) throw new InvalidOperationException();
        bool exclusive=q.Headers.Contains("x-cos-forbid-overwrite");
        if(exclusive && !auth.Contains("x-cos-forbid-overwrite")) throw new InvalidOperationException();
        if(exclusive && !IgnoreForbid && Files.ContainsKey(key)){res.StatusCode=HttpStatusCode.Conflict;return res;}
        var acl=q.Headers.GetValues("x-cos-acl").Single();
        if(key.StartsWith("v1/") && acl!="public-read" || key.StartsWith("locks/") && (!exclusive || acl!="private"))
            throw new InvalidOperationException();
        if(key==FailUpload){res.StatusCode=HttpStatusCode.ServiceUnavailable;return res;}
        if(acl=="public-read" && !(DropAcl && Files.ContainsKey(key))) Public.Add(key);else Public.Remove(key);
        Files[key]=body;
        if(SwapLock && key.StartsWith("locks/")) Files[key]=new byte[32];
        if(key.StartsWith("v1/")) Uploads.Add(key);
        return res;
    }
}
'@
}
function Confirm-MirrorTest([bool]$Valid,[string]$Name){
    if(!$Valid){throw "FAILED $Name"}
    Write-Output "OK $Name"
}
function Test-MirrorRefusal([scriptblock]$Run,[string]$Reason){
    try {$null=& $Run} catch {
        if(!$_.Exception.Message.Contains($Reason)){throw}
        Write-Output "OK refuses $Reason"
        return
    }
    throw "Expected refusal for $Reason"
}
$cloud=[ClearBarMemoryObjects]::new()
$testKey=[Security.Cryptography.RSA]::Create(3072)
$secondKey=[Security.Cryptography.RSA]::Create(3072)
$pinA=[Convert]::ToBase64String($testKey.ExportParameters($false).Modulus)
$pinB=[Convert]::ToBase64String($secondKey.ExportParameters($false).Modulus)
$spec=@{Origin='https://test-00000.cos.ap-shanghai.myqcloud.com';Channel='github';Feeds='rnp'
    Modulus="$pinA,$pinB"}
function New-OfflineDevice {
    $id=[guid]::NewGuid().ToString('N')
    $password=ConvertTo-SecureString ([guid]::NewGuid().ToString('N')) -AsPlainText -Force
    return @{Origin=$spec.Origin;Http=[Net.Http.HttpClient]::new($cloud,$false)
        Credential=[pscredential]::new($id,$password);Token='offline'}
}
$firstDevice=New-OfflineDevice
$secondDevice=New-OfflineDevice
$samplePath=$null
try {
    $current='v1/notices/current.json'
    $latest='v1/desktop/latest.json'
    $sampleNote=@{Message='Original';Revision=('a'*40);When=$serial-90;RawFails=$false}
    function Read-ClearBarMetadata([string]$Path){
        if($Path -like 'commits*'){return ,@(@{sha=$sampleNote.Revision;commit=@{committer=@{date=[DateTimeOffset]::FromUnixTimeSeconds($sampleNote.When)}}})}
        if($Path -cin 'contents/NOTICE.txt?ref=main',('contents/NOTICE.txt?ref='+$sampleNote.Revision)){
            $raw=$encoding.GetBytes($sampleNote.Message)
            return @{encoding='base64';size=$raw.Length;content=[Convert]::ToBase64String($raw)}
        }
        if($Path -ceq 'releases/latest'){return $releaseEntry}
        if($Path -ceq 'releases?per_page=50&page=1'){return ,@($releaseEntry)}
        throw 'Unexpected metadata path.'
    }
    function Read-ClearBarObject([string]$Url,[long]$Limit){
        if($sampleNote.RawFails){throw 'Simulated raw file failure.'}
        if($Url -cne "https://raw.githubusercontent.com/$repo/$($sampleNote.Revision)/NOTICE.txt"){throw 'Unexpected file URL.'}
        return ,$encoding.GetBytes($sampleNote.Message)
    }
    Test-MirrorRefusal {Assert-ClearBarMirrorReady $firstDevice $spec} 'current missing, latest missing, releases missing'
    Test-ClearBarCloudProbe $firstDevice
    Confirm-MirrorTest ($cloud.Files.Count -eq 0) 'anonymous overwrite and cleanup'
    $cloud.IgnoreForbid=$true
    Test-MirrorRefusal {Test-ClearBarCloudProbe $firstDevice} 'exclusive create'
    $cloud.IgnoreForbid=$false
    $cloud.DropAcl=$true
    Test-MirrorRefusal {Test-ClearBarCloudProbe $firstDevice} 'read-back failed'
    $cloud.DropAcl=$false
    $cloud.PublicList=$true
    Test-MirrorRefusal {Test-ClearBarCloudProbe $firstDevice} 'COS GET failed'
    $cloud.PublicList=$false
    $cloud.ReturnRedirect=$true
    Test-MirrorRefusal {Test-ClearBarCloudProbe $firstDevice} 'Anonymous listing'
    $cloud.ReturnRedirect=$false
    $before=$cloud.Count
    Test-MirrorRefusal {Invoke-ClearBarCos $firstDevice DELETE $current} 'Invalid cloud request'
    Test-MirrorRefusal {Invoke-ClearBarCos $firstDevice PUT $latest ([byte[]](1,2)) -Acl private} 'Invalid cloud request'
    Test-MirrorRefusal {Invoke-ClearBarCos $firstDevice GET 'probes/../v1/notices/current.json'} 'Invalid cloud request'
    Test-MirrorRefusal {Invoke-ClearBarCos $firstDevice GET $current -Limit 33MB} 'Invalid cloud request'
    Test-MirrorRefusal {Assert-ClearBarCloudOrigin ($spec.Origin+'/?extra')} 'Expected a Shanghai'
    $storeTarget=$spec.Clone()
    $storeTarget.Channel='store'
    $storeTarget.Feeds='n'
    Test-MirrorRefusal {New-ClearBarMirrorPlan $storeTarget Release 14 'unused' $false $false} 'Only the desktop'
    $noticePlan={New-ClearBarMirrorPlan $spec Notice 14 '' $true $false}
    $preview=& $noticePlan
    $one=$spec.Clone()
    $one.Modulus=$pinA
    $onePlan=New-ClearBarMirrorPlan $one Notice 14 '' $true $false
    Confirm-MirrorTest ($onePlan.Digest -cne $preview.Digest) 'approval binds both keys'
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $secondDevice $one $secondKey Notice $preview.Digest $noticePlan} 'Invalid publishing target'
    $sampleNote.RawFails=$true
    $draft=& $noticePlan
    Confirm-MirrorTest ($preview.Digest -ceq $draft.Digest -and $cloud.Count -eq $before) 'raw fallback and preview produce no object requests'
    $longer=New-ClearBarMirrorPlan $spec Notice 15 '' $true $false
    Confirm-MirrorTest ($longer.Digest -cne $preview.Digest) 'approval binds lifetime'
    $sampleNote.Message='Different'
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $firstDevice $spec $testKey Notice $preview.Digest $noticePlan} 'Preview changed'
    $sampleNote.Message='Original'
    $cloud.BadDate=$true
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $firstDevice $spec $testKey Notice $preview.Digest $noticePlan} 'local clock'
    $cloud.BadDate=$false
    $cloud.SwapLock=$true
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $firstDevice $spec $testKey Notice $preview.Digest $noticePlan} 'read-back failed'
    $cloud.SwapLock=$false
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $secondDevice $spec $secondKey Notice $preview.Digest $noticePlan} 'other device'
    Confirm-MirrorTest ($cloud.Files.ContainsKey('locks/notice.lock') -and !$cloud.Uploads.Count) 'foreign lock preserved and no feed changed'
    $cloud.Files.Clear()
    $calls=@{n=0}
    $race={ $calls.n++; if($calls.n -eq 3){$sampleNote.Message='Concurrent change'}; & $noticePlan }
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $secondDevice $spec $secondKey Notice $preview.Digest $race} 'Official content changed'
    Confirm-MirrorTest (!$cloud.Files.ContainsKey($current) -and !$cloud.Files.ContainsKey('locks/notice.lock')) 'no announcement pointer after concurrent source change'
    $sampleNote.Message='Original'
    # 强制第一次计划与上一台的孤立页同号，下一次读取必须使用新编号。
    $abandoned=& $noticePlan
    $path="v1/notices/$($abandoned.Serial)/$($abandoned.Data.commit)/page-1.json"
    $orphan=New-ClearBarEnvelope $abandoned.Objects[$path] $secondKey
    $cloud.Files[$path]=$orphan
    $null=$cloud.Public.Add($path)
    $attempt=@{count=0}
    $resume={ $attempt.count++; if($attempt.count -le 2){$abandoned}else{& $noticePlan} }
    $stamp=Invoke-ClearBarMirrorPublish $firstDevice $spec $testKey Notice $preview.Digest $resume
    Confirm-MirrorTest ($stamp -gt $abandoned.Serial -and [object]::ReferenceEquals($cloud.Files[$path],$orphan)) 'abandoned same-second B page preserved on A retry'
    $data=Read-ClearBarCloudFeed $secondDevice $spec $current current
    Confirm-MirrorTest ($data.text -ceq 'Original' -and $data.serial -eq $stamp -and $cloud.Uploads[-1] -ceq $current) 'second device verifies notice after history'
    # 跨过一秒的清单序号边界，再用另一台设备续签相同内容。
    while([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() -le $stamp){Start-Sleep -Milliseconds 60}
    $updated=Invoke-ClearBarMirrorPublish $secondDevice $spec $secondKey Notice $preview.Digest $noticePlan
    $data=Read-ClearBarCloudFeed $firstDevice $spec $current current
    Confirm-MirrorTest ($data.serial -eq $updated -and $updated -gt $stamp) 'B renews A notice and A verifies B'
    Test-MirrorRefusal {Read-ClearBarCloudFeed $firstDevice $one $current current} 'failed verification'
    $oldPlan=$preview.Clone()
    $oldPlan.Serial=$data.serial
    Test-MirrorRefusal {Assert-ClearBarAdvance $oldPlan $data} 'Signing time'
    $oldPlan.Serial++
    $oldPlan.Data.pages=0
    Test-MirrorRefusal {Assert-ClearBarAdvance $oldPlan $data} 'Preserve the existing history'
    $cloud.Files[$current][22]=$cloud.Files[$current][22] -bxor 1
    Test-MirrorRefusal {Read-ClearBarCloudFeed $firstDevice $spec $current current} 'failed verification'
    $cloud.Files[$current][22]=$cloud.Files[$current][22] -bxor 1
    $sampleNote.Message=''
    Test-MirrorRefusal {& $noticePlan} 'Explicit withdrawal'
    $withdrawal=New-ClearBarMirrorPlan $spec Notice 14 '' $true $true
    Confirm-MirrorTest ($withdrawal.Data.withdrawn -and $withdrawal.Objects.Count -eq 1) 'explicit matching withdrawal'
    $exe=Get-Item -LiteralPath "$root\artifacts\github\bin\ClearBar.exe"
    $tag=$exe.VersionInfo.ProductVersion.Trim()
    $fixtureDir=Join-Path $root ('obj\mirror-'+[guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($fixtureDir)
    $fileName="ClearBar-$tag-win-x64-Setup.exe"
    $samplePath=Join-Path $fixtureDir $fileName
    [IO.File]::Copy($exe.FullName,$samplePath,$false)
    $digest=(Get-FileHash -LiteralPath $samplePath).Hash.ToLowerInvariant()
    $releaseEntry=@{draft=$false;prerelease=$false;tag_name=$tag;body='Summary'
        assets=@(@{size=$exe.Length;name=$fileName;state='uploaded';digest="sha256:$digest"
            browser_download_url="https://github.com/$repo/releases/download/$tag/$fileName"})}
    $releasePlan={New-ClearBarMirrorPlan $spec Release 14 $samplePath $false $false}
    $dry=& $releasePlan
    $packageKey="v1/desktop/$tag/$fileName"
    $cloud.FailUpload=$packageKey
    Test-MirrorRefusal {Invoke-ClearBarMirrorPublish $secondDevice $spec $secondKey Release $dry.Digest $releasePlan} 'Public upload failed'
    Confirm-MirrorTest (!$cloud.Files.ContainsKey($latest) -and !$cloud.Files.ContainsKey('locks/release.lock')) 'no version pointer when installer fails'
    $cloud.FailUpload=''
    $null=Invoke-ClearBarMirrorPublish $secondDevice $spec $secondKey Release $dry.Digest $releasePlan
    $record=Read-ClearBarCloudFeed $firstDevice $spec $latest latest
    Confirm-MirrorTest ($record.releases[0].sha256 -ceq $digest -and $cloud.Uploads[-3] -ceq $packageKey -and
        $cloud.Uploads[-2] -ceq 'v1/desktop/releases.json' -and $cloud.Uploads[-1] -ceq $latest) 'installer then index then latest with verified signature'
    while([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() -le $record.serial){Start-Sleep -Milliseconds 60}
    $renewed=Invoke-ClearBarMirrorPublish $firstDevice $spec $testKey Release $dry.Digest $releasePlan
    $record=Read-ClearBarCloudFeed $secondDevice $spec $latest latest
    $index=Read-ClearBarCloudFeed $secondDevice $spec 'v1/desktop/releases.json' releases
    Confirm-MirrorTest ($record.serial -eq $renewed -and $index.serial -eq $renewed) 'A renews B release and B verifies both pointers'
    # 读操作既要发现未同步的官方内容，也要发现仅入口可读的情况。确认不会额外写对象。
    $sampleNote.Message='Original'
    $writes=$cloud.Uploads.Count
    Assert-ClearBarMirrorReady $firstDevice $spec
    Assert-ClearBarMirrorReady $secondDevice $storeTarget
    $sampleNote.Message='New notice'
    Test-MirrorRefusal {Assert-ClearBarMirrorReady $firstDevice $spec} 'Notice differs from GitHub'
    $sampleNote.Message='Original'
    $releaseEntry.body='Changed summary'
    Test-MirrorRefusal {Assert-ClearBarMirrorReady $secondDevice $spec} 'Release notes differ'
    $releaseEntry.body='Summary'
    $historyKey="v1/notices/$($data.serial)/$($data.commit)/page-1.json"
    $null=$cloud.Public.Remove($historyKey)
    Test-MirrorRefusal {Assert-ClearBarMirrorReady $firstDevice $spec} 'read-back failed (HTTP 403)'
    $null=$cloud.Public.Add($historyKey)
    $null=$cloud.Public.Remove($packageKey)
    Test-MirrorRefusal {Assert-ClearBarMirrorReady $secondDevice $spec} 'Installer unavailable or invalid (HTTP 403)'
    $null=$cloud.Public.Add($packageKey)
    $saved=$cloud.Files[$latest]
    $expired=$record.Clone()
    $expired.serial=$serial-120
    $expired.expires=$serial-60
    $cloud.Files[$latest]=New-ClearBarEnvelope $encoding.GetBytes((ConvertTo-Json $expired -Compress -Depth 10)) $testKey
    Test-MirrorRefusal {Assert-ClearBarMirrorReady $firstDevice $spec} 'latest expired'
    $cloud.Files[$latest]=$saved
    Confirm-MirrorTest ($writes -eq $cloud.Uploads.Count) 'readiness checks leave published objects unchanged'
    $dry.Serial=$record.serial+1
    $record.releases[0].sha256='0'*64
    Test-MirrorRefusal {Assert-ClearBarAdvance $dry $record} 'changed installer'
    $record.releases[0].tag='9.0.20991231.01'
    Test-MirrorRefusal {Assert-ClearBarAdvance $dry $record} 'rollback'
    Confirm-MirrorTest (@($cloud.Files.Keys|Where-Object {$_ -notlike 'v1/*'}).Count -eq 0) 'all owned locks and probes removed'
} finally {
    if($samplePath -and [IO.File]::Exists($samplePath)){[IO.File]::Delete($samplePath)}
    foreach($device in $firstDevice,$secondDevice){$device.Http.Dispose();$device.Credential.Password.Dispose()}
    $testKey.Dispose()
    $secondKey.Dispose()
    $cloud.Dispose()
}
