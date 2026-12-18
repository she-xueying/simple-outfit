# Requires PowerShell 7 on Windows and the Windows SDK.
param(
    [string]$MakeAppx = 'makeappx.exe',
    [string]$Publisher = 'CN=FittingStudio.Preview',
    [string]$Identity = 'FittingStudio.Preview',
    [version]$Version = '0.3.0.0'
)
$ErrorActionPreference = 'Stop'
$tool = (Get-Command $MakeAppx).Source
$work = Join-Path $PWD ('.tools/msix-' + [guid]::NewGuid().ToString('N'))
[System.IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path 'build/FittingStudio-win-x64.zip'),$work)
[xml]$manifest = @'
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap rescap">
  <Identity Name="FittingStudio.Preview" Version="0.3.0.0" Publisher="CN=FittingStudio.Preview" ProcessorArchitecture="x64"/>
  <Properties>
    <DisplayName>3D 穿搭试衣间</DisplayName>
    <PublisherDisplayName>Fitting Studio</PublisherDisplayName>
    <Logo>Logo50.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.22000.0" MaxVersionTested="10.0.26100.0"/>
  </Dependencies>
  <Resources><Resource Language="zh-CN"/></Resources>
  <Applications>
    <Application Id="FittingStudio" Executable="FittingStudio.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="3D 穿搭试衣间" Description="离线穿搭推荐与整套试穿"
       BackgroundColor="#385947" Square44x44Logo="Logo44.png" Square150x150Logo="Logo150.png"/>
    </Application>
  </Applications>
  <Capabilities><rescap:Capability Name="runFullTrust"/></Capabilities>
</Package>
'@
$manifest.Package.Identity.SetAttribute("Name",$Identity)
$manifest.Package.Identity.SetAttribute("Publisher",$Publisher)
$manifest.Package.Identity.SetAttribute("Version",$Version.ToString(4))
$manifest.Save((Join-Path $work 'AppxManifest.xml'))
Add-Type -AssemblyName System.Drawing
foreach ($size in 44,50,150) {
    $bitmap = [System.Drawing.Bitmap]::new($size,$size)
    $canvas = [System.Drawing.Graphics]::FromImage($bitmap)
    $canvas.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $canvas.ScaleTransform($size/100.0,$size/100.0)
    $canvas.Clear([System.Drawing.Color]::FromArgb(56,89,71))
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FloralWhite,5)
    $pen.StartCap = $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $canvas.DrawArc($pen,39,20,22,22,180,270)
    $canvas.DrawLine($pen,50,42,50,49)
    $canvas.DrawLine($pen,50,49,15,70)
    $canvas.DrawLine($pen,50,49,85,70)
    $canvas.DrawLine($pen,15,70,85,70)
    $bitmap.Save((Join-Path $work "Logo$size.png"),[System.Drawing.Imaging.ImageFormat]::Png)
    $pen.Dispose()
    $canvas.Dispose()
    $bitmap.Dispose()
}
$package = Join-Path $PWD 'build/FittingStudio-unsigned.msix'
& $tool pack /d $work /p $package /h SHA256 /o 2>&1 | Select-Object -Last 10
if ($LASTEXITCODE -ne 0) { throw 'MSIX validation or packing failed.' }
Get-Item -LiteralPath $package | Select-Object FullName,Length
