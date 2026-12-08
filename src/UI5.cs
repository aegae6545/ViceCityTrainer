// UI5.cs - 「任务」页：全部任务状态、当前进行中任务、选中一键完成结算、卡住状态/存档修复
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        private TabPage tabMission;
        private ListView lvMissions;
        private Label lblCurTask, lblOnMission, lblSelInfo;
        private TextBox txtMissionDetail;
        private Button btnMarkMission;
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

            GroupBox g1 = Group(t, "全部任务状态（主线 / 资产 / 支线，共 " + Mission.All.Length + " 项）", 8, 98, 960, 292);
            lvMissions = new ListView();
            lvMissions.SetBounds(12, 22, 936, 220);
            lvMissions.View = View.Details;
            lvMissions.FullRowSelect = true;
            lvMissions.MultiSelect = false;
            lvMissions.GridLines = true;
            lvMissions.HideSelection = false;
            lvMissions.Columns.Add("状态", 70);
            lvMissions.Columns.Add("任务", 190);
            lvMissions.Columns.Add("分类", 46);
            lvMissions.Columns.Add("说明", 580);
            lvMissions.SelectedIndexChanged += delegate { UpdateSelectedInfo(); };
            g1.Controls.Add(lvMissions);

            Btn(g1, "刷新列表", 12, 250, 84, 28, delegate { RefreshMissionList(); });
            Btn(g1, "一键完成结算", 104, 250, 140, 28, delegate { DoCompleteSelected(); });
            Btn(g1, "修复存档卡任务", 252, 250, 140, 28, delegate { Log(Mission.RepairSaveOnMission()); });
            lblSelInfo = Lbl(g1, "选中任务后查看下方详情", 402, 252, 546, 24);

            GroupBox g2 = Group(t, "说明（选中任务后自动显示地点 / 触发条件 / 前置）", 8, 392, 960, 136);
            btnMarkMission = Btn(g2, "标记（60秒）", 812, 26, 136, 30, delegate { DoMarkSelected(); });
            txtMissionDetail = new TextBox();
            txtMissionDetail.SetBounds(12, 26, 790, 102);
            txtMissionDetail.Multiline = true;
            txtMissionDetail.ReadOnly = true;
            txtMissionDetail.WordWrap = true;
            txtMissionDetail.ScrollBars = ScrollBars.Vertical;
            txtMissionDetail.BackColor = Color.White;
            txtMissionDetail.BorderStyle = BorderStyle.FixedSingle;
            txtMissionDetail.Font = new Font("Microsoft YaHei UI", 8f);
            g2.Controls.Add(txtMissionDetail);

            RefreshMissionList();
            RefreshCurrentMission();
            MissionMarker.Log = Log;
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

        private void DoMarkSelected()
        {
            MissionDef m = SelectedMission();
            if (m == null) { Log("先在列表里选一个任务"); return; }
            Log(MissionMarker.Mark(m));
        }

        private void UpdateSelectedInfo()
        {
            MissionDef m = SelectedMission();
            if (m == null)
            {
                if (btnMarkMission != null) btnMarkMission.Enabled = false;
                lblSelInfo.Text = "选中任务后查看下方详情";
                if (txtMissionDetail != null)
                    txtMissionDetail.Text = "选中列表中的任务后，这里会显示：地点、触发条件、前置任务。\r\n" +
                        "「标记（60秒）」会在游戏雷达/地图上标注该任务位置，60 秒后自动消失；再次标记会替换旧标记。\r\n" +
                        "「一键完成结算」只对正在进行的任务有效：让任务线程跑游戏自己的结算段（奖金、后续任务点、mission_cleanup）。";
                return;
            }
            lblSelInfo.Text = m.Name + " · " + Mission.StatusTag(m) +
                       (m.Reward > 0 ? " · 奖金 $" + m.Reward : "") +
                       (m.HasFlag ? " · g" + m.Flag : " · 无标志");

            MissionExtra e = MissionInfo.Get(m);
            if (btnMarkMission != null) btnMarkMission.Enabled = e != null && e.HasPoint;
            StringBuilder sb = new StringBuilder();
            sb.Append("任务：").Append(m.Name);
            if (m.English.Length > 0) sb.Append("（").Append(m.English).Append("）");
            sb.Append("    分类：").Append(m.Category).Append("    状态：").Append(Mission.StatusTag(m));
            if (m.Reward > 0) sb.Append("    奖金：$").Append(m.Reward);
            sb.AppendLine();
            if (e != null)
            {
                sb.Append("地点：").AppendLine(e.Location);
                sb.Append("触发：").AppendLine(e.Trigger);
                sb.Append("前置：").AppendLine(string.IsNullOrEmpty(e.Prereq) ? "无" : e.Prereq);
                if (e.HasPoint)
                {
                    int n = e.Points.Length / 3;
                    sb.Append("坐标：").Append(e.Points[0].ToString("F1")).Append(", ").Append(e.Points[1].ToString("F1"));
                    if (n > 1) sb.Append("（共 ").Append(n).Append(" 处，标记时自动选离你最近的一处）");
                    sb.AppendLine();
                }
                else sb.AppendLine("坐标：无固定接取点（不需要标记）");
            }
            else
            {
                sb.Append("地点：未收录（脚本 ").Append(m.OfferScript).AppendLine("）");
            }
            sb.Append("提示：点「标记（60秒）」在游戏雷达上标注位置；标记只存在 60 秒，不会写存档。");
            txtMissionDetail.Text = sb.ToString();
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
