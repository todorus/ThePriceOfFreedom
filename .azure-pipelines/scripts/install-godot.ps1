<#
.SYNOPSIS
    Downloads the Godot .NET editor for this OS and publishes its path as the pipeline variable GODOT.
#>
param(
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $InstallDir
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/GodotPlatform.ps1"

$platform = Get-GodotPlatform -Version $Version
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null

$archive = Join-Path $InstallDir $platform.EditorAsset
Invoke-Download -Url (Get-GodotReleaseUrl -Version $Version -Asset $platform.EditorAsset) -OutFile $archive

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($archive, $InstallDir, $true)
Remove-Item $archive

$godot = Join-Path $InstallDir $platform.EditorBinary
if (-not (Test-Path $godot)) {
    throw "Godot binary not found at $godot after unpacking $($platform.EditorAsset)."
}
if (-not $IsWindows) {
    chmod +x $godot
}

& $godot --version
if ($LASTEXITCODE -ne 0) { throw "Godot failed to start (exit code $LASTEXITCODE)." }

Write-Host "##vso[task.setvariable variable=GODOT]$godot"
