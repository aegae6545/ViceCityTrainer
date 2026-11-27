@echo off
cd /d "%~dp0"
type nul > focus_guard.off
echo 已暂停焦点护卫：游戏再被抢焦点/最小化时不会自动拉回。
echo 恢复请双击「焦点护卫-恢复.bat」。
pause