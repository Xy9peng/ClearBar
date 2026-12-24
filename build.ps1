# 2026/12/24 14:09:53  Xy9peng  在程序和测试中包含诊断、配色与过渡界面模块。
# 2026/12/24 11:52:13  Xy9peng  在同一程序和回归测试中编译版本校验及安装逻辑。
# 2026/12/24 10:08:00  Xy9peng  桌面版编入控制台和本地主题，可选注入公开反馈端点，源码不保存部署信息。
# 2026/12/23 17:57:18  Xy9peng  压缩内嵌界面词表并编译媒体和通知模块。
# 2026/12/23 12:50:48  Xy9peng  独立编译整条前景和异常退出保护。
# 2026/12/23 12:01:10  Xy9peng  将局部材质与主程序编入同一程序集。
# 2026/12/23 11:19:57  Xy9peng  可选原生 XAML 回归测试，仅测试程序引用系统元数据。
# 2026/12/23 10:33:11  Xy9peng  使用系统 UI 自动化库检查任务栏按钮边界。
# 2026/12/23 10:18:56  Xy9peng  支持只生成候选文件与 MSIX 专用构建。
# 2026/12/23 09:53:15  Xy9peng  仅依赖本机 .NET Framework，先测试候选文件再替换现有程序。
param([switch]$CandidateOnly,[switch]$Msix,[switch]$TestXaml,[switch]$CompositeOnly,[switch]$TestDiagnostics)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'bin'))
    $renderer=@()
    if(!$Msix -and !$CompositeOnly){
        & .\native\build.ps1 -Test:($TestXaml -or $TestDiagnostics) -Fixture:$TestDiagnostics
        $renderer=@('/resource:bin\ClearBar.Xaml.dll,ClearBar.Xaml.dll','/define:TASKBAR_XAML')
    }
    # 桌面程序与测试共用一份压缩语言表，无需部署外部资源。
    $output=[IO.File]::Create("$PSScriptRoot\bin\Languages.gz")
    try {
        $zip=[IO.Compression.GZipStream]::new($output,[IO.Compression.CompressionMode]::Compress)
        try {
            $data=[IO.File]::ReadAllBytes("$PSScriptRoot\Languages.txt")
            $zip.Write($data,0,$data.Length)
        } finally { $zip.Dispose() }
    } finally { $output.Dispose() }
    $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $csc /nologo /codepage:65001 /out:Icon.exe Icon.cs
    if($LASTEXITCODE){throw 'Icon build failed'}
    & .\Icon.exe
    if($LASTEXITCODE){throw 'Icon generation failed'}
    $wpf = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF"
    $flavor=if($Msix){'/define:MSIX'}else{'/define:PORTABLE'}
    $desktop='/reference:WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll,System.Runtime.Serialization.dll,Microsoft.CSharp.dll'
    $composition=@("/lib:$env:windir\System32\WinMetadata",
        '/reference:Windows.Foundation.winmd,Windows.UI.winmd,Windows.System.winmd,Windows.Graphics.winmd',
        '/reference:System.Numerics.dll,System.Numerics.Vectors.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll')
    $endpoint=@()
    if($env:CLEARBAR_FEEDBACK_URL){
        if($env:CLEARBAR_FEEDBACK_URL -cnotmatch '^https://script\.google\.com/macros/s/[A-Za-z0-9_-]+/exec$'){throw 'Invalid feedback endpoint'}
        [IO.File]::WriteAllText("$PSScriptRoot\bin\Feedback.url",$env:CLEARBAR_FEEDBACK_URL)
        $endpoint=@('/resource:bin\Feedback.url,Feedback.url')
    }
    $shared=@('Diagnostics.cs','Upgrade.cs','Scenes.cs','Feedback.cs','Attachments.cs','NoticeHistory.cs','NativeTaskbar.cs','LoginStartup.cs','Probe.cs','Recovery.cs','Engine.cs','Segments.cs','GapMaterial.cs',
        'TaskbarLayer.cs','TaskbarGuard.cs','Locale.cs','Motion.cs','Updates.cs','NewsAlerts.cs','/resource:bin\Languages.gz,Languages.gz',
        '/resource:Panel.xaml,Panel.xaml','/reference:PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll')
    & $csc /nologo /codepage:65001 /utf8output $flavor /lib:$wpf $desktop @composition @renderer /target:winexe /platform:x64 /optimize+ /out:bin\ClearBar.exe /win32icon:ClearBar.ico /win32manifest:app.manifest App.cs Console.cs Appearance.cs @endpoint @shared
    if($LASTEXITCODE){throw 'ClearBar build failed'}
    $native=@()
    if($TestXaml) {
        $native=@('/define:NATIVE_XAML','/win32manifest:app.manifest',"/lib:$env:windir\System32\WinMetadata",
            '/reference:Windows.Storage.winmd,Windows.Foundation.winmd,Windows.UI.winmd,Windows.UI.Xaml.winmd,Windows.System.winmd,Windows.Graphics.winmd,Windows.ApplicationModel.winmd',
            '/reference:System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.WindowsRuntime.UI.Xaml.dll,System.Runtime.InteropServices.WindowsRuntime.dll',
            'XamlAppearance.cs')
    }
    & $csc /nologo /codepage:65001 /utf8output /lib:$wpf $desktop /platform:x64 /out:Tests.exe @composition @renderer @shared Tests.cs @native
    if($LASTEXITCODE){throw 'Test build failed'}
    if($TestXaml) {
        & .\Tests.exe --candidate --native
    } else {
        & .\Tests.exe --candidate
    }
    if($LASTEXITCODE){throw 'Tests failed'}
    if($TestDiagnostics){
        if(!$renderer.Count){throw 'Diagnostics tests require the native desktop build'}
        & $csc /nologo /codepage:65001 /utf8output /lib:$wpf $desktop /platform:x64 /out:obj\Fixture.exe @composition @shared native\Fixture.cs
        if($LASTEXITCODE){throw 'Diagnostics fixture build failed'}
        & .\obj\Fixture.exe
        if($LASTEXITCODE){throw "Owned island diagnostics failed ($LASTEXITCODE)"}
    }
    $candidate=Join-Path $PSScriptRoot 'bin\ClearBar.exe'
    if($CandidateOnly -or $Msix) {
        Get-FileHash -Algorithm SHA256 $candidate
        return
    }
    $target=Join-Path $PSScriptRoot 'ClearBar.exe'
    if(Test-Path -LiteralPath $target) {
        [IO.File]::Replace($candidate,$target,[System.Management.Automation.Language.NullString]::Value)
    } else {
        [IO.File]::Move($candidate,$target)
    }
    Get-FileHash -Algorithm SHA256 $target
} finally { Pop-Location }
