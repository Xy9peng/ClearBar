# 共享同一套官方元数据校验和签名格式。调用方管理网络、证书与文件输出。
$repo='Xy9peng/ClearBar'
$api="https://api.github.com/repos/$repo"
$encoding=[Text.UTF8Encoding]::new($false,$true)
$versionPattern='\Av?[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{8}\.[0-9]{1,5}\z'
$serial=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$expires=$serial+86400L*$ValidDays
$files=[ordered]@{}
$planOnly=$false
$signer=$certificate=$client=$null

function Read-ClearBarObject([string]$Url,[long]$Limit) {
    # 只接受调用方构造的固定 URL，拒绝重定向和超长响应。异常不带主机、路径或查询参数。
    $timeout=[Threading.CancellationTokenSource]::new(30000)
    $response=$stream=$null
    $buffer=[IO.MemoryStream]::new()
    try {
        $response=$client.GetAsync($Url,[Net.Http.HttpCompletionOption]::ResponseHeadersRead,$timeout.Token).GetAwaiter().GetResult()
        if([int]$response.StatusCode -ne 200 -or $response.Content.Headers.ContentLength -gt $Limit -or
           ($response.Content.Headers.ContentType -and $response.Content.Headers.ContentType.MediaType -eq 'text/html')){
            throw 'Unexpected response'
        }
        $stream=$response.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
        $block=[byte[]]::new(65536)
        while(($count=$stream.ReadAsync($block,0,$block.Length,$timeout.Token).GetAwaiter().GetResult()) -gt 0){
            if($buffer.Length+$count -gt $Limit){throw 'Oversize response'}
            $buffer.Write($block,0,$count)
        }
        if($null -ne $response.Content.Headers.ContentLength -and $buffer.Length -ne $response.Content.Headers.ContentLength){
            throw 'Incomplete response'
        }
        return ,$buffer.ToArray()
    } catch {throw 'Public object could not be verified.'}
    finally {
        if($stream){$stream.Dispose()}
        if($response){$response.Dispose()}
        $buffer.Dispose()
        $timeout.Dispose()
    }
}

function Read-ClearBarMetadata([string]$Path) {
    try {
        $json=$encoding.GetString((Read-ClearBarObject "$api/$Path" 2MB))
        return ,(ConvertFrom-Json -InputObject $json -Depth 32 -NoEnumerate -AsHashtable)
    } catch {throw 'Invalid GitHub response.'}
}

function Add-ClearBarFeed([string]$Path,[string]$Type,[hashtable]$Body) {
    $data=[ordered]@{schema=1;kind=$Type;serial=$serial;expires=$expires}
    foreach($key in ($Body.Keys | Sort-Object -CaseSensitive)){$data.Add($key,$Body[$key])}
    $bytes=$encoding.GetBytes((ConvertTo-Json -InputObject $data -Depth 10 -Compress))
    if($planOnly){
        # 预览只产生内存中的待签字节。只有内容核对一致并取得独占锁后才签署。
        $files.Add($Path,$bytes)
        return
    }
    $files.Add($Path,(New-ClearBarEnvelope $bytes $signer))
}

function New-ClearBarEnvelope([byte[]]$Bytes,$SigningKey) {
    $sha=[Security.Cryptography.HashAlgorithmName]::SHA256
    $padding=[Security.Cryptography.RSASignaturePadding]::Pkcs1
    $signature=$SigningKey.SignData($bytes,$sha,$padding)
    if(!$SigningKey.VerifyData($bytes,$signature,$sha,$padding)){throw 'Signing failed.'}
    $envelope=[ordered]@{payload=[Convert]::ToBase64String($bytes);signature=[Convert]::ToBase64String($signature)}
    $result=$encoding.GetBytes((ConvertTo-Json -InputObject $envelope -Compress))
    if($result.Length -gt 256KB){throw 'Signed feed exceeds client limit.'}
    return ,$result
}

function Get-ClearBarPackage($Release,[switch]$Latest) {
    if($Release.draft -ne $false -or $Release.prerelease -ne $false -or $Release.tag_name -cnotmatch $versionPattern){
        throw 'A stable ClearBar release is required.'
    }
    $tag=$Release.tag_name
    $name='ClearBar-'+$tag.TrimStart('v')+'-win-x64-Setup.exe'
    $items=@($Release.assets | Where-Object { $_.name -ceq $name })
    $package=[ordered]@{tag=$tag;arch='x64';name=$name;bytes=0L;sha256=''}
    if($items.Count -eq 1 -and $items[0].state -ceq 'uploaded' -and $items[0].size -gt 0 -and
        $items[0].size -le 32MB -and $items[0].browser_download_url -ceq "https://github.com/$repo/releases/download/$tag/$name" -and
        $items[0]['digest'] -cmatch '\Asha256:[a-fA-F0-9]{64}\z'){
        $package.bytes=[long]$items[0].size
        $package.sha256=$items[0].digest.Substring(7).ToLowerInvariant()
    } elseif($Latest) {throw 'Missing, ambiguous or invalid latest installer.'}
    # 历史上没有可验证附件时保留该版本的位置。客户端查到该项时不会跳过它。
    if($Latest){
        $notes=([string]$Release.body).Replace([string][char]13,'').Trim()
        if(!$notes.Length -or $notes.Length -gt 800 -or $notes.Contains('<!-- ClearBar:')){throw 'Use short standalone release notes.'}
        $package.notes=$notes
    }
    return $package
}

function Add-ClearBarReleases($Latest,$Index) {
    if($Index.Count -lt 1 -or $Index.Count -gt 200){throw 'Incomplete index.'}
    $ordered=@($Index | Sort-Object { [version]$_.tag.TrimStart('v') } -Descending)
    $head=$ordered[0]
    if($head.tag -cne $Latest.tag -or $head.bytes -ne $Latest.bytes -or $head.sha256 -cne $Latest.sha256){
        throw 'Latest release changed while reading the index.'
    }
    for($i=1;$i -lt $ordered.Count;$i++){
        if([version]$ordered[$i-1].tag.TrimStart('v') -le [version]$ordered[$i].tag.TrimStart('v')){throw 'Ambiguous release sequence.'}
    }
    Add-ClearBarFeed 'v1/desktop/releases.json' 'releases' @{complete=$true;releases=$ordered}
    Add-ClearBarFeed 'v1/desktop/latest.json' 'latest' @{releases=@($Latest)}
}

function Add-ClearBarNotices([string]$Commit,[long]$Changed,[string]$Text,[array]$History) {
    if($Commit -cnotmatch '\A[a-f0-9]{40}\z' -or $Changed -le 0 -or $Changed -gt $serial -or $Text.Length -gt 800 -or
        $History.Count -gt 30){throw 'Invalid notice snapshot.'}
    $pages=0
    for($i=0;$i -lt $History.Count;$i+=10){
        $pages++
        $end=[Math]::Min($i+9,$History.Count-1)
        Add-ClearBarFeed "v1/notices/$serial/$Commit/page-$pages.json" 'history' @{commit=$Commit;page=$pages;entries=@($History[$i..$end])}
    }
    Add-ClearBarFeed 'v1/notices/current.json' 'current' @{commit=$Commit;changed=$Changed;text=$Text;withdrawn=($Text.Length -eq 0);pages=$pages}
}

function Get-ClearBarDigest([byte[]]$Bytes) {
    $sha=[Security.Cryptography.SHA256]::Create()
    try {return [BitConverter]::ToString($sha.ComputeHash($Bytes)).Replace('-','').ToLowerInvariant()}
    finally {$sha.Dispose()}
}

function New-ClearBarReleaseSnapshot {
    $latest=Get-ClearBarPackage (Read-ClearBarMetadata 'releases/latest') -Latest
    $path=Get-Item -LiteralPath $Installer -ErrorAction SilentlyContinue
    if(!$path -or $path.PSIsContainer -or ($path.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $path.Name -cne $latest.name -or $path.Length -ne $latest.bytes -or
        $path.VersionInfo.ProductVersion.Trim() -cne $latest.tag.TrimStart('v') -or
        (Get-FileHash -LiteralPath $path.FullName -Algorithm SHA256).Hash -ne $latest.sha256){
        throw 'Local installer differs from GitHub.'
    }
    if($feeds.Contains('p')){
        $version=$latest.tag.TrimStart('v')
        $packageKey="v1/desktop/$version/$($latest.name)"
        if($planOnly){
            $copy=[IO.File]::ReadAllBytes($path.FullName)
            if($copy.Length -ne $latest.bytes -or (Get-ClearBarDigest $copy) -cne $latest.sha256){throw 'Installer changed.'}
            $files.Add($packageKey,$copy)
        } else {
            $copy=Read-ClearBarObject "$origin/$packageKey" $latest.bytes
            if($copy.Length -ne $latest.bytes -or (Get-ClearBarDigest $copy) -cne $latest.sha256){
                throw 'Anonymous mirror read-back differs from GitHub.'
            }
        }
    }
    $index=@()
    for($page=1;$page -le 4;$page++){
        $items=Read-ClearBarMetadata "releases?per_page=50&page=$page"
        if($items -isnot [array] -or $items.Count -gt 50){throw 'Invalid release list.'}
        foreach($item in $items){
            if(!$item.draft -and !$item.prerelease -and $item.tag_name -cmatch $versionPattern){$index+=Get-ClearBarPackage $item}
        }
        if($items.Count -lt 50){Add-ClearBarReleases $latest $index;return}
    }
    throw 'Cannot prove the index is complete.'
}

function Read-ClearBarNoticeContent([string]$Revision) {
    if($Revision -cne 'main' -and $Revision -cnotmatch '\A[a-f0-9]{40}\z'){throw 'Invalid notice revision.'}
    $data=Read-ClearBarMetadata "contents/NOTICE.txt?ref=$Revision"
    if($data.encoding -cne 'base64' -or $data.size -lt 0 -or $data.size -gt 4096 -or
       $data.content -isnot [string] -or $data.content.Length -gt 8192){throw 'Invalid notice metadata.'}
    $decoded=[Convert]::FromBase64String($data.content)
    if($decoded.Length -ne $data.size){throw 'Incomplete notice data.'}
    return ,$decoded
}

function New-ClearBarNoticeSnapshot {
    $limit=if($IncludeHistory){30}else{1}
    $changes=Read-ClearBarMetadata "commits?sha=main&path=NOTICE.txt&per_page=$limit"
    if($changes -isnot [array] -or !$changes.Count -or $changes.Count -gt $limit){throw 'Invalid notice history.'}
    $history=@()
    $prior=$serial
    foreach($change in $changes){
        $hash=$change.sha
        $when=([DateTimeOffset]$change.commit.committer.date).ToUnixTimeSeconds()
        if($hash -cnotmatch '\A[a-f0-9]{40}\z' -or $when -le 0 -or $when -gt $prior){throw 'Invalid notice revision.'}
        $prior=$when
        try {$raw=Read-ClearBarObject "https://raw.githubusercontent.com/$repo/$hash/NOTICE.txt" 4096}
        catch {
            # 某些网络只屏蔽 raw 域名。回退时仍按同一个提交读取，不能用 main 的正文替代历史。
            $raw=Read-ClearBarNoticeContent $hash
        }
        $body=$encoding.GetString($raw).TrimStart([char]0xfeff).Replace([string][char]13,'').Trim()
        if($body.Length -gt 800){throw 'Notice exceeds client limit.'}
        if($hash -ceq $changes[0].sha){$current=$body;$changed=$when}
        if($IncludeHistory -and $body.Length){$history+=[ordered]@{time=$when;text=$body}}
    }
    # 在签署前再核对一次主分支，尤其避免把短暂空响应当作撤下。
    $check=Read-ClearBarNoticeContent 'main'
    if($encoding.GetString($check).TrimStart([char]0xfeff).Replace([string][char]13,'').Trim() -cne $current){
        throw 'The current notice changed during signing.'
    }
    Add-ClearBarNotices $changes[0].sha $changed $current $history
}
