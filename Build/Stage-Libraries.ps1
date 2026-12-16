param(
    [Parameter(Mandatory=$true)][string]$ProtectedDirectory,
    [Parameter(Mandatory=$true)][string]$ProtectedHashManifest
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$target = Join-Path $root 'Libraries'
$names = @('SadrScaleSDK.dll','SadrCommunicationDiagnostics.dll')
$expected = @{}
foreach ($line in Get-Content -LiteralPath $ProtectedHashManifest -Encoding ASCII) {
    if ($line -match '^([a-fA-F0-9]{64})\s+\*(.+)$') {
        $relative = $Matches[2].Replace('/','\')
        if ($names -contains $relative) {
            if ($expected.ContainsKey($relative)) { throw "Duplicate manifest entry: $relative" }
            $expected[$relative] = $Matches[1].ToLowerInvariant()
        }
    }
}
foreach ($name in $names) {
    $source = Join-Path $ProtectedDirectory $name
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing protected DLL: $name" }
    if (!$expected.ContainsKey($name)) { throw "Missing protected hash: $name" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash.ToLowerInvariant() -ne $expected[$name]) {
        throw "Protected DLL hash mismatch: $name"
    }
}
New-Item -ItemType Directory -Force -Path $target | Out-Null
# A previous internal laboratory staging is not a developer deliverable.
$oldInternal = Join-Path $target 'SibeSadrServer.SadrGroup.ir.dll'
if (Test-Path -LiteralPath $oldInternal) { Remove-Item -LiteralPath $oldInternal -Force }
$manifest = Join-Path $target 'SHA256SUMS-approved.txt'
if (Test-Path $manifest) { Remove-Item -LiteralPath $manifest -Force }
foreach ($name in $names) {
    Copy-Item -LiteralPath (Join-Path $ProtectedDirectory $name) -Destination (Join-Path $target $name) -Force
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $target $name)).Hash.ToLowerInvariant() -ne $expected[$name]) { throw "Staged DLL mismatch: $name" }
}
$names | ForEach-Object { "{0} *{1}" -f $expected[$_], $_ } | Set-Content -LiteralPath $manifest -Encoding ASCII
Write-Host 'Protected DLL pair staged and verified against the supplied approved manifest.'
