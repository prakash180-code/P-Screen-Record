@echo off
title P-Screen Record Installer
if exist "%~dp0P-Screen-Record-Setup.exe" (
    start "" "%~dp0P-Screen-Record-Setup.exe"
    exit /b
)
echo Setup program not found; falling back to script-based install...
powershell -ExecutionPolicy Bypass -File "%~dp0install.ps1"
pause
