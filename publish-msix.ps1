# Build an unsigned MSIX package for the Microsoft Store (the Store signs it on submission)
# A folder publish, not single-file: the package is installed and updated as a whole
# -Version is the release version X.Y.Z; the package version is X.Y.Z.0 (the Store requires the last part to be 0)
param(
  [Parameter(Mandatory)][string]$Version
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must be X.Y.Z: $Version" }

$root = Join-Path $PSScriptRoot 'dist\msix'
$package = Join-Path $PSScriptRoot 'dist\MiniTimer.msix'
if (Test-Path $root) { Remove-Item $root -Recurse -Force }

dotnet publish src\MiniTimer\MiniTimer.csproj -c Release -r win-x64 --self-contained true `
  -p:DebugType=None "-p:Version=$Version" -o $root
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Copy-Item packaging\Assets (Join-Path $root 'Assets') -Recurse
[xml]$manifest = Get-Content packaging\AppxManifest.xml -Raw
$manifest.Package.Identity.Version = "$Version.0"
$manifest.Save((Join-Path $root 'AppxManifest.xml'))

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" |
  Sort-Object { [version]$_.Directory.Parent.Name } |
  Select-Object -Last 1
if (-not $makeappx) { throw 'makeappx.exe not found; install the Windows SDK' }
& $makeappx.FullName pack /d $root /p $package /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed with exit code $LASTEXITCODE" }
Write-Host "-> $package"
