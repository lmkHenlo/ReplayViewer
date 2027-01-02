<#
  Builds the package for r2modman, Thunderstore and GitHub: lmkHenlo-ReplayViewer-<version>.zip with manifest.json, icon.png, README.md (the one for players, in thunderstore),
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
# The manifest and BepInEx take numbers only. The whole version, such as 0.1.0-beta.1, is in the zip's name and the changelog.
$release = $manifest.version_number
if ($plugin -match 'Release = Version \+ "([^"]*)"') { $release += $Matches[1] }
$changelog = Get-Content (Join-Path $PSScriptRoot "CHANGELOG.md") -Raw
if ($changelog -notmatch "(?m)^## \[$([regex]::Escape($release))\] - \d{4}-\d\d-\d\d\s*$") { throw "CHANGELOG.md has no entry for $release with the day of its release." }

$dll = Join-Path $PSScriptRoot "bin/ReplayViewer.dll"
if (-not (Test-Path $dll)) { throw "Build the DLL first: $dll is missing." }
# A build for trying things out has a label, which build.sh writes into it as an attribute: 1, 0, the length of its key, and the key.
$bytes = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($dll))
if ($bytes.Contains("$([char]1)$([char]0)$([char]9)TestBuild")) { throw "$dll is a test build. Build it again without DEV and DEV_LABEL." }
$newest = Get-ChildItem -Recurse -Filter *.cs (Join-Path $PSScriptRoot "src") | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
if ((Get-Item $dll).LastWriteTimeUtc -lt $newest.LastWriteTimeUtc) { throw "$dll is older than $($newest.Name). Build it again." }

$stage = Join-Path ([IO.Path]::GetTempPath()) ("replayviewer-package-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $stage | Out-Null
try {
    Copy-Item (Join-Path $PSScriptRoot "thunderstore/manifest.json"), (Join-Path $PSScriptRoot "thunderstore/icon.png"),
              (Join-Path $PSScriptRoot "thunderstore/README.md"), (Join-Path $PSScriptRoot "CHANGELOG.md"), (Join-Path $PSScriptRoot "LICENSE"), $dll -Destination $stage
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
    $zip = Join-Path $OutDir "lmkHenlo-ReplayViewer-$release.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
    Write-Host "Packaged $zip"
} finally {
    Remove-Item -Recurse -Force $stage
}
