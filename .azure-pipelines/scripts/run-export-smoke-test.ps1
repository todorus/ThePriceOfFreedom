<#
.SYNOPSIS
    Starts an exported game and checks that it gets to the start menu.

.DESCRIPTION
    Runs the export headless for -QuitAfter frames, with Godot's log written to a file outside the export folder
    (the Windows exe is a GUI program, so its stdout is not reliable to read). The test passes when the log shows
    the start menu running (SceneSwitcherNode logs each scene it switches to) and no resource or scene failed to
    load, and the game exits with code 0 within -TimeoutSeconds.

    -Binary is what the export produced: the Linux binary, the Windows .exe, or for macOS the .zip or .app that
    holds <name>.app/Contents/MacOS/<binary>; a .zip is unpacked into a temporary folder first. An export that does
    not resolve to an executable fails the test, so a platform cannot skip it.

    With -BuildNumber, the log must also show the start menu's build number being that number
    (BuildNumberNode logs it), which proves the export carries the number the pipeline stamped in.

    It does not fail on every ERROR line: a release build always logs one for the editor-only rider-plugin
    GDExtension.
#>
param(
    [Parameter(Mandatory)][string] $Binary,
    [string] $BuildNumber,
    [int] $TimeoutSeconds = 300,
    [int] $QuitAfter = 600,
    [string] $WorkDirectory = $(if ($env:AGENT_TEMPDIRECTORY) { $env:AGENT_TEMPDIRECTORY } else { [System.IO.Path]::GetTempPath() })
)

$ErrorActionPreference = 'Stop'

# The start menu is the main scene's start scene: once it runs, the main scene and its dependencies loaded.
$marker = "SceneSwitcherNode: 'res://scenes/start_menu.tscn' is running."
# BuildNumberNode logs the version the export carries when the start menu opens.
$buildMarker = if ($BuildNumber) { "BuildNumberNode: build '$BuildNumber'." }
$failures = @(
    'Failed loading scene'
    "Cannot open file '"
    'Failed loading resource'
)

$smokeDir = Join-Path $WorkDirectory "export-smoke-test-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force -Path $smokeDir | Out-Null

function Find-AppExecutable {
    param([Parameter(Mandatory)][string] $Root)

    $app = if ($Root.EndsWith('.app') -and (Test-Path $Root -PathType Container)) { Get-Item $Root }
           else { Get-ChildItem -Path $Root -Recurse -Directory -Filter '*.app' | Select-Object -First 1 }
    if (-not $app) { throw "No .app bundle found in $Root." }

    $macos = Join-Path $app.FullName 'Contents/MacOS'
    $executable = Get-ChildItem -Path $macos -File -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $executable) { throw "The bundle $($app.FullName) has no executable in Contents/MacOS." }
    $executable.FullName
}

function Resolve-Executable {
    param([Parameter(Mandatory)][string] $Path)

    if (-not (Test-Path $Path)) { throw "The export $Path does not exist." }
    if (Test-Path $Path -PathType Container) { return Find-AppExecutable -Root $Path }
    if ($Path.EndsWith('.zip')) {
        $unpacked = Join-Path $smokeDir 'unpacked'
        Write-Host "Unpacking $Path"
        Expand-Archive -Path $Path -DestinationPath $unpacked -Force
        return Find-AppExecutable -Root $unpacked
    }
    $Path
}

# The temporary folder holds the log and an unpacked macOS export; it goes whatever happens.
try {
    $executable = Resolve-Executable -Path (Resolve-Path $Binary).Path
    if (-not $IsWindows) { chmod +x $executable }
    $log = Join-Path $smokeDir 'godot.log'

    Write-Host "Starting $executable (headless, $QuitAfter frames, at most $TimeoutSeconds s)"
    $info = [System.Diagnostics.ProcessStartInfo]::new($executable)
    foreach ($argument in @('--headless', '--verbose', '--log-file', $log, '--quit-after', "$QuitAfter")) {
        $info.ArgumentList.Add($argument)
    }
    $info.WorkingDirectory = Split-Path $executable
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

    # The log file holds what Godot printed; stdout is only read when Godot died before it could open the file.
    $output = if ((Test-Path $log) -and (Get-Item $log).Length -gt 0) { Get-Content $log -Raw }
              else { $stdout.Result + $stderr.Result }
    $lines = $output -split "\r?\n"

    # The verbose log lists every resource it loads; leave those out of the printed log.
    Write-Host '##[group]Godot log'
    $lines | Where-Object { $_ -notmatch '^(Loading resource|Completed load for): ' } | ForEach-Object { Write-Host $_ }
    Write-Host '##[endgroup]'

    $problems = @()
    if ($timedOut) { $problems += "the game did not exit within $TimeoutSeconds s" }
    elseif ($process.ExitCode -ne 0) {
        # Windows reports NTSTATUS codes as negative numbers; their hex form is the one to look up.
        $status = [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$process.ExitCode), 0)
        $problems += "the game exited with code $($process.ExitCode) (0x$($status.ToString('X8')))"
    }
    if (-not $output.Contains($marker)) { $problems += "the log does not show the start menu running (no ""$marker"")" }
    elseif ($buildMarker -and -not $output.Contains($buildMarker)) {
        $shown = @($lines | Where-Object { $_.StartsWith('BuildNumberNode: ') } | Select-Object -First 1)
        $found = if ($shown.Count -gt 0) { "it logged ""$($shown[0])""" } else { 'it logged no build number' }
        $problems += "the export does not carry build number $BuildNumber (no ""$buildMarker""; $found)"
    }
    $failed = @($lines | Where-Object { $line = $_; $failures | Where-Object { $line.Contains($_) } } | Select-Object -Unique)
    if ($failed.Count -gt 0) { $problems += "$($failed.Count) load failures:`n  " + ($failed -join "`n  ") }
}
finally {
    Remove-Item -Recurse -Force $smokeDir -ErrorAction SilentlyContinue
}

if ($problems.Count -gt 0) {
    foreach ($problem in $problems) { Write-Host "##[error]$problem" }
    Write-Host "##vso[task.logissue type=error]The exported game failed the smoke test: $($problems[0])"
    exit 1
}
if ($BuildNumber) { Write-Host "The exported game got to the start menu, showing build $BuildNumber." }
else { Write-Host 'The exported game got to the start menu.' }
