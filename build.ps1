# 2026/12/23 17:57:18  Xy9peng  压缩内嵌界面词表并编译媒体和通知模块。
# 2026/12/23 12:50:48  Xy9peng  独立编译整条前景和异常退出保护。
# 2026/12/23 12:01:10  Xy9peng  将局部材质与主程序编入同一程序集。
# 2026/12/23 11:19:57  Xy9peng  可选原生 XAML 回归测试，仅测试程序引用系统元数据。
# 2026/12/23 10:33:11  Xy9peng  使用系统 UI 自动化库检查任务栏按钮边界。
# 2026/12/23 10:18:56  Xy9peng  支持只生成候选文件与 MSIX 专用构建。
# 2026/12/23 09:53:15  Xy9peng  仅依赖本机 .NET Framework，先测试候选文件再替换现有程序。
param([switch]$CandidateOnly,[switch]$Msix,[switch]$TestXaml)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'bin'))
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
    $desktop='/reference:WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll,System.Runtime.Serialization.dll'
    $composition=@("/lib:$env:windir\System32\WinMetadata",
        '/reference:Windows.Foundation.winmd,Windows.UI.winmd,Windows.System.winmd,Windows.Graphics.winmd',
        '/reference:System.Numerics.dll,System.Numerics.Vectors.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll')
    & $csc /nologo /codepage:65001 $flavor /lib:$wpf $desktop @composition /reference:PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll /resource:Panel.xaml,Panel.xaml /target:winexe /platform:x64 /optimize+ /out:bin\ClearBar.exe /win32icon:ClearBar.ico /win32manifest:app.manifest App.cs Probe.cs Recovery.cs Engine.cs Segments.cs GapMaterial.cs TaskbarLayer.cs TaskbarGuard.cs /resource:bin\Languages.gz,Languages.gz Locale.cs Motion.cs Updates.cs
    if($LASTEXITCODE){throw 'ClearBar build failed'}
    $native=@()
    if($TestXaml) {
        $native=@('/define:NATIVE_XAML','/win32manifest:app.manifest',"/lib:$env:windir\System32\WinMetadata",
            '/reference:Windows.Storage.winmd,Windows.Foundation.winmd,Windows.UI.winmd,Windows.UI.Xaml.winmd,Windows.System.winmd,Windows.Graphics.winmd,Windows.ApplicationModel.winmd',
            '/reference:System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.WindowsRuntime.UI.Xaml.dll,System.Runtime.InteropServices.WindowsRuntime.dll',
            'XamlAppearance.cs')
    }
    & $csc /nologo /codepage:65001 /lib:$wpf $desktop /platform:x64 /out:Tests.exe @composition /reference:PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll /resource:Panel.xaml,Panel.xaml Tests.cs Probe.cs Recovery.cs Engine.cs Segments.cs GapMaterial.cs TaskbarLayer.cs TaskbarGuard.cs /resource:bin\Languages.gz,Languages.gz Locale.cs Motion.cs Updates.cs @native
    if($LASTEXITCODE){throw 'Test build failed'}
    if($TestXaml) {
        & .\Tests.exe --candidate --native
    } else {
        & .\Tests.exe --candidate
    }
    if($LASTEXITCODE){throw 'Tests failed'}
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
