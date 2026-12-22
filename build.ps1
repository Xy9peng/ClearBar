$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $zip = 'TranslucentTB-portable-x64.zip'
    if (!(Test-Path -LiteralPath $zip)) {
        Invoke-WebRequest -UseBasicParsing 'https://github.com/TranslucentTB/TranslucentTB/releases/download/2026.4/TranslucentTB-portable-x64.zip' -OutFile $zip
    }
    if ((Get-FileHash -Algorithm SHA256 $zip).Hash -ne '7c0007cc1a1a1f6a3124fee3551fc3653a301d3162aeba78ed9ecf4cdd16aea3') {throw 'Unexpected upstream SHA-256'}
    $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $csc /nologo /out:Icon.exe Icon.cs
    if($LASTEXITCODE){throw 'Icon build failed'}
    & .\Icon.exe
    if($LASTEXITCODE){throw 'Icon generation failed'}
    & $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:ClearBar.exe /win32icon:ClearBar.ico /win32manifest:app.manifest /resource:TranslucentTB-portable-x64.zip,portable.zip /resource:GPL-3.0.md,GPL /reference:System.IO.Compression.dll App.cs Probe.cs Recovery.cs Engine.cs
    if($LASTEXITCODE){throw 'ClearBar build failed'}
    & $csc /nologo /codepage:65001 /platform:x64 /out:Tests.exe /reference:System.IO.Compression.dll /resource:TranslucentTB-portable-x64.zip,portable.zip Tests.cs Probe.cs Recovery.cs Engine.cs
    if($LASTEXITCODE){throw 'Test build failed'}
    & .\Tests.exe
    if($LASTEXITCODE){throw 'Tests failed'}
} finally { Pop-Location }
