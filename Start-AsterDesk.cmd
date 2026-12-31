@echo off
setlocal
cd /d "%~dp0"
if not exist "AsterDesk.exe" goto build
if not exist "AsterDesk-built.version" goto build
findstr /x /c:"v0.7.1" "AsterDesk-built.version" >nul
if errorlevel 1 goto build
goto run
:build
call "%~dp0Build.cmd"
if errorlevel 1 (
  echo.
  echo Build failed. Copy the exact output above before closing this window.
  pause
  exit /b 1
)
:run
start "" "%~dp0AsterDesk.exe"
