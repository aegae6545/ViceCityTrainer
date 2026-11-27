@echo off
chcp 65001 >nul
cd /d "%~dp0"
pwsh -NoProfile -ExecutionPolicy Bypass -File "сно╥в╢л╛.ps1"
if errorlevel 1 pause