// UI4.cs - 「无双」页：侠盗无双 0.3 / FLiNG 修改器的功能对齐界面。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        private Label lblPick;
        private CheckBox cbNos, cbAirBrake, cbSuperJump, cbRunFast;
        private int _pickTick;

        private void BuildWushuangTab()
        {
            TabPage t = NewTab(tabs, "无双");
            tabWushuang = t;

            // ---------------- 驾驶 ----------------
            GroupBox g1 = Group(t, "驾驶（侠盗无双对齐）", 8, 8, 470, 268);
            cbNos = Cb(g1, "氮气加速（按住 Shift，沿车头补推力）", 12, 24, 430, delegate(bool on)
            {
                Feat.Nos = on;
                Log("氮气加速 " + (on ? "开（按住 Shift）" : "关"));
            });
            cbAirBrake = Cb(g1, "空中刹车 / 悬停（按住空格，WASD 平移）", 12, 50, 440, delegate(bool on)
            {
                Feat.AirBrake = on;
                Log("空中刹车 " + (on ? "开（按住空格）" : "关"));
            });
            cbSuperJump = Cb(g1, "超级跳（起跳时追加一次上升冲量）", 12, 76, 380, delegate(bool on)
            {
                Feat.SuperJump = on;
                Log("超级跳 " + (on ? "开" : "关"));
            });
            cbRunFast = Cb(g1, "超级速度（步行速度拉到设定值）", 12, 102, 380, delegate(bool on)
            {
                Feat.RunSpeedOn = on;
                Log("超级速度 " + (on ? "开" : "关"));
            });

            Lbl(g1, "氮气推力", 12, 136, 70);
            NumericUpDown nos = Num(g1, 88, 134, 70, 0.02m, 0.5m, 0.10m, 2);
            Btn(g1, "应用", 164, 133, 60, 26, delegate { Feat.NosPower = (float)nos.Value; Log("氮气推力 = " + nos.Value); });
            Lbl(g1, "跳力", 236, 136, 40);
            NumericUpDown jump = Num(g1, 278, 134, 70, 0.1m, 1.5m, 0.42m, 2);
            Btn(g1, "应用", 354, 133, 60, 26, delegate { Feat.JumpPower = (float)jump.Value; Log("跳跃冲量 = " + jump.Value); });

            Btn(g1, "立即加速", 12, 170, 100, 30, delegate
            {
                uint v = G.PlayerVehicle();
                if (v == 0) { Log("不在车上"); return; }
                G.Boost(v, 0.35f);
                Log("已助推");
            });
            Btn(g1, "车辆瞬移到面前", 120, 170, 130, 30, delegate { Log(G.BringVehicle()); });
            Btn(g1, "传送到载具旁", 258, 170, 120, 30, delegate { Log(G.WarpToVehicle()); });
            Lbl(g1, "空格同时是手刹：地面上按住会把车钉死，空中按住就是悬停/刹车。", 12, 210, 440);
            Lbl(g1, "这些功能都靠 20ms 周期任务写内存，不需要注入动态链接库。", 12, 232, 440);

            // ---------------- 拾取物 ----------------
            GroupBox g2 = Group(t, "拾取物聚拢（对应「所有武器/包裹集中在一个地方」）", 486, 8, 470, 196);
            lblPick = Lbl(g2, "统计：--", 12, 24, 440);
            Btn(g2, "聚拢所有武器", 12, 56, 140, 32, delegate { Log(Feat.GatherPickups(0)); RefreshPickupLabel(); });
            Btn(g2, "聚拢隐藏包裹", 160, 56, 140, 32, delegate { Log(Feat.GatherPickups(1)); RefreshPickupLabel(); });
            Btn(g2, "全部聚拢", 308, 56, 120, 32, delegate { Log(Feat.GatherPickups(2)); RefreshPickupLabel(); });
            Btn(g2, "刷新统计", 12, 96, 100, 28, delegate { RefreshPickupLabel(); });
            Btn(g2, "导出清单", 120, 96, 100, 28, delegate { Log(G.ExportPickups()); });
            Btn(g2, "刷武器箱", 228, 96, 100, 28, delegate { Log(Feat.SpawnPickupRing(0, 30)); RefreshPickupLabel(); });
            Btn(g2, "刷包裹箱", 336, 96, 100, 28, delegate { Log(Feat.SpawnPickupRing(1, 30)); RefreshPickupLabel(); });
            Lbl(g2, "实现：直接改写拾取物表（0x945D30，336 × 0x34）里的坐标，", 12, 128, 440);
            Lbl(g2, "并同步改写对应物件的坐标与速度，按 10 列网格排在玩家前方。", 12, 150, 440);
            Lbl(g2, "已收集的包裹（类型 0）不会复活，这一点与无双一致。", 12, 172, 440);

            // ---------------- 一键召唤 / 作弊 ----------------
            GroupBox g3 = Group(t, "一键召唤 / 视野与交通", 8, 284, 948, 268);
            Lbl(g3, "召唤", 12, 24, 60);
            Btn(g3, "坦克", 60, 20, 90, 30, delegate { Log(G.SpawnSpecial("tank", true)); });
            Btn(g3, "飞机", 158, 20, 90, 30, delegate { Log(G.SpawnSpecial("plane", true)); });
            Btn(g3, "直升机", 256, 20, 90, 30, delegate { Log(G.SpawnSpecial("heli", true)); });
            Btn(g3, "随机车", 354, 20, 90, 30, delegate { Log(G.SpawnSpecial("random", true)); });

            Lbl(g3, "交通", 12, 70, 60);
            Btn(g3, "信号灯全绿", 60, 66, 110, 30, delegate { CheatToggle("GREENLIGHT", sessionGreen, delegate(bool on) { sessionGreen = on; }); });
            Btn(g3, "激进交通", 178, 66, 100, 30, delegate { CheatToggle("MIAMITRAFFIC", sessionTraffic, delegate(bool on) { sessionTraffic = on; }); });
            Btn(g3, "武装路人", 286, 66, 100, 30, delegate { G.Cheat("OURGODGIVENRIGHTTOBEARMS"); Log("作弊码：武装路人"); });
            Btn(g3, "行人暴动", 394, 66, 100, 30, delegate { G.Cheat("FIGHTFIGHTFIGHT"); Log("作弊码：行人群殴"); });
            Btn(g3, "吸引女性", 502, 66, 100, 30, delegate { G.Cheat("FANNYMAGNET"); Log("作弊码：女人跟随你"); });
            Btn(g3, "行人攻击你", 610, 66, 110, 30, delegate { G.Cheat("NOBODYLIKESME"); Log("作弊码：行人攻击你"); });

            Lbl(g3, "载具", 12, 116, 60);
            Btn(g3, "水上行驶", 60, 112, 100, 30, delegate { CheatToggle("SEAWAYS", sessionSeaways, delegate(bool on) { sessionSeaways = on; }); });
            Btn(g3, "载具飞行", 168, 112, 100, 30, delegate { CheatToggle("COMEFLYWITHME", sessionFlyCar, delegate(bool on) { sessionFlyCar = on; }); });
            Btn(g3, "改善操控", 276, 112, 100, 30, delegate { CheatToggle("GRIPISEVERYTHING", sessionGrip, delegate(bool on) { sessionGrip = on; }); });
            Btn(g3, "船会飞", 384, 112, 100, 30, delegate { CheatToggle("AIRSHIP", sessionAirship, delegate(bool on) { sessionAirship = on; }); });
            Btn(g3, "只剩轮子", 492, 112, 100, 30, delegate { CheatToggle("WHEELSAREALLINEED", sessionWheels, delegate(bool on) { sessionWheels = on; }); });

            Lbl(g3, "说明：这几项直接写游戏自己的作弊开关变量（与「作弊码」页共用），", 12, 160, 900);
            Lbl(g3, "点一下开、再点一下关；不需要输入作弊码，也不会弹「作弊已激活」提示。", 12, 182, 900);
            Lbl(g3, "「行人暴动 / 行人攻击你」是一次性覆盖，重读存档才会恢复。", 12, 204, 900);

            Lbl(g3, "当前车颜色", 12, 238, 80);
            NumericUpDown c1 = Num(g3, 96, 236, 60, 0, 255, 0, 0);
            NumericUpDown c2 = Num(g3, 162, 236, 60, 0, 255, 0, 0);
            Btn(g3, "应用到当前车", 230, 235, 110, 26, delegate
            {
                uint v = G.PlayerVehicle();
                if (v == 0) { Log("不在车上"); return; }
                G.SetColors(v, (int)c1.Value, (int)c2.Value);
                Log("颜色 = " + c1.Value + "/" + c2.Value);
            });
            Btn(g3, "读当前颜色", 348, 235, 100, 26, delegate
            {
                uint v = G.PlayerVehicle();
                if (v == 0) { Log("不在车上"); return; }
                c1.Value = G.P.ReadByte((uint)(v + 0x1A0));
                c2.Value = G.P.ReadByte((uint)(v + 0x1A1));
                Log("当前颜色 = " + c1.Value + "/" + c2.Value);
            });

            GroupBox g4 = Group(t, "体型缩放（整身巨人 / 迷你）", 486, 212, 470, 62);
            Lbl(g4, "倍率", 12, 26, 40);
            NumericUpDown bs = Num(g4, 54, 22, 60, 0.3m, 3.0m, 1m, 2);
            Btn(g4, "应用", 122, 21, 70, 26, delegate { Feat.BodyScale = (float)bs.Value; Log("体型缩放 = " + bs.Value); });
            Btn(g4, "还原 1.0", 200, 21, 80, 26, delegate { Feat.BodyScale = 1f; bs.Value = 1m; Log("体型还原"); });
            Lbl(g4, "整身缩放；1.5-2.0 巨人，0.3-0.7 迷你", 290, 26, 175);

            TabPage mt = NewTab(tabs, "模型缩放");
            GroupBox g6 = Group(mt, "大头模式（只缩头骨）", 8, 8, 470, 62);
            Lbl(g6, "倍率", 12, 26, 40);
            NumericUpDown hs = Num(g6, 54, 22, 60, 1m, 3.0m, 1m, 2);
            Btn(g6, "应用", 122, 21, 70, 26, delegate { Feat.HeadScale = (float)hs.Value; Log("大头 = " + hs.Value); });
            Btn(g6, "还原 1.0", 200, 21, 80, 26, delegate { Feat.HeadScale = 1f; hs.Value = 1m; Log("大头还原"); });
            Lbl(g6, "只缩头骨骨骼（编号 5），身体不变", 290, 26, 175);

            GroupBox g5 = Group(mt, "模型替换（奥特曼 · 可逆）", 8, 80, 470, 96);
            Btn(g5, "安装奥特曼模型", 12, 24, 140, 28, delegate
            {
                string g = Ultra.FindGameDir();
                string refDir = System.IO.Path.Combine(g ?? "", "工具\\_ref\\侠盗无双0.3");
                Log("安装奥特曼模型（需先退出游戏）...");
                Log(Ultra.Install(System.IO.Path.Combine(refDir, "player.dff"), System.IO.Path.Combine(refDir, "models\\player.bmp")));
            });
            Btn(g5, "还原原模型", 160, 24, 110, 28, delegate
            {
                Log("还原原模型（需先退出游戏）...");
                Log(Ultra.Uninstall());
            });
            Lbl(g5, "改的是 models\\gta3.img 里的 player.dff；备份在 工具\\备份\\ultraman.txt，可随时还原；重启游戏生效。", 12, 62, 450);
        }

        private bool sessionGreen, sessionTraffic, sessionSeaways, sessionFlyCar, sessionGrip, sessionAirship, sessionWheels;

        private void CheatToggle(string code, bool current, Toggle setter)
        {
            CheatFlag f = Data.FindFlag(code);
            if (f == null) { Log("没有这个作弊开关：" + code); return; }
            bool on = !current;
            Data.SetFlag(f, on);
            setter(on);
            Log("作弊开关 " + Data.DescOf(code) + " → " + (on ? "开" : "关"));
        }

        private void RefreshPickupLabel()
        {
            if (lblPick == null) return;
            if (!G.Ready) { lblPick.Text = "统计：未连接游戏"; return; }
            int w, p, other;
            try
            {
                w = G.CountPickups(0); p = G.CountPickups(1);
                other = G.GetPickupList().Count - w - p;
            }
            catch { lblPick.Text = "统计：读取失败"; return; }
            lblPick.Text = string.Format("统计：武器拾取物 {0} 个 / 隐藏包裹 {1} 个 / 其它 {2} 个（共 336 槽）", w, p, other);
        }
    }
}
