@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-installer.ps1" -LaunchInstaller
if errorlevel 1 (
  echo.
  echo Build failed. Review the error above. No installer was launched.
  pause
  exit /b 1
)
endlocal
