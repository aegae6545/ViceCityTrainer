// UI.cs - 罪恶都市全能修改器 主界面（第一部分：框架 / 玩家 / 战斗 / 武器）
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
    internal sealed partial class MainForm : Form
    {
        private delegate void Toggle(bool on);

        private GameProcess P = new GameProcess();
        private TabControl tabs;
        private ListBox log;
        private Label lblStatus, lblState, lblVeh;
        private System.Windows.Forms.Timer uiTimer;
        private Thread tickThread;
        private volatile bool running = true;
        private OverlayForm overlay;

        // controls the periodic refresh touches
        private NumericUpDown numHealth, numArmour, numMoney, numWanted, numMaxHp, numMaxArmour, numFov;
        private ListBox lstVeh, lstPeds, lstBlips, lstPositions, lstGarage;
        private TextBox txtSearch, txtX, txtY, txtZ, txtPedSearch;
        private ComboBox cmbVehKind, cmbWeapon, cmbWeather, cmbPedKind, cmbGuardPed, cmbPedWeapon, cmbCheatGroup;
        private FlowLayoutPanel flowCheats;
        private List<CheckBox> flagBoxes = new List<CheckBox>();
        private bool loadingFlags;
        /// <summary>人物出现后做一次数值同步；连上时可能还在主菜单，max health 读出来是 0。</summary>
        private bool playerSynced;

        private List<Data.VehDef> vehicles = new List<Data.VehDef>();
        private List<Data.PedDef> peds = new List<Data.PedDef>();
        private List<G.Blip> blips = new List<G.Blip>();
        private List<string[]> bookmarks = new List<string[]>();
        private List<string[]> garage = new List<string[]>();
        private TabPage tabCheats, tabWushuang, tabCombat;

        public MainForm()
        {
            Text = "罪恶都市 · 全能修改器  (GTA Vice City 1.0)";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1000, 760);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9f);
            BackColor = Color.FromArgb(246, 246, 248);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;

            BuildTop();
            tabs = new TabControl();
            tabs.SetBounds(8, 52, 984, 566);
            Controls.Add(tabs);
            BuildWushuangTab();
            BuildPlayerTab();
            BuildCombatTab();
            BuildWeaponTab();
            BuildVehicleTab();
            BuildPedTab();
            BuildWorldTab();
            BuildMissionTab();
            BuildAssetTeleportTab();
            BuildTeleportTab();
            BuildCheatTab();
            BuildHotkeyTab();
            BuildAboutTab();
            BuildBottom();
            // 调试/自检：命令行带 --mission 时直接打开任务页，--assets 打开产业·传送页
            try
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--mission") >= 0)
                {
                    int mi = tabs.TabPages.IndexOf(tabMission);
                    if (mi >= 0) tabs.SelectedIndex = mi;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--assets") >= 0)
                {
                    int ai = tabs.TabPages.IndexOf(tabAssetTp);
                    if (ai >= 0) tabs.SelectedIndex = ai;
                }
            }
            catch { }

            LoadBookmarks();
            LoadGarage();

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 300;
            uiTimer.Tick += new EventHandler(OnTick);
            uiTimer.Start();

            tickThread = new Thread(TickLoop);
            tickThread.IsBackground = true;
            tickThread.Start();

            overlay = new OverlayForm();
            Shown += delegate { AutoAttach(); };
            FormClosing += delegate
            {
                running = false;
                try { UnhookKeyboard(); } catch { }
                try { MissionMarker.RemoveNow(); } catch { }
                try { Hooks.UninstallAll(); } catch { }
                try { G.RestorePatches(); } catch { }
                try { Scm.Shutdown(); } catch { }
                try { G.FreeAll(); } catch { }
                if (P.Attached) P.Detach();
                if (overlay != null) overlay.Close();
            };
        }

        // ================= helpers =================
        private static Label Lbl(Control parent, string text, int x, int y, int w)
        {
            return Lbl(parent, text, x, y, w, 20);
        }

        private static Label Lbl(Control parent, string text, int x, int y, int w, int h)
        {
            Label l = new Label();
            l.Text = text; l.AutoSize = false;
            l.SetBounds(x, y, w, h);
            l.TextAlign = ContentAlignment.MiddleLeft;
            parent.Controls.Add(l);
            return l;
        }

        private static Button Btn(Control parent, string text, int x, int y, int w, int h, EventHandler h2)
        {
            Button b = new Button();
            b.Text = text; b.SetBounds(x, y, w, h);
            b.FlatStyle = FlatStyle.System;
            b.Click += h2;
            parent.Controls.Add(b);
            return b;
        }

        private static NumericUpDown Num(Control parent, int x, int y, int w, decimal min, decimal max, decimal val, int dec)
        {
            NumericUpDown n = new NumericUpDown();
            n.SetBounds(x, y, w, 24);
            n.Minimum = min; n.Maximum = max; n.Value = val;
            n.DecimalPlaces = dec;
            n.Increment = dec > 0 ? 0.01m : 1m;
            parent.Controls.Add(n);
            return n;
        }

        private static CheckBox Cb(Control parent, string text, int x, int y, int w, Toggle h)
        {
            CheckBox c = new CheckBox();
            c.Text = text; c.SetBounds(x, y, w, 22);
            if (h != null) c.CheckedChanged += delegate { h(c.Checked); };
            parent.Controls.Add(c);
            _toggles.Add(c);
            return c;
        }

        private static GroupBox Group(Control parent, string title, int x, int y, int w, int h)
        {
            GroupBox g = new GroupBox();
            g.Text = title; g.SetBounds(x, y, w, h);
            g.BackColor = Color.White;
            parent.Controls.Add(g);
            return g;
        }

        private static ComboBox Combo(Control parent, int x, int y, int w, object[] items, int sel)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.SetBounds(x, y, w, 24);
            if (items != null) c.Items.AddRange(items);
            if (items != null && items.Length > 0) c.SelectedIndex = Math.Max(0, Math.Min(sel, items.Length - 1));
            parent.Controls.Add(c);
            return c;
        }

        private static TabPage NewTab(TabControl t, string name)
        {
            TabPage p = new TabPage(name);
            p.BackColor = Color.FromArgb(246, 246, 248);
            p.AutoScroll = true;
            t.TabPages.Add(p);
            return p;
        }

        // ================= top / bottom =================
        private void BuildTop()
        {
            Panel p = new Panel();
            p.SetBounds(0, 0, 1000, 48);
            p.BackColor = Color.FromArgb(28, 34, 48);
            Controls.Add(p);

            Label t = new Label();
            t.Text = "罪恶都市 · 全能修改器";
            t.ForeColor = Color.White;
            t.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            t.SetBounds(14, 8, 320, 32);
            p.Controls.Add(t);

            lblStatus = new Label();
            lblStatus.Text = "未连接游戏";
            lblStatus.ForeColor = Color.FromArgb(180, 230, 190);
            lblStatus.SetBounds(340, 5, 444, 38);
            p.Controls.Add(lblStatus);

            Button btnAttach = new Button();
            btnAttach.Text = "连接游戏";
            btnAttach.SetBounds(792, 9, 96, 30);
            btnAttach.FlatStyle = FlatStyle.System;
            btnAttach.Click += new EventHandler(OnAttach);
            p.Controls.Add(btnAttach);

            Button launch = new Button();
            launch.Text = "启动游戏";
            launch.SetBounds(892, 9, 96, 30);
            launch.FlatStyle = FlatStyle.System;
            launch.Click += new EventHandler(OnLaunch);
            p.Controls.Add(launch);
        }

        private void BuildBottom()
        {
            GroupBox g = Group(this, "日志", 8, 622, 984, 130);
            log = new ListBox();
            log.SetBounds(10, 20, 964, 100);
            log.Font = new Font("Consolas", 8.5f);
            log.HorizontalScrollbar = true;
            g.Controls.Add(log);
        }

        private void Log(string s)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            log.Items.Add(line);
            if (log.Items.Count > 800) log.Items.RemoveAt(0);
            log.TopIndex = Math.Max(0, log.Items.Count - 1);
        }

        // ================= 玩家 =================
        private void BuildPlayerTab()
        {
            TabPage t = NewTab(tabs, "玩家");

            GroupBox g1 = Group(t, "生命 / 护甲", 8, 8, 310, 200);
            Lbl(g1, "生命值", 12, 24, 60);
            numHealth = Num(g1, 74, 22, 66, 0, 255, 100, 0);
            Btn(g1, "写入", 146, 21, 56, 26, delegate { G.SetHealth((float)numHealth.Value); Log("生命值 = " + numHealth.Value); });
            cbGod = Cb(g1, "无敌（持续锁血）", 12, 52, 190, delegate(bool on) { Feat.God = on; Log("无敌 " + (on ? "开" : "关")); });
            Lbl(g1, "护甲值", 12, 84, 60);
            numArmour = Num(g1, 74, 82, 66, 0, 255, 100, 0);
            Btn(g1, "写入", 146, 81, 56, 26, delegate { G.SetArmour((float)numArmour.Value); Log("护甲值 = " + numArmour.Value); });
            cbArmourLock = Cb(g1, "无限护甲（持续锁定）", 12, 112, 200, delegate(bool on) { Feat.ArmourLock = on; });
            Lbl(g1, "上限", 12, 146, 40);
            numMaxHp = Num(g1, 50, 144, 60, 1, 255, 100, 0);
            numMaxArmour = Num(g1, 116, 144, 60, 1, 255, 100, 0);
            Btn(g1, "应用上限", 182, 143, 76, 26, delegate
            {
                G.SetMaxHealth((int)numMaxHp.Value); G.SetMaxArmour((int)numMaxArmour.Value);
                Feat.MaxHealth = (int)numMaxHp.Value; Feat.MaxArmour = (int)numMaxArmour.Value;
                Log("上限 = " + numMaxHp.Value + " / " + numMaxArmour.Value);
            });
            Btn(g1, "满血满甲", 12, 172, 90, 26, delegate
            {
                // 不能用「上限」输入框里可能过期的值：修改器在主菜单连上时
                // 读到的 max health 是 0，SyncPlayerUi 会把它夹成 1，之后读档
                // 人物出现也不会自动刷新，点一次就只写 1 点血/甲，等于送死。
                uint ped = G.PlayerPed();
                if (ped == 0) { Log("找不到玩家（还在菜单/读档）"); return; }
                int st = G.P.ReadInt32((uint)(ped + G.PED_STATE));
                if (st == G.PED_DIE || st == G.PED_DEAD) { Log("人物已死亡/重生中，等重生后再补"); return; }
                int mh = G.GetMaxHealth(); if (mh <= 0) mh = 100;
                int ma = G.GetMaxArmour(); if (ma <= 0) ma = 100;
                numMaxHp.Value = Math.Max(numMaxHp.Minimum, Math.Min(numMaxHp.Maximum, mh));
                numMaxArmour.Value = Math.Max(numMaxArmour.Minimum, Math.Min(numMaxArmour.Maximum, ma));
                Feat.MaxHealth = mh; Feat.MaxArmour = ma;
                G.SetHealth(mh); G.SetArmour(ma);
                Log("已补满（生命 " + mh + " / 护甲 " + ma + "）");
            });
            Btn(g1, "自杀", 108, 172, 70, 26, delegate { G.Suicide(); Log("自杀"); });
            Btn(g1, "读当前值", 184, 172, 74, 26, delegate { SyncPlayerUi(); Log("已读取玩家数值"); });

            GroupBox g2 = Group(t, "金钱 / 通缉", 326, 8, 300, 200);
            Lbl(g2, "金钱", 12, 24, 40);
            numMoney = Num(g2, 56, 22, 120, 0, 999999999, 0, 0);
            Btn(g2, "写入", 182, 21, 60, 26, delegate { G.SetMoney((int)numMoney.Value); Feat.MoneyValue = (int)numMoney.Value; Log("金钱 = " + numMoney.Value); });
            Btn(g2, "+1万", 12, 56, 74, 26, delegate { G.AddMoney(10000); Log("金钱 +10000"); });
            Btn(g2, "+100万", 92, 56, 74, 26, delegate { G.AddMoney(1000000); Log("金钱 +1000000"); });
            Btn(g2, "+1000万", 172, 56, 80, 26, delegate { G.AddMoney(10000000); Log("金钱 +10000000"); });
            cbMoneyLock = Cb(g2, "锁定金钱", 12, 92, 130, delegate(bool on)
            {
                Feat.MoneyValue = (int)numMoney.Value; Feat.MoneyLock = on;
            });
            Lbl(g2, "星级", 12, 126, 40);
            numWanted = Num(g2, 56, 124, 50, 0, 6, 0, 0);
            Btn(g2, "设定", 112, 123, 56, 26, delegate { G.SetWanted((int)numWanted.Value); Log("星级 = " + numWanted.Value); });
            Btn(g2, "清零", 174, 123, 56, 26, delegate { G.ClearWanted(); Log("已清除通缉"); });
            Btn(g2, "+2星", 236, 123, 56, 26, delegate { G.SetWanted(Math.Min(6, G.GetWanted() + 2)); Log("星级 +2"); });
            cbStars = Cb(g2, "永远 0 星（持续压制）", 12, 160, 210, delegate(bool on) { Feat.NeverWanted = on; });

            GroupBox g3 = Group(t, "防护 / 属性", 636, 8, 320, 200);
            Cb(g3, "防弹", 12, 24, 90, delegate(bool on) { Feat.P_Bullet = on; });
            Cb(g3, "防火", 108, 24, 90, delegate(bool on) { Feat.P_Fire = on; });
            Cb(g3, "防爆", 204, 24, 90, delegate(bool on) { Feat.P_Expl = on; });
            Cb(g3, "防撞", 12, 50, 90, delegate(bool on) { Feat.P_Coll = on; });
            Cb(g3, "防近战", 108, 50, 100, delegate(bool on) { Feat.P_Melee = on; });
            Cb(g3, "隐形", 204, 50, 90, delegate(bool on) { Feat.Invisible = on; if (!on && G.Ready) G.SetVisible(G.PlayerPed(), true); });
            Cb(g3, "无限体力（跑步不喘）", 12, 78, 200, delegate(bool on) { G.SetInfiniteSprint(on); Log("无限体力 " + (on ? "开" : "关")); });
            Cb(g3, "快速换弹", 12, 104, 140, delegate(bool on) { G.SetFastReload(on); });
            Cb(g3, "不累（体力永不下降）", 160, 104, 150, delegate(bool on) { G.SetNeverTired(on); });
            Cb(g3, "全部防护一键开", 12, 134, 150, delegate(bool on)
            {
                Feat.P_Bullet = Feat.P_Fire = Feat.P_Expl = Feat.P_Coll = Feat.P_Melee = on;
            });
            Lbl(g3, "防护位是实体标志，等价于游戏自带的角色防护指令。", 12, 164, 300);

            GroupBox g4 = Group(t, "移动 / 外观 / 状态", 8, 216, 948, 236);
            Cb(g4, "人物/载具飞行（WASD 平移，空格上升，Shift 下降，自动悬停）", 12, 24, 470, delegate(bool on)
            {
                Feat.FlyMode = on;
                if (on) Feat.CaptureFlyPoint();
                Log("飞行模式 " + (on ? "开（WASD / 空格 / Shift，小键盘也可）" : "关"));
            });
            Lbl(g4, "速度", 492, 26, 40);
            NumericUpDown fs = Num(g4, 534, 22, 60, 0.1m, 2.0m, 0.55m, 2);
            Btn(g4, "应用", 600, 21, 56, 26, delegate { Feat.FlySpeed = (float)fs.Value; Log("飞行速度 = " + fs.Value); });
            Cb(g4, "超级速度", 12, 50, 120, delegate(bool on) { Feat.SuperRun = on; });
            Cb(g4, "水上行走", 140, 50, 120, delegate(bool on) { Feat.WaterWalk = on; });
            Cb(g4, "冻结位置", 268, 50, 120, delegate(bool on) { Feat.FreezePos = on; if (on) { Feat.CaptureFreezePoint(); Log("已记录冻结坐标"); } });
            Lbl(g4, "视野角度", 400, 52, 70);
            numFov = Num(g4, 472, 48, 60, 20, 150, 70, 0);
            Btn(g4, "应用", 538, 47, 56, 26, delegate { Feat.FovValue = (float)numFov.Value; Feat.FovOn = true; Log("视野角度 = " + numFov.Value); });
            Btn(g4, "还原", 600, 47, 56, 26, delegate { Feat.FovOn = false; G.SetFov(70f); Log("视野角度还原为 70"); });
            Cb(g4, "覆盖层（F1 开关）", 668, 50, 180, delegate(bool on) { SetOverlay(on); });

            lblState = Lbl(g4, "状态：--", 12, 84, 920);
            lblVeh = Lbl(g4, "载具：--", 12, 108, 920);
            Lbl(g4, "热键：F1 覆盖层  F2 无敌  F3 锁甲  F4 永不通缉  F5 刷车  F6 修车  F9 飞行  F10 冻结任务计时器", 12, 136, 920);
            Lbl(g4, "说明：生命/护甲/金钱/通缉/属性都是内存直写；防护、隐形、飞行、水上行走由 20ms 周期任务持续维持。", 12, 164, 920);
            Lbl(g4, "★ 所有「持续」类功能在人物出现（读档/开新档）后才生效；菜单里读不到玩家属正常。", 12, 188, 920);
            Btn(g4, "修复鼠标视角", 12, 205, 150, 26, delegate { DoRepairMouseLook(); });
            Cb(g4, "车内鼠标拖拽视角", 172, 208, 140, delegate(bool on)
            {
                Feat.CarMouseLook = on;
                Log("车内鼠标视角 " + (on ? "开" : "关"));
            });
            Lbl(g4, "灵敏度", 320, 210, 45);
            NumericUpDown cms = Num(g4, 370, 206, 60, 0.0005m, 0.02m, 0.0035m, 4);
            Btn(g4, "应用", 438, 205, 50, 26, delegate { Feat.CarMouseSens = (float)cms.Value; Log("车内鼠标灵敏度 = " + cms.Value); });
            Lbl(g4, "失灵时自动重置并重启", 500, 210, 140, 20);
        }

        // ================= 鼠标视角修复 =================
        private enum MouseProbeResult { CannotTest, Working, Broken }
        private string _probeWhy = "";
        private float _probeDev;

        /// <summary>检测相机是否跟鼠标：鼠标位移能进游戏但相机 beta 不变，就是 gta_vc.set 控制绑定坏掉的老毛病。
        /// 过场/任务/菜单里相机本来就不吃鼠标，必须先排除，避免误报把设置重置掉。</summary>
        private MouseProbeResult ProbeMouseLook(out float before, out float after, out float mouseMax)
        {
            before = after = mouseMax = 0f;
            _probeWhy = "";
            if (!G.Ready) { _probeWhy = "未连接游戏"; return MouseProbeResult.CannotTest; }
            if (G.PlayerPed() == 0) { _probeWhy = "人物未出现"; return MouseProbeResult.CannotTest; }
            try { G.ResumeGame(800); } catch { }
            for (int i = 0; i < 25 && Native.GetForegroundWindow() != P.MainWindow; i++) Thread.Sleep(100);
            if (Native.GetForegroundWindow() != P.MainWindow) { _probeWhy = "游戏窗口拿不到前台"; return MouseProbeResult.CannotTest; }
            if (G.MenuOpen()) { _probeWhy = "暂停菜单还开着"; return MouseProbeResult.CannotTest; }
            // 开场/读档过场、任务过场：$ONMISSION=1，相机由脚本控制，不吃鼠标
            int on = Mission.ReadGlobal(Mission.ONMISSION_OFF);
            if (on != 0) { _probeWhy = "$ONMISSION=" + on; return MouseProbeResult.CannotTest; }
            uint cam = G.ActiveCam();
            // 暂停菜单刚关掉时相机会自己回正，先等它稳定再取基线
            Thread.Sleep(700);
            before = G.P.ReadFloat((uint)(cam + G.CAM_BETA));
            int seen = 0;
            float maxDev = 0f;
            // 右推 5 次再左推 5 次：正常相机先转出去再转回来，最终视角基本不动；
            // 坏掉的相机全程不动。用过程中的最大偏移判定，比只看最终值可靠。
            for (int dir = 0; dir < 2; dir++)
            {
                int step = dir == 0 ? 20 : -20;
                for (int i = 0; i < 5; i++)
                {
                    Native.mouse_event(0x0001, step, 0, 0, UIntPtr.Zero);   // MOUSEEVENTF_MOVE
                    for (int j = 0; j < 4; j++)
                    {
                        Thread.Sleep(10);
                        float dx, dy;
                        G.GetMouseDelta(out dx, out dy);
                        float m = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        if (m > 0.5f) { seen++; if (m > mouseMax) mouseMax = m; }
                    }
                    float dev = Math.Abs(G.P.ReadFloat((uint)(cam + G.CAM_BETA)) - before);
                    if (dev > maxDev) maxDev = dev;
                }
            }
            Thread.Sleep(200);
            after = G.P.ReadFloat((uint)(cam + G.CAM_BETA));
            _probeDev = maxDev;
            if (seen == 0) { _probeWhy = "鼠标位移没有进游戏（窗口未聚焦）"; return MouseProbeResult.CannotTest; }
            return maxDev >= 0.1f ? MouseProbeResult.Working : MouseProbeResult.Broken;
        }

        /// <summary>自动检测 + 修复鼠标视角：备份并重建 gta_vc.set、重启游戏。</summary>
        private void DoRepairMouseLook()
        {
            bool running = Process.GetProcessesByName("gta-vc").Length > 0;
            float b0 = 0, b1 = 0, mm = 0;
            MouseProbeResult probe = running ? ProbeMouseLook(out b0, out b1, out mm) : MouseProbeResult.CannotTest;
            if (probe == MouseProbeResult.Working)
            {
                EnsureFocusGuard();
                Log(string.Format("鼠标视角正常：相机最大偏移 {0:F3}（beta {1:F3} → {2:F3}，鼠标位移 {3:F1}），不需要修复", _probeDev, b0, b1, mm));
                return;
            }
            if (running && probe == MouseProbeResult.CannotTest)
            {
                Log("当前无法检测鼠标视角（" + _probeWhy + "）：请回到自由行走状态（人物可操作、不在任务/过场/菜单）再点一次");
                return;
            }
            string reason = running
                ? string.Format("检测到鼠标视角失灵：鼠标位移已经进游戏（{0:F1}），但相机全程最大偏移只有 {1:F3}（beta {2:F3} → {3:F3}）。", mm, _probeDev, b0, b1)
                : "游戏没有在运行。";
            DialogResult dr = MessageBox.Show(
                reason + "\r\n\r\n修复流程：关闭游戏 → 备份 gta_vc.set → 删除它让游戏重建默认控制 → 自动重启游戏。\r\n" +
                "分辨率、按键、灵敏度会恢复默认；未保存的游戏进度会丢失。\r\n\r\n继续修复？",
                "修复鼠标视角", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dr != DialogResult.Yes) { Log("已取消鼠标视角修复"); return; }

            // 1) 关游戏：先发 WM_CLOSE 正常退出，12 秒不退再强制结束
            int n = 0;
            foreach (Process p in Process.GetProcessesByName("gta-vc"))
                try { if (p.CloseMainWindow()) n++; } catch { }
            if (n > 0) Log("正在关闭游戏（" + n + " 个窗口）…");
            for (int i = 0; i < 60 && Process.GetProcessesByName("gta-vc").Length > 0; i++) Thread.Sleep(200);
            bool forced = false;
            foreach (Process p in Process.GetProcessesByName("gta-vc"))
                try { p.Kill(); forced = true; } catch { }
            if (forced) { Log("游戏未正常退出，已强制结束"); Thread.Sleep(800); }
            try { Scm.Shutdown(); } catch { }
            try { G.FreeAll(); } catch { }
            if (P.Attached) P.Detach();

            // 2) 备份并删除 gta_vc.set，让游戏重建默认控制绑定
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "GTA Vice City User Files");
            string set = Path.Combine(dir, "gta_vc.set");
            try
            {
                if (File.Exists(set))
                {
                    string bak = set + ".bak_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(set, bak, true);
                    File.Delete(set);
                    Log("已备份并重置控制设置：" + bak);
                }
                else Log("gta_vc.set 不存在，游戏会直接生成默认设置");
            }
            catch (Exception ex) { Log("重置 gta_vc.set 失败：" + ex.Message); return; }

            // 3) 起焦点护卫并重启游戏
            EnsureFocusGuard();
            if (!LaunchGame()) return;
            Log("鼠标视角修复完成：进入游戏后相机应跟随鼠标；分辨率/按键需要在设置里重新调整。");
        }

        private CheckBox cbGod, cbArmourLock, cbMoneyLock, cbStars;
        private Label lblHook;

        // ================= 战斗 =================
        private void BuildCombatTab()
        {
            TabPage t = NewTab(tabs, "战斗");
            tabCombat = t;

            GroupBox g1 = Group(t, "瞄准 / 时间", 8, 8, 460, 170);
            Cb(g1, "自动瞄准（锁定最近的敌人，持续写相机角度）", 12, 24, 430, delegate(bool on) { Feat.AimLock = on; Log("自动瞄准 " + (on ? "开" : "关")); });
            Cb(g1, "子弹时间（开镜/右键瞄准时慢动作）", 12, 52, 380, delegate(bool on) { Feat.BulletTime = on; Log("子弹时间 " + (on ? "开" : "关")); });
            Lbl(g1, "慢动作倍率", 12, 84, 90);
            NumericUpDown bt = Num(g1, 106, 82, 60, 0.05m, 1.0m, 0.25m, 2);
            Btn(g1, "应用", 174, 81, 60, 26, delegate { Feat.BulletTimeScale = (float)bt.Value; Log("子弹时间倍率 = " + bt.Value); });
            Lbl(g1, "自动瞄准会与鼠标抢相机；松开鼠标时最稳。", 12, 118, 420);

            GroupBox g2 = Group(t, "射击", 8, 186, 460, 200);
            Cb(g2, "连发（约 22 发/秒，持续清零射击计时器）", 12, 24, 400, delegate(bool on) { Feat.RapidFire = on; Log("连发 " + (on ? "开" : "关")); });
            Cb(g2, "无限弹药", 12, 52, 160, delegate(bool on) { Feat.InfiniteAmmo = on; });
            Cb(g2, "无需换弹（弹夹常满）", 180, 52, 220, delegate(bool on) { Feat.NoReload = on; });
            Lbl(g2, "伤害倍率（全局武器表，敌我同效）", 12, 86, 260);
            NumericUpDown dmg = Num(g2, 280, 84, 60, 0.1m, 100m, 1m, 1);
            Btn(g2, "应用", 348, 83, 60, 26, delegate
            {
                Feat.ApplyDamageMultiplier((float)dmg.Value);
                Log("伤害倍率 = " + dmg.Value + "（对所有武器生效）");
            });
            Btn(g2, "还原", 414, 83, 56, 26, delegate { Feat.ApplyDamageMultiplier(1f); dmg.Value = 1m; Log("伤害倍率还原"); });
            Btn(g2, "击杀附近行人", 12, 120, 130, 30, delegate { Log(Feat.Nearby(Feat.NearbyAction.Fire)); });
            Btn(g2, "炸毁附近车辆", 150, 120, 130, 30, delegate
            {
                uint me = G.PlayerPed(); int n = 0;
                // 走 SCM 020B（已反汇编确认就是取载具虚表 +0x80 引爆）：直接在这条线程调虚函数
                // 会和游戏主线程并行改实体池，实测 2026-11-27 02:37 战斗页 0xC0000005 / 偏移 0。
                if (me != 0) foreach (uint v in G.AllVehicles())
                {
                    if (G.Dist(v, me) >= 40f) continue;
                    int h = G.CarHandle(v);
                    if (h <= 0 || Scm.Run(0x020B, h) < 0) continue;
                    n++;
                }
                Log("已引爆 " + n + " 辆车");
            });
            Btn(g2, "清空通缉", 288, 120, 110, 30, delegate { G.ClearWanted(); Log("已清空通缉"); });
            Lbl(g2, "说明：瞄准/连发/弹药都是外部周期写入，无需注入动态链接库；", 12, 156, 440);
            Lbl(g2, "真正需要改代码（爆炸弹、穿墙弹、传送枪）的能力见「关于」页。", 12, 176, 440);

            GroupBox g3 = Group(t, "子弹特效（代码洞挂钩）", 476, 8, 480, 378);
            Cb(g3, "爆炸子弹（命中点 3 米爆炸）", 12, 24, 320, delegate(bool on)
            {
                Feat.ExplosiveBullets = on;
                Log("爆炸子弹 " + (on ? "开" : "关"));
            });
            Cb(g3, "燃烧弹（ 0.8 米小爆炸 + 火焰）", 12, 52, 340, delegate(bool on)
            {
                Feat.BurningBullets = on;
                Log("燃烧弹 " + (on ? "开" : "关"));
            });
            Cb(g3, "一枪炸车（子弹命中载具直接清血）", 12, 80, 340, delegate(bool on)
            {
                Feat.OneHitVehicle = on;
                Log("一枪炸车 " + (on ? "开" : "关"));
            });
            Cb(g3, "穿墙弹（开火时子弹无视建筑）", 12, 108, 340, delegate(bool on)
            {
                Feat.PierceBullets = on;
                Log("穿墙弹 " + (on ? "开" : "关"));
            });
            Cb(g3, "静默瞄准（不按右键也锁最近敌人头部）", 12, 136, 380, delegate(bool on)
            {
                Feat.AimAlways = on;
                Log("静默瞄准 " + (on ? "开" : "关"));
            });
            Cb(g3, "传送枪（命中点直接传送过去）", 12, 164, 380, delegate(bool on)
            {
                Feat.GunTeleport = on;
                Log("传送枪 " + (on ? "开" : "关"));
            });
            Cb(g3, "删除枪（命中：载具爆炸 / 行人击杀）", 12, 192, 380, delegate(bool on)
            {
                Feat.GunDelete = on;
                Log("删除枪 " + (on ? "开" : "关"));
            });
            Cb(g3, "车辆枪（命中的载具拉到面前）", 12, 220, 380, delegate(bool on)
            {
                Feat.GunCar = on;
                Log("车辆枪 " + (on ? "开" : "关"));
            });
            lblHook = Lbl(g3, "代码钩子：未挂载", 12, 252, 450);
            Lbl(g3, "原理：把命中处理函数（CWeapon::DoBulletImpact，0x5CEE60）前 10 字节改成跳转，", 12, 280, 450);
            Lbl(g3, "代码洞里记下命中点与命中实体（模式变量 +0x18/0x1C/0x20），主程序周期任务里", 12, 302, 450);
            Lbl(g3, "做传送/击毁载具/拉车；穿墙弹另挂视线检测（ProcessLineOfSight，0x4D92D0）。", 12, 324, 450);
            Lbl(g3, "全部关掉会把原字节写回；游戏重启后重新点一下即可。", 12, 346, 450);
        }

        // ================= 武器 =================
        private static readonly string[] WeaponNames = new string[]
        {
            "1 铜指环","2 螺丝刀","3 高尔夫球杆","4 警棍","5 匕首","6 棒球棍","7 锤子","8 剁肉刀",
            "9 砍刀","10 武士刀","11 电锯","12 手雷","13 遥控手雷","14 催泪瓦斯","15 燃烧瓶",
            "17 柯尔特45","18 蟒蛇左轮","19 霰弹枪","20 SPAS-12 霰弹枪","21 短管霰弹枪",
            "22 泰克-9 冲锋枪","23 乌兹","24 消音英格拉姆","25 MP5 冲锋枪","26 M4 步枪",
            "27 鲁格步枪","28 狙击枪","29 激光狙击枪","30 火箭筒","31 火焰喷射器",
            "32 M60 机枪","33 加特林","36 照相机"
        };

        // weapon.dat 的 b 列（武器槽）：同槽武器互相覆盖，所以「随机给 10 种」按槽各抽 1 把，
        // 抽到的 10 把才能真的同时拿在手上。槽 0 = 拳头槽（只有指虎）。
        // 槽 9 只留照相机：起爆器(34) 只要存量弹药 > 0，引擎就每帧强制持握它，所有武器都切不了（实测）。
        private static readonly int[][] WeaponBySlot = new int[][]
        {
            new int[] { 1 },
            new int[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 },
            new int[] { 12, 13, 14, 15 },
            new int[] { 17, 18 },
            new int[] { 19, 20, 21 },
            new int[] { 22, 23, 24, 25 },
            new int[] { 26, 27 },
            new int[] { 30, 31, 32, 33 },
            new int[] { 28, 29 },
            new int[] { 36 }
        };

        private static readonly Random WepRnd = new Random();
        private static readonly string[] WeaponNameById = BuildWeaponNames();

        private static string[] BuildWeaponNames()
        {
            string[] t = new string[64];
            foreach (string s in WeaponNames)
            {
                int sp = s.IndexOf(' ');
                int id;
                if (sp > 0 && int.TryParse(s.Substring(0, sp), out id)) t[id] = s.Substring(sp + 1);
            }
            t[34] = "遥控起爆器";
            return t;
        }

        private void BuildWeaponTab()
        {
            TabPage t = NewTab(tabs, "武器");

            GroupBox g1 = Group(t, "武器套装（游戏原生作弊码）", 8, 8, 480, 110);
            Btn(g1, "套装 1 · 混混", 12, 26, 140, 34, delegate { G.Cheat("THUGSTOOLS"); Log("武器套装 1"); });
            Btn(g1, "套装 2 · 专业", 160, 26, 150, 34, delegate { G.Cheat("PROFESSIONALTOOLS"); Log("武器套装 2"); });
            Btn(g1, "套装 3 · 疯子", 318, 26, 140, 34, delegate { G.Cheat("NUTTERTOOLS"); Log("武器套装 3"); });
            Lbl(g1, "作弊码由游戏自己的作弊输入接口注入，游戏无需在前台。", 12, 74, 450);

            GroupBox g2 = Group(t, "弹药", 8, 126, 480, 160);
            Lbl(g2, "补满所有武器弹药为", 12, 26, 150);
            NumericUpDown ammo = Num(g2, 168, 24, 80, 1, 9999, 9999, 0);
            Btn(g2, "立即补满", 256, 23, 100, 28, delegate { int n = G.RefillAmmo((int)ammo.Value); Log("已补满 " + n + " 个武器槽"); });
            Cb(g2, "持续锁定弹药", 12, 60, 160, delegate(bool on) { Feat.InfiniteAmmo = on; });
            Btn(g2, "清空所有武器", 12, 92, 130, 30, delegate { G.RemoveAllWeapons(); Log("已清空武器"); });
            Lbl(g2, "锁定为 20ms 周期写入，射击不消耗。", 152, 96, 300);

            GroupBox g3 = Group(t, "单独给武器", 496, 8, 460, 278);
            cmbWeapon = Combo(g3, 12, 24, 430, WeaponNames, 0);
            NumericUpDown ammo2 = Num(g3, 12, 58, 100, 1, 9999, 500, 0);
            Lbl(g3, "弹药", 118, 60, 40);
            Btn(g3, "给予该武器", 164, 56, 130, 28, delegate
            {
                int type = 1;
                string s = cmbWeapon.SelectedItem.ToString();
                int sp = s.IndexOf(' ');
                int.TryParse(s.Substring(0, sp), out type);
                G.GiveWeapon(type, (int)ammo2.Value);
                Log("已给予 " + s + "（模型已载入）");
            });
            Btn(g3, "随机满槽（10 种）", 302, 56, 140, 28, delegate
            {
                // 每次点击重新抽：10 个槽各从该槽的所有武器里随机抽 1 把（同槽互盖），
                // 抽到的正好 10 种，而且全部真的在手。
                List<string> got = new List<string>();
                bool hasRemote = false;
                foreach (int[] cand in WeaponBySlot)
                {
                    int type = cand[WepRnd.Next(cand.Length)];
                    G.GiveWeapon(type, 9999, false);
                    got.Add(WeaponNameById[type]);
                    if (type == 13) hasRemote = true;
                }
                int models = G.PreloadWeaponModels();
                Log("随机满槽（每槽随机 1 把）：" + string.Join(" / ", got.ToArray()) + "；载入 " + models + " 个武器模型"
                    + (hasRemote ? "（遥控手雷：扔出后先左键引爆才能切回其他枪，原版就这样）" : ""));
            });
            Lbl(g3, "说明：游戏引擎只有 10 个武器槽，同槽武器互相覆盖；", 12, 100, 430);
            Lbl(g3, "「随机满槽」= 10 个槽各随机抽 1 把，每次点击都重抽。", 12, 124, 430);
            Lbl(g3, "其余武器用上面下拉框单给；全类型在手用「无双」页聚拢。", 12, 148, 430);
            Lbl(g3, "给予武器接口会自动请求并载入模型，图标/枪模立刻可见。", 12, 172, 430);
            Lbl(g3, "「清空武器」不影响任务进度；连发/弹药在「战斗」页。", 12, 196, 430);
            Lbl(g3, "槽 9 只给照相机：起爆器带弹会被强制持握、切枪锁死。", 12, 220, 430);
        }
    }
}
