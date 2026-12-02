// UI5.cs - 「任务」页：任务完成标志（全局变量）、当前脚本线程/局部条件变量、任务计时器
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        private TabPage tabMission;
        private ListBox lstMissions, lstThreads, lstLocals;
        private Label lblMissionTimerInfo, lblCurMission;
        private NumericUpDown numLocalVal;
        private NumericUpDown numGlobalOff, numGlobalVal;
        private int _missionTick;
        private List<ScriptThreadInfo> _threads = new List<ScriptThreadInfo>();

        private void BuildMissionTab()
        {
            TabPage t = NewTab(tabs, "任务");
            tabMission = t;

            GroupBox g1 = Group(t, "任务完成标志（主线 / 支线 58 项）", 8, 8, 470, 520);
            Lbl(g1, "写的是游戏主脚本里每个任务自带的完成标志（全局变量 gNNN）。标记完成 = 该任务视为已通过，任务点消失，后续任务前置条件满足；正在进行的任务先让它结束再改。", 12, 20, 446, 44);
            lstMissions = new ListBox();
            lstMissions.SetBounds(12, 66, 446, 370);
            lstMissions.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5f);
            lstMissions.IntegralHeight = false;
            g1.Controls.Add(lstMissions);
            Btn(g1, "刷新", 12, 444, 80, 28, delegate { RefreshMissionList(); Log("任务列表已刷新"); });
            Btn(g1, "标记完成", 100, 444, 90, 28, delegate { SetSelectedMission(true); });
            Btn(g1, "取消标记", 198, 444, 90, 28, delegate { SetSelectedMission(false); });
            Btn(g1, "全部标记完成", 296, 444, 160, 28, delegate
            {
                if (!G.Ready) { Log("未连接游戏"); return; }
                int n = 0;
                foreach (MissionDef m in Mission.All) { Mission.SetCompleted(m, true); n++; }
                RefreshMissionList();
                Log("已写入 " + n + " 个任务完成标志（全局变量 = 1）");
            });
            Lbl(g1, "全局偏移", 12, 482, 60);
            numGlobalOff = Num(g1, 74, 478, 70, 0, 0x861F, 0, 0);
            Lbl(g1, "值", 150, 482, 20);
            numGlobalVal = Num(g1, 172, 478, 90, -2147483648m, 2147483647m, 0, 0);
            Btn(g1, "读", 268, 477, 44, 24, delegate
            {
                int off = (int)numGlobalOff.Value;
                int v = Mission.ReadGlobal(off);
                numGlobalVal.Value = Math.Max(-2147483648m, Math.Min(2147483647m, (decimal)v));
                Log("全局变量 0x" + off.ToString("X") + " = " + v);
            });
            Btn(g1, "写", 316, 477, 44, 24, delegate
            {
                int off = (int)numGlobalOff.Value;
                Mission.WriteGlobal(off, (int)numGlobalVal.Value);
                int got = Mission.ReadGlobal(off);
                Log("全局变量 0x" + off.ToString("X") + " ← " + numGlobalVal.Value + "（读回 " + got + "）");
            });

            GroupBox g2 = Group(t, "当前脚本线程 / 局部条件变量", 486, 8, 490, 320);
            Lbl(g2, "活动脚本线程（任务运行时会多出任务线程；局部变量就是任务内部的条件计数）", 12, 20, 466, 20);
            lstThreads = new ListBox();
            lstThreads.SetBounds(12, 44, 200, 210);
            lstThreads.Font = new System.Drawing.Font("Consolas", 8.5f);
            lstThreads.IntegralHeight = false;
            lstThreads.HorizontalScrollbar = true;
            lstThreads.SelectedIndexChanged += delegate { FillLocals(); };
            g2.Controls.Add(lstThreads);
            lstLocals = new ListBox();
            lstLocals.SetBounds(216, 44, 262, 210);
            lstLocals.Font = new System.Drawing.Font("Consolas", 8.5f);
            lstLocals.IntegralHeight = false;
            lstLocals.HorizontalScrollbar = true;
            g2.Controls.Add(lstLocals);
            Btn(g2, "刷新线程", 12, 262, 90, 26, delegate { RefreshThreads(); Log("脚本线程：" + _threads.Count + " 个"); });
            Lbl(g2, "选中局部", 108, 266, 60);
            numLocalVal = Num(g2, 172, 262, 90, -2147483648m, 2147483647m, 0, 0);
            Btn(g2, "写入", 268, 262, 70, 26, delegate { WriteSelectedLocal(); });
            Btn(g2, "+1", 344, 262, 60, 26, delegate { AddSelectedLocal(1); });
            Lbl(g2, "用法：先「刷新线程」→ 选线程 → 选 l0..l15 → 填值/写入。任务条件变量（击杀数、收集数、名次等）大多在这里。", 12, 292, 466, 22);

            GroupBox g3 = Group(t, "任务计时器（屏幕计时器）", 486, 336, 490, 192);
            lblMissionTimerInfo = Lbl(g3, "计时器：--", 12, 22, 466, 22);
            Btn(g3, "刷新", 12, 50, 70, 26, delegate { RefreshMissionLive(); Log("计时器：" + Mission.ReadTimer()); });
            Btn(g3, "+30秒", 90, 50, 76, 26, delegate { Log(Feat.TimerAddSeconds(30)); });
            Btn(g3, "+1分钟", 174, 50, 80, 26, delegate { Log(Feat.TimerAddSeconds(60)); });
            Btn(g3, "设为30秒", 262, 50, 88, 26, delegate { Log(Feat.TimerSetSeconds(30)); });
            Btn(g3, "设为5分钟", 358, 50, 88, 26, delegate { Log(Feat.TimerSetSeconds(300)); });
            Cb(g3, "冻结任务计时器（双层冻结：标志位 + 数值按住）", 12, 86, 400, delegate(bool on)
            {
                Feat.FreezeTimer = on;
                Log("任务计时器 " + (on ? "已冻结（数值每 20ms 写回）" : "已恢复"));
            });
            Lbl(g3, "冻结后：引擎冻结位（计时器结构 +0xF1）= 1，同时把当前计时器变量按住写回，", 12, 118, 466, 20);
            Lbl(g3, "比赛/限时任务的倒计时停在当前数值，不会走到 0 触发失败。", 12, 140, 466, 20);
            Btn(g3, "一键通过「破坏者」", 12, 160, 168, 26, delegate { Log(Mission.CompleteDemolitionMan()); RefreshCurrentMission(); });
            Btn(g3, "只写完成标志", 188, 160, 116, 26, delegate { Log(Mission.MarkDemolitionManDone()); });
            lblCurMission = Lbl(g3, "当前：--", 312, 162, 166, 20);

            RefreshMissionList();
            RefreshCurrentMission();
        }

        private void RefreshMissionList()
        {
            int sel = lstMissions.SelectedIndex;
            lstMissions.BeginUpdate();
            lstMissions.Items.Clear();
            foreach (MissionDef m in Mission.All) lstMissions.Items.Add(m.ToString());
            lstMissions.EndUpdate();
            if (sel >= 0 && sel < lstMissions.Items.Count) lstMissions.SelectedIndex = sel;
        }

        private void RefreshCurrentMission()
        {
            if (lblCurMission != null) lblCurMission.Text = Mission.DemoStateShort();
        }

        private void SetSelectedMission(bool done)
        {
            if (!G.Ready) { Log("未连接游戏"); return; }
            int i = lstMissions.SelectedIndex;
            if (i < 0 || i >= Mission.All.Length) { Log("先在列表里选一个任务"); return; }
            MissionDef m = Mission.All[i];
            Mission.SetCompleted(m, done);
            int got = Mission.ReadGlobal(m.GlobalOff);
            RefreshMissionList();
            Log(m.Name + " → " + (done ? "标记完成" : "取消标记") + "（g" + m.GlobalOff + " 读回 " + got + "）");
        }

        private void RefreshThreads()
        {
            int sel = lstThreads.SelectedIndex;
            _threads = Mission.GetThreads();
            lstThreads.BeginUpdate();
            lstThreads.Items.Clear();
            foreach (ScriptThreadInfo s in _threads) lstThreads.Items.Add(s.ToString());
            lstThreads.EndUpdate();
            if (_threads.Count > 0)
                lstThreads.SelectedIndex = Math.Max(0, Math.Min(sel < 0 ? 0 : sel, _threads.Count - 1));
            else
                FillLocals();
        }

        private void FillLocals()
        {
            lstLocals.BeginUpdate();
            lstLocals.Items.Clear();
            int i = lstThreads.SelectedIndex;
            if (i >= 0 && i < _threads.Count)
            {
                ScriptThreadInfo s = _threads[i];
                for (int j = 0; j < 16; j++)
                    lstLocals.Items.Add("l" + j + " = " + s.Locals[j]);
            }
            lstLocals.EndUpdate();
        }

        private void WriteSelectedLocal()
        {
            int ti = lstThreads.SelectedIndex, li = lstLocals.SelectedIndex;
            if (ti < 0 || ti >= _threads.Count) { Log("先选一个脚本线程"); return; }
            if (li < 0 || li > 15) { Log("先选一个局部变量 l0..l15"); return; }
            ScriptThreadInfo s = _threads[ti];
            Mission.SetLocal(s, li, (int)numLocalVal.Value);
            s.Locals[li] = G.P.ReadInt32((uint)(s.Ptr + 0x30 + li * 4));
            FillLocals();
            Log(s.Name + " l" + li + " = " + s.Locals[li] + "（已写入并读回）");
        }

        private void AddSelectedLocal(int delta)
        {
            int ti = lstThreads.SelectedIndex, li = lstLocals.SelectedIndex;
            if (ti < 0 || ti >= _threads.Count || li < 0 || li > 15) { Log("先选线程和局部变量"); return; }
            ScriptThreadInfo s = _threads[ti];
            int v = G.P.ReadInt32((uint)(s.Ptr + 0x30 + li * 4)) + delta;
            Mission.SetLocal(s, li, v);
            s.Locals[li] = G.P.ReadInt32((uint)(s.Ptr + 0x30 + li * 4));
            FillLocals();
            Log(s.Name + " l" + li + " += " + delta + " → " + s.Locals[li]);
        }

        /// <summary>轻量刷新：计时器读数 + 当前线程列表的局部变量值（不重建线程列表）。</summary>
        private void RefreshMissionLive()
        {
            if (!G.Ready) { lblMissionTimerInfo.Text = "计时器：未连接"; return; }            TimerInfo ti = Mission.ReadTimer();
            lblMissionTimerInfo.Text = "计时器：" + ti;
            int tiSel = lstThreads.SelectedIndex;
            if (tiSel >= 0 && tiSel < _threads.Count)
            {
                ScriptThreadInfo s = _threads[tiSel];
                bool changed = false;
                for (int j = 0; j < 16; j++)
                {
                    int v = G.P.ReadInt32((uint)(s.Ptr + 0x30 + j * 4));
                    if (v != s.Locals[j]) { s.Locals[j] = v; changed = true; }
                }
                if (changed && lstLocals.Items.Count == 16)
                {
                    int li = lstLocals.SelectedIndex;
                    lstLocals.BeginUpdate();
                    for (int j = 0; j < 16; j++) lstLocals.Items[j] = "l" + j + " = " + s.Locals[j];
                    lstLocals.EndUpdate();
                    if (li >= 0) lstLocals.SelectedIndex = li;
                }
            }
        }
    }
}
