param([ValidateSet('Debug','Release')][string]$Configuration='Release',[string]$MsBuildPath='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
& (Join-Path $PSScriptRoot 'Verify-Libraries.ps1')
foreach($name in @('SibeSadrServer.SadrGroup.ir.dll','SadrCommunicationDiagnostics.dll')){
    if(!(Test-Path -LiteralPath (Join-Path $root "Libraries\$name"))){throw "Stage approved DLL first: $name"}
}
$msbuild=Get-Command msbuild.exe -ErrorAction SilentlyContinue
if($MsBuildPath){$exe=(Resolve-Path -LiteralPath $MsBuildPath).Path}elseif($msbuild){$exe=$msbuild.Source}else{
    $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if(!(Test-Path $vswhere)){throw 'Install Visual Studio Build Tools and .NET Framework 4.8 targeting pack.'}
    $exe=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
}
if(!$exe){throw 'MSBuild not found.'}
& $exe (Join-Path $root 'SadrRetailScaleSDK.sln') /m /t:Rebuild "/p:Configuration=$Configuration" '/p:Platform=Any CPU'
if($LASTEXITCODE -ne 0){throw "Build failed: $LASTEXITCODE"}
