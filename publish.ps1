# Build a distributable single-file exe (runs without .NET installed)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish src\MiniTimer\MiniTimer.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -o dist
Write-Host "-> $PSScriptRoot\dist\MiniTimer.exe"
