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

function Get-ClearBarReleaseConfig([switch]$Msix,[switch]$UseLocalConfig) {
    $channel=if($Msix){'store'}else{'github'}
    if($UseLocalConfig) {
        if($PSVersionTable.PSVersion.Major -lt 7){throw 'Release profiles require PowerShell 7.'}
        $file=Join-Path (Get-ClearBarConfigDirectory) "$channel.release.json"
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $channel.release.json"}
        $keys=if($Msix){'channel','identity','publisher','publisherDisplayName','feedbackUrl'}
              else{'channel','feedbackUrl','countUrl'}
        $settings=@{}
        $doc=$null
        try {
            # 拒绝重复、拼错及跨渠道字段。解析失败时不将原文写入构建日志。
            $doc=[Text.Json.JsonDocument]::Parse([IO.File]::ReadAllText($file))
            foreach($entry in $doc.RootElement.EnumerateObject()) {
                $value=$entry.Value.GetString()
                if($entry.Name -cnotin $keys -or $settings.ContainsKey($entry.Name) -or
                   [string]::IsNullOrWhiteSpace($value) -or $value.Trim() -cne $value -or $value -match '\p{Cc}') {
                    throw 'Invalid field'
                }
                $settings[$entry.Name]=$value
            }
            if($settings.Count -ne $keys.Count -or $settings.channel -cne $channel){throw 'Incorrect profile'}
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
    }
    foreach($url in $settings.feedbackUrl,$settings.countUrl) {
        if($url -and $url -cnotmatch '\Ahttps://script\.google\.com/macros/s/[A-Za-z0-9_-]+/exec\z') {
            throw "Invalid $channel endpoint."
        }
    }
    if($settings.countUrl -and $settings.countUrl -ceq $settings.feedbackUrl) {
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
