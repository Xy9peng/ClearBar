# 2026/12/28 10:44:53  Xy9peng  双渠道支持第二把清单公钥，Actions 复用本地配置校验。
# 直接运行时仅检查两份配置，不编译、不联网、不打印值。构建时由脚本显式选择渠道。
function Get-ClearBarConfigDirectory {
    if($env:CLEARBAR_CONFIG_DIR) {
        if(![IO.Path]::IsPathFullyQualified($env:CLEARBAR_CONFIG_DIR)) {
            throw 'CLEARBAR_CONFIG_DIR must be an absolute directory.'
        }
        return $env:CLEARBAR_CONFIG_DIR
    }
    $root=Split-Path -Parent $PSScriptRoot
    $external=Join-Path (Split-Path -Parent $root) 'ClearBar-config'
    $internal=Join-Path $root 'local'
    if(Test-Path -LiteralPath $external -PathType Container) {
        if((Test-Path -LiteralPath "$internal\github.release.json") -or
           (Test-Path -LiteralPath "$internal\store.release.json")) {
            throw 'Multiple release directories. Choose one with CLEARBAR_CONFIG_DIR.'
        }
        return $external
    }
    return $internal
}

function Assert-ClearBarCloudOrigin([string]$Origin) {
    if($Origin -cnotmatch '\Ahttps://[a-z0-9][a-z0-9-]{0,48}-[0-9]{5,12}\.cos\.ap-shanghai\.myqcloud\.com\z'){
        throw 'Expected a Shanghai COS HTTPS origin without a path or query.'
    }
}

# 单独白名单解析可选的分发配置。禁止把 JSON 原文、签名私钥、查询参数和其他渠道配置嵌入程序。
function Get-ClearBarDeliveryResource([string]$Channel,$Value) {
    $fields=@{}
    foreach($entry in $Value.EnumerateObject()){
        if($entry.Name -cnotin 'origin','modulus','secondaryModulus','feeds' -or $fields.ContainsKey($entry.Name)){throw 'Invalid field'}
        $fields[$entry.Name]=$entry.Value.GetString()
    }
    Assert-ClearBarCloudOrigin $fields.origin
    if(!$fields.modulus -or !$fields.feeds -or $fields.feeds -cnotmatch '\Ar?n?p?\z' -or
       ($Channel -ceq 'store' -and $fields.feeds -cne 'n')){throw 'Invalid fields'}
    $pins=@($fields.modulus)
    if($fields.ContainsKey('secondaryModulus')){
        if(!$fields.secondaryModulus -or $fields.secondaryModulus -ceq $fields.modulus){throw 'Expected two distinct public keys'}
        $pins+=$fields.secondaryModulus
    }
    foreach($pin in $pins){
        if($pin -cnotmatch '\A[A-Za-z0-9+/]{512}\z'){throw 'Invalid public key'}
        $bytes=[Convert]::FromBase64String($pin)
        if($bytes[0] -lt 128 -or !($bytes[-1] -band 1)){throw 'Invalid public key'}
    }
    return ($fields.origin,($pins -join ','),$fields.feeds -join '|')
}

function Get-ClearBarReleaseConfig([switch]$Msix,[switch]$UseLocalConfig) {
    $channel=if($Msix){'store'}else{'github'}
    if($UseLocalConfig) {
        if($PSVersionTable.PSVersion.Major -lt 7){throw 'Release profiles require PowerShell 7.'}
        $file=Join-Path (Get-ClearBarConfigDirectory) "$channel.release.json"
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $channel.release.json"}
        $keys=if($Msix){'channel','identity','publisher','publisherDisplayName','feedbackUrl'}
              else{'channel','feedbackUrl','countUrl'}
        $settings=@{}
        $delivery=$null
        $doc=$null
        try {
            # 拒绝重复、拼错及跨渠道字段。解析失败时不将原文写入构建日志。
            $fileInfo=Get-Item -LiteralPath $file
            if($fileInfo.Length -gt 16384 -or $fileInfo.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid file'}
            $doc=[Text.Json.JsonDocument]::Parse([IO.File]::ReadAllText($file))
            foreach($entry in $doc.RootElement.EnumerateObject()) {
                if($entry.Name -ceq 'feedbackChinaUrl'){
                    if($settings.ContainsKey('feedbackChinaUrl')){throw 'Duplicate feedback route'}
                    $settings.feedbackChinaUrl=$entry.Value.GetString()
                    if(!$settings.feedbackChinaUrl){throw 'Empty feedback route'}
                    continue
                }
                if($entry.Name -ceq 'delivery'){
                    if($delivery){throw 'Duplicate delivery'}
                    $delivery=Get-ClearBarDeliveryResource -Channel $channel -Value $entry.Value
                    continue
                }
                $value=$entry.Value.GetString()
                if($entry.Name -cnotin $keys -or $settings.ContainsKey($entry.Name) -or
                   [string]::IsNullOrWhiteSpace($value) -or $value.Trim() -cne $value -or $value -match '\p{Cc}') {
                    throw 'Invalid field'
                }
                $settings[$entry.Name]=$value
            }
            if($settings.Count -ne ($keys.Count+[int]$settings.ContainsKey('feedbackChinaUrl')) -or $settings.channel -cne $channel){throw 'Incorrect profile'}
            if($delivery){$settings.delivery=$delivery}
            if($Msix -and ($settings.identity -cnotmatch '\A[A-Za-z0-9.-]{3,50}\z' -or
               !$settings.publisher.StartsWith('CN=') -or $settings.publisher.Length -le 3)) {
                throw 'Invalid package identity'
            }
        } catch {
            throw "Invalid $channel.release.json. Check the fields against build/config/$channel.example.json."
        } finally {
            if($doc){$doc.Dispose()}
        }
    } elseif($Msix) {
        $settings=@{channel='store';feedbackUrl=$env:CLEARBAR_STORE_FEEDBACK_URL}
    } else {
        $settings=@{channel='github';feedbackUrl=$env:CLEARBAR_FEEDBACK_URL;countUrl=$env:CLEARBAR_COUNT_URL}
        # 只读取桌面分流的公开字段。手动工作流必须配置完整，普通源码构建仍允许省略。
        if($env:CLEARBAR_DELIVERY_JSON){
            $doc=$null
            try {
                if($env:CLEARBAR_DELIVERY_JSON.Length -gt 4096){throw 'Invalid size'}
                $doc=[Text.Json.JsonDocument]::Parse($env:CLEARBAR_DELIVERY_JSON)
                $settings.delivery=Get-ClearBarDeliveryResource 'github' $doc.RootElement
            } catch {throw 'Invalid desktop delivery variable.'}
            finally {if($doc){$doc.Dispose()}}
        }
    }
    if(!$UseLocalConfig){
        $settings.feedbackChinaUrl=if($Msix){$env:CLEARBAR_STORE_FEEDBACK_CN_URL}else{$env:CLEARBAR_FEEDBACK_CN_URL}
    }
    if($settings['feedbackChinaUrl'] -and $settings['feedbackChinaUrl'] -cnotmatch '\Ahttps://(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}/v1/feedback\z'){
        throw 'Invalid domestic feedback endpoint.'
    }
    foreach($url in $settings['feedbackUrl'],$settings['countUrl']) {
        if($url -and $url -cnotmatch '\Ahttps://script\.google\.com/macros/s/[A-Za-z0-9_-]+/exec\z') {
            throw "Invalid $channel endpoint."
        }
    }
    if($settings['countUrl'] -and $settings['countUrl'] -ceq $settings.feedbackUrl) {
        throw 'Feedback and count endpoints must differ.'
    }
    return $settings
}

if($MyInvocation.InvocationName -ne '.') {
    $ErrorActionPreference='Stop'
    $dir=Get-ClearBarConfigDirectory
    foreach($channel in 'github','store') {
        if(Test-Path -LiteralPath "$dir\$channel.release.json" -PathType Leaf) {
            $null=Get-ClearBarReleaseConfig -Msix:($channel -eq 'store') -UseLocalConfig
            Write-Output "$channel release profile OK"
        } else {
            Write-Output "$channel release profile missing (development builds available)"
        }
    }
}
