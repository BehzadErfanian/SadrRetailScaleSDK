param([Parameter(Mandatory=$true)][string]$SourceDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$target = Join-Path $root 'Libraries'
$names = @('SibeSadrServer.SadrGroup.ir.dll','SadrCommunicationDiagnostics.dll')
foreach ($name in $names) {
    $source = Join-Path $SourceDirectory $name
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing approved DLL: $name" }
}
New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach ($name in $names) {
    Copy-Item -LiteralPath (Join-Path $SourceDirectory $name) -Destination (Join-Path $target $name) -Force
    Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $target $name)
}
Write-Host 'Staged allowlisted DLLs only. Confirm origin and hashes before release.'
