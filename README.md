# 罪恶都市 · 全能修改器（GTA Vice City 1.0）

针对《Grand Theft Auto: Vice City》1.0 美版（`gta-vc.exe`，3,088,896 字节，模块基址 `0x400000`）的外置内存修改器与自检工具集，功能 160+ 项。

修改器是 32 位 WinForms 程序，通过 `ReadProcessMemory` / `WriteProcessMemory` 直接读写游戏进程；需要调用游戏函数时用 `VirtualAllocEx` + `CreateRemoteThread` 执行调用桩；特效类功能用代码洞 hook（改前 10 字节为 `jmp`，执行完原指令跳回，开关关闭自动还原）。**不需要向游戏注入 DLL**。

> 本仓库只包含修改器源码、工具、文档与预编译二进制，**不包含游戏本体、汉化补丁和第三方 MOD 的二进制文件**。运行需要自备 GTA Vice City 1.0 游戏。

## 下载

直接到 [Releases](https://github.com/aegae6545/ViceCityTrainer/releases/latest) 下载：

- `ViceCityTrainer.exe` — 主程序（界面标题为「罪恶都市 · 全能修改器」，254,464 字节，2026-12-07 构建）
- `VCTest.exe` — 命令行自检工具（233,984 字节）

也可以在 `bin/` 目录直接取用。运行前请先启动 1.0 版 `gta-vc.exe`。

## 界面

| 无双 | 武器 |
| --- | --- |
| <img src="assets/screenshots/01_wushuang.png" width="480"> | <img src="assets/screenshots/02_weapon.png" width="480"> |

| 载具 | 任务 |
| --- | --- |
| <img src="assets/screenshots/03_vehicle.png" width="480"> | <img src="assets/screenshots/04_mission.png" width="480"> |

<img src="assets/screenshots/05_about.png" width="480">

## 更新日志

- **2026-12-07**：新增「资产·传送」页——9 个生钱资产的收益自动扫描与一键收取（直接读 `CPickups` 收益拾取物并清零，与游戏收取逻辑一致）、93 个传送点自动扫描（资产/安全屋/任务点/武器店/24/7/雷达点/书签）与精确传送；沿用 2026-12-05 的刷车驾驶权、满血满甲与任务页修复。新增 `src/Assets.cs`、`src/MissionInfo.cs`、`src/MissionMarker.cs`、`src/UI6.cs`，重建主程序与 `VCTest.exe`。
- **2026-12-04**：同步 2026-12-03 版源码、文档与重新构建的二进制——任务页补全到 93 项（51 个剧情任务 + 15 个资产购买 + 杂项），新增「当前进行中任务」实时检测与「触发当前任务完成」；「满槽武器」改为「随机满槽（10 种）」，修复起爆器锁切枪；「聚拢武器/包裹」改为 `CWorld::Remove` → 改坐标 → `CWorld::Add`，修复物件不可见但能捡；新增 `src/MissionData.cs`，重建主程序与 `VCTest.exe`。
- **2026-12-01**：新增「任务」页——58 项主线/支线任务完成标志读写、运行中脚本线程与 16 个局部条件变量查看/写入、屏幕任务计时器读写与双层冻结（计时器结构 `+0xF1` 标志位 + 数值）；重新构建主程序与 `VCTest.exe`。
- **2026-11-30**：完成 58 项任务标志、脚本线程、任务计时器的实机验证，记录写入 [说明.md](说明.md) 第八节。
- **2026-11-28**：FocusGuard 焦点护卫更新——增加 allowlist，Alt+Tab、桌面、修改器窗口不再被强制拉回，QQ/微信/NVIDIA 覆盖层仍会抢回游戏焦点。
- **2026-11-27**：仓库首次发布（160+ 功能、全量源码与文档）。

## 功能概览

| 分组 | 内容 |
| --- | --- |
| 玩家 | 生命/护甲/金钱/通缉读写与锁定、无敌、防弹防火防爆、隐形、无限体力、快速换弹 |
| 移动 | 飞行模式（WASD + 空格/Shift）、超级速度、水上行走、冻结位置、FOV |
| 战斗 | 自动瞄准、子弹时间、连发、无限弹药、伤害倍率、爆炸/燃烧/穿墙/一枪炸车子弹 |
| 武器 | 三套原生武器套装、33 种武器单给、随机满槽（10 种）、弹药补满 |
| 载具 | 修车、翻正、无敌、防爆胎、彩虹涂装、重型车、自动翻正、107 辆车生成、车库 |
| 行人 | 保镖、刷人、点燃/冻结/互殴/删除、招队友 |
| 世界 | 时间冻结、时钟速度、天气、隐藏 HUD、自由相机、标记传送、地点清单 |
| 任务 | 93 项任务完成标志、当前任务实时检测与触发完成、脚本线程/局部变量、任务计时器读写与冻结 |
| 资产·传送 | 9 个生钱资产收益扫描与一键收取、93 个传送点（资产/安全屋/任务点/武器店/24/7/雷达点/书签）扫描与精确传送 |
| 无双 | NOS 加速、空中刹车、超级跳、聚拢武器/包裹、体型缩放、大头模式、模型替换 |
| 其它 | 车内鼠标视角、热键总开关（默认关闭）、覆盖层状态显示 |

完整功能表与实现说明见 [说明.md](说明.md)，逐项对照见 [功能对照表.md](功能对照表.md)。

## 目录结构

```
src/        修改器 C# 源码（WinForms，/platform:x86）
bin/        预编译二进制：罪恶都市全能修改器.exe、VCTest.exe 及小工具
tools/      辅助源码与脚本（scm_scan.py、cnclick.cs、FocusGuard、PowerShell 测试脚本）
config/     配置与数据样例（garage.txt、pickups.csv、mousefix.txt 等）
docs/       实测报告与实测清单
assets/     图标与界面截图
build.ps1   一键编译脚本
```

## 构建

需要 Windows + .NET Framework 4.0（使用系统自带 `C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe`）：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

输出 `bin\罪恶都市全能修改器.exe`（winexe）与 `bin\VCTest.exe`（命令行自检工具）。

## 运行

1. 启动 `gta-vc.exe`（1.0 版；Steam 版地址表不同，不适用）
2. 运行 `bin\罪恶都市全能修改器.exe`，点「连接游戏」
3. 热键总开关默认关闭，需要时在「热键」页手动开启；所有热键功能在其它页签都有按钮

`VCTest.exe` 提供 `info / scm / feat / steps / set / hp / veh / raw / find / pickups / pickmap / pickcsv / pickstat / objects / gather / ws / hook / hookstat / hookoff / hookfix / hookmode / cavetest / calltest / hookshot / hooklive / scmtest / missions / missiondone / missionstates / curtask / forcecomplete / threads / timermake / timerhold / timerinfo / timerclear / stat / pickexport / assetscan / assetpick / assetcollect / assetpoints` 等子命令，具体用法见 [说明.md](说明.md)。

## 兼容性与已知限制

- 只对应 1.0 版 `gta-vc.exe`（大小与哈希见 `说明.md`），其它版本地址表不同，功能会失效甚至崩溃
- 模型替换等功能需要退出游戏再重启才生效
- 任务「标记完成」写的是任务自带的完成标志；正在进行的任务要先让它结束再改，否则可能出现状态冲突
- 文档中保留原始本地路径（`D:\桌面\罪恶都市`），按本仓库目录结构对应即可

## 未包含的第三方内容

| 内容 | 说明 |
| --- | --- |
| 游戏本体与资源 | 版权归 Rockstar Games，仓库不附带 |
| 罪吧汉化组汉化补丁 | 版权归罪吧汉化组，其自述声明保留所有权利、严禁盗用或商用，仓库不附带；安装记录见 [汉化安装说明.md](汉化安装说明.md) |
| SilentPatchVC | CookiePLMonster |
| WidescreenFix / Ultimate ASI Loader | ThirteenAG |
| gta-vc-mouse-fix | sfwidde |
| Classic Axis | gennariarmando |
| plugin-sdk / reVC | DK22Pac / re3 团队（结构体布局与地址核对参考） |

以上第三方项目请到各自仓库获取，遵守其许可证。

## 文档

- [说明.md](说明.md) — 完整功能表、实现分层与版本记录
- [功能对照表.md](功能对照表.md) — 与原版及参考修改器的功能对照
- [游戏问题修复说明.md](游戏问题修复说明.md) — 运行问题与修复记录
- [汉化安装说明.md](汉化安装说明.md) — 罪吧汉化补丁与垂直灵敏度修复的安装记录
- [docs/全功能实测报告.md](docs/全功能实测报告.md) — 实测记录

## 许可

本仓库中由作者编写的代码与文档采用 MIT 许可证，见 [LICENSE](LICENSE)。第三方内容版权归各自作者所有。
