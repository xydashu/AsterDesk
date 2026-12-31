@echo off
setlocal
cd /d "%~dp0"
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo The Windows .NET Framework 4.x compiler was not found.
  exit /b 1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Verify-Source.ps1"
if errorlevel 1 exit /b 1
"%FX%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32manifest:app.manifest /win32icon:"assets\asterdesk.ico" /resource:"assets\asterdesk.png",AsterDesk.BrandIcon.png /out:AsterDesk.exe /reference:"%FX%\WPF\PresentationFramework.dll" /reference:"%FX%\WPF\PresentationCore.dll" /reference:"%FX%\WPF\WindowsBase.dll" /reference:"%FX%\System.Xaml.dll" /reference:"%FX%\System.Web.Extensions.dll" /reference:"%FX%\System.Core.dll" /reference:"%FX%\System.IO.Compression.dll" src\*.cs
if errorlevel 1 exit /b 1
echo v0.7.1>AsterDesk-built.version
echo AsterDesk v0.7.1 built successfully.
