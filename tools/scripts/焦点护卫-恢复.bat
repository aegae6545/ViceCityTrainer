@echo off
cd /d "%~dp0"
if exist focus_guard.off del focus_guard.off
if not exist "FocusGuard.exe" (
  echo 找不到 FocusGuard.exe
  pause
  exit /b 1
)
tasklist /fi "imagename eq FocusGuard.exe" | find /i "FocusGuard.exe" >nul
if errorlevel 1 start "" "FocusGuard.exe"
echo 焦点护卫已恢复（常驻单实例，游戏一启动就会接管）。
pause