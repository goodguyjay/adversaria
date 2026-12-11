<#
.SYNOPSIS
    Publishes Adversaria and packs it with Velopack into a local release feed.
.PARAMETER Version
    Semver2 version to release, e.g. 1.0.1.
.PARAMETER Rid
    Runtime identifier: win-x64 (default on Windows) or linux-x64 (default elsewhere).
.PARAMETER OutputDir
    Release feed folder. Re-using the same folder across versions is what produces delta packages.
#>
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$Rid = $(if ($IsWindows) { 'win-x64' } else { 'linux-x64' }),
    [string]$OutputDir
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDir) { $OutputDir = Join-Path $root "artifacts/releases/$Rid" }
$publishDir = Join-Path $root "artifacts/publish/$Rid"

# Not "Adversaria": Velopack installs into %LocalAppData%/<packId>, and that folder is where the
# app keeps its config and snapshots. Uninstalling would delete them.
$packId = 'Adversaria.Desktop'

Push-Location $root
try {
    dotnet tool restore | Out-Null
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

    dotnet publish Adversaria.App/Adversaria.App.csproj -c Release -r $Rid --self-contained `
        -p:Version=$Version -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

    $isWin = $Rid.StartsWith('win')
    $mainExe = if ($isWin) { 'Adversaria.App.exe' } else { 'Adversaria.App' }
    $vpkArgs = @(
        'pack', '--packId', $packId, '--packVersion', $Version, '--packDir', $publishDir,
        '--mainExe', $mainExe, '--packTitle', 'Adversaria', '--outputDir', $OutputDir
    )
    if ($isWin) { $vpkArgs += @('--icon', (Join-Path $root 'Adversaria.App/Assets/avalonia-logo.ico')) }

    # Packing a Linux release from Windows needs the [linux] directive.
    if ($Rid.StartsWith('linux') -and $IsWindows) { $vpkArgs = @('[linux]') + $vpkArgs }

    dotnet tool run vpk @vpkArgs
    if ($LASTEXITCODE -ne 0) { throw 'vpk pack failed' }
    Write-Host "Release feed: $OutputDir"
}
finally { Pop-Location }
