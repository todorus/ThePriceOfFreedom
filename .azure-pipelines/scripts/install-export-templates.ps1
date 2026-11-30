<#
.SYNOPSIS
    Installs the Godot .NET export templates this OS exports with.

.DESCRIPTION
    The official .tpz holds the templates for every platform (about 1 GB). Only this OS's templates are
    unpacked into -CacheDir, which the pipeline caches between runs. On a cache hit nothing is downloaded.
    The cached templates are then copied to where Godot looks for them.
#>
param(
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $CacheDir
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/GodotPlatform.ps1"

$platform = Get-GodotPlatform -Version $Version
$expectedVersion = "$Version.stable.mono"
$versionFile = Join-Path $CacheDir 'version.txt'

$cached = (Test-Path $versionFile) -and ((Get-Content $versionFile -Raw).Trim() -eq $expectedVersion)
if ($cached) {
    Write-Host "Export templates $expectedVersion found in the cache."
}
else {
    $tpz = Join-Path ([System.IO.Path]::GetTempPath()) "Godot_v$Version-stable_mono_export_templates.tpz"
    Invoke-Download -Url (Get-GodotReleaseUrl -Version $Version -Asset "Godot_v$Version-stable_mono_export_templates.tpz") -OutFile $tpz

    if (Test-Path $CacheDir) { Remove-Item -Recurse -Force $CacheDir }
    New-Item -ItemType Directory -Force -Path $CacheDir | Out-Null

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($tpz)
    try {
        foreach ($entry in $zip.Entries) {
            # Entries are templates/<file>; keep version.txt and the templates this OS exports with.
            if (-not $entry.FullName.StartsWith('templates/') -or $entry.Name -eq '') { continue }
            $name = $entry.Name
            if ($name -ne 'version.txt' -and $name -notmatch $platform.TemplatePattern) { continue }
            Write-Host "  $name"
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $CacheDir $name), $true)
        }
    }
    finally {
        $zip.Dispose()
        Remove-Item $tpz
    }

    if (-not (Test-Path $versionFile)) { throw 'The export templates archive has no templates/version.txt.' }
    $found = (Get-Content $versionFile -Raw).Trim()
    if ($found -ne $expectedVersion) { throw "Export templates are version $found, expected $expectedVersion." }
}

New-Item -ItemType Directory -Force -Path $platform.TemplatesDir | Out-Null
Copy-Item -Path (Join-Path $CacheDir '*') -Destination $platform.TemplatesDir -Force
Write-Host "Installed export templates into $($platform.TemplatesDir):"
Get-ChildItem $platform.TemplatesDir | ForEach-Object { Write-Host "  $($_.Name)" }
