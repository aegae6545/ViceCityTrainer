// UI6.cs - 「资产·传送」页：
//   左：自动扫描 9 个资产（含未购买），读取 CPickups 里类型 16 的收益拾取物，
//       显示当前累计 / 上限 / 日收益；勾选后可直接收取，不用角色走到资产门口。
//   右：自动扫描可传送点位（资产 / 安全屋 / 任务点 / 商店服务 / 雷达点 / 书签），
//       选中即传送到该坐标。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace VCMod
{
    internal sealed partial class MainForm
    {
        private TabPage tabAssetTp;
        private ListView lvAssets, lvPoints;
        private ComboBox cmbPointKind;
        private CheckBox cbAssetPrecise;
        private Label lblAssetSum, lblAssetDetail;
        private List<AssetState> assetStates = new List<AssetState>();
        private List<TeleportPoint> teleportPoints = new List<TeleportPoint>();
        private string _assetSig = "";
        private bool _assetTpActive;
        private int _assetTpTick;

        private void BuildAssetTeleportTab()
        {
            TabPage t = NewTab(tabs, "资产·传送");
            tabAssetTp = t;

            GroupBox g1 = Group(t, "资产收益（自动扫描：已拥有 / 会持续生钱的资产，单位 $）", 8, 6, 470, 508);
            lvAssets = new ListView();
            lvAssets.SetBounds(12, 22, 446, 328);
            lvAssets.View = View.Details;
            lvAssets.FullRowSelect = true;
            lvAssets.MultiSelect = true;
            lvAssets.CheckBoxes = true;
            lvAssets.GridLines = true;
            lvAssets.HideSelection = false;
            lvAssets.Columns.Add("资产", 130);
            lvAssets.Columns.Add("状态", 74);
            lvAssets.Columns.Add("已累计", 74);
            lvAssets.Columns.Add("上限", 68);
            lvAssets.Columns.Add("日收益", 70);
            lvAssets.SelectedIndexChanged += delegate { UpdateAssetDetail(); };
            lvAssets.ItemCheck += delegate { UpdateAssetDetail(); };
            lvAssets.DoubleClick += delegate { TeleportToAsset(); };
            g1.Controls.Add(lvAssets);

            Btn(g1, "刷新扫描", 12, 358, 86, 28, delegate { ScanAssets(true); });
            Btn(g1, "全选", 104, 358, 58, 28, delegate { CheckAllOwned(true); });
            Btn(g1, "收取选中", 168, 358, 96, 28, delegate { CollectAssets(false); });
            Btn(g1, "一键全收", 270, 358, 96, 28, delegate { CollectAssets(true); });
            Btn(g1, "传送", 372, 358, 86, 28, delegate { TeleportToAsset(); });

            lblAssetSum = Lbl(g1, "正在扫描资产…", 12, 392, 446, 22);
            lblAssetSum.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            lblAssetDetail = Lbl(g1, "勾选资产后点「收取选中」，或直接点「一键全收」。\r\n收益点由资产任务完成后生成；「已累计」= 走到门口能拿到的金额。\r\n收取只加钱并清零累计，不改任务、资产归属或存档标志。", 12, 416, 446, 76);

            GroupBox g2 = Group(t, "传送点（资产 / 安全屋 / 任务点 / 商店 / 雷达点 / 书签）", 486, 6, 482, 508);
            List<object> kinds = new List<object>();
            kinds.Add("全部");
            kinds.Add("资产");
            kinds.Add("安全屋");
            kinds.Add("任务点");
            kinds.Add("商店/服务");
            kinds.Add("雷达点");
            kinds.Add("书签");
            cmbPointKind = Combo(g2, 12, 20, 118, kinds.ToArray(), 0);
            cmbPointKind.SelectedIndexChanged += delegate { FillPointList(); };
            Btn(g2, "刷新扫描", 138, 18, 86, 28, delegate { BuildTeleportPoints(true); });
            cbAssetPrecise = Cb(g2, "精确传送", 232, 22, 96, null);
            cbAssetPrecise.Checked = true;

            lvPoints = new ListView();
            lvPoints.SetBounds(12, 54, 458, 408);
            lvPoints.View = View.Details;
            lvPoints.FullRowSelect = true;
            lvPoints.MultiSelect = false;
            lvPoints.GridLines = true;
            lvPoints.HideSelection = false;
            lvPoints.Columns.Add("分类", 64);
            lvPoints.Columns.Add("名称", 190);
            lvPoints.Columns.Add("备注", 190);
            lvPoints.DoubleClick += delegate { TeleportToPoint(); };
            g2.Controls.Add(lvPoints);

            Btn(g2, "传送到选中点", 12, 470, 140, 30, delegate { TeleportToPoint(); });
            Btn(g2, "传送到第一个任务点", 160, 470, 168, 30, delegate
            {
                foreach (ListViewItem it in lvPoints.Items)
                {
                    TeleportPoint p = it.Tag as TeleportPoint;
                    if (p != null && p.Category == "任务点") { it.Selected = true; it.EnsureVisible(); TeleportToPoint(); return; }
                }
                Log("列表里没有任务点");
            });

            ScanAssets(false);
            BuildTeleportPoints(false);
        }

        // ================= 资产扫描 / 收取 =================
        private void ScanAssets(bool log)
        {
            if (lvAssets == null) return;

            string selKey = "";
            if (lvAssets.SelectedItems.Count > 0)
            {
                AssetState ss = lvAssets.SelectedItems[0].Tag as AssetState;
                if (ss != null) selKey = ss.Key;
            }
            HashSet<string> checkedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ListViewItem it in lvAssets.Items)
            {
                AssetState ss = it.Tag as AssetState;
                if (ss != null && it.Checked) checkedKeys.Add(ss.Key);
            }

            List<AssetState> next = Assets.Scan();
            StringBuilder sig = new StringBuilder();
            int owned = 0;
            int total = 0;
            foreach (AssetState s in next)
            {
                if (!s.Owned) continue;
                owned++;
                total += s.PendingInt;
                sig.Append(s.Key).Append(';');
            }
            string sigText = sig.ToString() + "#" + next.Count;

            bool rebuild = sigText != _assetSig || lvAssets.Items.Count != next.Count;
            assetStates = next;
            if (rebuild)
            {
                _assetSig = sigText;
                lvAssets.BeginUpdate();
                lvAssets.Items.Clear();
                foreach (AssetState s in next)
                {
                    ListViewItem it = new ListViewItem(s.Name);
                    if (s.Def != null && s.Def.English.Length > 0)
                        it.ToolTipText = s.Def.English;
                    it.SubItems.Add(s.StatusShort);
                    it.SubItems.Add("$" + s.PendingInt);
                    it.SubItems.Add(s.Max > 0 ? "$" + s.Max : "--");
                    it.SubItems.Add(s.Def != null && s.Def.Daily > 0 ? "$" + s.Def.Daily : "--");
                    it.Tag = s;
                    it.Checked = checkedKeys.Contains(s.Key);
                    it.ForeColor = !s.Owned ? Color.Gray : (s.PendingInt > 0 ? Color.ForestGreen : Color.Black);
                    lvAssets.Items.Add(it);
                    if (selKey.Length > 0 && s.Key == selKey) it.Selected = true;
                }
                lvAssets.EndUpdate();
            }
            else
            {
                // 只刷新数值，避免每 2 秒重建列表打断勾选 / 滚动
                Dictionary<string, AssetState> map = new Dictionary<string, AssetState>(StringComparer.OrdinalIgnoreCase);
                foreach (AssetState s in next) map[s.Key] = s;
                foreach (ListViewItem it in lvAssets.Items)
                {
                    AssetState old = it.Tag as AssetState;
                    if (old == null) continue;
                    AssetState s;
                    if (!map.TryGetValue(old.Key, out s)) continue;
                    it.Tag = s;
                    it.SubItems[1].Text = s.StatusShort;
                    it.SubItems[2].Text = "$" + s.PendingInt;
                    it.SubItems[3].Text = s.Max > 0 ? "$" + s.Max : "--";
                    it.SubItems[4].Text = s.Def != null && s.Def.Daily > 0 ? "$" + s.Def.Daily : "--";
                    it.ForeColor = !s.Owned ? Color.Gray : (s.PendingInt > 0 ? Color.ForestGreen : Color.Black);
                }
            }

            lblAssetSum.Text = G.Ready
                ? "已拥有 " + owned + " 个资产 · 当前可收 $ " + total + " · 修改器金钱 $ " + G.GetMoney()
                : "未连接游戏（连上后自动扫描资产）";
            UpdateAssetDetail();
            if (log) Log("资产扫描：" + owned + " 个已拥有，当前可收 $" + total + (G.Ready ? "" : "（未连接）"));
        }

        private void UpdateAssetDetail()
        {
            if (lblAssetDetail == null) return;
            AssetState s = null;
            if (lvAssets != null && lvAssets.SelectedItems.Count > 0) s = lvAssets.SelectedItems[0].Tag as AssetState;
            if (s == null && lvAssets != null)
            {
                foreach (ListViewItem it in lvAssets.Items)
                    if (it.Checked) { s = it.Tag as AssetState; break; }
            }
            if (s == null)
            {
                lblAssetDetail.Text = "勾选资产后点「收取选中」，或直接点「一键全收」。\r\n" +
                    "收益点由游戏脚本在资产任务完成后生成；「已累计」就是游戏里走到门口能拿到的金额。\r\n" +
                    "收取只加钱并把累计清零，不改变任务、资产归属或存档里的标志。";
                return;
            }
            string name = s.Def != null && s.Def.English.Length > 0 ? s.Name + "（" + s.Def.English + "）" : s.Name;
            lblAssetDetail.Text = name + "\r\n" +
                "状态：" + s.StatusShort + "    当前累计：$" + s.PendingInt +
                (s.Max > 0 ? "    上限：$" + s.Max : "") +
                (s.Def != null && s.Def.Daily > 0 ? "    日收益：$" + s.Def.Daily : "") + "\r\n" +
                "位置：" + s.X.ToString("F1") + ", " + s.Y.ToString("F1") + ", " + s.Z.ToString("F1") +
                "    双击行可直接传送过去。";
        }

        private void CheckAllOwned(bool on)
        {
            if (lvAssets == null) return;
            lvAssets.BeginUpdate();
            foreach (ListViewItem it in lvAssets.Items)
            {
                AssetState s = it.Tag as AssetState;
                it.Checked = on && s != null && s.Owned;
            }
            lvAssets.EndUpdate();
            UpdateAssetDetail();
        }

        private void CollectAssets(bool all)
        {
            if (!G.Ready) { Log("未连接游戏"); return; }
            List<AssetState> targets = new List<AssetState>();
            if (all)
            {
                foreach (AssetState s in assetStates)
                    if (s.Owned && s.PendingInt > 0) targets.Add(s);
            }
            else
            {
                foreach (ListViewItem it in lvAssets.Items)
                {
                    if (!it.Checked) continue;
                    AssetState s = it.Tag as AssetState;
                    if (s != null && s.Owned) targets.Add(s);
                }
                if (targets.Count == 0 && lvAssets.SelectedItems.Count > 0)
                {
                    AssetState s = lvAssets.SelectedItems[0].Tag as AssetState;
                    if (s != null && s.Owned) targets.Add(s);
                }
            }
            if (targets.Count == 0)
            {
                Log(all ? "没有已拥有且已累计收益的资产" : "先勾选要收取的资产（或选中一行再点）");
                return;
            }

            int total = 0, gotCount = 0;
            foreach (AssetState s in targets)
            {
                int got;
                Assets.Collect(s, out got);
                if (got > 0) { total += got; gotCount++; }
            }
            if (total <= 0) Log("选中的资产当前累计都是 $0（收益需要游戏时间流逝才会增长）");
            else Log("已收取 " + gotCount + "/" + targets.Count + " 个资产，到账 $" + total + "，当前金钱 $" + G.GetMoney());
            ScanAssets(false);
        }

        private void TeleportToAsset()
        {
            if (lvAssets == null || lvAssets.SelectedItems.Count == 0) { Log("先选一个资产"); return; }
            AssetState s = lvAssets.SelectedItems[0].Tag as AssetState;
            if (s == null) return;
            DoTeleportXYZ(s.X, s.Y, s.Z + 0.5f, s.Name);
        }

        // ================= 传送点扫描 / 传送 =================
        private void BuildTeleportPoints(bool log)
        {
            List<TeleportPoint> list = Assets.BuildPoints();

            if (G.Ready)
            {
                try
                {
                    foreach (G.Blip b in G.GetBlips())
                    {
                        string sprite = G.SpriteName(b.Sprite);
                        string name = "雷达点 #" + b.Index + (sprite.Length > 0 ? " " + sprite : "");
                        list.Add(new TeleportPoint("雷达点", name, "类型" + b.Type + "（游戏中当前显示）", b.X, b.Y, b.Z, b));
                    }
                }
                catch { }
            }

            foreach (string[] bm in bookmarks)
            {
                if (bm == null || bm.Length < 3) continue;
                float x, y, z;
                if (!float.TryParse(bm[0], out x) || !float.TryParse(bm[1], out y) || !float.TryParse(bm[2], out z)) continue;
                string name = bm.Length > 3 ? string.Join(" ", bm, 3, bm.Length - 3) : "书签";
                list.Add(new TeleportPoint("书签", name, "自定义位置", x, y, z, bm));
            }

            teleportPoints = list;
            FillPointList();
            if (log) Log("传送点扫描：" + list.Count + " 个（资产/安全屋/任务点/商店/雷达点/书签）");
        }

        private void FillPointList()
        {
            if (lvPoints == null) return;
            string filter = cmbPointKind == null || cmbPointKind.SelectedIndex <= 0 ? "" : cmbPointKind.SelectedItem.ToString();
            string selKey = "";
            if (lvPoints.SelectedItems.Count > 0)
            {
                TeleportPoint sp = lvPoints.SelectedItems[0].Tag as TeleportPoint;
                if (sp != null) selKey = sp.Key;
            }
            lvPoints.BeginUpdate();
            lvPoints.Items.Clear();
            foreach (TeleportPoint p in teleportPoints)
            {
                if (filter.Length > 0 && p.Category != filter) continue;
                ListViewItem it = new ListViewItem(p.Category);
                it.SubItems.Add(p.Name);
                it.SubItems.Add(p.Note);
                it.Tag = p;
                if (p.Category == "任务点") it.ForeColor = Color.RoyalBlue;
                else if (p.Category == "资产") it.ForeColor = Color.Purple;
                else if (p.Category == "雷达点") it.ForeColor = Color.Gray;
                lvPoints.Items.Add(it);
                if (selKey.Length > 0 && p.Key == selKey) it.Selected = true;
            }
            lvPoints.EndUpdate();
        }

        private void TeleportToPoint()
        {
            if (lvPoints == null || lvPoints.SelectedItems.Count == 0) { Log("先选一个传送点"); return; }
            TeleportPoint p = lvPoints.SelectedItems[0].Tag as TeleportPoint;
            if (p == null) return;
            DoTeleportXYZ(p.X, p.Y, p.Z + 0.5f, p.Name);
        }

        private void DoTeleportXYZ(float x, float y, float z, string name)
        {
            if (!G.Ready) { Log("未连接游戏"); return; }
            if (cbAssetPrecise != null && cbAssetPrecise.Checked) G.TeleportPrecise(x, y, z);
            else G.SetPos(x, y, z);
            Log("已传送到「" + name + "」 " + x.ToString("F1") + ", " + y.ToString("F1") + ", " + z.ToString("F1"));
        }

        /// <summary>UI3 的 300ms 周期任务调用：本页激活时自动扫描一次，之后每 1.8 秒刷新累计金额。</summary>
        private void RefreshAssetTeleportLive()
        {
            if (tabs.SelectedTab != tabAssetTp) { _assetTpActive = false; return; }
            if (!_assetTpActive)
            {
                _assetTpActive = true;
                ScanAssets(true);
                BuildTeleportPoints(true);
                return;
            }
            if ((++_assetTpTick % 6) == 0) ScanAssets(false);
        }
    }
}
