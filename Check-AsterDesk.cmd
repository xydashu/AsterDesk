@echo off
setlocal
cd /d "%~dp0"
echo AsterDesk v0.7.1 diagnostics - no storage changes
echo.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Verify-Source.ps1"
echo.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$PSVersionTable.PSVersion; Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -Name ProductName | Select-Object -ExpandProperty ProductName; Get-Module -ListAvailable Storage,BitLocker | Select-Object Name,Version; Get-Volume | Where-Object DriveLetter | Select-Object DriveLetter,FileSystem,SizeRemaining,Size | Format-Table -AutoSize"
echo.
echo To diagnose a storage operation, use the copy-report button in AsterDesk.
pause
