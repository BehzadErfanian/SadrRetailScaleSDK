$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$folder = Join-Path $root 'Libraries'
$manifest = Join-Path $folder 'SHA256SUMS-approved.txt'
$names = @('SadrScaleSDK.dll','SadrCommunicationDiagnostics.dll')
if (Test-Path -LiteralPath (Join-Path $folder 'SibeSadrServer.SadrGroup.ir.dll')) { throw 'Internal engine is forbidden in Developer staging.' }
if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw 'Stage the approved protected pair first.' }
$expected = @{}
foreach ($line in Get-Content -LiteralPath $manifest -Encoding ASCII) {
    if ($line -notmatch '^([a-fA-F0-9]{64})\s+\*(.+)$') { throw 'Invalid approved manifest.' }
    $name = $Matches[2]
    if ($names -notcontains $name -or $expected.ContainsKey($name)) { throw "Unexpected manifest entry: $name" }
    $expected[$name] = $Matches[1].ToLowerInvariant()
}
foreach ($name in $names) {
    $path = Join-Path $folder $name
    if (!$expected.ContainsKey($name) -or !(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing approved DLL: $name" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant() -ne $expected[$name]) { throw "Unapproved DLL: $name" }
}
Write-Host 'Approved protected library hashes verified.'
