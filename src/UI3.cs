// UI3.cs - 连接、周期刷新、载具/行人/雷达列表、书签、车库、全局热键
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        // ================= 关于文本 =================
        private string AboutText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("罪恶都市 · 全能修改器");
            sb.AppendLine("目标版本：GTA Vice City 1.0（gta-vc.exe，3,088,896 字节，基址 0x400000）");
            sb.AppendLine();
            sb.AppendLine("一、实现方式（三层）");
            sb.AppendLine("  1) 数值/标志类：直接读写游戏进程内存（ReadProcessMemory / WriteProcessMemory）。");
            sb.AppendLine("  2) 动作类：在游戏里申请内存并远程调用（VirtualAllocEx + CreateRemoteThread），调用游戏自己的函数");
            sb.AppendLine("     （给武器 / 修车 / 设定时钟 / 强制天气 / 新建载具 / 把人塞进车里 等）。");
            sb.AppendLine("  3) 脚本指令桥：把一条脚本指令写进游戏内存，用游戏自己的脚本执行入口（ProcessOneCommand，0x44FBE0）");
            sb.AppendLine("     执行，等价于游戏脚本自己跑一行。刷人、保镖、放火、冻结、删除、招队友、藏雷达、防爆胎都走这条路。");
            sb.AppendLine();
            sb.AppendLine("二、持续型功能怎么跑");
            sb.AppendLine("  一个 20ms 的后台周期任务不断把开关状态写回游戏：无敌/锁甲/防护位/隐形/飞行/水上行走/");
            sb.AppendLine("  视野角度/连发/弹药/自动瞄准/子弹时间/载具无敌/修复/防护/隐形/轮胎/彩虹/重型/压人/");
            sb.AppendLine("  自动翻正/自动锁门/屠杀/雷达/计时器。等价于原版修改器的每帧挂钩，只是从进程外做。");
            sb.AppendLine();
            sb.AppendLine("三、会改游戏代码的功能（可还原）");
            sb.AppendLine("  · 无限体力：0x537327（文件偏移 0x136F27）的条件跳转改成无条件跳转");
            sb.AppendLine("  · 永不摔下摩托：0x613920（摩托摔人函数入口）首字节改成返回指令 ret");
            sb.AppendLine("  关掉开关即写回原字节。");
            sb.AppendLine();
            sb.AppendLine("四、代码洞挂钩（2026-11-26 第二批）");
            sb.AppendLine("  挂子弹命中处理（CWeapon::DoBulletImpact，0x5CEE60）：前 10 字节改成跳转，跳到游戏里申请的代码洞；");
            sb.AppendLine("  代码洞先判断是不是玩家开的枪，再调用游戏的爆炸函数（CWorld::TriggerExplosion，0x4D82D0）放爆炸；");
            sb.AppendLine("  载具模型 130-239 直接把车血清零（+0x204）；最后执行被搬走的原指令再跳回去。");
            sb.AppendLine("  原字节存在代码洞 +0x200（长度 +0x210），关开关或下次连接会自动还原。");
            sb.AppendLine("  穿墙弹、静默瞄准、大头/缩放、传送枪另有各自挂钩点。");
            sb.AppendLine();
            sb.AppendLine("五、关键地址（VC 1.0）");
            sb.AppendLine("  玩家人物 0x94AD28   金钱 0x94ADC8   生命 人物+0x354  护甲 人物+0x358");
            sb.AppendLine("  通缉 人物+0x5F4 → +0x20   武器槽 人物+0x408（10 × 0x18）");
            sb.AppendLine("  时钟 0xA10B6B / 0xA10B92   强制天气 0xA10A42   游戏速度 0x97F264");
            sb.AppendLine("  行人池 0x97F2AC   车辆池 0xA0FDE4   槽位：对象表+0 / 标志+4 / 容量+8");
            sb.AppendLine("  输入接口 0x7DBCB0   鼠标状态 0x94D788   相机表 0x7E4810（+0x1CC×序号）");
            sb.AppendLine("  脚本执行入口 0x44FBE0   脚本空间 0x821280   给武器 0x4FFA30");
            sb.AppendLine("  新建载具 0x5BAB20 / 汽车构造 0x59E620 / 摩托构造 0x615740 / 船构造 0x5A6470");
            sb.AppendLine("  世界添加 0x4DB3F0   汽车修复 0x588530   摩托修复 0x609F00");
            sb.AppendLine("  雷达点 0x7D7D38（75 × 0x38）   拾取物 0x945D30（336 × 0x34）");
            sb.AppendLine("  拾取物布局（2026-11-26 实机核对）：+0x00 坐标 xyz / +0x10 物件指针 /");
            sb.AppendLine("    +0x22 模型编号（410 = 隐藏包裹，259-294 = 武器）/ +0x2E 类型（6 包裹、15 武器）");
            sb.AppendLine();
            sb.AppendLine("五之二、「无双」页新增能力（外部进程实现）");
            sb.AppendLine("  · 氮气加速（Shift）/ 空中刹车与悬停（空格 + WASD）：写移动速度与坐标");
            sb.AppendLine("  · 超级跳：检测垂直速度后追加一次冲量；超级速度：把水平速度拉到设定值");
            sb.AppendLine("  · 拾取物聚拢：改写拾取物表坐标 + 对应物件坐标（武器/包裹）");
            sb.AppendLine("  · 一键召唤：犀牛坦克 / 水上飞机 / 小牛直升机 / 随机汽车；作弊开关直写（信号灯/交通/水上…）");
            sb.AppendLine();
            sb.AppendLine("六、地址表来源");
            sb.AppendLine("  GTAVC-Classic-ModernTrainer（sahil 出品，动态库版）与 VCTRNR（TETYYS 出品，C# 外部版），");
            sb.AppendLine("  两个项目都声明在 1.0 版 gta-vc.exe 的反汇编里逐个核对过。");
            return sb.ToString();
        }

        // ================= 连接 =================
        /// <summary>确保焦点护卫在跑：它负责把被抢走的前台拉回、补 WM_SETFOCUS 让光标回中、
        /// 并把帧率压到 60。缺了它，VC 会失焦后鼠标视角失灵（老毛病）。</summary>
        private void EnsureFocusGuard()
        {
            try
            {
                if (Process.GetProcessesByName("FocusGuard").Length > 0) return;
                string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "工具", "FocusGuard.exe");
                if (!File.Exists(exe)) return;
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                psi.UseShellExecute = true;
                Process.Start(psi);
                Log("已启动焦点护卫（防鼠标视角失灵）");
            }
            catch (Exception ex) { Log("焦点护卫启动失败：" + ex.Message); }
        }

        private void OnAttach(object sender, EventArgs e)
        {
            GameProcess[] all = GameProcess.FindAll();
            if (all.Length == 0)
            {
                Log("没找到 gta-vc.exe，先启动游戏");
                lblStatus.Text = "未找到游戏进程";
                return;
            }
            EnsureFocusGuard();     // 手动先开游戏、再开修改器时也要把护卫拉起来
            int pid = all[0].Pid;
            try { MissionMarker.RemoveNow(); } catch { }
            try { Scm.Shutdown(); } catch { }
            try { Hooks.UninstallAll(); } catch { }
            try { G.FreeAll(); } catch { }
            Feat.ResetHookState();
            playerSynced = false;
            if (P.Attached) P.Detach();
            if (P.Attach(pid))
            {
                G.P = P;
                Scm.HookEnabled = true;      // 修改器独占主线程 SCM 钩子
                Scm.Init();
                Log("已连接 进程号 " + pid + "，模块基址 0x400000 校验通过；脚本指令桥 " + (Scm.Ready ? ("就绪" + (Scm.MainThreadMode ? "（游戏主线程执行）" : "（远程线程）")) : "不可用：" + Scm.LastError));
                if (overlay != null) overlay.SetGame(P.MainWindow);
                SyncPlayerUi();
                LoadVehicleList();
                LoadPedList();
                RefreshBlips();
                try { RefreshMissionList(); } catch { }     // 连上后重读一遍完成标志
                try { RefreshCurrentMission(); } catch { }
                try { numGravity.Value = (decimal)Math.Round((double)G.GetGravity(), 4); } catch { }
            }
            else
            {
                Log("连接失败：" + P.AttachError);
                lblStatus.Text = "连接失败：" + P.AttachError;
            }
        }

        private void OnLaunch(object sender, EventArgs e)
        {
            LaunchGame();
        }

        /// <summary>启动游戏（先拉起焦点护卫），8 秒后自动连接。启动失败返回 false。</summary>
        private bool LaunchGame()
        {
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gta-vc.exe");
            if (!File.Exists(exe)) { Log("同目录下没有 gta-vc.exe"); return false; }
            EnsureFocusGuard();     // 和「启动游戏.bat」保持一致：先起护卫，再起游戏
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                Process.Start(psi);
                Log("已启动 gta-vc.exe，8 秒后自动连接…");
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                t.Interval = 8000;
                t.Tick += delegate { t.Stop(); t.Dispose(); OnAttach(null, EventArgs.Empty); };
                t.Start();
                return true;
            }
            catch (Exception ex) { Log("启动失败：" + ex.Message); return false; }
        }

        private void AutoAttach()
        {
            if (G.Ready) return;
            GameProcess[] all = GameProcess.FindAll();
            if (all.Length == 0) { Log("未发现 gta-vc.exe，可以点「启动游戏」"); return; }
            OnAttach(null, EventArgs.Empty);
        }

        // ================= 周期任务 =================
        private void TickLoop()
        {
            while (running)
            {
                try
                {
                    if (G.Ready) Feat.Tick();
                }
                catch { }
                try { MissionMarker.Tick(); } catch { }
                Thread.Sleep(20);
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                if (!G.Ready) { lblStatus.Text = "未连接游戏"; if (overlay != null) overlay.SetText(""); return; }
                uint ped = G.PlayerPed();
                if (ped == 0)
                {
                    lblStatus.Text = string.Format("已连接 进程号 {0}（人物未出现：读档或开新档后自动生效）", P.Pid);
                    if (overlay != null) overlay.SetText("");
                    return;
                }
                if (!playerSynced) { playerSynced = true; SyncPlayerUi(); }
                float x, y, z;
                G.GetPos(out x, out y, out z);
                float speed = G.Speed(ped);
                uint veh = G.PlayerVehicle();
                float vhp = G.GetVehicleHealth();
                lblStatus.Text = string.Format("已连接 进程号 {0}   人物 0x{1:X}   生命 {2:F0}  护甲 {3:F0}   金钱 {4}   星级 {5}",
                    P.Pid, ped, G.GetHealth(), G.GetArmour(), G.GetMoney(), G.GetWanted());
                lblState.Text = string.Format("状态：坐标 {0:F1}, {1:F1}, {2:F1}   速度 {3:F1} 单位/秒（约 {4:F0} 公里/小时）   时间 {5:00}:{6:00}   生效功能 {7} 项",
                    x, y, z, speed, speed * 3.6f, G.GetHour(), G.GetMinute(), ActiveCount());
                lblVeh.Text = veh == 0 ? "载具：无（步行）"
                    : string.Format("载具：0x{0:X}   血量 {1:F0}   车速 {2:F1} 单位/秒", veh, vhp, G.Speed(veh));
                if (lblVehState != null)
                    lblVehState.Text = veh == 0 ? "当前载具：无（步行）"
                        : string.Format("当前载具：0x{0:X}   血量 {1:F0}", veh, vhp);

                if (overlay != null && overlay.Enabled)
                {
                    overlay.SetText(string.Format(
                        "坐标 {0:F1}, {1:F1}, {2:F1}\n速度 {3:F1} 单位/秒（约 {4:F0} 公里/小时）\n{5}\n时间 {6:00}:{7:00}   星级 {8}   金钱 {9}\n生效功能 {10} 项",
                        x, y, z, speed, speed * 3.6f,
                        veh == 0 ? "载具 无" : string.Format("载具 0x{0:X}  血量 {1:F0}", veh, vhp),
                        G.GetHour(), G.GetMinute(), G.GetWanted(), G.GetMoney(), ActiveCount()));
                }
                if (lblMissionTimer != null)
                {
                    TimerInfo ti = Mission.ReadTimer();
                    lblMissionTimer.Text = "任务计时器：" + (ti.Active ? TimerInfo.FormatMs(ti.Ms) : "--");
                }
                if (tabs.SelectedTab == tabMission && (++_missionTick % 4 == 0)) { RefreshMissionLive(); RefreshCurrentMission(); }
                try { RefreshAssetTeleportLive(); } catch { }
                if (tabs.SelectedTab == tabCheats && flagBoxes.Count > 0) RefreshFlagBoxes();
                if (tabs.SelectedTab == tabWushuang && (++_pickTick % 5 == 0)) RefreshPickupLabel();
                if (tabs.SelectedTab == tabCombat && lblHook != null) lblHook.Text = "代码钩子：" + Hooks.Bullet.Status();
            }
            catch { }
        }

        private int ActiveCount()
        {
            int n = 0;
            if (Feat.God) n++; if (Feat.ArmourLock) n++; if (Feat.NeverWanted) n++;
            if (Feat.P_Bullet) n++; if (Feat.P_Fire) n++; if (Feat.P_Expl) n++; if (Feat.P_Coll) n++; if (Feat.P_Melee) n++;
            if (Feat.Invisible) n++; if (Feat.FlyMode) n++; if (Feat.SuperRun) n++; if (Feat.WaterWalk) n++;
            if (Feat.FreezePos) n++; if (Feat.FovOn) n++; if (Feat.RapidFire) n++; if (Feat.NoReload) n++;
            if (Feat.InfiniteAmmo) n++; if (Feat.AimLock) n++; if (Feat.BulletTime) n++; if (Feat.MoneyLock) n++;
            if (Feat.CarGod) n++; if (Feat.CarAutoRepair) n++; if (Feat.CarProofs) n++; if (Feat.CarInvisible) n++;
            if (Feat.CarBulletproofTyres) n++; if (Feat.CarRainbow) n++; if (Feat.CarHeavy) n++; if (Feat.CarKillPeds) n++;
            if (Feat.AutoFlip) n++; if (Feat.AutoLockDoors) n++; if (Feat.Genocide) n++; if (Feat.HideRadar) n++;
            if (Feat.DisableTimers) n++; if (Feat.ClockSpeedOn) n++; if (Feat.FreezeTime) n++; if (Feat.FreezeTimer) n++;
            if (Feat.Nos) n++; if (Feat.AirBrake) n++; if (Feat.SuperJump) n++; if (Feat.RunSpeedOn) n++;
            if (Feat.ExplosiveBullets) n++; if (Feat.BurningBullets) n++; if (Feat.OneHitVehicle) n++;
            if (Feat.NoPeds) n++; if (Feat.NoCars) n++; if (Feat.CarMouseLook) n++;
            return n;
        }

        private void SetOverlay(bool on)
        {
            if (overlay == null) return;
            overlay.Enabled = on;
            if (on) { overlay.SetGame(G.Ready ? P.MainWindow : IntPtr.Zero); overlay.Show(); }
            else overlay.Hide();
            Log("覆盖层 " + (on ? "开" : "关"));
        }

        private void SyncPlayerUi()
        {
            if (!G.Ready) return;
            try
            {
                numHealth.Value = (decimal)Math.Max(0, Math.Min(255, (int)G.GetHealth()));
                numArmour.Value = (decimal)Math.Max(0, Math.Min(255, (int)G.GetArmour()));
                int mh = G.GetMaxHealth(); if (mh <= 0) mh = 100;
                int ma = G.GetMaxArmour(); if (ma <= 0) ma = 100;
                numMaxHp.Value = (decimal)Math.Max(1, Math.Min(255, mh));
                numMaxArmour.Value = (decimal)Math.Max(1, Math.Min(255, ma));
                Feat.MaxHealth = (int)numMaxHp.Value; Feat.MaxArmour = (int)numMaxArmour.Value;
                numMoney.Value = Math.Max(0, Math.Min(999999999, G.GetMoney()));
                numWanted.Value = Math.Max(0, Math.Min(6, G.GetWanted()));
                numHour.Value = G.GetHour(); numMinute.Value = G.GetMinute();
            }
            catch { }
        }

        // ================= 载具列表 =================
        private void LoadVehicleList()
        {
            vehicles = Data.LoadVehicles(AppDomain.CurrentDomain.BaseDirectory);
            FillVehicleList();
            Log("车辆列表：" + vehicles.Count + " 辆（data\\*.ide）");
        }

        private void FillVehicleList()
        {
            if (lstVeh == null) return;
            lstVeh.BeginUpdate();
            lstVeh.Items.Clear();
            string kind = cmbVehKind == null || cmbVehKind.SelectedItem == null ? "全部" : cmbVehKind.SelectedItem.ToString();
            string kindKey = Data.KindKey(kind);
            string q = txtSearch == null ? "" : txtSearch.Text.Trim().ToLowerInvariant();
            foreach (Data.VehDef v in vehicles)
            {
                if (kind != "全部" && v.Kind != kindKey) continue;
                if (q.Length > 0 && v.ToString().ToLowerInvariant().IndexOf(q) < 0) continue;
                lstVeh.Items.Add(v);
            }
            lstVeh.EndUpdate();
        }

        private void DoSpawn()
        {
            Data.VehDef v = null;
            int i = lstVeh == null ? -1 : lstVeh.SelectedIndex;
            if (i >= 0 && i < lstVeh.Items.Count) v = lstVeh.Items[i] as Data.VehDef;
            if (v == null) { Log("先在列表里选一辆车"); return; }
            // 飞机/直升机/滑翔机（kind 被 ide 标成 car/boat）必须走 00A5，按 CAutomobile 的尺寸 new 会崩
            bool air = v.Kind == "plane" || v.Kind == "heli" || v.Name.Equals("Skimmer", StringComparison.OrdinalIgnoreCase);
            bool sit = cbWarp != null && cbWarp.Checked;
            Log("刷车 " + v.DisplayName + "：" + (air ? G.SpawnVehicleScm(v.Id, sit) : G.SpawnVehicle(v.Id, sit)));
        }

        // ================= 行人列表 =================
        private void LoadPedList()
        {
            peds = Data.LoadPeds(AppDomain.CurrentDomain.BaseDirectory);
            if (cmbGuardPed != null)
            {
                cmbGuardPed.Items.Clear();
                foreach (Data.PedDef p in peds) cmbGuardPed.Items.Add(p);
                if (cmbGuardPed.Items.Count > 0) cmbGuardPed.SelectedIndex = 0;
            }
            FillPedList();
            Log("行人模型：" + peds.Count + " 个（data\\*.ide）");
        }

        private void FillPedList()
        {
            if (lstPeds == null) return;
            lstPeds.BeginUpdate();
            lstPeds.Items.Clear();
            string kind = cmbPedKind == null || cmbPedKind.SelectedItem == null ? "全部" : cmbPedKind.SelectedItem.ToString();
            string kindKey = Data.KindKey(kind);
            string q = txtPedSearch == null ? "" : txtPedSearch.Text.Trim().ToLowerInvariant();
            foreach (Data.PedDef p in peds)
            {
                if (kind != "全部" && p.Kind != kindKey) continue;
                if (q.Length > 0 && p.ToString().ToLowerInvariant().IndexOf(q) < 0) continue;
                lstPeds.Items.Add(p);
            }
            lstPeds.EndUpdate();
        }

        private void SpawnSelectedPed(bool hostile)
        {
            Data.PedDef d = null;
            int i = lstPeds == null ? -1 : lstPeds.SelectedIndex;
            if (i >= 0 && i < lstPeds.Items.Count) d = lstPeds.Items[i] as Data.PedDef;
            if (d == null) { Log("先选一个行人模型"); return; }
            int weapon = cmbPedWeapon == null || cmbPedWeapon.SelectedItem == null ? 0 : WeaponTypeOf(cmbPedWeapon.SelectedItem.ToString());
            Log(Feat.SpawnPedAt(d.Id, hostile, weapon));
        }

        private static int WeaponTypeOf(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int sp = s.IndexOf(' ');
            int t;
            if (sp > 0 && int.TryParse(s.Substring(0, sp), out t)) return t;
            return 0;
        }

        // ================= 传送 =================
        private void ReadPosToBoxes()
        {
            float x, y, z;
            if (!G.GetPos(out x, out y, out z)) { Log("读不到坐标"); return; }
            txtX.Text = x.ToString("F2"); txtY.Text = y.ToString("F2"); txtZ.Text = z.ToString("F2");
        }

        private void DoTeleport()
        {
            float x, y, z;
            if (!float.TryParse(txtX.Text, out x) || !float.TryParse(txtY.Text, out y) || !float.TryParse(txtZ.Text, out z))
            { Log("坐标格式不对"); return; }
            if (cbPrecise != null && cbPrecise.Checked) G.TeleportPrecise(x, y, z);
            else G.SetPos(x, y, z);
            Log("已传送到 " + x.ToString("F1") + ", " + y.ToString("F1") + ", " + z.ToString("F1"));
        }

        private void RefreshBlips()
        {
            blips = G.GetBlips();
            if (lstBlips == null) return;
            lstBlips.Items.Clear();
            foreach (G.Blip b in blips) lstBlips.Items.Add(b.ToString());
            Log("雷达点：" + blips.Count + " 个");
        }

        private void TeleportToBlip()
        {
            int i = lstBlips == null ? -1 : lstBlips.SelectedIndex;
            if (i < 0 || i >= blips.Count) { Log("先选一个雷达点"); return; }
            G.Blip b = blips[i];
            if (cbPrecise != null && cbPrecise.Checked) G.TeleportPrecise(b.X, b.Y, b.Z + 1f);
            else G.SetPos(b.X, b.Y, b.Z + 1f);
            Log("已传送到雷达点 " + b);
        }

        // ================= 书签 =================
        private string BookmarkFile { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "positions.txt"); } }

        private void LoadBookmarks()
        {
            bookmarks.Clear();
            try
            {
                if (File.Exists(BookmarkFile))
                    foreach (string line in File.ReadAllLines(BookmarkFile, Encoding.UTF8))
                    {
                        string[] p = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (p.Length >= 3) bookmarks.Add(p);
                    }
            }
            catch { }
            FillBookmarks();
        }

        private void SaveBookmarks()
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (string[] b in bookmarks) lines.Add(string.Join(" ", b));
                File.WriteAllLines(BookmarkFile, lines.ToArray(), Encoding.UTF8);
            }
            catch (Exception e) { Log("保存书签失败：" + e.Message); }
        }

        private void FillBookmarks()
        {
            if (lstPositions == null) return;
            lstPositions.Items.Clear();
            foreach (string[] b in bookmarks)
            {
                string name = b.Length > 3 ? string.Join(" ", b, 3, b.Length - 3) : "(未命名)";
                lstPositions.Items.Add(name + "   [" + b[0] + ", " + b[1] + ", " + b[2] + "]");
            }
        }

        private void AddBookmark()
        {
            float x, y, z;
            if (!G.GetPos(out x, out y, out z)) { Log("读不到坐标"); return; }
            string name = "点" + (bookmarks.Count + 1) + "@" + DateTime.Now.ToString("HHmm");
            bookmarks.Add(new string[] { x.ToString("F2"), y.ToString("F2"), z.ToString("F2"), name });
            SaveBookmarks(); FillBookmarks();
            Log("已记录坐标 " + name);
        }

        private void UseBookmark()
        {
            if (lstPositions.SelectedIndex < 0 || lstPositions.SelectedIndex >= bookmarks.Count) return;
            string[] b = bookmarks[lstPositions.SelectedIndex];
            float x, y, z;
            if (!float.TryParse(b[0], out x) || !float.TryParse(b[1], out y) || !float.TryParse(b[2], out z)) return;
            G.SetPos(x, y, z);
            Log("已传送到书签");
        }

        // ================= 车库 =================
        private string GarageFile { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "garage.txt"); } }

        private void LoadGarage()
        {
            garage.Clear();
            try
            {
                if (File.Exists(GarageFile))
                    foreach (string line in File.ReadAllLines(GarageFile, Encoding.UTF8))
                    {
                        string[] p = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (p.Length >= 1) garage.Add(p);
                    }
            }
            catch { }
            FillGarage();
        }

        private void SaveGarage()
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (string[] g in garage) lines.Add(string.Join(" ", g));
                File.WriteAllLines(GarageFile, lines.ToArray(), Encoding.UTF8);
            }
            catch (Exception e) { Log("保存车库失败：" + e.Message); }
        }

        private void FillGarage()
        {
            if (lstGarage == null) return;
            lstGarage.Items.Clear();
            foreach (string[] g in garage)
            {
                int model;
                int.TryParse(g[0], out model);
                string name = model.ToString();
                foreach (Data.VehDef v in vehicles) if (v.Id == model) { name = v.DisplayName; break; }
                string colors = g.Length >= 3 ? "  颜色 " + g[1] + "/" + g[2] : "";
                lstGarage.Items.Add(name + "  [" + model + "]" + colors);
            }
        }

        private void SaveCurrentCar()
        {
            uint v = G.PlayerVehicle();
            if (v == 0) { Log("不在车上"); return; }
            int model = G.P.ReadInt16((uint)(v + G.ENT_MODEL));
            int c1 = G.P.ReadByte((uint)(v + 0x1A0));
            int c2 = G.P.ReadByte((uint)(v + 0x1A1));
            garage.Add(new string[] { model.ToString(), c1.ToString(), c2.ToString() });
            SaveGarage(); FillGarage();
            Log("已保存车型 " + model + "（颜色 " + c1 + "/" + c2 + "）");
        }

        private void SpawnFromGarage()
        {
            int i = lstGarage == null ? -1 : lstGarage.SelectedIndex;
            if (i < 0 || i >= garage.Count) { Log("先选一条车库记录"); return; }
            int model;
            if (!int.TryParse(garage[i][0], out model)) return;
            Log("车库刷车：" + G.SpawnVehicle(model, cbWarp != null && cbWarp.Checked));
            uint v = G.PlayerVehicle();
            if (v != 0 && garage[i].Length >= 3)
                G.SetColors(v, int.Parse(garage[i][1]), int.Parse(garage[i][2]));
        }

        // ================= 热键 =================
        private CheckBox cbHotkeys;
        private static readonly List<CheckBox> _toggles = new List<CheckBox>();

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // 2026-11-26：全局热键默认不注册（避免和游戏内按键冲突），
            // 需要时在「热键」页勾选「启用全局热键」。
        }

        private IntPtr _kbHook = IntPtr.Zero;
        private Native.HookProc _kbProc;                 // 字段持引用，避免委托被 GC
        private readonly HashSet<int> _hkDown = new HashSet<int>();   // 屏蔽按键自动重复

        /// <summary>开关全部全局热键（F1-F12 + Ctrl+F1-F6）。
        /// 用低级键盘钩子而不是 RegisterHotKey：F12 被系统保留给调试器、其它进程也可能抢占，
        /// 这两种情况下 RegisterHotKey 必然失败，钩子则可以照常收到按键。</summary>
        private void SetHotkeys(bool on)
        {
            if (on)
            {
                if (_kbHook == IntPtr.Zero)
                {
                    _kbProc = KbHookProc;
                    _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, Native.GetModuleHandle(null), 0);
                }
                Feat.HotkeysEnabled = _kbHook != IntPtr.Zero;
                Log(_kbHook != IntPtr.Zero
                    ? "全局热键 开（F1-F12 / Ctrl+F1-F6，底层键盘钩子）"
                    : "全局热键开启失败：系统钩子接口错误码 " + Marshal.GetLastWin32Error());
            }
            else
            {
                UnhookKeyboard();
                Log("全局热键 关");
            }
        }

        private void UnhookKeyboard()
        {
            if (_kbHook != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(_kbHook);
                _kbHook = IntPtr.Zero;
                _kbProc = null;
            }
            _hkDown.Clear();
            Feat.HotkeysEnabled = false;
        }

        /// <summary>VK → 热键编号（1-12 = F1-F12，21-26 = Ctrl+F1-F6，0 = 不处理）。</summary>
        private static int HotkeyId(int vk)
        {
            if (vk < 0x70 || vk > 0x7B) return 0;
            bool ctrl = (Native.GetAsyncKeyState(0x11) & 0x8000) != 0;
            if (ctrl) return vk <= 0x75 ? 21 + (vk - 0x70) : 0;
            return 1 + (vk - 0x70);
        }

        private IntPtr KbHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && Feat.HotkeysEnabled)
            {
                int msg = wParam.ToInt32();
                int vk = Marshal.ReadInt32(lParam);          // KBDLLHOOKSTRUCT.vkCode
                if (msg == 0x0100 || msg == 0x0104)          // WM_KEYDOWN / WM_SYSKEYDOWN
                {
                    if (_hkDown.Add(vk))
                    {
                        int id = HotkeyId(vk);
                        // 钩子回调要尽快返回，功能放到 UI 消息循环里执行
                        if (id > 0 && IsHandleCreated)
                            BeginInvoke(new Action(delegate
                            {
                                try { HotkeyAction(id); } catch (Exception ex) { Log("热键出错：" + ex.Message); }
                            }));
                    }
                }
                else if (msg == 0x0101 || msg == 0x0105)     // WM_KEYUP / WM_SYSKEYUP
                {
                    _hkDown.Remove(vk);
                }
            }
            return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private void HotkeyAction(int id)
        {
            switch (id)
            {
                case 1: SetOverlay(overlay == null ? false : !overlay.Enabled); break;
                case 2: Feat.God = !Feat.God; Log("F2 无敌 " + (Feat.God ? "开" : "关")); break;
                case 3: Feat.ArmourLock = !Feat.ArmourLock; Log("F3 无限护甲 " + (Feat.ArmourLock ? "开" : "关")); break;
                case 4: Feat.NeverWanted = !Feat.NeverWanted; Log("F4 永远0星 " + (Feat.NeverWanted ? "开" : "关")); break;
                case 5: DoSpawn(); break;
                case 6: G.RepairVehicle(); Log("F6 已修车"); break;
                case 7: if (blips.Count == 0) RefreshBlips(); if (lstBlips != null && lstBlips.Items.Count > 0) { lstBlips.SelectedIndex = 0; TeleportToBlip(); } break;
                case 8: Log("F8 " + Feat.Nearby(Feat.NearbyAction.Fire)); break;
                case 9: Feat.FlyMode = !Feat.FlyMode; Log("F9 飞行模式 " + (Feat.FlyMode ? "开（小键盘 8/2/4/6/9/3）" : "关")); break;
                case 10: Feat.FreezeTimer = !Feat.FreezeTimer; Log("F10 冻结任务计时器 " + (Feat.FreezeTimer ? "开（双层冻结）" : "关")); break;
                case 11:
                    if (cmbGuardPed != null && cmbGuardPed.SelectedItem != null)
                    {
                        Data.PedDef d = (Data.PedDef)cmbGuardPed.SelectedItem;
                        Log("F11 " + Feat.SpawnBodyguards(d.Id, (int)numCount.Value, WeaponTypeOf(cmbPedWeapon == null ? "" : cmbPedWeapon.SelectedItem.ToString())));
                    }
                    break;
                case 12:
                    // 只清「持续型功能」开关；热键总开关本身保持不变，否则按一次 F12 之后热键就全失效了
                    foreach (CheckBox cb in _toggles.ToArray()) if (cb != cbHotkeys) cb.Checked = false;
                    Feat.ClearStates();
                    G.RestorePatches();
                    Log("F12 已关闭所有持续型功能并还原代码补丁");
                    break;
                case 21: Feat.AirBrake = !Feat.AirBrake; Log("Ctrl+F1 空中刹车 " + (Feat.AirBrake ? "开" : "关")); break;
                case 22: Feat.Nos = !Feat.Nos; Log("Ctrl+F2 氮气加速 " + (Feat.Nos ? "开" : "关")); break;
                case 23: Feat.SuperJump = !Feat.SuperJump; Log("Ctrl+F3 超级跳 " + (Feat.SuperJump ? "开" : "关")); break;
                case 24: Log(Feat.GatherPickups(0)); RefreshPickupLabel(); break;
                case 25: Log(Feat.GatherPickups(1)); RefreshPickupLabel(); break;
                case 26: Log(G.BringVehicle()); break;
            }
        }
    }
}
