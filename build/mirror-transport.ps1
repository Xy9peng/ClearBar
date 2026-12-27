#requires -Version 7.0
# 仅供发布端调用。所有请求走同一上海源站，不自动跟随重定向，不输出请求头或响应正文。
. "$PSScriptRoot\release-config.ps1"

function Get-ClearBarCloudHash([byte[]]$Bytes) {
    $hash=[Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash($Bytes)).Replace('-','').ToLowerInvariant() }
    finally { $hash.Dispose() }
}

function New-ClearBarCloudSession([string]$Origin,[pscredential]$Credential,[string]$Token) {
    Assert-ClearBarCloudOrigin $Origin
    if(!$Credential -or $Credential.UserName -cnotmatch '\A[A-Za-z0-9_.-]{12,128}\z' -or
       $Credential.Password.Length -lt 16 -or $Token -match '[\r\n]'){throw 'Invalid cloud credential.'}
    $handler=[Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect=$false
    $handler.UseCookies=$false
    $http=[Net.Http.HttpClient]::new($handler)
    return @{Origin=$Origin;Http=$http;Credential=$Credential;Token=$Token}
}

# COS XML API 的请求签名。仅支持无查询串、ASCII 路径。清单的 RSA 签名独立进行。
# https://cloud.tencent.com/document/product/436/7778
function New-ClearBarCosAuthorization([string]$Method,[string]$Key,[hashtable]$Headers,[pscredential]$Credential,[long]$Now) {
    $utf8=[Text.Encoding]::UTF8
    $period=($Now-60).ToString()+';'+($Now+300).ToString()
    [string[]]$names=$Headers.Keys
    [Array]::Sort($names,[StringComparer]::Ordinal)
    $pairs=foreach($name in $names){
        if($name -cnotmatch '\A[a-z0-9-]+\z'){throw 'Invalid COS header.'}
        $name+'='+[Uri]::EscapeDataString([string]$Headers[$name])
    }
    $canonical=$Method.ToLowerInvariant()+"`n/"+$Key+"`n`n"+($pairs -join '&')+"`n"
    $sha=[Security.Cryptography.SHA1]::Create()
    $secret=$utf8.GetBytes($Credential.GetNetworkCredential().Password)
    $hmac=[Security.Cryptography.HMACSHA1]::new($secret)
    try {
        $digest=[BitConverter]::ToString($sha.ComputeHash($utf8.GetBytes($canonical))).Replace('-','').ToLowerInvariant()
        $signKey=[BitConverter]::ToString($hmac.ComputeHash($utf8.GetBytes($period))).Replace('-','').ToLowerInvariant()
        $hmac.Key=$utf8.GetBytes($signKey)
        $mac=$hmac.ComputeHash($utf8.GetBytes("sha1`n$period`n$digest`n"))
        $signature=[BitConverter]::ToString($mac).Replace('-','').ToLowerInvariant()
        return 'q-sign-algorithm=sha1&q-ak='+$Credential.UserName+"&q-sign-time=$period&q-key-time=$period&q-header-list="+
            ($names -join ';')+'&q-url-param-list=&q-signature='+$signature
    } finally {
        $hmac.Dispose()
        $sha.Dispose()
        [Array]::Clear($secret,0,$secret.Length)
    }
}

function Invoke-ClearBarCos {
    param($Session,[ValidateSet('PUT','GET','DELETE')][string]$Method,[string]$Key,
          [byte[]]$Body,[ValidateSet('private','public-read','default')][string]$Acl='private',
          [switch]$CreateOnly,[switch]$Anonymous,[int]$Limit=256KB)
    Assert-ClearBarCloudOrigin $Session.Origin
    $probe=$Key -cmatch '\Aprobes/[a-f0-9]{32}-(access|guard)\.txt\z'
    $lock=$Key -cmatch '\Alocks/(release|notice)\.lock\z'
    $package=$Key -cmatch '\Av1/desktop/([0-9]{1,5}\.[0-9]{1,5}\.[0-9]{8}\.[0-9]{1,5})/ClearBar-\1-win-x64-Setup\.exe\z'
    $feed=$Key -cmatch '\Av1/(desktop/(latest|releases)|notices/(current|[0-9]{1,12}/[a-f0-9]{40}/page-[1-3]))\.json\z'
    if($Method -cnotin 'GET','PUT','DELETE' -or
       (!$probe -and !$lock -and !$package -and !$feed -and !(!$Key -and $Anonymous -and $Method -ceq 'GET')) -or
       ($Anonymous -and $Method -cne 'GET') -or ($Method -ceq 'DELETE' -and !$probe -and !$lock) -or
       ($Method -ceq 'PUT' -and (
           !$Body -or $Body.Length -gt 32MB -or (!$package -and $Body.Length -gt 256KB) -or
           (($feed -or $package) -and $Acl -cne 'public-read') -or ($package -and !$CreateOnly) -or
           ($lock -and ($Acl -cne 'private' -or !$CreateOnly)) )) -or
       ($Method -cne 'PUT' -and ($Body -or $CreateOnly)) -or $Limit -lt 1 -or $Limit -gt 32MB){
        throw 'Invalid cloud request.'
    }
    $uri=[uri]($Session.Origin+'/'+$Key)
    $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($Method),$uri)
    $timeout=[Threading.CancellationTokenSource]::new(60000)
    $result=$stream=$null
    try {
        $headers=@{host=$uri.Host}
        if($Method -ceq 'PUT'){
            $request.Content=[Net.Http.ByteArrayContent]::new($Body)
            $headers['x-cos-acl']=$Acl
            if($CreateOnly){$headers['x-cos-forbid-overwrite']='true'}
            $headers['content-type']=if($package){'application/octet-stream'}elseif($feed){'application/json'}else{'text/plain'}
            $md5=[Security.Cryptography.MD5]::Create()
            try {$headers['content-md5']=[Convert]::ToBase64String($md5.ComputeHash($Body))} finally {$md5.Dispose()}
            $headers['cache-control']='no-store'
        } else { $headers['cache-control']='no-cache' }
        if(!$Anonymous -and $Session.Token){$headers['x-cos-security-token']=$Session.Token}
        foreach($entry in $headers.GetEnumerator()){
            $target=$request.Headers
            if($entry.Key.StartsWith('content-')){$target=$request.Content.Headers}
            if(!$target.TryAddWithoutValidation($entry.Key,[string]$entry.Value)){throw 'Invalid HTTP header.'}
        }
        if(!$Anonymous){
            $auth=New-ClearBarCosAuthorization $Method $Key $headers $Session.Credential ([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())
            if(!$request.Headers.TryAddWithoutValidation('Authorization',$auth)){throw 'Invalid COS authorization.'}
        }
        $result=$Session.Http.SendAsync($request,[Net.Http.HttpCompletionOption]::ResponseHeadersRead,$timeout.Token).GetAwaiter().GetResult()
        $status=[int]$result.StatusCode
        $bytes=[byte[]]@()
        if($status -eq 200 -and $Method -ceq 'GET'){
            if(!$Key){throw 'Bucket list is public.'}
            if($result.Content.Headers.ContentLength -gt $Limit){throw 'Object too large.'}
            $stream=$result.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
            $buffer=[IO.MemoryStream]::new()
            try {
                $block=[byte[]]::new(65536)
                while(($n=$stream.ReadAsync($block,0,$block.Length,$timeout.Token).GetAwaiter().GetResult()) -gt 0){
                    if($buffer.Length+$n -gt $Limit){throw 'Object too large.'}
                    $buffer.Write($block,0,$n)
                }
                if($null -ne $result.Content.Headers.ContentLength -and $buffer.Length -ne $result.Content.Headers.ContentLength){
                    throw 'Truncated response.'
                }
                $bytes=$buffer.ToArray()
            } finally {$buffer.Dispose()}
        }
        return @{Status=$status;Bytes=$bytes;Date=$result.Headers.Date}
    } catch { throw "COS $Method failed. Check network, clock and endpoint." }
    finally {
        if($stream){$stream.Dispose()}
        if($result){$result.Dispose()}
        $timeout.Dispose()
        $request.Dispose()
    }
}

function Confirm-ClearBarBytes($Result,[byte[]]$Expected) {
    if($Result.Status -ne 200 -or $Result.Bytes.Length -ne $Expected.Length -or
        (Get-ClearBarCloudHash $Result.Bytes) -cne (Get-ClearBarCloudHash $Expected)){
        throw "Cloud read-back failed (HTTP $($Result.Status))."
    }
}

function Test-ClearBarCloudProbe($Session,[switch]$GuardOnly) {
    $utf8=[Text.Encoding]::UTF8
    $id=[guid]::NewGuid().ToString('N')
    $guard="probes/$id-guard.txt"
    $access="probes/$id-access.txt"
    $first=$utf8.GetBytes('ClearBar probe A')
    $next=$utf8.GetBytes('ClearBar probe B updated')
    $owned=[Collections.Generic.List[string]]::new()
    try {
        if((Invoke-ClearBarCos $Session GET '' -Anonymous).Status -ne 403){throw 'Anonymous listing must be forbidden.'}
        $created=Invoke-ClearBarCos $Session PUT $guard $first -Acl default -CreateOnly
        if($created.Status -ne 200){throw "Probe was not created (HTTP $($created.Status))."}
        $owned.Add($guard)
        if((Invoke-ClearBarCos $Session GET $guard -Anonymous).Status -ne 403){throw 'Private control was readable.'}
        $denied=Invoke-ClearBarCos $Session PUT $guard $next -CreateOnly
        if($denied.Status -ne 409){throw 'Cloud does not enforce exclusive create.'}
        Confirm-ClearBarBytes (Invoke-ClearBarCos $Session GET $guard) $first
        if(!$GuardOnly){
            $created=Invoke-ClearBarCos $Session PUT $access $first -Acl public-read -CreateOnly
            if($created.Status -ne 200){throw "Public test upload failed (HTTP $($created.Status))."}
            $owned.Add($access)
            Confirm-ClearBarBytes (Invoke-ClearBarCos $Session GET $access -Anonymous) $first
            $replaced=Invoke-ClearBarCos $Session PUT $access $next -Acl public-read
            if($replaced.Status -ne 200){throw "Test overwrite failed (HTTP $($replaced.Status))."}
            Confirm-ClearBarBytes (Invoke-ClearBarCos $Session GET $access -Anonymous) $next
            if((Invoke-ClearBarCos $Session GET $guard -Anonymous).Status -ne 403 -or
               (Invoke-ClearBarCos $Session GET '' -Anonymous).Status -ne 403){throw 'Private checks failed.'}
        }
    } finally {
        $owned.Reverse()
        $dirty=$false
        foreach($item in $owned){
            try {
                if((Invoke-ClearBarCos $Session DELETE $item).Status -ne 204 -or
                   (Invoke-ClearBarCos $Session GET $item -Anonymous).Status -notin 403,404 -or
                   (Invoke-ClearBarCos $Session GET $item).Status -ne 404){$dirty=$true}
            } catch {$dirty=$true}
        }
        if($dirty){throw "Check cleanup of probe $id."}
    }
}
