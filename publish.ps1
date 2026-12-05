# Build a distributable single-file exe (runs without .NET installed)
# IncludeAllContentForSelfExtract: .NET 11 cannot load the mixed-mode DirectWriteForwarder.dll (WPF) from the bundle in memory
# -Version overrides <Version> in the csproj (CI passes the release version)
param(
  [string]$Version
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$publishArgs = @(
  'src\MiniTimer\MiniTimer.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
  '-p:PublishSingleFile=true',
  '-p:IncludeAllContentForSelfExtract=true',
  '-p:EnableCompressionInSingleFile=true',
  '-p:DebugType=None',
  '-o', 'dist'
)
if ($Version) { $publishArgs += "-p:Version=$Version" }
dotnet publish @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
Write-Host "-> $PSScriptRoot\dist\MiniTimer.exe"
