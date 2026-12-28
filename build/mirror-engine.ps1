#requires -Version 7.5
# 2026/12/28 14:51:10  Xy9peng  回读签名入口、历史页和安装包，核对当前公开内容及有效期。
# 2026/12/28 10:44:53  Xy9peng  跨机回验两台设备的清单并绑定整组公钥到预览摘要。
# 同步对象仅来自已确认的 GitHub 稳定发行或 NOTICE.txt。此文件自身不发出请求。
. "$PSScriptRoot\mirror-transport.ps1"
. "$PSScriptRoot\publisher-store.ps1"
. "$PSScriptRoot\delivery-content.ps1"

function Get-ClearBarMirrorTarget([switch]$Msix) {
    $desktop=Get-ClearBarReleaseConfig -UseLocalConfig
    $store=Get-ClearBarReleaseConfig -UseLocalConfig -Msix
    if(!$desktop.ContainsKey('delivery') -or !$store.ContainsKey('delivery')){throw 'Both delivery profiles are required.'}
    $address,$publicKey,$features=$desktop.delivery.Split('|')
    if($store.delivery -cne "$address|$publicKey|n" -or !$features.Contains('n')){
        throw 'The two profiles must use the same notice source and verification keys.'
    }
    $profile=if($Msix){$store}else{$desktop}
    return @{Origin=$address;Modulus=$publicKey;Feeds=$profile.delivery.Split('|')[2];Channel=$profile.channel}
}

function Get-ClearBarPlanDigest($Target,[string]$Kind,[int]$Days,$Objects) {
    # 预览与执行可以相隔数秒。只忽略本次生成的签署时间和有效期起点。
    $records=[Collections.Generic.List[string]]::new()
    $records.Add(('ClearBar-1',$Target.Origin,$Target.Modulus,$Target.Channel,$Target.Feeds,$Kind,$Days -join '|'))
    foreach($entry in $Objects.GetEnumerator()){
        $key=$entry.Key -creplace '\Av1/notices/[0-9]+/','v1/notices/'
        $bytes=$entry.Value
        if($key.EndsWith('.json')){
            $data=ConvertFrom-Json -InputObject $encoding.GetString($bytes) -AsHashtable -DateKind String -Depth 12
            $data.Remove('serial')
            $data.Remove('expires')
            $bytes=$encoding.GetBytes((ConvertTo-Json -InputObject $data -Compress -Depth 12))
        }
        $records.Add($key+'|'+(Get-ClearBarCloudHash $bytes))
    }
    return Get-ClearBarCloudHash $encoding.GetBytes(($records -join "`n"))
}

function New-ClearBarMirrorPlan($Target,[string]$Kind,[int]$Days,[string]$Installer,[bool]$IncludeHistory,[bool]$Withdraw) {
    if($Days -lt 1 -or $Days -gt 31 -or $Kind -cnotin 'Release','Notice'){throw 'Invalid plan type or lifetime.'}
    $serial=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $expires=$serial+86400L*$Days
    $planOnly=$true
    $files=[ordered]@{}
    $feeds=$Target.Feeds
    if($Kind -ceq 'Release'){
        if($Target.Channel -cne 'github' -or !$feeds.Contains('r') -or !$Installer -or $IncludeHistory -or $Withdraw){
            throw 'Only the desktop release channel can mirror installers.'
        }
        New-ClearBarReleaseSnapshot
        $pointer='v1/desktop/latest.json'
    } else {
        if(!$feeds.Contains('n') -or $Installer){throw 'Invalid notice options.'}
        New-ClearBarNoticeSnapshot
        $pointer='v1/notices/current.json'
    }
    $data=ConvertFrom-Json -InputObject $encoding.GetString($files[$pointer]) -AsHashtable -DateKind String -Depth 12
    if($Kind -ceq 'Notice' -and $data.withdrawn -ne $Withdraw){throw 'Explicit withdrawal must match the current notice.'}
    foreach($entry in $files.GetEnumerator()){
        if($entry.Key.EndsWith('.json') -and (4*[math]::Ceiling($entry.Value.Length/3)+560) -gt 256KB){
            throw 'Signed feed would exceed the client limit.'
        }
    }
    return @{Kind=$Kind;Serial=$serial;Pointer=$pointer;Data=$data;Objects=$files
        Digest=(Get-ClearBarPlanDigest $Target $Kind $Days $files)}
}

function Read-ClearBarCloudFeed($Session,$Target,[string]$Key,[string]$Kind) {
    if($Session.Origin -cne $Target.Origin){throw 'Source mismatch.'}
    $response=Invoke-ClearBarCos $Session GET $Key
    if($response.Status -eq 404){return $null}
    if($response.Status -ne 200){throw "Cannot read the previous feed (HTTP $($response.Status))."}
    $rsa=[Security.Cryptography.RSA]::Create()
    try {
        $params=[Security.Cryptography.RSAParameters]::new()
        $params.Exponent=[byte[]](1,0,1)
        $envelope=ConvertFrom-Json -InputObject $encoding.GetString($response.Bytes) -AsHashtable -DateKind String -Depth 3
        $payload=[Convert]::FromBase64String($envelope.payload)
        $sig=[Convert]::FromBase64String($envelope.signature)
        # 任一被授权的设备都可以接续上一份清单，后续仍须逐项检查版本及递增时间。
        $verified=$false
        foreach($pin in $Target.Modulus.Split(',')){
            $params.Modulus=[Convert]::FromBase64String($pin)
            $rsa.ImportParameters($params)
            if($rsa.VerifyData($payload,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256,
                [Security.Cryptography.RSASignaturePadding]::Pkcs1)){
                $verified=$true
                break
            }
        }
        if(!$verified){throw 'Bad signature.'}
        $data=ConvertFrom-Json -InputObject $encoding.GetString($payload) -AsHashtable -DateKind String -Depth 12
        $now=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        # 过期清单仍作为防倒退基准，不能作为新发布的有效内容。
        if($data.schema -ne 1 -or $data.kind -cne $Kind -or $data.serial -le 0 -or $data.serial -gt $now+300 -or
            $data.expires -le $data.serial -or $data.expires-$data.serial -gt 31L*86400){throw 'Invalid data.'}
        if($Kind -ceq 'current'){
            if($data.commit -cnotmatch '\A[a-f0-9]{40}\z' -or $data.changed -le 0 -or $data.changed -gt $data.serial -or
               $data.pages -notin 0,1,2,3 -or $data.withdrawn -isnot [bool] -or $data.withdrawn -ne ($data.text.Length -eq 0)){
                throw 'Invalid notice.'
            }
        } elseif($Kind -cin 'latest','releases'){
            if(!$data.releases.Count -or $data.releases[0].tag -cnotmatch $versionPattern -or
               ($Kind -ceq 'latest' -and $data.releases.Count -ne 1) -or
               ($Kind -ceq 'releases' -and !$data.complete)){throw 'Invalid release.'}
        }
    } catch {throw 'The existing feed failed verification. No overwrite allowed.'}
    finally {$rsa.Dispose()}
    Confirm-ClearBarBytes (Invoke-ClearBarCos $Session GET $Key -Anonymous) $response.Bytes
    return $data
}

# 检查 Session 对应 Target 的全部已启用入口。只读镜像和 GitHub，输出各项结果，
# 没有返回值。失败抛错供发布检查识别，不影响续签时读取已过期的防倒退基准。
function Assert-ClearBarMirrorReady($Session,$Target) {
    if((Invoke-ClearBarCos $Session GET '' -Anonymous).Status -ne 403){throw 'Anonymous bucket listing must be forbidden.'}
    $entries=[ordered]@{current='v1/notices/current.json'}
    if($Target.Feeds.Contains('r')){
        $entries.latest='v1/desktop/latest.json'
        $entries.releases='v1/desktop/releases.json'
    }
    $checked=@{}
    $missing=@()
    $now=[DateTimeOffset]::UtcNow
    foreach($item in $entries.GetEnumerator()){
        $feed=Read-ClearBarCloudFeed $Session $Target $item.Value $item.Key
        if(!$feed){$missing+="$($item.Key) missing";continue}
        $until=[DateTimeOffset]::FromUnixTimeSeconds($feed.expires)
        if($until -le $now){$missing+="$($item.Key) expired";continue}
        if($until -le $now.AddDays(3)){Write-Warning "$($item.Key) needs renewal."}
        $checked[$item.Key]=$feed
        Write-Output "$($item.Key) signed / expires UTC $($until.UtcDateTime.ToString('s'))"
    }
    if($missing.Count){throw "Mirror not ready: $($missing -join ', '). Clients fall back to GitHub."}

    # 公告入口只能指向同一批次的完整历史页，未公开的对象会在匿名回读时失败。
    $notice=$checked.current
    for($i=1;$i -le $notice.pages;$i++){
        $path="v1/notices/$($notice.serial)/$($notice.commit)/page-$i.json"
        $page=Read-ClearBarCloudFeed $Session $Target $path 'history'
        if(!$page -or $page.serial -ne $notice.serial -or $page.expires -ne $notice.expires -or
           $page.commit -cne $notice.commit -or $page.page -ne $i -or $page.entries.Count -notin (1..10) -or
           ($i -lt $notice.pages -and $page.entries.Count -ne 10)){throw "Missing or inconsistent notice history page $i."}
    }
    # 已签名的旧内容仍可能有效。对照 GitHub 发布状态，避免漏同步被误报为就绪。
    $changes=Read-ClearBarMetadata 'commits?sha=main&path=NOTICE.txt&per_page=1'
    $body=$encoding.GetString((Read-ClearBarNoticeContent 'main')).TrimStart([char]0xfeff).Replace([string][char]13,'').Trim()
    if($changes.Count -ne 1 -or $notice.commit -cne $changes[0].sha -or $notice.text -cne $body){
        throw 'Notice differs from GitHub. Review the Notice preview.'
    }
    Write-Output "OK current notice matches GitHub / history pages $($notice.pages)"
    if(!$Target.Feeds.Contains('r') -and !$Target.Feeds.Contains('p')){return}
    $official=Get-ClearBarPackage (Read-ClearBarMetadata 'releases/latest') -Latest
    if($Target.Feeds.Contains('r')){
        if($checked.latest.serial -ne $checked.releases.serial -or $checked.latest.expires -ne $checked.releases.expires){
            throw 'Release index and latest are from different snapshots.'
        }
        foreach($head in $checked.latest.releases[0],$checked.releases.releases[0]){
            if($head.tag -cne $official.tag -or $head.arch -cne $official.arch -or $head.name -cne $official.name -or
               $head.bytes -ne $official.bytes -or $head.sha256 -cne $official.sha256){
                throw 'Release differs from GitHub. Review the Release preview.'
            }
        }
        if($checked.latest.releases[0].notes -cne $official.notes){throw 'Release notes differ from GitHub.'}
        Write-Output "OK latest and index match GitHub $($official.tag)"
    }
    if($Target.Feeds.Contains('p')){
        $key="v1/desktop/$($official.tag.TrimStart('v'))/$($official.name)"
        $asset=Invoke-ClearBarCos $Session GET $key -Anonymous -Limit $official.bytes
        if($asset.Status -ne 200 -or $asset.Bytes.Length -ne $official.bytes -or (Get-ClearBarCloudHash $asset.Bytes) -cne $official.sha256){
            throw "Installer unavailable or invalid (HTTP $($asset.Status))."
        }
        Write-Output 'OK anonymous installer matches GitHub size and SHA-256'
    }
}

function Assert-ClearBarAdvance($Plan,$Existing) {
    if($null -eq $Existing){return}
    if($Plan.Serial -le $Existing.serial){throw 'Signing time did not advance. Check both clocks.'}
    if($Plan.Kind -ceq 'Release'){
        $head=$Plan.Data.releases[0]
        $old=$Existing.releases[0]
        $version=[version]$head.tag.TrimStart('v')
        $prior=[version]$old.tag.TrimStart('v')
        if($version -lt $prior -or ($version -eq $prior -and ($old.tag -cne $head.tag -or
            $old.sha256 -cne $head.sha256 -or $old.bytes -ne $head.bytes))){
            throw 'Release rollback or changed installer refused.'
        }
    } else {
        $next=$Plan.Data
        if($next.changed -lt $Existing.changed -or
            ($next.changed -eq $Existing.changed -and $next.commit -cne $Existing.commit) -or
            ($next.commit -ceq $Existing.commit -and ($next.text -cne $Existing.text -or
             $next.changed -ne $Existing.changed -or $next.pages -lt $Existing.pages))){
            throw 'Stale or conflicting notice. Preserve the existing history on renewal.'
        }
    }
}

function Assert-ClearBarLock($Session,$Lock) {
    $response=Invoke-ClearBarCos $Session GET $Lock.Key
    Confirm-ClearBarBytes $response $Lock.Token
    if(!$response.Date -or [Math]::Abs(([DateTimeOffset]::UtcNow-$response.Date).TotalSeconds) -gt 120){
        throw 'Check the local clock against the cloud before publishing.'
    }
}

function Write-ClearBarPublicFile($Session,$Lock,[string]$Key,[byte[]]$Bytes,[switch]$Immutable) {
    Assert-ClearBarLock $Session $Lock
    $res=Invoke-ClearBarCos $Session PUT $Key $Bytes -Acl public-read -CreateOnly:$Immutable
    # 固定版本安装包只允许复用完全相同且可公开读取的文件。
    if($res.Status -ne 200 -and !($Immutable -and $res.Status -eq 409)){
        throw "Public upload failed (HTTP $($res.Status))."
    }
    Confirm-ClearBarBytes (Invoke-ClearBarCos $Session GET $Key -Anonymous -Limit $Bytes.Length) $Bytes
}

function Invoke-ClearBarMirrorPublish {
    param($Session,$Target,$SigningKey,[string]$Kind,[string]$Digest,[scriptblock]$ReadPlan)
    if($Kind -cnotin 'Release','Notice' -or $Session.Origin -cne $Target.Origin -or
        $Digest -cnotmatch '\A[a-f0-9]{64}\z' -or $SigningKey.KeySize -ne 3072 -or
        $Target.Modulus.Split(',') -cnotcontains [Convert]::ToBase64String($SigningKey.ExportParameters($false).Modulus)){
        throw 'Invalid publishing target, signer or approval.'
    }
    $plan=& $ReadPlan
    if($plan.Kind -cne $Kind -or $plan.Digest -cne $Digest){throw 'Preview changed. Review again.'}
    Test-ClearBarCloudProbe $Session -GuardOnly
    $lock=@{Key='locks/'+$Kind.ToLowerInvariant()+'.lock';Token=[Security.Cryptography.RandomNumberGenerator]::GetBytes(32)}
    $created=Invoke-ClearBarCos $Session PUT $lock.Key $lock.Token -Acl private -CreateOnly
    if($created.Status -eq 409){throw 'The other device is publishing or a lock needs manual inspection.'}
    if($created.Status -ne 200){throw "Cannot acquire private lock (HTTP $($created.Status))."}
    try {
        Assert-ClearBarLock $Session $lock
        if((Invoke-ClearBarCos $Session GET $lock.Key -Anonymous).Status -ne 403){throw 'Publishing lock was not private.'}
        $plan=& $ReadPlan
        if($plan.Kind -cne $Kind -or $plan.Digest -cne $Digest){throw 'Source changed while waiting for lock.'}
        if($Kind -ceq 'Notice' -and $plan.Data.pages -gt 0){
            # 上台设备中断后可能留下同秒的不可变历史页。不同私钥的签名不同，
            # 保留旧页并在锁内重新取一次编号，内容或授权范围变化时仍拒绝发布。
            $page="v1/notices/$($plan.Serial)/$($plan.Data.commit)/page-1.json"
            $occupied=(Invoke-ClearBarCos $Session GET $page).Status
            if($occupied -eq 200){
                $prior=$plan.Serial
                Start-Sleep -Milliseconds 1050
                Assert-ClearBarLock $Session $lock
                $plan=& $ReadPlan
                if($plan.Kind -cne $Kind -or $plan.Digest -cne $Digest -or $plan.Serial -le $prior){
                    throw 'No fresh history slot or source changed. Pointer unchanged.'
                }
            } elseif($occupied -ne 404){throw 'Could not verify history slot.'}
        }
        if($Kind -ceq 'Release'){
            Assert-ClearBarAdvance $plan (Read-ClearBarCloudFeed $Session $Target 'v1/desktop/latest.json' 'latest')
            Assert-ClearBarAdvance $plan (Read-ClearBarCloudFeed $Session $Target 'v1/desktop/releases.json' 'releases')
        } else {
            Assert-ClearBarAdvance $plan (Read-ClearBarCloudFeed $Session $Target 'v1/notices/current.json' 'current')
        }
        # 安装包或历史页先行。所有指向它们的稳定入口在核对后最后写入。
        $mutable=[ordered]@{}
        foreach($entry in $plan.Objects.GetEnumerator()){
            if($entry.Key.EndsWith('.exe')){
                Write-ClearBarPublicFile $Session $lock $entry.Key $entry.Value -Immutable
            } elseif($entry.Key.EndsWith($plan.Pointer) -or $entry.Key -ceq 'v1/desktop/releases.json'){
                $mutable.Add($entry.Key,$entry.Value)
            } else {
                Write-ClearBarPublicFile $Session $lock $entry.Key (New-ClearBarEnvelope $entry.Value $SigningKey) -Immutable
            }
        }
        $confirmed=& $ReadPlan
        if($confirmed.Kind -cne $Kind -or $confirmed.Digest -cne $Digest){throw 'Official content changed. Pointer unchanged.'}
        foreach($entry in $mutable.GetEnumerator()){
            Write-ClearBarPublicFile $Session $lock $entry.Key (New-ClearBarEnvelope $entry.Value $SigningKey)
        }
        return $plan.Serial
    } finally {
        # 不清理其他设备持有的锁。网络状态不确定时保留锁，等待人工核实。
        Confirm-ClearBarBytes (Invoke-ClearBarCos $Session GET $lock.Key) $lock.Token
        if((Invoke-ClearBarCos $Session DELETE $lock.Key).Status -ne 204){throw 'Verify lock cleanup before retrying.'}
    }
}
