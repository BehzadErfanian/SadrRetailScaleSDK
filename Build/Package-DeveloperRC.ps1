param([string]$OutputDirectory = '', [string]$MsBuildPath = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (!$OutputDirectory) { $OutputDirectory = Join-Path $root 'artifacts\Packages' }
# Fresh build verifies approved hashes and runs the smoke test. Archive any
# required local tester logs before this step: Build.ps1 recreates bin/obj.
& (Join-Path $PSScriptRoot 'Build.ps1') -Configuration Release -MsBuildPath $MsBuildPath
& (Join-Path $PSScriptRoot 'Verify-Libraries.ps1')
$smoke = Join-Path $root 'artifacts\DeveloperSmoke.txt'
if (!(Test-Path -LiteralPath $smoke) -or !( (Get-Content -LiteralPath $smoke -Raw).StartsWith('PASS:'))) {
    throw 'Successful developer smoke report required.'
}
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$zip = Join-Path $OutputDirectory "SadrScaleSDK-1.0.0-RC-$stamp.zip"
if (Test-Path -LiteralPath $zip) { throw "Package already exists: $zip" }
$temp = Join-Path ([IO.Path]::GetTempPath()) ('SadrSdkPackage-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    # Exact allowlist: never zip the repository or the full bin directory.
    $files = @(
        'README.md', 'CHANGELOG.md',
        'Documentation\DeveloperEdition_FA.md', 'Documentation\Acceptance_RC_FA.md',
        'Documentation\GettingStarted_FA.md', 'Documentation\APIReference_FA.md',
        'Documentation\MigrationGuide_FA.md', 'Documentation\SalesReception_FA.md',
        'Documentation\CodeExamples_FA.md', 'Documentation\TesterGuide_FA.md', 'Documentation\Troubleshooting_FA.md',
        'Documentation\Images\01-connections.png',
        'Documentation\Images\02-sales.png',
        'Documentation\Images\03-products.png',
        'Documentation\Images\04-hotkeys.png',
        'Documentation\Images\05-parameters.png',
        'Documentation\Images\06-operations.png',
        'Documentation\Images\07-readback.png',
        'Documentation\Images\08-logs.png',
        'Build\Build.ps1', 'Build\Verify-Libraries.ps1', 'Build\Stage-Libraries.ps1', 'Build\Package-DeveloperRC.ps1',
        'Libraries\README.md', 'Libraries\SadrScaleSDK.dll', 'Libraries\SadrCommunicationDiagnostics.dll', 'Libraries\SHA256SUMS-approved.txt',
        'Samples\DirectIntegration.WinForms\DirectIntegration.WinForms.csproj',
        'Samples\DirectIntegration.WinForms\Program.cs', 'Samples\DirectIntegration.WinForms\SampleProducts.cs',
        'Samples\DirectIntegration.WinForms\TesterForm.cs', 'Samples\DirectIntegration.WinForms\TesterForm.Designer.cs',
        'Samples\DirectIntegration.WinForms\TesterForm.resx', 'Samples\DirectIntegration.WinForms\App.config',
        'artifacts\DeveloperSmoke.txt'
    )
    foreach ($relative in $files) {
        $source = Join-Path $root $relative
        if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing package member: $relative" }
        $target = Join-Path $temp $relative
        New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
        Copy-Item -LiteralPath $source -Destination $target
    }
    $testerFolder = Join-Path $temp 'Tester'
    New-Item -ItemType Directory -Path $testerFolder | Out-Null
    $bin = Join-Path $root 'Samples\DirectIntegration.WinForms\bin\Release'
    foreach ($name in @('SadrRetailScaleTester.exe','SadrScaleSDK.dll','SadrCommunicationDiagnostics.dll')) {
        Copy-Item -LiteralPath (Join-Path $bin $name) -Destination $testerFolder
    }
    $config = Join-Path $bin 'SadrRetailScaleTester.exe.config'
    if (Test-Path -LiteralPath $config -PathType Leaf) { Copy-Item -LiteralPath $config -Destination $testerFolder }
    $git = Get-Command git -ErrorAction SilentlyContinue
    $commit = 'not available'
    if ($git) {
        $head = & $git.Source -C $root rev-parse HEAD 2>$null
        if ($LASTEXITCODE -eq 0 -and $head) { $commit = $head }
    }
    @(
        'SADR Scale SDK 1.0.0 RC — NOT a production release',
        'Developer: Behzad Erfanian / SADR Group',
        ('Packaged UTC: ' + [DateTime]::UtcNow.ToString('O')),
        ('Sample repository HEAD: ' + $commit),
        'DLL identity: Libraries/SHA256SUMS-approved.txt',
        'T-PLUS physical testing reported successful; legacy PLUS, scale/load and host database acceptance remain pending.'
    ) | Set-Content -LiteralPath (Join-Path $temp 'RC-STATUS.txt') -Encoding UTF8
    # Manifest of all distributed members, except the manifest itself.
    Get-ChildItem -LiteralPath $temp -Recurse -File | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($temp.Length + 1).Replace('\','/')
        '{0} *{1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
    } | Set-Content -LiteralPath (Join-Path $temp 'SHA256SUMS.txt') -Encoding ASCII
    Compress-Archive -Path (Join-Path $temp '*') -DestinationPath $zip -CompressionLevel Optimal
    $hash = Get-FileHash -LiteralPath $zip -Algorithm SHA256
    ('{0} *{1}' -f $hash.Hash.ToLowerInvariant(), (Split-Path $zip -Leaf)) |
        Set-Content -LiteralPath ($zip + '.sha256') -Encoding ASCII
    Write-Host "RC package created (not published): $zip" -ForegroundColor Green
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
