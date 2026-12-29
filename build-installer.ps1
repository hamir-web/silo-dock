param([switch]$LaunchInstaller, [switch]$NoInstallDependencies)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Find-Iscc {
  $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
  if ($cmd) { return $cmd.Source }
  $paths = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 7\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
  )
  foreach ($candidate in $paths) {
    if ($candidate -and (Test-Path -LiteralPath $candidate)) { return $candidate }
  }
  return $null
}

$dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
if (-not $dotnet) {
  $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
  $dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
}
$sdks = if ($dotnet) { @(dotnet --list-sdks) } else { @() }
if (-not ($sdks -match '^10\.')) {
  if ($NoInstallDependencies) { throw 'NET 10 SDK is missing.' }
  if (-not (Get-Command winget.exe -ErrorAction SilentlyContinue)) { throw 'Install .NET 10 SDK manually.' }
  Write-Host 'Installing Microsoft .NET 10 SDK...' -ForegroundColor Cyan
  winget install -e --id Microsoft.DotNet.SDK.10 --source winget --accept-package-agreements --accept-source-agreements
  if ($LASTEXITCODE -ne 0) { throw 'Could not install .NET 10 SDK.' }
  $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
}
$iscc = Find-Iscc
if (-not $iscc) {
  if ($NoInstallDependencies) { throw 'Inno Setup ISCC.exe is missing.' }
  if (-not (Get-Command winget.exe -ErrorAction SilentlyContinue)) { throw 'Install Inno Setup manually.' }
  Write-Host 'Installing Inno Setup (personal/non-commercial use)...' -ForegroundColor Cyan
  winget install --id JRSoftware.InnoSetup -e -s winget -i --accept-package-agreements --accept-source-agreements
  if ($LASTEXITCODE -ne 0) { throw 'Could not install Inno Setup.' }
  $iscc = Find-Iscc
  if (-not $iscc) { throw 'Inno Setup installation succeeded but ISCC.exe could not be located.' }
}

Write-Host "Using ISCC: $iscc" -ForegroundColor Green
$project = Join-Path $PSScriptRoot 'src\HamirDock.csproj'
$out = Join-Path $PSScriptRoot 'dist\win-x64'
Write-Host 'Publishing self-contained Windows x64 WPF executable...' -ForegroundColor Cyan
& dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $out
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed. The installer has not been generated.' }
$exe = Join-Path $out 'HamirDock.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'EXE missing after publish.' }
Write-Host 'Publishing WinUI 3 Desktop Acrylic host...' -ForegroundColor Cyan
$glassProject = Join-Path $PSScriptRoot 'glass-host\HamirDock.GlassHost.csproj'
$glassOut = Join-Path $PSScriptRoot 'dist\glass-host'
& dotnet publish $glassProject -c Release -r win-x64 --self-contained true -o $glassOut
if ($LASTEXITCODE -ne 0) { throw 'WinUI host publish failed. No installer was generated.' }
if (!(Test-Path (Join-Path $glassOut 'HamirDock.GlassHost.exe'))) { throw 'WinUI host executable missing.' }
Copy-Item -Path (Join-Path $glassOut '*') -Destination $out -Recurse -Force
Write-Host 'Building branded Installer Wizard...'  -ForegroundColor Cyan
& $iscc (Join-Path $PSScriptRoot 'installer\HamirDock.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compiler failed.' }
$setup = Join-Path $PSScriptRoot 'release\HamirDock-0.4.5-Setup.exe'
if (-not (Test-Path -LiteralPath $setup)) { throw "Installer was not created: $setup" }
Write-Host "READY: $setup" -ForegroundColor Green
Get-FileHash -LiteralPath $setup -Algorithm SHA256 | Format-List
if ($LaunchInstaller) { Start-Process -FilePath $setup }
