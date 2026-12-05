# Build a distributable single-file exe (runs without .NET installed)
# IncludeAllContentForSelfExtract: .NET 11 cannot load the mixed-mode DirectWriteForwarder.dll (WPF) from the bundle in memory
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish src\MiniTimer\MiniTimer.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeAllContentForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -o dist
Write-Host "-> $PSScriptRoot\dist\MiniTimer.exe"
