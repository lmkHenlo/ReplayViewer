<#
  Builds the Thunderstore package: ReplayViewer-<version>.zip with manifest.json, icon.png, README.md,
  CHANGELOG.md, LICENSE and ReplayViewer.dll at the top level (r2modman puts the DLL in BepInEx/plugins/<package>/).

  Build the DLL first (pwsh ./build.ps1 ...), then:
    pwsh ./package.ps1
#>
param([string]$OutDir = (Join-Path $PSScriptRoot "dist"))
$ErrorActionPreference = 'Stop'

$manifest = Get-Content (Join-Path $PSScriptRoot "thunderstore/manifest.json") -Raw | ConvertFrom-Json
$plugin = Get-Content (Join-Path $PSScriptRoot "src/Integration/Plugin.cs") -Raw
if ($plugin -notmatch 'Version = "([^"]+)"') { throw "Plugin.Version not found." }
if ($Matches[1] -ne $manifest.version_number) { throw "Plugin.Version $($Matches[1]) and manifest version $($manifest.version_number) differ." }
$changelog = Get-Content (Join-Path $PSScriptRoot "CHANGELOG.md") -Raw
if ($changelog -notmatch "## \[$([regex]::Escape($manifest.version_number))\]") { throw "CHANGELOG.md has no entry for $($manifest.version_number)." }

$dll = Join-Path $PSScriptRoot "bin/ReplayViewer.dll"
if (-not (Test-Path $dll)) { throw "Build the DLL first: $dll is missing." }

$stage = Join-Path ([IO.Path]::GetTempPath()) ("replayviewer-package-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $stage | Out-Null
try {
    Copy-Item (Join-Path $PSScriptRoot "thunderstore/manifest.json"), (Join-Path $PSScriptRoot "thunderstore/icon.png"),
              (Join-Path $PSScriptRoot "README.md"), (Join-Path $PSScriptRoot "CHANGELOG.md"), (Join-Path $PSScriptRoot "LICENSE"), $dll -Destination $stage
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
    $zip = Join-Path $OutDir "ReplayViewer-$($manifest.version_number).zip"
    if (Test-Path $zip) { Remove-Item $zip }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
    Write-Host "Packaged $zip"
} finally {
    Remove-Item -Recurse -Force $stage
}
