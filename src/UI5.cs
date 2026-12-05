// UI5.cs - 「任务」页：全部任务状态、当前进行中任务、选中一键完成结算、卡住状态/存档修复
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        private TabPage tabMission;
        private ListView lvMissions;
        private Label lblCurTask, lblOnMission, lblSelInfo;
        private int _missionTick;
        private string _missionSig = "";
        private DateTime _stuckSince = DateTime.MinValue;

        private void BuildMissionTab()
        {
            TabPage t = NewTab(tabs, "任务");
            tabMission = t;

            GroupBox g0 = Group(t, "当前进行中任务", 8, 6, 960, 86);
            lblCurTask = Lbl(g0, "当前任务：--", 12, 18, 690, 24);
            lblCurTask.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            lblOnMission = Lbl(g0, "$ONMISSION=--", 710, 18, 238, 24);
            Btn(g0, "刷新", 12, 50, 80, 26, delegate { RefreshMissionList(); Log("任务状态已刷新"); });
            Btn(g0, "修复卡住状态", 100, 50, 150, 26, delegate
            {
                Log(Mission.RepairOnMission());
                RefreshMissionList();
            });
            Lbl(g0, "判定：任务体线程在 = 进行中；$ONMISSION=1 且无任务体、无 intro 过场 = 可能卡住。", 260, 52, 690, 22);

            GroupBox g1 = Group(t, "全部任务状态（主线 / 资产 / 支线，共 " + Mission.All.Length + " 项）", 8, 98, 960, 360);
            lvMissions = new ListView();
            lvMissions.SetBounds(12, 22, 936, 272);
            lvMissions.View = View.Details;
            lvMissions.FullRowSelect = true;
            lvMissions.MultiSelect = false;
            lvMissions.GridLines = true;
            lvMissions.HideSelection = false;
            lvMissions.Columns.Add("状态", 70);
            lvMissions.Columns.Add("任务", 190);
            lvMissions.Columns.Add("分类", 46);
            lvMissions.Columns.Add("说明", 410);
            lvMissions.SelectedIndexChanged += delegate { UpdateSelectedInfo(); };
            g1.Controls.Add(lvMissions);

            Btn(g1, "刷新列表", 12, 302, 84, 28, delegate { RefreshMissionList(); });
            Btn(g1, "一键完成结算", 104, 302, 140, 28, delegate { DoCompleteSelected(); });
            Btn(g1, "修复存档卡任务", 252, 302, 140, 28, delegate { Log(Mission.RepairSaveOnMission()); });
            lblSelInfo = Lbl(g1, "选中正在进行的任务后点「一键完成结算」", 402, 304, 546, 24);

            GroupBox g2 = Group(t, "说明", 8, 464, 960, 66);
            Lbl(g2, "一键完成结算 = 原生结算：让任务线程跑游戏自己的结算段（MISSION PASSED、奖金、后续任务点、mission_cleanup、$ONMISSION）。", 12, 16, 936, 20);
            Lbl(g2, "只能结算正在进行的任务；未开始的任务先进入任务点触发。开场/读档过场中 $ONMISSION 会暂时为 1，属正常。「修复存档」只补缺失值，改前备份。", 12, 38, 936, 20);

            RefreshMissionList();
            RefreshCurrentMission();
        }

        private MissionDef SelectedMission()
        {
            if (lvMissions == null || lvMissions.SelectedItems.Count == 0) return null;
            return lvMissions.SelectedItems[0].Tag as MissionDef;
        }

        private void DoCompleteSelected()
        {
            MissionDef m = SelectedMission();
            if (m == null) { Log("先在列表里选一个任务"); return; }
            Log(Mission.CompleteMission(m, true));
            RefreshMissionList();
            RefreshCurrentMission();
        }

        private void UpdateSelectedInfo()
        {
            MissionDef m = SelectedMission();
            if (m == null) { lblSelInfo.Text = "选中任务后点「一键完成结算」"; return; }
            string s = m.Name + " · " + Mission.StatusTag(m) +
                       (m.Reward > 0 ? " · 奖金 $" + m.Reward : "") +
                       (m.HasFlag ? " · g" + m.Flag : " · 无标志");
            lblSelInfo.Text = s;
        }

        private void RefreshMissionList()
        {
            if (lvMissions == null) return;
            MissionDef sel = SelectedMission();
            HashSet<string> active = Mission.ActiveNames();
            MissionDef cur = Mission.CurrentMission(active);
            lvMissions.BeginUpdate();
            lvMissions.Items.Clear();
            foreach (MissionDef m in Mission.All)
            {
                MissionState st = Mission.GetState(m, active);
                ListViewItem it = new ListViewItem(Mission.StatusTag(st));
                it.SubItems.Add(m.Name);
                it.SubItems.Add(m.Category);
                string desc = (m.English.Length > 0 ? m.English + " " : "") +
                              "[" + m.OfferScript + "]" +
                              (m.BodyScripts.Length > 0 ? "  体:" + m.BodyScripts : "") +
                              (m.Reward > 0 ? "  奖金:$" + m.Reward : "");
                it.SubItems.Add(desc);
                it.Tag = m;
                switch (st)
                {
                    case MissionState.Done: it.ForeColor = Color.ForestGreen; break;
                    case MissionState.InProgress: it.ForeColor = Color.DarkOrange; break;
                    case MissionState.Available: it.ForeColor = Color.RoyalBlue; break;
                    case MissionState.Asset: it.ForeColor = Color.Purple; break;
                    default: it.ForeColor = Color.Gray; break;
                }
                lvMissions.Items.Add(it);
                if (sel != null && ReferenceEquals(sel, m)) it.Selected = true;
            }
            if (lvMissions.SelectedItems.Count == 0 && cur != null)
            {
                foreach (ListViewItem it in lvMissions.Items)
                    if (ReferenceEquals(it.Tag, cur)) { it.Selected = true; it.EnsureVisible(); break; }
            }
            lvMissions.EndUpdate();
            UpdateSelectedInfo();
        }

        private void RefreshCurrentMission()
        {
            if (lblCurTask == null) return;
            lblCurTask.Text = Mission.CurrentText();
            int on = Mission.ReadGlobal(Mission.ONMISSION_OFF);
            bool intro = Mission.IntroActive();
            bool noBody = on != 0 && Mission.CurrentMission(Mission.ActiveNames()) == null;
            // 开场/读档过场期间 ONMISSION 本来就是 1，且没有任务体线程；
            // 这里只显示状态，绝对不自动写游戏内存（旧版 12 秒自动清零会打断开场流程）。
            if (intro && on != 0)
            {
                _stuckSince = DateTime.MinValue;
                lblOnMission.Text = "$ONMISSION=" + on + "  （开场/读档过场中）";
                lblOnMission.ForeColor = Color.Black;
                return;
            }
            if (noBody)
            {
                if (_stuckSince == DateTime.MinValue) _stuckSince = DateTime.Now;
            }
            else _stuckSince = DateTime.MinValue;
            double secs = noBody ? (DateTime.Now - _stuckSince).TotalSeconds : 0;
            bool stuck = secs >= 3.0;
            lblOnMission.Text = "$ONMISSION=" + on + (stuck ? "  （可能卡住，可点「修复卡住状态」）" : noBody ? "  （任务启动中…）" : "");
            lblOnMission.ForeColor = stuck ? Color.Firebrick : Color.Black;
        }

        /// <summary>UI3 定时调用：活动任务线程集合变化时才重建列表，其余时间只刷新“当前任务”一行。
        /// 旧版每 2.4 秒把 92 行 ListView 整个清空重建，用户滚动/选中会被不断打断。</summary>
        private void RefreshMissionLive()
        {
            if (!G.Ready) { lblCurTask.Text = "当前任务：未连接"; lblOnMission.Text = "$ONMISSION=--"; return; }
            HashSet<string> active = Mission.ActiveNames();
            List<string> names = new List<string>(active);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            string sig = string.Join("|", names.ToArray()) + "#" + Mission.ReadGlobal(Mission.ONMISSION_OFF);
            if (sig != _missionSig)
            {
                _missionSig = sig;
                RefreshMissionList();
            }
            RefreshCurrentMission();
        }
    }
}
