<#
.SYNOPSIS
    Writes a build number into project.godot as application/config/version, for the export to carry.

.DESCRIPTION
    The start menu shows application/config/version (BuildNumberNode), and the smoke test checks the export logs
    it. The repository holds no version: only the agent's checkout is changed, right before the export, and nothing
    is committed. Replaces config/version in the [application] section, or adds it as that section's first entry.
#>
param(
    [Parameter(Mandatory)][string] $ProjectFile,
    [Parameter(Mandatory)][AllowEmptyString()][string] $BuildNumber
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($BuildNumber)) { throw 'The build number is empty.' }
# The value goes between double quotes in project.godot, which has no escaping we want to rely on.
if ($BuildNumber -match '["\\\r\n]') { throw "The build number '$BuildNumber' contains a quote, backslash or line break." }
if (-not (Test-Path $ProjectFile)) { throw "$ProjectFile does not exist." }

$lines = [System.Collections.Generic.List[string]]::new([string[]](Get-Content -Path $ProjectFile))
$entry = "config/version=""$BuildNumber"""

$section = $lines.IndexOf('[application]')
if ($section -lt 0) { throw "$ProjectFile has no [application] section." }

# The section runs to the next [section] header or the end of the file.
$end = $lines.Count
for ($i = $section + 1; $i -lt $lines.Count; $i++) {
    if ($lines[$i].StartsWith('[')) { $end = $i; break }
}

$existing = -1
for ($i = $section + 1; $i -lt $end; $i++) {
    if ($lines[$i].StartsWith('config/version=')) { $existing = $i; break }
}

if ($existing -ge 0) { $lines[$existing] = $entry }
else {
    # Godot leaves a blank line under each section header.
    $at = $section + 1
    if ($at -lt $end -and $lines[$at] -eq '') { $at++ }
    $lines.Insert($at, $entry)
}

# Godot writes project.godot with LF line endings and a trailing newline.
[System.IO.File]::WriteAllText((Resolve-Path $ProjectFile).Path, ($lines -join "`n") + "`n")
Write-Host "Set application/config/version to '$BuildNumber' in $ProjectFile."
