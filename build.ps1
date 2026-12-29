param([switch]$Run)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& dotnet publish .\src\HamirDock.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\dist\win-x64
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
if ($Run) { & (Join-Path $PSScriptRoot 'dist\win-x64\HamirDock.exe') }
