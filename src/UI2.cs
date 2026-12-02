// UI2.cs - 主界面第二部分：载具 / 行人 / 世界 / 传送 / 作弊码 / 热键 / 关于
//         以及连接、周期刷新、热键注册、书签与车库。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        private Label lblVehState;
        private CheckBox cbWarp;
        private NumericUpDown numCount, numSpeed, numPedDen, numCarDen, numGravity, numHour, numMinute, numClockSpeed;
        private CheckBox cbPrecise;
        private Label lblMissionTimer;

        // ================= 载具 =================
        private void BuildVehicleTab()
        {
            TabPage t = NewTab(tabs, "载具");

            GroupBox g1 = Group(t, "当前载具", 8, 8, 470, 226);
            lblVehState = Lbl(g1, "当前载具：无（步行）", 12, 24, 440);
            Btn(g1, "修车", 12, 54, 110, 30, delegate { G.RepairVehicle(); Log("已修复当前载具"); });
            Btn(g1, "翻正", 130, 54, 80, 30, delegate { uint v = G.PlayerVehicle(); if (v != 0) { G.FlipUpright(v); Log("已翻正"); } });
            Btn(g1, "停车", 218, 54, 80, 30, delegate { uint v = G.PlayerVehicle(); if (v != 0) { G.SetVelocity(v, 0, 0, 0); Log("已停车"); } });
            Btn(g1, "助推", 306, 54, 80, 30, delegate { uint v = G.PlayerVehicle(); if (v != 0) { G.Boost(v, 0.35f); Log("已助推"); } });
            Btn(g1, "跳跃", 12, 90, 80, 30, delegate { uint v = G.PlayerVehicle(); if (v != 0) { G.VehicleJump(v); Log("已跳跃"); } });
            Btn(g1, "开锁", 100, 90, 80, 30, delegate { G.SetDoorLock(1); Log("车门解锁"); });
            Btn(g1, "锁车", 188, 90, 80, 30, delegate { G.SetDoorLock(2); Log("车门上锁"); });
            Btn(g1, "炸车", 276, 90, 80, 30, delegate { G.BlowUpVehicle(); Log("载具已引爆"); });
            Btn(g1, "删除", 364, 90, 90, 30, delegate
            {
                uint v = G.PlayerVehicle();
                if (v == 0) { Log("不在车上"); return; }
                // 引爆走 SCM 020B（游戏主线程）。不再在这条 UI 线程调载具虚函数 RemoveEntity：
                // 玩家在车里时游戏本来就会把车挂回世界，且与爆炸后的实体回收并发，
                // 实测 2026-11-27 07:28:27 在这条路径上触发 0xC0000005（偏移 0）。
                // 现在只引爆，残骸与池槽交给游戏自己回收（玩家会被炸死并重生）。
                int hv = G.CarHandle(v);
                if (hv > 0) Scm.Run(0x020B, hv);
                Log("已引爆当前载具，残骸由游戏回收");
            });
            Btn(g1, "坐进最近的车", 12, 126, 130, 30, delegate
            {
                uint me = G.PlayerPed(); uint v = G.NearestVehicle(30f);
                if (me != 0 && v != 0)
                {
                    if (G.WarpIntoCar(me, v)) Log("已上车");
                    else Log("上车失败（句柄无效）");
                }
                else Log("附近没有车");
            });
            Btn(g1, "再刷一辆当前型号", 150, 126, 140, 30, delegate
            {
                uint v = G.PlayerVehicle();
                if (v == 0) { Log("不在车上"); return; }
                int model = G.P.ReadInt16((uint)(v + G.ENT_MODEL));
                Log("刷车 " + G.SpawnVehicle(model, false));
            });
            Cb(g1, "自动巡航（定速前进）", 12, 164, 200, delegate(bool on) { Feat.Cruise = on; Log("自动巡航 " + (on ? "开" : "关")); });
            Lbl(g1, "速度", 220, 166, 40);
            NumericUpDown cs = Num(g1, 262, 162, 60, 0.05m, 1.0m, 0.35m, 2);
            Btn(g1, "应用", 330, 161, 60, 26, delegate { Feat.CruiseSpeed = (float)cs.Value; Log("巡航速度 = " + cs.Value); });
            Lbl(g1, "删除载具走游戏的世界移除接口（CWorld::Remove），不会留下碰撞。", 12, 196, 440);

            GroupBox g2 = Group(t, "载具强化", 8, 242, 470, 300);
            Cb(g2, "载具无敌（锁血 + 每次清损伤）", 12, 24, 260, delegate(bool on) { Feat.CarGod = on; Log("载具无敌 " + (on ? "开" : "关")); });
            Cb(g2, "自动修复", 12, 50, 140, delegate(bool on) { Feat.CarAutoRepair = on; });
            Cb(g2, "车身防护（弹/火/爆/撞/近战）", 12, 76, 260, delegate(bool on) { Feat.CarProofs = on; });
            Cb(g2, "隐形载具", 12, 102, 140, delegate(bool on) { Feat.CarInvisible = on; if (!on && G.Ready) G.SetVisible(G.PlayerVehicle(), true); });
            Cb(g2, "防爆轮胎", 12, 128, 140, delegate(bool on) { Feat.CarBulletproofTyres = on; });
            Cb(g2, "彩虹涂装", 12, 154, 140, delegate(bool on) { Feat.CarRainbow = on; });
            Cb(g2, "重型车（推土机质量）", 12, 180, 200, delegate(bool on) { Feat.CarHeavy = on; });
            Cb(g2, "压死触到的行人", 12, 206, 200, delegate(bool on) { Feat.CarKillPeds = on; });
            Cb(g2, "自动翻正（翻车后自动扳正）", 240, 24, 220, delegate(bool on) { Feat.AutoFlip = on; });
            Cb(g2, "自动锁车门", 240, 50, 180, delegate(bool on) { Feat.AutoLockDoors = on; });
            Cb(g2, "永不摔下摩托（改摩托摔人函数入口）", 240, 76, 280, delegate(bool on)
            {
                G.SetNeverFallOffBike(on);
                Feat.CarNeverFallOffBike = on;
                Log("永不摔下摩托 " + (on ? "开" : "关"));
            });
            Lbl(g2, "「永不摔下摩托」是唯一一个会改游戏代码字节的功能（0x613920），关掉即还原。", 12, 240, 440);
            Lbl(g2, "其他强化都是实体标志/血量/质量的内存写入。", 12, 262, 440);

            GroupBox g3 = Group(t, "刷车", 486, 8, 470, 348);
            cmbVehKind = Combo(g3, 12, 24, 110, new object[] { "全部", "汽车", "摩托车", "船", "直升机", "飞机", "自行车", "火车" }, 0);
            cmbVehKind.SelectedIndexChanged += delegate { FillVehicleList(); };
            txtSearch = new TextBox();
            txtSearch.SetBounds(130, 24, 180, 24);
            txtSearch.TextChanged += delegate { FillVehicleList(); };
            g3.Controls.Add(txtSearch);
            Lbl(g3, "搜索", 316, 26, 40);
            lstVeh = new ListBox();
            lstVeh.SetBounds(12, 56, 440, 218);
            lstVeh.DoubleClick += delegate { DoSpawn(); };
            g3.Controls.Add(lstVeh);
            cbWarp = Cb(g3, "刷出后直接坐上去", 12, 282, 170, null);
            Btn(g3, "刷出这辆车", 12, 306, 130, 32, delegate { DoSpawn(); });
            Btn(g3, "重载列表", 150, 306, 110, 32, delegate { LoadVehicleList(); });

            GroupBox g4 = Group(t, "车库（保存车型+颜色）", 486, 364, 470, 178);
            lstGarage = new ListBox();
            lstGarage.SetBounds(12, 24, 440, 96);
            g4.Controls.Add(lstGarage);
            Btn(g4, "保存当前车", 12, 128, 110, 30, delegate { SaveCurrentCar(); });
            Btn(g4, "刷出选中", 130, 128, 110, 30, delegate { SpawnFromGarage(); });
            Btn(g4, "删除记录", 248, 128, 110, 30, delegate
            {
                if (lstGarage.SelectedIndex >= 0 && lstGarage.SelectedIndex < garage.Count)
                {
                    garage.RemoveAt(lstGarage.SelectedIndex);
                    SaveGarage(); FillGarage();
                }
            });
        }

        // ================= 行人 =================
        private void BuildPedTab()
        {
            TabPage t = NewTab(tabs, "行人");

            GroupBox g1 = Group(t, "保镖", 8, 8, 470, 176);
            cmbGuardPed = Combo(g1, 12, 24, 240, null, 0);
            Lbl(g1, "数量", 264, 26, 40);
            numCount = Num(g1, 306, 24, 60, 1, 12, 3, 0);
            cmbPedWeapon = Combo(g1, 12, 58, 240, WeaponNames, 15);
            Btn(g1, "刷出保镖", 264, 58, 110, 28, delegate
            {
                if (cmbGuardPed.SelectedItem == null) { Log("先选模型"); return; }
                Data.PedDef d = (Data.PedDef)cmbGuardPed.SelectedItem;
                Log(Feat.SpawnBodyguards(d.Id, (int)numCount.Value, WeaponTypeOf(cmbPedWeapon.SelectedItem.ToString())));
            });
            Btn(g1, "解散保镖", 382, 58, 76, 28, delegate { Log(Feat.Nearby(Feat.NearbyAction.Recruit) == null ? "" : "保镖已按「招为队友」方式处理，解散请用「清空附近」"); });
            Lbl(g1, "保镖会跟随你、坐你的车、攻击正在打你的人（脚本 01DE/01CB）。", 12, 98, 440);
            Btn(g1, "解散（标记不再需要）", 12, 124, 200, 30, delegate
            {
                int n = 0;
                uint me = G.PlayerPed();
                foreach (uint p in G.AllPeds())
                {
                    if (p == me) continue;
                    if (G.Dist(p, me) > 30f) continue;
                    int h = G.PedHandle(p);
                    if (h < 0) continue;
                    Scm.MarkNoLongerNeeded(h); n++;
                }
                Log("已释放 " + n + " 个最近的行人");
            });

            GroupBox g2 = Group(t, "刷人", 8, 192, 470, 320);
            cmbPedKind = Combo(g2, 12, 24, 110, new object[] { "全部", "平民男", "平民女", "警察", "帮派1", "帮派2", "帮派3", "帮派4", "罪犯", "特殊", "妓女", "急救", "消防员" }, 0);
            cmbPedKind.SelectedIndexChanged += delegate { FillPedList(); };
            txtPedSearch = new TextBox();
            txtPedSearch.SetBounds(130, 24, 160, 24);
            txtPedSearch.TextChanged += delegate { FillPedList(); };
            g2.Controls.Add(txtPedSearch);
            lstPeds = new ListBox();
            lstPeds.SetBounds(12, 56, 440, 190);
            lstPeds.DoubleClick += delegate { SpawnSelectedPed(false); };
            g2.Controls.Add(lstPeds);
            CheckBox cbHostile = Cb(g2, "敌对（会来打你）", 12, 254, 160, null);
            Btn(g2, "刷出选中模型", 12, 280, 120, 30, delegate { SpawnSelectedPed(cbHostile.Checked); });
            Btn(g2, "重载列表", 140, 280, 100, 30, delegate { LoadPedList(); });

            GroupBox g3 = Group(t, "对「附近 40 米内所有人」操作", 486, 8, 470, 300);
            Btn(g3, "点燃他们", 12, 24, 140, 34, delegate { Log(Feat.Nearby(Feat.NearbyAction.Fire)); });
            Btn(g3, "冻结", 160, 24, 100, 34, delegate { Log(Feat.Nearby(Feat.NearbyAction.Freeze)); });
            Btn(g3, "解冻", 268, 24, 100, 34, delegate { Log(Feat.Nearby(Feat.NearbyAction.Unfreeze)); });
            Btn(g3, "让他们互殴", 12, 66, 140, 34, delegate { Log(Feat.Nearby(Feat.NearbyAction.Riot)); });
            Btn(g3, "删除", 160, 66, 100, 34, delegate { Log(Feat.Nearby(Feat.NearbyAction.Delete)); });
            Btn(g3, "招为队友", 268, 66, 100, 34, delegate { Log(Feat.Nearby(Feat.NearbyAction.Recruit)); });
            Lbl(g3, "实现方式：读行人对象池的槽位与标志位（CPool<CPed>）枚举活着的行人，", 12, 116, 440);
            Lbl(g3, "再按句柄（槽位编号<<8|序号）执行脚本指令 0326/04D7/01CB/009B/01DE。", 12, 138, 440);
            Lbl(g3, "句柄会校验编号，槽位被别人复用后不会误伤。", 12, 160, 440);
            Lbl(g3, "「删除」只对 40 米内的普通行人生效。", 12, 182, 440);
        }

        // ================= 世界 =================
        private void BuildWorldTab()
        {
            TabPage t = NewTab(tabs, "世界");

            GroupBox g1 = Group(t, "时间", 8, 8, 300, 190);
            Lbl(g1, "时", 12, 26, 20);
            numHour = Num(g1, 34, 24, 60, 0, 23, 12, 0);
            Lbl(g1, "分", 102, 26, 20);
            numMinute = Num(g1, 124, 24, 60, 0, 59, 0, 0);
            Btn(g1, "设定时间", 192, 23, 96, 28, delegate { G.SetClock((int)numHour.Value, (int)numMinute.Value); Log("时间 = " + numHour.Value + ":" + numMinute.Value); });
            Btn(g1, "读当前时间", 12, 60, 110, 28, delegate { numHour.Value = G.GetHour(); numMinute.Value = G.GetMinute(); });
            Cb(g1, "冻结时间", 12, 96, 120, delegate(bool on) { Feat.FreezeTime = on; });
            Cb(g1, "冻结任务计时器", 132, 62, 160, delegate(bool on) { Feat.FreezeTimer = on; Log("任务计时器 " + (on ? "已冻结" : "已恢复")); });
            Lbl(g1, "时钟速度", 132, 98, 70);
            numClockSpeed = Num(g1, 204, 94, 60, 0.1m, 20m, 1m, 1);
            Btn(g1, "应用", 12, 126, 70, 28, delegate { Feat.ClockSpeed = (float)numClockSpeed.Value; Feat.ClockSpeedOn = true; Log("时钟速度 = " + numClockSpeed.Value); });
            Btn(g1, "还原", 88, 126, 70, 28, delegate { Feat.ClockSpeedOn = false; G.SetClockSpeed(1f); Log("时钟速度还原"); });
            lblMissionTimer = Lbl(g1, "任务计时器：--", 12, 158, 170);
            Btn(g1, "+30秒", 186, 154, 48, 24, delegate { Log(Feat.TimerAddSeconds(30)); });
            Btn(g1, "+1分", 240, 154, 48, 24, delegate { Log(Feat.TimerAddSeconds(60)); });

            GroupBox g2 = Group(t, "天气", 316, 8, 300, 190);
            cmbWeather = Combo(g2, 12, 26, 140, WeatherItems(), 0);
            Btn(g2, "应用", 162, 25, 80, 28, delegate
            {
                if (cmbWeather.SelectedIndex == 0) { G.ReleaseWeather(); Log("已解除天气强制"); }
                else { G.ForceWeather(cmbWeather.SelectedIndex - 1); Log("强制天气 #" + (cmbWeather.SelectedIndex - 1)); }
            });
            Lbl(g2, "天气编号是游戏内部编号（0 起，0-25）。", 12, 66, 270);
            Lbl(g2, "强制后天气会立刻重算（调用游戏天气强制接口）。", 12, 88, 270);

            GroupBox g3 = Group(t, "全局参数", 8, 206, 620, 200);
            Lbl(g3, "游戏速度", 12, 26, 70);
            numSpeed = Num(g3, 90, 24, 80, 0.10m, 5.00m, 1.00m, 2);
            Btn(g3, "应用", 178, 23, 70, 26, delegate { G.SetTimeScale((float)numSpeed.Value); Log("游戏速度 = " + numSpeed.Value); });
            Btn(g3, "还原", 254, 23, 70, 26, delegate { G.SetTimeScale(1f); numSpeed.Value = 1m; });
            Lbl(g3, "行人密度", 12, 62, 70);
            numPedDen = Num(g3, 90, 60, 80, 0m, 5m, 1m, 2);
            Btn(g3, "应用", 178, 59, 70, 26, delegate { G.SetPedDensity((float)numPedDen.Value); Log("行人密度 = " + numPedDen.Value); });
            Lbl(g3, "车辆密度", 12, 98, 70);
            numCarDen = Num(g3, 90, 96, 80, 0m, 5m, 1m, 2);
            Btn(g3, "应用", 178, 95, 70, 26, delegate { G.SetCarDensity((float)numCarDen.Value); Log("车辆密度 = " + numCarDen.Value); });
            Lbl(g3, "重力倍率", 12, 134, 70);
            numGravity = Num(g3, 90, 132, 80, 0m, 2m, 0.01m, 4);
            Btn(g3, "应用", 178, 131, 70, 26, delegate { G.SetGravity((float)numGravity.Value); Log("重力 = " + numGravity.Value); });
            Btn(g3, "还原 0.008", 254, 131, 90, 26, delegate { G.SetGravity(0.008f); numGravity.Value = 0.008m; });
            Lbl(g3, "说明：速度/密度/重力为全局浮点；密度过高明显掉帧。", 12, 168, 580);

            GroupBox g4 = Group(t, "特殊", 636, 206, 320, 200);
            Cb(g4, "屠杀模式（附近全灭）", 12, 24, 200, delegate(bool on) { Feat.Genocide = on; Log("屠杀模式 " + (on ? "开" : "关")); });
            Cb(g4, "隐藏雷达", 12, 52, 140, delegate(bool on) { Feat.SetRadarHidden(on); Log("隐藏雷达 " + (on ? "开" : "关")); });
            Cb(g4, "关闭任务/狂暴倒计时", 12, 80, 220, delegate(bool on) { Feat.DisableTimers = on; });
            Cb(g4, "无行人（密度持续 0）", 12, 108, 200, delegate(bool on) { Feat.NoPeds = on; Log("无行人 " + (on ? "开" : "关")); });
            Cb(g4, "无交通（密度持续 0）", 12, 136, 200, delegate(bool on) { Feat.NoCars = on; Log("无交通 " + (on ? "开" : "关")); });
            Lbl(g4, "屠杀模式每 60ms 清一次 45 米内的行人与 30 米内车辆，", 12, 166, 300);
            Lbl(g4, "你自己和你开的车会被跳过。", 12, 186, 300);

            GroupBox g6 = Group(t, "界面", 8, 416, 620, 170);
            Cb(g6, "隐藏界面（血条/雷达/武器/金钱/时钟全隐藏）", 12, 24, 420, delegate(bool on) { Feat.HideHud = on; Log("隐藏界面 " + (on ? "开" : "关")); });
            Lbl(g6, "直接写界面绘制开关（CHud::m_Wants_To_Draw_Hud，0xA10B45）= 0，关掉写回 1。", 12, 54, 590);
            Lbl(g6, "过场/任务脚本可能把它改回 1，周期任务会每 20ms 再按回去。", 12, 76, 590);
            Cb(g6, "自由相机（WASD 平移，空格/Shift 升降，鼠标转视角）", 12, 100, 480, delegate(bool on)
            {
                Feat.FreeCam = on;
                if (!on) Feat.EndFreeCam();
                Log("自由相机 " + (on ? "开" : "关"));
            });
            Lbl(g6, "脚本指令 015F 固定相机 + 0160 指向；关掉时发 0164 跳切指令交还游戏相机。", 12, 130, 590);

            GroupBox g5 = Group(t, "统计（直接写游戏统计表）", 636, 416, 320, 130);
            Lbl(g5, "杀人", 12, 24, 50);
            NumericUpDown nk = Num(g5, 66, 22, 100, 0, 999999, (decimal)G.GetStat(G.STAT_PEOPLE_KILLED), 0);
            Btn(g5, "写", 176, 21, 50, 26, delegate { G.SetStat(G.STAT_PEOPLE_KILLED, (int)nk.Value); Log("统计 杀人 = " + nk.Value); });
            Lbl(g5, "炸车", 12, 52, 50);
            NumericUpDown nc = Num(g5, 66, 50, 100, 0, 999999, (decimal)G.GetStat(G.STAT_CARS_EXPLODED), 0);
            Btn(g5, "写", 176, 49, 50, 26, delegate { G.SetStat(G.STAT_CARS_EXPLODED, (int)nc.Value); Log("统计 炸车 = " + nc.Value); });
            Lbl(g5, "命中", 12, 80, 50);
            NumericUpDown nh = Num(g5, 66, 78, 100, 0, 9999999, (decimal)G.GetStat(G.STAT_BULLETS_HIT), 0);
            Btn(g5, "读全部", 236, 21, 74, 26, delegate
            {
                nk.Value = Math.Max(0, Math.Min(999999, G.GetStat(G.STAT_PEOPLE_KILLED)));
                nc.Value = Math.Max(0, Math.Min(999999, G.GetStat(G.STAT_CARS_EXPLODED)));
                nh.Value = Math.Max(0, Math.Min(9999999, G.GetStat(G.STAT_BULLETS_HIT)));
                Log("已读取统计");
            });
            Btn(g5, "写", 176, 77, 50, 26, delegate { G.SetStat(G.STAT_BULLETS_HIT, (int)nh.Value); Log("统计 命中 = " + nh.Value); });
        }

        private static object[] WeatherItems()
        {
            List<object> l = new List<object>();
            l.Add("解除强制");
            for (int i = 0; i <= 25; i++) l.Add("天气 #" + i);
            return l.ToArray();
        }

        // ================= 传送 =================
        private void BuildTeleportTab()
        {
            TabPage t = NewTab(tabs, "传送");

            GroupBox g1 = Group(t, "坐标传送", 8, 8, 470, 210);
            Lbl(g1, "X", 12, 30, 16);
            txtX = new TextBox(); txtX.SetBounds(30, 28, 110, 24); g1.Controls.Add(txtX);
            Lbl(g1, "Y", 150, 30, 16);
            txtY = new TextBox(); txtY.SetBounds(168, 28, 110, 24); g1.Controls.Add(txtY);
            Lbl(g1, "Z", 288, 30, 16);
            txtZ = new TextBox(); txtZ.SetBounds(306, 28, 110, 24); g1.Controls.Add(txtZ);
            cbPrecise = Cb(g1, "精确传送（先载入碰撞与场景）", 12, 60, 280, null);
            Btn(g1, "读取当前位置", 12, 90, 120, 30, delegate { ReadPosToBoxes(); });
            Btn(g1, "传送", 140, 90, 100, 30, delegate { DoTeleport(); });
            Lbl(g1, "精确传送会先载入碰撞与场景（调用游戏的碰撞载入接口）再落地，", 12, 132, 440);
            Lbl(g1, "普通传送只写坐标（快，但可能落进未加载区域）。", 12, 154, 440);

            GroupBox g2 = Group(t, "雷达点（游戏内任务/商店/图标）", 486, 8, 470, 290);
            lstBlips = new ListBox();
            lstBlips.SetBounds(12, 24, 440, 160);
            lstBlips.DoubleClick += delegate { TeleportToBlip(); };
            g2.Controls.Add(lstBlips);
            Btn(g2, "刷新", 12, 194, 80, 30, delegate { RefreshBlips(); });
            Btn(g2, "传送到选中的点", 100, 194, 140, 30, delegate { TeleportToBlip(); });
            Btn(g2, "传送到第一个任务点", 248, 194, 170, 30, delegate
            {
                RefreshBlips();
                if (lstBlips.Items.Count > 0) { lstBlips.SelectedIndex = 0; TeleportToBlip(); }
                else Log("没有可用的雷达点");
            });
            Btn(g2, "传送到地图标记", 12, 232, 210, 30, delegate
            {
                float wx, wy, wz;
                if (!G.GetCoordBlip(out wx, out wy, out wz)) { Log("没有坐标类雷达点"); return; }
                G.TeleportPrecise(wx, wy, wz + 1f);
                Log("已传送到地图标记 " + wx.ToString("F0") + "," + wy.ToString("F0"));
            });
            Btn(g2, "读标记坐标", 230, 232, 130, 30, delegate
            {
                float wx, wy, wz;
                if (!G.GetCoordBlip(out wx, out wy, out wz)) { Log("没有坐标类雷达点"); return; }
                txtX.Text = wx.ToString("F1"); txtY.Text = wy.ToString("F1"); txtZ.Text = (wz + 1f).ToString("F1");
                Log("已填入地图标记坐标");
            });

            GroupBox g3 = Group(t, "位置书签", 8, 224, 470, 316);
            lstPositions = new ListBox();
            lstPositions.SetBounds(12, 24, 440, 200);
            lstPositions.DoubleClick += delegate { UseBookmark(); };
            g3.Controls.Add(lstPositions);
            Btn(g3, "记录当前坐标", 12, 234, 130, 30, delegate { AddBookmark(); });
            Btn(g3, "传送到选中书签", 148, 234, 140, 30, delegate { UseBookmark(); });
            Btn(g3, "删除", 296, 234, 90, 30, delegate
            {
                if (lstPositions.SelectedIndex >= 0 && lstPositions.SelectedIndex < bookmarks.Count)
                { bookmarks.RemoveAt(lstPositions.SelectedIndex); SaveBookmarks(); FillBookmarks(); }
            });
            Lbl(g3, "书签保存在程序目录 positions.txt（每行 x y z 名称）。", 12, 276, 440);
        }

        // ================= 作弊码 =================
        private void BuildCheatTab()
        {
            TabPage t = NewTab(tabs, "作弊码");
            tabCheats = t;
            Lbl(t, "分组", 12, 12, 40);
            cmbCheatGroup = Combo(t, 56, 10, 200, null, 0);
            List<object> names = new List<object>();
            foreach (CheatGroup g in Data.Cheats) names.Add(g.Name);
            cmbCheatGroup.Items.Clear();
            cmbCheatGroup.Items.AddRange(names.ToArray());
            cmbCheatGroup.SelectedIndex = 0;
            cmbCheatGroup.SelectedIndexChanged += delegate { RebuildCheatButtons(); };
            Btn(t, "关闭全部状态型作弊", 276, 8, 160, 28, delegate { TurnOffAllFlags(); });
            Lbl(t, "（行人群殴 / 行人攻击你 属一次性覆盖，需重读存档）", 446, 14, 480);

            flowCheats = new FlowLayoutPanel();
            flowCheats.SetBounds(8, 44, 968, 490);
            flowCheats.AutoScroll = true;
            flowCheats.BackColor = Color.White;
            flowCheats.Padding = new Padding(8);
            t.Controls.Add(flowCheats);
            RebuildCheatButtons();
        }

        private void RebuildCheatButtons()
        {
            if (flowCheats == null || cmbCheatGroup.SelectedIndex < 0) return;
            flowCheats.SuspendLayout();
            flowCheats.Controls.Clear();
            flagBoxes.Clear();
            CheatGroup g = Data.Cheats[cmbCheatGroup.SelectedIndex];
            foreach (CheatDef c in g.Items)
            {
                CheatFlag f = Data.FindFlag(c.Code);
                if (f != null && !Data.IsOneWay(c.Code))
                {
                    CheckBox cb = new CheckBox();
                    cb.Text = c.Desc + "   [" + c.Code + "]";
                    cb.AutoSize = false;
                    cb.SetBounds(0, 0, 460, 30);
                    cb.Tag = f;
                    cb.CheckedChanged += new EventHandler(OnFlagBox);
                    flowCheats.Controls.Add(cb);
                    flagBoxes.Add(cb);
                }
                else
                {
                    Button b = new Button();
                    b.Text = c.Desc;
                    b.Tag = c.Code;
                    b.SetBounds(0, 0, 230, 34);
                    b.FlatStyle = FlatStyle.System;
                    b.Click += new EventHandler(OnCheatButton);
                    flowCheats.Controls.Add(b);
                }
            }
            flowCheats.ResumeLayout();
            RefreshFlagBoxes();
        }

        private void OnCheatButton(object sender, EventArgs e)
        {
            string code = (string)((Button)sender).Tag;
            // 「刷车」组：游戏自身实现会把车刷在同一点上堆叠、爆炸，玩家死亡重生阶段偶发崩溃；
            // 改为修改器按环形空位创建同一车型（见 G.SpawnCheatVehicle）。
            int model;
            if (Data.CheatVehicleModels.TryGetValue(code, out model))
            {
                Log("作弊码：" + Data.DescOf(code) + "  [" + code + "] → " + G.SpawnCheatVehicle(code));
                return;
            }
            G.Cheat(code);
            Log("作弊码：" + Data.DescOf(code) + "  [" + code + "]");
        }

        private void OnFlagBox(object sender, EventArgs e)
        {
            if (loadingFlags) return;
            CheckBox cb = (CheckBox)sender;
            CheatFlag f = (CheatFlag)cb.Tag;
            Data.SetFlag(f, cb.Checked);
            Log("作弊开关：" + Data.DescOf(f.Code) + " → " + (cb.Checked ? "开" : "关"));
        }

        private void RefreshFlagBoxes()
        {
            if (flagBoxes.Count == 0) return;
            loadingFlags = true;
            foreach (CheckBox cb in flagBoxes)
            {
                CheatFlag f = (CheatFlag)cb.Tag;
                try { cb.Checked = Data.FlagOn(f); } catch { }
            }
            loadingFlags = false;
        }

        private void TurnOffAllFlags()
        {
            foreach (CheatFlag f in Data.Flags) Data.SetFlag(f, false);
            RefreshFlagBoxes();
            Log("已关闭全部状态型作弊");
        }

        // ================= 热键 =================
        private void BuildHotkeyTab()
        {
            TabPage t = NewTab(tabs, "热键");
            cbHotkeys = Cb(t, "启用全局热键（F1-F12 / Ctrl+F1-F6）—— 默认关闭，避免和游戏内按键冲突", 12, 10, 700, delegate(bool on)
            {
                SetHotkeys(on);
            });
            Btn(t, "一键关闭所有持续型功能（等同 F12）", 740, 8, 230, 28, delegate
            {
                foreach (CheckBox cb in _toggles.ToArray()) if (cb != cbHotkeys) cb.Checked = false;
                Feat.ClearStates();
                G.RestorePatches();
                Log("已关闭所有持续型功能并还原代码补丁");
            });
            TextBox tb = new TextBox();
            tb.Multiline = true; tb.ReadOnly = true; tb.ScrollBars = ScrollBars.Vertical;
            tb.SetBounds(8, 44, 968, 494);
            tb.Font = new Font("Consolas", 9.5f);
            tb.Text =
                "全局热键（需先勾选上面的「启用全局热键」；游戏在前台也生效）\r\n" +
                "───────────────────────────────────────────────\r\n" +
                "F1    覆盖层开/关（坐标、速度、载具血量、生效功能）\r\n" +
                "F2    无敌 开/关\r\n" +
                "F3    无限护甲 开/关\r\n" +
                "F4    永远 0 星 开/关\r\n" +
                "F5    刷出列表里选中的车\r\n" +
                "F6    修车\r\n" +
                "F7    传送到第一个雷达点（任务标记）\r\n" +
                "F8    点燃附近 40 米的行人\r\n" +
                "F9    飞行模式 开/关\r\n" +
                "F10   冻结任务计时器 开/关（= 世界页的「冻结任务计时器」）\r\n" +
                "F11   刷保镖（用「行人」页选的模型与数量）\r\n" +
                "F12   一键关闭所有持续型功能\r\n\r\n" +
                "Ctrl+F1   空中刹车 / 悬停 开/关（按住空格往空中钉住）\r\n" +
                "Ctrl+F2   氮气加速 开/关（按住 Shift 补推力）\r\n" +
                "Ctrl+F3   超级跳 开/关\r\n" +
                "Ctrl+F4   聚拢所有武器拾取物\r\n" +
                "Ctrl+F5   聚拢所有隐藏包裹\r\n" +
                "Ctrl+F6   把最近的载具拉到面前\r\n\r\n" +
                "飞行模式下的移动键（不需要切窗口）：\r\n" +
                "  小键盘 8 / 2   前进 / 后退\r\n" +
                "  小键盘 4 / 6   左移 / 右移\r\n" +
                "  小键盘 9 / 3   上升 / 下降\r\n\r\n" +
                "说明：热键用底层键盘钩子捕获，不占用系统热键注册表，\r\n" +
                "F12 / Ctrl+F5 这类被系统或其它进程占用的按键也能正常触发；\r\n" +
                "默认不启用，需要时在顶部勾选，避免 F1/F2 这类键和游戏内功能撞车。\r\n" +
                "所有热键对应的功能在其它页签都有按钮，不依赖热键也能全部操作。\r\n";
            t.Controls.Add(tb);
        }

        // ================= 关于 =================
        private void BuildAboutTab()
        {
            TabPage t = NewTab(tabs, "关于");
            TextBox tb = new TextBox();
            tb.Multiline = true; tb.ReadOnly = true; tb.ScrollBars = ScrollBars.Vertical;
            tb.SetBounds(8, 8, 968, 530);
            tb.Font = new Font("Consolas", 9f);
            tb.Text = AboutText();
            t.Controls.Add(tb);
        }
    }
}
