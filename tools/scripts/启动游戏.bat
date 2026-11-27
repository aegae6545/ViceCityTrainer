@echo off
cd /d "%~dp0"
rem 先起焦点护卫：游戏被 QQ/微信/NVIDIA 等抢焦点时自动拉回，抢占者记在 工具\焦点护卫.log
start "" "工具\FocusGuard.exe"
start "" "gta-vc.exe"