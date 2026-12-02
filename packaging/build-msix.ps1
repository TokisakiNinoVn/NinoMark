<#
.SYNOPSIS
  Builds the NinoMark .msix package for the Microsoft Store.

.EXAMPLE
  .\packaging\build-msix.ps1 `
    -IdentityName "12345TokisakiNino.NinoMark" `
    -Publisher "CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX" `
    -PublisherDisplayName "Tokisaki Nino"

  Copy the three values from Partner Center > your app > Product management > Product identity.
  The package is written to dist\NinoMark-<version>-x64.msix and can be uploaded on the Packages page.
#>
param(
    [Parameter(Mandatory)][string]$IdentityName,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$PublisherDisplayName,
    [string]$Version,                 # 3-part app version, defaults to <Version> in NinoMark.csproj
    [string]$OutDir = "dist"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $Version) {
    $Version = ([xml](Get-Content src/NinoMark/NinoMark.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version '$Version' must look like 1.2.3" }
$msixVersion = "$Version.0"          # the Store requires the 4th part to be 0

# Locate makeappx.exe in the newest installed Windows SDK
$kits = Join-Path ${env:ProgramFiles(x86)} "Windows Kits/10/bin"
$makeappx = Get-ChildItem (Join-Path $kits "*/x64/makeappx.exe") -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1
if (-not $makeappx) { throw "makeappx.exe not found. Install the Windows 10/11 SDK." }

$publish = Join-Path $root "out/msix-publish"
$stage = Join-Path $root "out/msix-stage"
Remove-Item $publish, $stage -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "==> Publishing NinoMark $Version (self-contained, win-x64)"
dotnet publish src/NinoMark/NinoMark.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None -p:DebugSymbols=false -p:Version=$Version -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

Write-Host "==> Staging package layout"
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item (Join-Path $publish "NinoMark.exe") $stage
Copy-Item (Join-Path $root "packaging/msix/Assets") (Join-Path $stage "Assets") -Recurse

$esc = { param($s) [System.Security.SecurityElement]::Escape($s) }
$manifest = Get-Content (Join-Path $root "packaging/msix/AppxManifest.template.xml") -Raw
$manifest = $manifest.Replace("{{IDENTITY_NAME}}", (& $esc $IdentityName)).
    Replace("{{PUBLISHER}}", (& $esc $Publisher)).
    Replace("{{PUBLISHER_DISPLAY_NAME}}", (& $esc $PublisherDisplayName)).
    Replace("{{VERSION}}", $msixVersion)
[System.IO.File]::WriteAllText((Join-Path $stage "AppxManifest.xml"), $manifest, (New-Object System.Text.UTF8Encoding($false)))

New-Item -ItemType Directory -Force $OutDir | Out-Null
$msix = Join-Path (Resolve-Path $OutDir) "NinoMark-$Version-x64.msix"
Write-Host "==> Packing $msix"
& $makeappx.FullName pack /d $stage /p $msix /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed" }

Write-Host "Done: $msix"
