param([ValidateSet('Debug','Release')][string]$Configuration='Release',[string]$MsBuildPath='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
& (Join-Path $PSScriptRoot 'Verify-Libraries.ps1')
foreach($name in @('SadrScaleSDK.dll','SadrCommunicationDiagnostics.dll')){
    if(!(Test-Path -LiteralPath (Join-Path $root "Libraries\$name"))){throw "Stage approved DLL first: $name"}
}
$msbuild=Get-Command msbuild.exe -ErrorAction SilentlyContinue
if($MsBuildPath){$exe=(Resolve-Path -LiteralPath $MsBuildPath).Path}elseif($msbuild){$exe=$msbuild.Source}else{
    $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if(!(Test-Path $vswhere)){throw 'Install Visual Studio Build Tools and .NET Framework 4.8 targeting pack.'}
    $exe=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
}
if(!$exe){throw 'MSBuild not found.'}
$sample = Join-Path $root 'Samples\DirectIntegration.WinForms'
# Remove prior build output that may contain the internal assembly.
foreach ($folder in @('bin','obj')) {
    $target = Join-Path $sample $folder
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
}
# Build the sole consumer project directly. Visual Studio may rewrite the local
# solution platform mappings; they are not needed for this reproducible build.
$project = Join-Path $sample 'DirectIntegration.WinForms.csproj'
& $exe $project /m /t:Rebuild "/p:Configuration=$Configuration" '/p:Platform=AnyCPU'
if($LASTEXITCODE -ne 0){throw "Build failed: $LASTEXITCODE"}

# Exercise the exact protected DLLs copied to the consumer output.
$out = Join-Path $sample "bin\$Configuration"
foreach ($name in @('SadrScaleSDK.dll','SadrCommunicationDiagnostics.dll')) {
    $source = Join-Path $root "Libraries\$name"
    $target = Join-Path $out $name
    if (!(Test-Path -LiteralPath $target) -or (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash) {
        throw "Consumer output does not match the approved pair: $name"
    }
}
if (Test-Path -LiteralPath (Join-Path $out 'SibeSadrServer.SadrGroup.ir.dll')) { throw 'Internal DLL present in consumer output.' }
$reportDir = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force -Path $reportDir | Out-Null
$report = Join-Path $reportDir 'DeveloperSmoke.txt'
if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report -Force }
$tester = Join-Path $out 'SadrRetailScaleTester.exe'
$process = Start-Process -FilePath $tester -ArgumentList @('--smoke', ('"{0}"' -f $report)) -PassThru
if (!$process.WaitForExit(45000)) {
    try { $process.Kill(); $process.WaitForExit() } catch { }
    throw 'Developer tester smoke timed out.'
}
if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report }
if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $report)) { throw "Developer tester smoke failed: $($process.ExitCode)" }
Write-Host "Developer test application: $tester"
