# Run from the project root with PowerShell 7.
param(
    [string]$Godot = 'godot-mono',
    [string]$Templates = "$env:APPDATA/Godot/export_templates/4.8.stable.mono",
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath 'project.godot')) { throw 'Run in the directory containing project.godot.' }
$editor = (Get-Command $Godot).Source
$engineVersion = & $editor --version
if ($engineVersion -notmatch '^4\.8.*mono') { throw 'Godot 4.8 .NET is required.' }
dotnet build FittingStudio.csproj --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$checkLog = & $editor --headless --path . --quit-after 3600 -- --check-studio
$checkLog | Write-Output
if ($LASTEXITCODE -ne 0 -or $checkLog -notcontains 'STUDIO_CHECK_OK') { throw 'Studio check failed.' }
if ($CheckOnly) { return }

$template = Join-Path $Templates 'windows_release_x86_64.exe'
if (-not (Test-Path -LiteralPath $template)) { throw 'Install the matching Godot .NET export templates.' }
$assembly = 'data_FittingStudio_windows_x86_64'
$target = Join-Path $PWD "build/$assembly"
New-Item -ItemType Directory -Force -Path build | Out-Null
$catalog = Get-Content -LiteralPath 'data/catalog.json' -Raw -Encoding utf8 | ConvertFrom-Json
$assetHashes = foreach ($role in $catalog.roles) {
    $pieces = $catalog.items | Where-Object { $_.roles -contains $role }
    $paths = @('person','base_top','base_bottom','feet') | ForEach-Object { "assets/$role/$_.scn" }
    $paths += "data/reference/$role.png"
    $paths += foreach ($item in $pieces) {
        "assets/$role/$($item.model).scn"
        if ($item.art) { "previews/$role/$($item.art)" }
        else { "previews/$role/$($item.model).webp" }
    }
    foreach ($path in $paths) {
        $file = Get-Item -LiteralPath $path
        if ($file.Length -eq 0 -or $file.Length -gt 64MB) { throw "Invalid asset size for $path" }
        [pscustomobject]@{ path=$path; bytes=$file.Length; sha256=(Get-FileHash -LiteralPath $path).Hash }
    }
}
$assetHashes | ConvertTo-Json | Set-Content -LiteralPath build/assets.json -Encoding utf8
dotnet publish FittingStudio.csproj -r win-x64 --self-contained -c ExportRelease -p:DebugType=None -o $target
if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
$packLog = & $editor --headless --path . --script res://tools/pack.gd --quit-after 10
$packLog | Write-Output
if ($LASTEXITCODE -ne 0 -or -not ($packLog -match '^Packed ')) { throw 'Asset packaging failed.' }

Copy-Item -LiteralPath $template -Destination build/FittingStudio.exe -Force
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
$config = Get-Content -Raw -LiteralPath "$target/FittingStudio.runtimeconfig.json" | ConvertFrom-Json
$version = $config.runtimeOptions.includedFrameworks[0].version
$runtime = Join-Path $packages "microsoft.netcore.app.runtime.win-x64/$version"
Copy-Item -LiteralPath "$runtime/LICENSE.TXT" -Destination "$target/DOTNET-LICENSE.txt" -Force
Copy-Item -LiteralPath "$runtime/THIRD-PARTY-NOTICES.TXT" -Destination "$target/DOTNET-NOTICES.txt" -Force

$archive = Join-Path $PWD 'build/FittingStudio-win-x64.zip'
$files = Get-ChildItem -File -Path "$target/*" -Exclude '*.pdb'
$temporary = $archive + '.tmp-' + [guid]::NewGuid().ToString('N')
$zip = [System.IO.Compression.ZipFile]::Open($temporary, 'Create')
try {
    foreach ($file in $files) {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,"$assembly/$($file.Name)")
    }
    foreach ($name in 'FittingStudio.exe','FittingStudio.pck') {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $PWD "build/$name"),$name)
    }
} finally { $zip.Dispose() }
Move-Item -LiteralPath $temporary -Destination $archive -Force
(Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash | Set-Content -LiteralPath "$archive.sha256"
Get-Item -LiteralPath $archive | Select-Object FullName,Length
