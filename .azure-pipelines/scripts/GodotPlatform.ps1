# Per-OS facts about Godot's .NET (mono) builds, shared by the install scripts.
# Dot-source it: . "$PSScriptRoot/GodotPlatform.ps1"
#
# Adding a platform to the build matrix needs no change here as long as it runs on Linux, Windows or macOS.
# TemplatePattern selects the export templates this OS exports with: x86_64 only, as in export_presets.cfg.

function Get-GodotPlatform {
    param([Parameter(Mandatory)][string] $Version)

    $tag = "$Version-stable"
    $templatesVersion = "$Version.stable.mono"

    if ($IsWindows) {
        $folder = "Godot_v${tag}_mono_win64"
        return [pscustomobject]@{
            Name             = 'windows'
            EditorAsset      = "$folder.zip"
            # The console build writes to stdout, so the pipeline log shows Godot's output.
            EditorBinary     = "$folder/${folder}_console.exe"
            TemplatesDir     = Join-Path $env:APPDATA "Godot/export_templates/$templatesVersion"
            TemplatePattern  = '^windows_(debug|release)_x86_64(_console)?\.exe$'
        }
    }
    if ($IsMacOS) {
        return [pscustomobject]@{
            Name             = 'macos'
            EditorAsset      = "Godot_v${tag}_mono_macos.universal.zip"
            EditorBinary     = 'Godot_mono.app/Contents/MacOS/Godot'
            TemplatesDir     = Join-Path $HOME "Library/Application Support/Godot/export_templates/$templatesVersion"
            TemplatePattern  = '^macos\.zip$'
        }
    }
    if ($IsLinux) {
        $dataHome = if ($env:XDG_DATA_HOME) { $env:XDG_DATA_HOME } else { Join-Path $HOME '.local/share' }
        return [pscustomobject]@{
            Name             = 'linux'
            EditorAsset      = "Godot_v${tag}_mono_linux_x86_64.zip"
            EditorBinary     = "Godot_v${tag}_mono_linux_x86_64/Godot_v${tag}_mono_linux.x86_64"
            TemplatesDir     = Join-Path $dataHome "godot/export_templates/$templatesVersion"
            TemplatePattern  = '^linux_(debug|release)\.x86_64$'
        }
    }
    throw 'Unsupported operating system for a Godot build.'
}

function Get-GodotReleaseUrl {
    param([Parameter(Mandatory)][string] $Version, [Parameter(Mandatory)][string] $Asset)
    "https://github.com/godotengine/godot/releases/download/$Version-stable/$Asset"
}

function Invoke-Download {
    param([Parameter(Mandatory)][string] $Url, [Parameter(Mandatory)][string] $OutFile)
    Write-Host "Downloading $Url"
    # Invoke-WebRequest's progress bar slows large downloads down considerably.
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest -Uri $Url -OutFile $OutFile -MaximumRetryCount 4 -RetryIntervalSec 15
}
