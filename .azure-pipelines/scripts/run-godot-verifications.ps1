<#
.SYNOPSIS
    Runs the headless Godot verification scenes from tests/godot/README.md.

.DESCRIPTION
    Expects the game to be built with -p:RunGodotVerification=true and the project imported. A scene passes
    when Godot exits with 0 and prints its pass marker, so a scene that quits early or crashes without a
    non-zero exit code still fails. Scenes that need a GPU or a display (building lines, nav display capture,
    map click, map options capture) and the fork jolt probe are not run here.
#>
param(
    [string] $Godot = $env:GODOT,
    [string] $ProjectPath = '.',
    [int] $TimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
if (-not $Godot) { throw 'Pass -Godot or set GODOT to the Godot editor binary.' }

$verifications = @(
    @{ Scene = 'traffic-verification.tscn';          Marker = 'TRAFFIC VERIFICATION PASSED' }
    @{ Scene = 'detour-verification.tscn';           Marker = 'DETOUR VERIFICATION PASSED' }
    @{ Scene = 'glance-verification.tscn';           Marker = 'GLANCE VERIFICATION PASSED' }
    @{ Scene = 'hud-mirror-verification.tscn';       Marker = 'HUD MIRROR VERIFICATION PASSED' }
    @{ Scene = 'mission-verification.tscn';          Marker = 'MISSION VERIFICATION PASSED' }
    @{ Scene = 'bark-verification.tscn';             Marker = 'BARK VERIFICATION PASSED' }
    @{ Scene = 'chapter-verification.tscn';          Marker = 'CHAPTER VERIFICATION PASSED' }
    @{ Scene = 'options-verification.tscn';          Marker = 'OPTIONS VERIFICATION PASSED' }
    @{ Scene = 'menu-verification.tscn';             Marker = 'MENU VERIFICATION PASSED' }
    @{ Scene = 'chapter-verification.tscn';          Marker = 'CHAPTER VERIFICATION PASSED'; UserArgs = @('--deferred') }
    @{ Scene = 'credits-verification.tscn';          Marker = 'CREDITS VERIFICATION PASSED' }
    @{ Scene = 'credits-verification.tscn';          Marker = 'CREDITS VERIFICATION PASSED'; UserArgs = @('--deferred') }
    @{ Scene = 'reveal-probe.tscn';                  Marker = 'REVEAL VERIFICATION PASSED'; GodotArgs = @('--fixed-fps', '60') }
    @{ Scene = 'reveal-probe.tscn';                  Marker = 'REVEAL VERIFICATION PASSED'; GodotArgs = @('--fixed-fps', '144') }
    @{ Scene = 'reveal-probe.tscn';                  Marker = 'REVEAL VERIFICATION PASSED'; GodotArgs = @('--fixed-fps', '144'); UserArgs = @('--deferred') }
)

function Invoke-Verification {
    param([hashtable] $Verification)

    $arguments = @('--headless', '--path', $ProjectPath)
    if ($Verification.GodotArgs) { $arguments += $Verification.GodotArgs }
    $arguments += "tests/godot/$($Verification.Scene)"
    if ($Verification.UserArgs) { $arguments += @('--') + $Verification.UserArgs }

    $title = "$($Verification.Scene) $(($Verification.GodotArgs + $Verification.UserArgs) -join ' ')".Trim()
    Write-Host "##[group]$title"

    $info = [System.Diagnostics.ProcessStartInfo]::new($Godot)
    foreach ($argument in $arguments) { $info.ArgumentList.Add($argument) }
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.UseShellExecute = $false

    $process = [System.Diagnostics.Process]::Start($info)
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()

    $timedOut = -not $process.WaitForExit($TimeoutSeconds * 1000)
    if ($timedOut) {
        $process.Kill($true)
        $process.WaitForExit()
    }
    $output = $stdout.Result + $stderr.Result
    Write-Host $output
    Write-Host '##[endgroup]'

    $failure =
        if ($timedOut) { "timed out after $TimeoutSeconds s" }
        elseif ($process.ExitCode -ne 0) { "exit code $($process.ExitCode)" }
        elseif (-not $output.Contains($Verification.Marker)) { "no '$($Verification.Marker)' in the output" }

    [pscustomobject]@{ Name = $title; Failure = $failure }
}

$results = foreach ($verification in $verifications) { Invoke-Verification $verification }

Write-Host ''
foreach ($result in $results) {
    if ($result.Failure) { Write-Host "##[error]FAILED  $($result.Name): $($result.Failure)" }
    else { Write-Host "passed  $($result.Name)" }
}

$failed = @($results | Where-Object Failure).Count
if ($failed -gt 0) {
    Write-Host "##vso[task.logissue type=error]$failed of $($results.Count) Godot verifications failed."
    exit 1
}
Write-Host "All $($results.Count) Godot verifications passed."
