@echo off
title 《＜Grand Theft Auto Vice City＞简体中文化计划》补丁卸载
echo _______________________________________________________________________________
echo		G r a n d  T h e f t  A u t o  V i c e  C i t y
echo _
echo			简　 体　 中　 文　 化　 计　 划
echo _
echo							——献给已经逝去的UOOTMK
echo _______________________________________________________________________________
echo _
echo 补丁卸载
echo _
echo _
echo _
echo 卸载汉化不会删除您的游戏存档（无论英文版还是汉化版）及设置，请您自行处理。
echo _
echo 按任意键开始《＜Grand Theft Auto Vice City＞简体中文化计划》补丁卸载。
pause>nul

set GamePath=%~dp0
del gta_cn.asi /s /q
del gta_cn.dat /s /q
del 汉化自述.txt /s /q
copy "%GamePath%BackupEn\fonts.txd" "%GamePath%models\" /Y
copy "%GamePath%BackupEn\intro1.txd" "%GamePath%txd\" /Y
copy "%GamePath%BackupEn\intro2.txd" "%GamePath%txd\" /Y
copy "%GamePath%BackupEn\intro3.txd" "%GamePath%txd\" /Y
copy "%GamePath%BackupEn\intro4.txd" "%GamePath%txd\" /Y
copy "%GamePath%BackupEn\splash1.txd" "%GamePath%txd\" /Y
copy "%GamePath%BackupEn\splash1.txd" "%GamePath%txd\" /Y
copy "%GamePath%BackupEn\loadsc0.txd" "%GamePath%txd\" /Y

del "%GamePath%BackupEn\*.*" /s /q
rmdir "%GamePath%BackupEn\"
cls
echo 卸载完成。按任意键退出。
pause>nul
del %0