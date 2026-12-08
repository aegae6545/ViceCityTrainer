// Assets.cs - 产业收益与传送点数据层。
// 收益读写依据（gta-vc.exe 1.0 反汇编核对）：
//   资产收益拾取物 bPickupType = 0x10（16），CPickups 表项 0x34 字节：
//   +0x0C float 当前累计金额 / +0x18 int 上限 / +0x20 uint16 增长速率 / +0x2E 类型。
//   游戏自己的收取代码在 0x441415：playerMoney += [+0x0C]，然后 [+0x0C] = 0。
// 产业坐标与日收益来自 data\main.scm 反汇编（04A6 参数与 MAIN 初始化表）。
using System;
using System.Collections.Generic;
using System.Text;

namespace VCMod
{
    internal sealed class AssetDef
    {
        public readonly string Name;
        public readonly string English;
        public readonly float X, Y, Z;
        public readonly int Price;      // 0 = 非购买产业（任务获得）
        public readonly int Daily;      // 每日收益（main.scm 里 04A6 的 money/rate 参数）

        public AssetDef(string name, string english, float x, float y, float z, int price, int daily)
        {
            Name = name; English = english; X = x; Y = y; Z = z; Price = price; Daily = daily;
        }
    }

    internal sealed class AssetState
    {
        public AssetDef Def;            // null = 未收录的资产收益点
        public string Name;
        public bool Owned;
        public double Pending;          // 当前累计（浮点，游戏内部值）
        public int Max;
        public int Speed;
        public float X, Y, Z;
        public readonly List<int> Slots = new List<int>();

        public int PendingInt
        {
            get
            {
                if (Pending <= 0) return 0;
                if (Pending >= int.MaxValue) return int.MaxValue;
                return (int)Pending;     // 与游戏 x87 fistp 一样向零截断
            }
        }

        public string Key { get { return Def != null ? Def.Name : Name; } }

        public string StatusShort
        {
            get { return Owned ? "已拥有" : "未拥有"; }
        }

        public override string ToString() { return Name; }
    }

    internal sealed class TeleportPoint
    {
        public string Category;
        public string Name;
        public string Note;
        public float X, Y, Z;
        public object Tag;

        public TeleportPoint(string category, string name, string note, float x, float y, float z, object tag)
        {
            Category = category; Name = name; Note = note; X = x; Y = y; Z = z; Tag = tag;
        }

        public string Key
        {
            get { return Category + "|" + Name + "|" + X.ToString("F1") + "," + Y.ToString("F1"); }
        }

        public override string ToString() { return Category + "  " + Name + "  " + Note; }
    }

    internal static class Assets
    {
        public const int PICKUP_TYPE_ASSET_MONEY = 0x10;
        public const int PK_POS = 0x00, PK_OBJECT = 0x10, PK_CURRENT = 0x0C;
        public const int PK_MAX = 0x18, PK_SPEED = 0x20, PK_TYPE = 0x2E, PK_REMOVED = 0x2F;

        /// <summary>9 个会持续产生收益的产业（坐标 = 游戏脚本里 04A6 的创建点）。</summary>
        public static readonly AssetDef[] All = new AssetDef[]
        {
            new AssetDef("印制厂", "Print Works", -1059.6f, -274.5f, 11.4f, 70000, 8000),
            new AssetDef("阳光车行", "Sunshine Autos", -1007.3f, -869.9f, 12.8f, 50000, 1500),
            new AssetDef("电影厂", "Film Studio", -1.9f, 959.9f, 10.9f, 60000, 7000),
            new AssetDef("樱桃冰激凌厂", "Cherry Popper Icecreams", -864.3f, -576.6f, 11.0f, 20000, 3000),
            new AssetDef("考夫曼出租车", "Kaufman Cabs", -997.1f, 189.8f, 11.4f, 40000, 5000),
            new AssetDef("马里布俱乐部", "Malibu Club", 487.2f, -81.5f, 11.4f, 120000, 10000),
            new AssetDef("船厂", "Boatyard", -640.8f, -1491.8f, 13.7f, 10000, 2000),
            new AssetDef("极点俱乐部", "Pole Position Club", 99.5f, -1468.5f, 9.9f, 30000, 4000),
            new AssetDef("维切蒂庄园", "Vercetti Estate", -378.4f, -536.9f, 17.2f, 0, 5000),
        };

        private static readonly TeleportPoint[] SafeHouses = new TeleportPoint[]
        {
            new TeleportPoint("安全屋", "Ocean View 酒店（初始安全屋）", "可存档 / 游戏起点", 209.5f, -1288.9f, 12.4f, null),
            new TeleportPoint("安全屋", "维切蒂庄园（豪宅）", "可存档 / 任务获得", -378.5f, -551.3f, 18.2f, null),
            new TeleportPoint("安全屋", "El Swanko Casa", "价格 $8,000", 428.4f, 605.9f, 12.2f, null),
            new TeleportPoint("安全屋", "Links View 公寓", "价格 $6,000", 304.5f, 376.3f, 12.7f, null),
            new TeleportPoint("安全屋", "Hyman Condo", "价格 $14,000", -834.8f, 1306.9f, 11.0f, null),
            new TeleportPoint("安全屋", "Ocean Heights 公寓", "价格 $7,000", 14.0f, -1500.7f, 12.7f, null),
            new TeleportPoint("安全屋", "1102 Washington 公寓", "价格 $3,000", 88.5f, -804.7f, 11.2f, null),
            new TeleportPoint("安全屋", "3321 Vice Point 公寓", "价格 $2,500", 531.4f, 1273.7f, 17.6f, null),
            new TeleportPoint("安全屋", "Skumole Shack", "价格 $1,000", -560.1f, 703.6f, 20.5f, null),
        };

        /// <summary>武器店与 24/7 商店门口坐标，来自 main.scm 的 AMMU / SHOP 脚本触发点。</summary>
        private static readonly TeleportPoint[] Shops = new TeleportPoint[]
        {
            new TeleportPoint("商店/服务", "Ammu-Nation 海洋海滩", "武器店", -63.4f, -1478.0f, 11.2f, null),
            new TeleportPoint("商店/服务", "Ammu-Nation 罪恶角商场", "武器店（商场内）", 365.0f, 1060.0f, 19.0f, null),
            new TeleportPoint("商店/服务", "Ammu-Nation 市中心", "武器店", -674.1f, 1205.2f, 12.0f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 罪恶角北 1", "可购买 / 可抢劫", 449.7f, 781.5f, 12.2f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 罪恶角北 2", "可购买 / 可抢劫", 383.2f, 759.7f, 11.0f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 罪恶角南", "可购买 / 可抢劫", 379.9f, 210.2f, 10.6f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 小海地", "可购买 / 可抢劫", -846.6f, -72.6f, 10.8f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 市中心 1", "可购买 / 可抢劫", -830.4f, 741.9f, 10.6f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 市中心 2", "可购买 / 可抢劫", -854.3f, 850.0f, 10.6f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 小哈瓦那 1", "可购买 / 可抢劫", -859.2f, -632.7f, 10.6f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 小哈瓦那 2", "可购买 / 可抢劫", -1167.1f, -615.8f, 11.0f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 小哈瓦那 3", "可购买 / 可抢劫", -1192.2f, -323.7f, 11.1f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 罪恶角商场 1", "可购买 / 可抢劫（商场内）", 352.7f, 1111.3f, 24.5f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 罪恶角商场 2", "可购买 / 可抢劫（商场内）", 423.5f, 1039.4f, 18.1f, null),
            new TeleportPoint("商店/服务", "24/7 商店 · 罪恶角商场 3", "可购买 / 可抢劫（商场内）", 468.7f, 1206.6f, 19.0f, null),
        };

        private static AssetDef NearestDef(float x, float y, float z, float radius)
        {
            AssetDef best = null;
            float bestD = radius * radius;
            foreach (AssetDef a in All)
            {
                float dx = a.X - x, dy = a.Y - y, dz = a.Z - z;
                float d = dx * dx + dy * dy + dz * dz;
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        /// <summary>
        /// 扫描 CPickups 表里的资产收益拾取物（类型 16）。返回固定 9 个产业（未拥有的也在列表里，
        /// 状态为“未拥有”），外加任何未收录的收益点（例如任务临时生成的）。
        /// </summary>
        public static List<AssetState> Scan()
        {
            List<AssetState> list = new List<AssetState>();
            Dictionary<AssetDef, AssetState> map = new Dictionary<AssetDef, AssetState>();
            foreach (AssetDef a in All)
            {
                AssetState s = new AssetState();
                s.Def = a; s.Name = a.Name; s.X = a.X; s.Y = a.Y; s.Z = a.Z;
                map[a] = s;
                list.Add(s);
            }
            if (!G.Ready) return list;

            List<G.PickupInfo> picks;
            try { picks = G.GetPickupList(); }
            catch { return list; }

            Dictionary<string, AssetState> unknown = new Dictionary<string, AssetState>();
            foreach (G.PickupInfo p in picks)
            {
                if (p.Type != PICKUP_TYPE_ASSET_MONEY) continue;
                uint e = (uint)(G.CPICKUPS + p.Index * G.PICKUP_STRIDE);
                float cur = G.P.ReadFloat((uint)(e + PK_CURRENT));
                int max = G.P.ReadInt32((uint)(e + PK_MAX));
                int speed = G.P.ReadUInt16((uint)(e + PK_SPEED));
                if (float.IsNaN(cur) || float.IsInfinity(cur) || cur < 0f) cur = 0f;
                if (max < 0) max = 0;

                AssetDef def = NearestDef(p.X, p.Y, p.Z, 25f);
                AssetState st;
                if (def != null)
                {
                    st = map[def];
                }
                else
                {
                    // 同一坐标的多个收益点合并成一行（Cap the Collector 会在同一处生成 6 个）
                    string k = ((int)Math.Round(p.X / 5f)) + "|" + ((int)Math.Round(p.Y / 5f)) + "|" + ((int)Math.Round(p.Z / 5f));
                    if (!unknown.TryGetValue(k, out st))
                    {
                        st = new AssetState();
                        st.Name = "未收录收益点 " + (unknown.Count + 1) + "（" + p.X.ToString("F0") + "," + p.Y.ToString("F0") + "）";
                        st.X = p.X; st.Y = p.Y; st.Z = p.Z;
                        unknown[k] = st;
                        list.Add(st);
                    }
                }
                st.Owned = true;
                st.Pending += cur;
                st.Max += max;
                st.Speed += speed;
                st.Slots.Add(p.Index);
                if (def == null && st.Slots.Count == 1) { st.X = p.X; st.Y = p.Y; st.Z = p.Z; }
            }
            return list;
        }

        /// <summary>把该产业所有收益点的累计金额加给玩家，并把累计清零（等同游戏内走进拾取物）。</summary>
        public static string Collect(AssetState st, out int amount)
        {
            amount = 0;
            if (st == null) return "没有选中资产";
            if (!G.Ready) return "未连接游戏";
            if (!st.Owned || st.Slots.Count == 0) return st.Name + "：尚未拥有或没有收益点";

            int total = 0;
            int slots = 0;
            foreach (int idx in st.Slots)
            {
                uint e = (uint)(G.CPICKUPS + idx * G.PICKUP_STRIDE);
                if (G.P.ReadByte((uint)(e + PK_TYPE)) != PICKUP_TYPE_ASSET_MONEY) continue;
                float cur = G.P.ReadFloat((uint)(e + PK_CURRENT));
                if (float.IsNaN(cur) || float.IsInfinity(cur) || cur < 0f) cur = 0f;
                int got = (int)cur;
                G.P.WriteFloat((uint)(e + PK_CURRENT), 0f);       // 游戏自己的收取路径也是清零 +0x0C
                uint obj = G.P.ReadUInt32((uint)(e + PK_OBJECT));
                if (obj >= 0x10000 && obj <= 0xBFFFFFFF)
                {
                    try { G.P.WriteInt16((uint)(obj + 0x170), 0); } catch { }  // 拾取物上显示的金額
                }
                if (got > 0) { total += got; slots++; }
            }
            if (total > 0) G.AddMoney(total);
            amount = total;
            if (total <= 0) return st.Name + "：当前累计为 $0";
            return st.Name + "：收取 $" + total + "（" + slots + " 个收益点）";
        }

        /// <summary>资产 / 安全屋 / 任务点 / 商店，静态部分。雷达点和书签由 UI 层追加。</summary>
        public static List<TeleportPoint> BuildPoints()
        {
            List<TeleportPoint> list = new List<TeleportPoint>();

            HashSet<string> owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<AssetState> states = Scan();
            foreach (AssetState s in states)
                if (s.Owned && s.Def != null) owned.Add(s.Def.Name);

            foreach (AssetDef a in All)
            {
                string note = owned.Contains(a.Name)
                    ? "已拥有 日$" + a.Daily
                    : (a.Price > 0 ? "未购 $" + a.Price + " 日$" + a.Daily : "未拥有 日$" + a.Daily);
                list.Add(new TeleportPoint("资产", a.Name, note, a.X, a.Y, a.Z, a));
            }

            foreach (TeleportPoint p in SafeHouses) list.Add(p);
            foreach (TeleportPoint p in Shops) list.Add(p);

            // ---- 任务点：按坐标合并同一地点的多个任务，状态取活动线程 ----
            HashSet<string> active = G.Ready ? Mission.ActiveNames() : new HashSet<string>();
            Dictionary<string, List<MissionDef>> groups = new Dictionary<string, List<MissionDef>>();
            Dictionary<string, float[]> groupPos = new Dictionary<string, float[]>();
            Dictionary<string, string> groupLoc = new Dictionary<string, string>();
            foreach (MissionDef m in Mission.All)
            {
                MissionExtra e = MissionInfo.Get(m);
                if (e == null || !e.HasPoint) continue;
                for (int i = 0; i + 2 < e.Points.Length; i += 3)
                {
                    float x = e.Points[i], y = e.Points[i + 1], z = e.Points[i + 2];
                    string key = x.ToString("F1") + "|" + y.ToString("F1") + "|" + z.ToString("F1");
                    List<MissionDef> g;
                    if (!groups.TryGetValue(key, out g))
                    {
                        g = new List<MissionDef>();
                        groups[key] = g;
                        groupPos[key] = new float[] { x, y, z };
                        groupLoc[key] = e.Location;
                    }
                    if (!g.Contains(m)) g.Add(m);
                }
            }
            foreach (KeyValuePair<string, List<MissionDef>> kv in groups)
            {
                float[] pos = groupPos[kv.Key];
                if (NearAssetOrSafehouse(pos[0], pos[1], pos[2], 15f)) continue;

                int done = 0, avail = 0, doing = 0;
                foreach (MissionDef m in kv.Value)
                {
                    MissionState st = Mission.GetState(m, active);
                    if (st == MissionState.Done) done++;
                    else if (st == MissionState.InProgress) doing++;
                    else if (st == MissionState.Available || st == MissionState.Asset) avail++;
                }
                string status;
                if (doing > 0) status = "进行中";
                else if (avail > 0) status = "可接取";
                else if (done == kv.Value.Count) status = "已完成";
                else status = "锁定";

                StringBuilder names = new StringBuilder();
                for (int i = 0; i < kv.Value.Count && i < 4; i++)
                {
                    if (i > 0) names.Append(" / ");
                    names.Append(kv.Value[i].Name);
                }
                if (kv.Value.Count > 4) names.Append(" 等 ").Append(kv.Value.Count).Append(" 个任务");

                string loc = groupLoc[kv.Key];
                string shortName = ShortLocation(loc);
                list.Add(new TeleportPoint("任务点", shortName, status + " · " + names, pos[0], pos[1], pos[2], kv.Value));
            }

            list.Sort(delegate(TeleportPoint a, TeleportPoint b)
            {
                int c = CategoryOrder(a.Category).CompareTo(CategoryOrder(b.Category));
                if (c != 0) return c;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            return list;
        }

        private static int CategoryOrder(string c)
        {
            if (c == "资产") return 0;
            if (c == "安全屋") return 1;
            if (c == "任务点") return 2;
            if (c == "商店/服务") return 3;
            if (c == "雷达点") return 4;
            if (c == "书签") return 5;
            return 9;
        }

        private static string ShortLocation(string loc)
        {
            if (string.IsNullOrEmpty(loc)) return "任务点";
            int i = loc.IndexOf('（');
            if (i > 0) return loc.Substring(0, i);
            return loc;
        }

        private static bool NearAssetOrSafehouse(float x, float y, float z, float radius)
        {
            float r2 = radius * radius;
            foreach (AssetDef a in All)
            {
                float dx = a.X - x, dy = a.Y - y, dz = a.Z - z;
                if (dx * dx + dy * dy + dz * dz < r2) return true;
            }
            foreach (TeleportPoint p in SafeHouses)
            {
                float dx = p.X - x, dy = p.Y - y, dz = p.Z - z;
                if (dx * dx + dy * dy + dz * dz < r2) return true;
            }
            return false;
        }
    }
}
