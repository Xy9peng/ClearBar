#requires -Version 7.0
param([int]$Rounds=3)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root ("obj\race-"+[guid]::NewGuid().ToString("N").Substring(0,8))
New-Item -ItemType Directory -Path $work|Out-Null
foreach($name in 'src','tests','build','build.ps1','LICENSE'){
    Copy-Item -LiteralPath "$root\$name" -Destination $work -Recurse
}
function Edit-RaceCopy([string]$Name,[string]$Before,[string]$After){
    $p=Join-Path $work $Name
    $text=[IO.File]::ReadAllText($p)
    if(!$text.Contains($Before)){throw "Missing anchor $Name"}
    [IO.File]::WriteAllText($p,$text.Replace($Before,$After))
}
Edit-RaceCopy src/Engine.cs 'Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearBar")' 'Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Race")'
Edit-RaceCopy build.ps1 'tests\Tests.cs tests\RenderTraceTests.cs' 'tests\Tests.cs tests\RenderTraceTests.cs tests\LogRace.cs'
Edit-RaceCopy tests/Tests.cs 'if(args.Length==3 && args[0]=="--delivery-fixtures")' 'if(args.Length==0 || (args.Length==1 && (args[0]=="1" || args[0]=="2" || args[0]=="3")))return LogRace.Run(args);if(args.Length==3 && args[0]=="--delivery-fixtures")'
$log=& pwsh -NoProfile -File "$work\build.ps1" -CandidateOnly -CompositeOnly 2>&1
if($LASTEXITCODE){$log|Where-Object {$_ -notmatch "^OK "}|Select-Object -First 15;throw "build failed"}
$failed=0
for($r=1;$r -le $Rounds;$r++){
    $dir=New-Item -ItemType Directory -Path "$work\R$r"
    Copy-Item -LiteralPath "$work\artifacts\github\obj\Tests.exe" -Destination $dir
    & "$dir\Tests.exe"
    if($LASTEXITCODE){$failed++}
}
if($failed){throw "$failed of $Rounds rounds failed"}
