# 2026/12/27 18:42:43  Xy9peng  将原生测试入口改为独立编译，支持仅编译和链接的自动检查。
# 2026/12/25 09:43:43  Xy9peng  原生组件从 src 读取，仅测试构建引入独立宿主和测试头文件。
# MSVC x64 + Windows 11 SDK (C++/WinRT). Run from an x64 developer shell.
param([switch]$Test,[switch]$Fixture,[switch]$CompileTestsOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$oldPath=$env:Path
$oldInclude=$env:INCLUDE
$oldLib=$env:LIB
Push-Location $root
try {
    if($CompileTestsOnly -and ($Test -or $Fixture)){throw 'CompileTestsOnly cannot be combined with Test or Fixture'}
    # Local toolsets are opt-in. Never run a compiler from an untrusted checkout.
    if($env:CLEARBAR_TOOLSET){
        $local=(Resolve-Path -LiteralPath $env:CLEARBAR_TOOLSET).Path
        $vc=(Get-ChildItem -LiteralPath "$local\Contents\VC\Tools\MSVC" -Directory |
            Sort-Object Name -Descending | Select-Object -First 1).FullName
        $inc=(Get-ChildItem -LiteralPath "$local\c\Include" -Directory |
            Sort-Object Name -Descending | Select-Object -First 1).FullName
        $sdk=Split-Path -Leaf $inc
        $env:PATH="$vc\bin\Hostx64\x64;$local\c\bin\$sdk\x64;$oldPath"
        $env:INCLUDE="$vc\include;$inc\ucrt;$inc\shared;$inc\um;$inc\winrt;$inc\cppwinrt"
        $env:LIB="$vc\lib\x64;$local\c\ucrt\x64;$local\c\um\x64"
    }
    if(!(Get-Command cl.exe -ErrorAction SilentlyContinue)){
        $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        if(Test-Path -LiteralPath $vswhere){
            $vs=& $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
            if($vs){
                $vc=(Get-ChildItem -LiteralPath "$vs\VC\Tools\MSVC" -Directory | Sort-Object Name -Descending | Select-Object -First 1).FullName
                $kit=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
                $sdk=(Get-ChildItem -LiteralPath "$kit\Include" -Directory | Where-Object {
                    Test-Path -LiteralPath "$($_.FullName)\cppwinrt\winrt\Windows.UI.Xaml.h"
                } | Sort-Object Name -Descending | Select-Object -First 1).Name
                $inc="$kit\Include\$sdk"
                $env:PATH="$vc\bin\Hostx64\x64;$kit\bin\$sdk\x64;$oldPath"
                $env:INCLUDE="$vc\include;$inc\ucrt;$inc\shared;$inc\um;$inc\winrt;$inc\cppwinrt"
                $env:LIB="$vc\lib\x64;$kit\Lib\$sdk\ucrt\x64;$kit\Lib\$sdk\um\x64"
            }
        }
    }
    if(!(Get-Command cl.exe -ErrorAction SilentlyContinue)){
        throw 'Open an x64 VS developer shell with a Windows 11 SDK or use -CompositeOnly.'
    }
    $obj='artifacts\github\obj'
    $bin='artifacts\github\bin'
    [void][IO.Directory]::CreateDirectory("$root\$obj")
    [void][IO.Directory]::CreateDirectory("$root\$bin")
    $opt=@('/nologo','/std:c++20','/EHsc','/utf-8','/permissive-','/W4','/MT','/O1','/Gy',
        # Do not embed the SDK or developer's absolute source paths in the DLL.
        '/DWINRT_NO_SOURCE_LOCATION','/DUNICODE','/D_UNICODE','/DWIN32_LEAN_AND_MEAN','/DNOMINMAX','/guard:cf',
        '/D_WIN32_WINNT=0x0A00','/DNTDDI_VERSION=0x0A00000C')
    $libs=@('/link','/MACHINE:X64','/DYNAMICBASE','/NXCOMPAT','/GUARD:CF','/OPT:REF','/OPT:ICF','/INCREMENTAL:NO',
        'WindowsApp.lib','User32.lib','Ole32.lib','OleAut32.lib','RuntimeObject.lib')
    if(!$CompileTestsOnly){
        & cl.exe @opt /LD src\Native\Taskbar.cpp "/Fo$obj\Taskbar.obj" "/Fe$bin\ClearBar.Xaml.dll" @libs /DEF:src\Native\Taskbar.def "/IMPLIB:$obj\ClearBar.Xaml.lib"
        if($LASTEXITCODE){throw 'Taskbar XAML build failed'}
    }
    if($Test -or $CompileTestsOnly){
        # Keep test objects separate. Hosted runners compile and link the tests without opening a desktop.
        [void][IO.Directory]::CreateDirectory("$root\$obj\NativeTests")
        & cl.exe @opt /DCLEARBAR_TEST src\Native\Taskbar.cpp tests\Native\Tests.cpp "/Fo$obj\NativeTests\" "/Fe$obj\NativeTests.exe" @libs /MANIFEST:EMBED /MANIFESTINPUT:src\app.manifest
        if($LASTEXITCODE){throw 'Native test build failed'}
        & cl.exe @opt /DCLEARBAR_TEST tests\Native\TrayTests.cpp "/Fo$obj\NativeTests\TrayTests.obj" "/Fe$obj\TrayTests.exe" @libs /MANIFEST:EMBED /MANIFESTINPUT:src\app.manifest
        if($LASTEXITCODE){throw 'Native tray test build failed'}
        if($Test){
            & ".\$obj\TrayTests.exe"
            if($LASTEXITCODE){throw 'Native tray tests failed'}
            & ".\$obj\NativeTests.exe"
            if($LASTEXITCODE){throw 'Native taskbar brush tests failed'}
        }
    }
    if($Fixture){
        & cl.exe @opt /LD /DCLEARBAR_FIXTURE src\Native\Taskbar.cpp "/Fo$obj\Fixture.obj" "/Fe$obj\Fixture.dll" @libs /DEF:tests\Native\Fixture.def "/IMPLIB:$obj\Fixture.lib"
        if($LASTEXITCODE){throw 'XAML test fixture build failed'}
    }
} finally {
    $env:Path=$oldPath
    $env:INCLUDE=$oldInclude
    $env:LIB=$oldLib
    Pop-Location
}
