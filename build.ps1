# 2026/12/29 14:17:08  Xy9peng  两种面板主题共用 WPF 布局，移除面板折射助手。
# 2026/12/28 12:52:10  Xy9peng  两个渠道共用显示器设置与渲染调度。
# 2026/12/25 10:16:42  Xy9peng  单独配置统计端点。
# 2026/12/25 09:43:43  Xy9peng  按模块编译桌面端与测试，图标和测试程序放在 obj。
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
param([switch]$CandidateOnly,[switch]$Msix,[switch]$TestXaml,[switch]$CompositeOnly,[switch]$TestDiagnostics,
      [switch]$UseLocalConfig,[switch]$RequireChinaFeedback)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    if(($Msix -or $CompositeOnly) -and ($TestXaml -or $TestDiagnostics)){
        throw 'Native tests require the GitHub native build.'
    }
    . .\build\release-config.ps1
    $settings=Get-ClearBarReleaseConfig -Msix:$Msix -UseLocalConfig:$UseLocalConfig
    if($RequireChinaFeedback -and !$settings['feedbackChinaUrl']){
        throw 'CN feedback required but not configured. Update and notice mirrors do not carry feedback.'
    }
    if(!$settings['feedbackChinaUrl']){
        Write-Output 'CN feedback relay not configured. No domestic feedback route in this build.'
    } else {
        Write-Output 'CN feedback configured. Delivery has not been tested.'
    }
    $bin="artifacts\$($settings.channel)\bin"
    $obj="artifacts\$($settings.channel)\obj"
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\$bin")
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\$obj")
    $renderer=@()
    if(!$Msix -and !$CompositeOnly){
        & .\build\native.ps1 -Test:($TestXaml -or $TestDiagnostics) -Fixture:$TestDiagnostics
        $renderer=@("/resource:$bin\ClearBar.Xaml.dll,ClearBar.Xaml.dll",'/define:TASKBAR_XAML')
    }
    # 桌面程序与测试共用一份压缩语言表，无需部署外部资源。
    $output=[IO.File]::Create("$PSScriptRoot\$obj\Languages.gz")
    try {
        $zip=[IO.Compression.GZipStream]::new($output,[IO.Compression.CompressionMode]::Compress)
        try {
            $data=[IO.File]::ReadAllBytes("$PSScriptRoot\src\UI\Languages.txt")
            $zip.Write($data,0,$data.Length)
        } finally { $zip.Dispose() }
    } finally { $output.Dispose() }
    # 由 WPF 从包资源读取字库，无需安装、解压或写入用户字体目录。
    $fonts=[Resources.ResourceWriter]::new("$PSScriptRoot\$obj\Fonts.resources")
    try {
        foreach($face in 'Medium','Bold') {
            $fonts.AddResource("fonts/$($face.ToLowerInvariant()).ttf",[IO.File]::OpenRead("$PSScriptRoot\src\UI\Fonts\$face.ttf"),$true)
        }
    } finally { $fonts.Dispose() }
    $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $csc /nologo /codepage:65001 "/out:$obj\Icon.exe" build\Icon.cs
    if($LASTEXITCODE){throw 'Icon build failed'}
    & ".\$obj\Icon.exe"
    if($LASTEXITCODE){throw 'Icon generation failed'}
    $wpf = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF"
    $flavor=if($Msix){'/define:MSIX'}else{'/define:PORTABLE'}
    $desktop='/reference:WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll,System.Runtime.Serialization.dll,Microsoft.CSharp.dll,Microsoft.VisualBasic.dll'
    $composition=@("/lib:$env:windir\System32\WinMetadata",
        '/reference:Windows.Foundation.winmd,Windows.UI.winmd,Windows.System.winmd,Windows.Graphics.winmd',
        '/reference:System.Numerics.dll,System.Numerics.Vectors.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll')
    # 显式列出应用与测试共用的模块，避免把本地实验、测试宿主和生成器编入主程序。
    $shared=@(
        'src\Engine.cs','src\Taskbar\DisplayProfiles.cs','src\Taskbar\StartOptions.cs','src\UI\StartEditor.cs','src\MediaHistory.cs','src\ExitCommand.cs','src\LoginStartup.cs','src\Taskbar\WindowPolicy.cs',
        'src\UI\Locale.cs','src\UI\Scenes.cs','src\UI\WindowSettings.cs','src\UI\MediaChooser.cs','src\UI\MediaCovers.cs','src\UI\HelpTips.cs','src\UI\NoticeReader.cs',
        'src\Taskbar\NativeTaskbar.cs','src\Taskbar\RenderTrace.cs','src\Taskbar\Flyouts.cs','src\Taskbar\Probe.cs','src\Taskbar\Recovery.cs',
        'src\Taskbar\Segments.cs','src\Taskbar\GlassEffect.cs','src\Taskbar\Refraction.cs','src\Taskbar\EdgeProjection.cs','src\Taskbar\EdgeWorker.cs','src\Taskbar\LiveEdges.cs',
        'src\UI\GlassPreview.cs','src\UI\PanelTheme.cs','src\UI\PanelLens.cs','src\UI\PanelBackdrop.cs','src\UI\PanelComposition.cs','src\Taskbar\GapMaterial.cs','src\Taskbar\TaskbarLayer.cs',
        'src\Taskbar\TaskbarGuard.cs','src\Taskbar\Motion.cs',
        'src\Updates\Upgrade.cs','src\Updates\NoticeHistory.cs','src\Updates\Updates.cs','src\Updates\NewsAlerts.cs',
        'src\Updates\Delivery.cs','src\Updates\SignedFeed.cs','src\Updates\DeliveryState.cs',
        'src\Feedback\Participation.cs','src\Feedback\Diagnostics.cs','src\Feedback\RuntimeTrace.cs','src\Feedback\Feedback.cs','src\Feedback\FailureReport.cs','src\Feedback\Attachments.cs',
        '/resource:src\UI\Fonts\OFL.txt,ClearBar.Rounded.OFL.txt',"/resource:$obj\Languages.gz,Languages.gz",'/resource:src\UI\Panel.xaml,Panel.xaml',
        '/reference:PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll'
    )
    $ui=@('src\App.cs','src\Taskbar\BarSession.cs','src\UI\Displays.cs','src\UI\FlyoutSettings.cs','src\UI\Console.cs','src\UI\Appearance.cs','src\UI\WindowBehavior.cs')
    $endpoint=@()
    $tempFiles=@()
    try {
        $resources=@{'Feedback.url'=$settings.feedbackUrl;'FeedbackCN.url'=$settings['feedbackChinaUrl']}
        if($settings.delivery){$resources['Delivery.public']=$settings.delivery}
        if(!$Msix){$resources['Count.url']=$settings.countUrl}
        foreach($item in $resources.GetEnumerator()){
            if(!$item.Value){continue}
            $file="$PSScriptRoot\$obj\$($item.Key)"
            $tempFiles+=$file
            [IO.File]::WriteAllText($file,$item.Value)
            $endpoint+="/resource:$obj\$($item.Key),$($item.Key)"
        }
        if(!$Msix){
            # 同版号的独立诊断入口，不依赖面板启动、原生任务栏组件或主进程。
            $appSource=[IO.File]::ReadAllText("$PSScriptRoot\src\App.cs")
            $product=[regex]::Match($appSource,'(?m)^\[assembly: AssemblyInformationalVersion\("([^"]+)"\)\]').Groups[1].Value
            $assembly=[regex]::Match($appSource,'(?m)^\[assembly: AssemblyVersion\("(\d+\.\d+\.\d+\.\d+)"\)\]').Groups[1].Value
            if(!$assembly -or $product -cnotmatch '^\d+\.\d+\.\d{8}\.\d+$'){throw 'Invalid report tool version'}
            [IO.File]::WriteAllLines("$PSScriptRoot\$obj\QuickVersion.cs",[string[]]@(
                '[assembly:System.Reflection.AssemblyVersion("'+$assembly+'")]'
                '[assembly:System.Reflection.AssemblyInformationalVersion("'+$product+'")]'
            ))
            $quick="$bin\特殊情况日志上传反馈点这个.exe"
            $routes=@($endpoint | Where-Object {$_ -match ',Feedback(CN)?\.url$'})
            & $csc /nologo /codepage:65001 /utf8output /lib:$wpf $desktop @composition /target:winexe /platform:x64 /optimize+ "/out:$quick" "/win32icon:$obj\ClearBar.ico" /win32manifest:src\app.manifest @routes @shared "$obj\QuickVersion.cs" src\Feedback\QuickReport.cs
            if($LASTEXITCODE){throw 'ClearBar quick report build failed'}
            # 将本次工具的摘要绑定在桌面主程序中，降级时只移走自己随包安装的文件。
            [IO.File]::WriteAllText("$PSScriptRoot\$obj\QuickReport.sha256",(Get-FileHash -LiteralPath $quick -Algorithm SHA256).Hash)
            $endpoint+="/resource:$obj\QuickReport.sha256,QuickReport.sha256"
        }
        & $csc /nologo /codepage:65001 /utf8output $flavor /lib:$wpf $desktop @composition @renderer "/resource:$obj\Fonts.resources,ClearBar.g.resources" /target:winexe /platform:x64 /optimize+ "/out:$bin\ClearBar.exe" "/win32icon:$obj\ClearBar.ico" /win32manifest:src\app.manifest @ui @endpoint @shared
        if($LASTEXITCODE){throw 'ClearBar build failed'}
    } finally {
        foreach($file in $tempFiles){[IO.File]::Delete($file)}
    }
    $native=@()
    if($TestXaml) {
        $native=@('/define:NATIVE_XAML','/win32manifest:src\app.manifest',"/lib:$env:windir\System32\WinMetadata",
            '/reference:Windows.Storage.winmd,Windows.Foundation.winmd,Windows.UI.winmd,Windows.UI.Xaml.winmd,Windows.System.winmd,Windows.Graphics.winmd,Windows.ApplicationModel.winmd',
            '/reference:System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.WindowsRuntime.UI.Xaml.dll,System.Runtime.InteropServices.WindowsRuntime.dll',
            'tests\Native\XamlAppearance.cs')
    }
    & $csc /nologo /codepage:65001 /utf8output /lib:$wpf $desktop /platform:x64 "/out:$obj\Tests.exe" "/resource:$obj\Fonts.resources,Tests.g.resources" @composition @renderer @shared tests\Tests.cs tests\RenderTraceTests.cs tests\PanelTests.cs tests\GlassTests.cs tests\FailureTests.cs tests\DeliveryTests.cs @native
    if($LASTEXITCODE){throw 'Test build failed'}
    $testArgs=@('--candidate')
    if($TestXaml){$testArgs+='--native'}
    if($Msix){$testArgs+='--store'}
    & ".\$obj\Tests.exe" @testArgs
    if($LASTEXITCODE){throw 'Tests failed'}
    if($TestDiagnostics){
        if(!$renderer.Count){throw 'Diagnostics tests require the native desktop build'}
        & ".\$obj\NativeTests.exe" --flyout-pixels
        if($LASTEXITCODE){throw "Popup glass test failed ($LASTEXITCODE)"}
        & $csc /nologo /codepage:65001 /utf8output /define:TASKBAR_XAML /win32manifest:src\app.manifest /lib:$wpf $desktop /platform:x64 "/out:$obj\LiveGlass.exe" /reference:Windows.Storage.winmd @composition @shared tests\Native\LiveGlass.cs
        if($LASTEXITCODE){throw 'Live glass test build failed'}
        & ".\$obj\LiveGlass.exe"
        if($LASTEXITCODE){throw "Private visual test failed ($LASTEXITCODE)"}
        & $csc /nologo /codepage:65001 /utf8output /define:TASKBAR_XAML /win32manifest:src\app.manifest /lib:$wpf $desktop /platform:x64 "/out:$obj\Fixture.exe" @composition @shared tests\Native\Fixture.cs
        if($LASTEXITCODE){throw 'Diagnostics fixture build failed'}
        & ".\$obj\Fixture.exe"
        if($LASTEXITCODE){throw "Owned island diagnostics failed ($LASTEXITCODE)"}
    }
    $candidate=Join-Path $PSScriptRoot "$bin\ClearBar.exe"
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
