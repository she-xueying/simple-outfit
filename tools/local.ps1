# Local bootstrap for the portable Windows toolchain in this workspace.
param([switch]$Build, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$keys = 'DOTNET_ROOT','Path','DOTNET_CLI_HOME','DOTNET_CLI_TELEMETRY_OPTOUT','NUGET_PACKAGES','APPDATA','LOCALAPPDATA'
$previous = @{}
foreach ($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key,'Process') }
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $tools = (Resolve-Path '.tools').Path
    $editor = (Get-ChildItem '.tools/Godot*/*console.exe' -File | Select-Object -First 1).FullName
    if (-not $editor -or -not (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe')) {
        throw 'Portable tools missing. Use the Godot and .NET setup in README.md.'
    }
    $env:DOTNET_ROOT = Join-Path $tools 'dotnet'
    $env:Path = "$env:DOTNET_ROOT;$env:Path"
    $env:DOTNET_CLI_HOME = $tools
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:NUGET_PACKAGES = Join-Path $tools 'packages'
    $env:APPDATA = Join-Path $tools 'appdata'
    $env:LOCALAPPDATA = Join-Path $tools 'local'
    if ($Build -or $CheckOnly) {
        & ./tools/windows.ps1 -Godot $editor -CheckOnly:$CheckOnly
    } else {
        dotnet build FittingStudio.csproj --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
        & $editor --path .
    }
} finally {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key],'Process') }
    Pop-Location
}
