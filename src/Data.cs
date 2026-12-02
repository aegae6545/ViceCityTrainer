// Data.cs - the game's own cheat codes plus the vehicle list read from data\*.ide
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VCMod
{
    internal sealed class CheatDef
    {
        public string Code;
        public string Desc;
        public CheatDef(string c, string d) { Code = c; Desc = d; }
    }

    internal sealed class CheatGroup
    {
        public string Name;
        public List<CheatDef> Items = new List<CheatDef>();
        public CheatGroup(string n) { Name = n; }
        public CheatGroup Add(string c, string d) { Items.Add(new CheatDef(c, d)); return this; }
    }

    /// <summary>A cheat that leaves a flag behind, so the UI can show / switch its real state.</summary>
    internal sealed class CheatFlag
    {
        public string Code; public uint Addr; public int Kind; // 0 byte toggle, 1 byte set-only, 2 dword set-only, 3 body size float
        public CheatFlag(string c, uint a, int k) { Code = c; Addr = a; Kind = k; }
    }

    internal static class Data
    {
        public static readonly List<CheatGroup> Cheats = BuildCheats();

        private static List<CheatGroup> BuildCheats()
        {
            List<CheatGroup> g = new List<CheatGroup>();
            g.Add(new CheatGroup("玩家")
                .Add("PRECIOUSPROTECTION", "满护甲")
                .Add("ASPIRINE", "满生命")
                .Add("YOUWONTTAKEMEALIVE", "通缉等级 +2")
                .Add("LEAVEMEALONE", "清除通缉")
                .Add("ICANTTAKEITANYMORE", "自杀")
                .Add("CERTAINDEATH", "抽雪茄")
                .Add("FANNYMAGNET", "女人跟随你")
                .Add("STILLLIKEDRESSINGUP", "换一套衣服"));
            g.Add(new CheatGroup("武器")
                .Add("THUGSTOOLS", "武器套装 1（棍棒）")
                .Add("PROFESSIONALTOOLS", "武器套装 2（专业）")
                .Add("NUTTERTOOLS", "武器套装 3（疯子）"));
            g.Add(new CheatGroup("天气与时间")
                .Add("APLEASANTDAY", "晴天")
                .Add("ALOVELYDAY", "大晴天")
                .Add("ABITDRIEG", "阴天")
                .Add("CATSANDDOGS", "下雨")
                .Add("CANTSEEATHING", "大雾")
                .Add("LIFEISPASSINGMEBY", "时钟加速")
                .Add("ONSPEED", "游戏加速")
                .Add("BOOOOOORING", "游戏减速"));
            g.Add(new CheatGroup("刷车")
                .Add("PANZER", "犀牛坦克")
                .Add("TRAVELINSTYLE", "血环赛车 A")
                .Add("GETTHEREQUICKLY", "血环赛车 B")
                .Add("GETTHEREFAST", "军刀涡轮")
                .Add("GETTHEREVERYFASTINDEED", "热环赛车 A")
                .Add("GETTHEREAMAZINGLYFAST", "热环赛车 B")
                .Add("THELASTRIDE", "罗梅罗灵车")
                .Add("ROCKANDROLLCAR", "爱之拳加长车")
                .Add("RUBBISHCAR", "垃圾车")
                .Add("BETTERTHANWALKING", "高尔夫球车"));
            g.Add(new CheatGroup("载具")
                .Add("BIGBANG", "炸毁附近车辆")
                .Add("GRIPISEVERYTHING", "更好的操控")
                .Add("COMEFLYWITHME", "汽车会飞")
                .Add("SEAWAYS", "汽车能在水上开")
                .Add("AIRSHIP", "船会飞")
                .Add("WHEELSAREALLINEED", "只剩轮子")
                .Add("LOADSOFLITTLETHINGS", "超大的轮子")
                .Add("GREENLIGHT", "所有红绿灯变绿")
                .Add("MIAMITRAFFIC", "激进驾驶的交通")
                .Add("AHAIRDRESSERSCAR", "粉色交通")
                .Add("IWANTITPAINTEDBLACK", "黑色交通"));
            g.Add(new CheatGroup("行人")
                .Add("FIGHTFIGHTFIGHT", "行人群殴")
                .Add("NOBODYLIKESME", "行人攻击你")
                .Add("OURGODGIVENRIGHTTOBEARARMS", "行人持枪")
                .Add("CHICKSWITHGUNS", "武装女性")
                .Add("HOPINGIRL", "行人上你的车")
                .Add("CHASESTAT", "媒体等级表")
                .Add("DEEPFRIEDMARSBARS", "玩家变胖")
                .Add("PROGRAMMER", "玩家变瘦"));
            g.Add(new CheatGroup("换皮肤")
                .Add("LOOKLIKELANCE", "兰斯·万斯")
                .Add("MYSONISALAWYER", "肯·罗森伯格")
                .Add("ILOOKLIKEHILARY", "希拉里·金")
                .Add("ROCKANDROLLMAN", "爱之拳主唱（杰兹）")
                .Add("WELOVEOURDICK", "爱之拳贝斯手（迪克）")
                .Add("ONEARMEDBANDIT", "菲尔·卡西迪")
                .Add("IDONTHAVETHEMONEYSONNY", "桑尼·福雷利")
                .Add("FOXYLITTLETHING", "梅赛德斯")
                .Add("CHEATSHAVEBEENCRACKED", "里卡多·迪亚兹")
                .Add("IWANTBIGTITS", "坎迪·苏克斯"));
            return g;
        }

        // 「刷车」组作弊码对应的车型 id（2026-11-27 逐个实测游戏自身刷出结果得到的 model 值）：
        // 游戏自己会把车刷在玩家正前方同一个点，连续点会堆叠、瞬间爆炸，玩家被炸死后重生阶段偶发 0xC0000005。
        // 修改器改为按这些 id 自己在环形空位创建（见 G.SpawnCheatVehicle）。
        public static readonly Dictionary<string, int> CheatVehicleModels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "PANZER",                  162 },   // 犀牛坦克
            { "TRAVELINSTYLE",           234 },   // Bloodring Banger
            { "GETTHEREQUICKLY",         235 },   // Bloodring Banger（2）
            { "GETTHEREFAST",            206 },   // Sabre Turbo
            { "GETTHEREVERYFASTINDEED",  232 },   // Hotring Racer（hotrina）
            { "GETTHEREAMAZINGLYFAST",   233 },   // Hotring Racer（2）（hotrinb）
            { "THELASTRIDE",             172 },   // Romero 灵车
            { "ROCKANDROLLCAR",          201 },   // Love Fist 加长车
            { "RUBBISHCAR",              138 },   // 垃圾车
            { "BETTERTHANWALKING",       187 },   // 高尔夫球车
        };

        public static readonly List<CheatFlag> Flags = new List<CheatFlag>
        {
            new CheatFlag("LIFEISPASSINGMEBY",          0xA10B87, 0),
            new CheatFlag("OURGODGIVENRIGHTTOBEARARMS", 0xA10AB3, 0),
            new CheatFlag("WHEELSAREALLINEED",          0xA10B30, 0),
            new CheatFlag("COMEFLYWITHME",              0xA10B28, 0),
            new CheatFlag("GRIPISEVERYTHING",           0xA10B0F, 0),
            new CheatFlag("SEAWAYS",                    0xA10B81, 0),
            new CheatFlag("AIRSHIP",                    0xA10B11, 0),
            new CheatFlag("CERTAINDEATH",               0xA10B23, 0),
            new CheatFlag("GREENLIGHT",                 0xA10ADC, 1),
            new CheatFlag("MIAMITRAFFIC",               0xA10B47, 1),
            new CheatFlag("AHAIRDRESSERSCAR",           0xA10B26, 1),
            new CheatFlag("IWANTITPAINTEDBLACK",        0xA10B82, 1),
            new CheatFlag("FANNYMAGNET",                0xA10B5F, 1),
            new CheatFlag("CHASESTAT",                  0x97F2C4, 2),
            new CheatFlag("DEEPFRIEDMARSBARS",          0x68E058, 3),
            new CheatFlag("PROGRAMMER",                 0x68E058, 3),
        };

        public static readonly string[] OneWayCheats = { "FIGHTFIGHTFIGHT", "NOBODYLIKESME" };

        public static CheatFlag FindFlag(string code)
        {
            foreach (CheatFlag f in Flags) if (f.Code == code) return f;
            return null;
        }

        public static bool IsOneWay(string code)
        {
            return Array.IndexOf(OneWayCheats, code) >= 0;
        }

        public static string DescOf(string code)
        {
            foreach (CheatGroup g in Cheats)
                foreach (CheatDef c in g.Items)
                    if (c.Code == code) return c.Desc;
            return code;
        }

        public static bool FlagOn(CheatFlag f)
        {
            if (!G.Ready) return false;
            if (f.Kind == 0 || f.Kind == 1) return G.P.ReadByte(f.Addr) != 0;
            if (f.Kind == 2) return G.P.ReadInt32(f.Addr) != 0;
            float v = G.P.ReadFloat(f.Addr);
            return f.Code == "DEEPFRIEDMARSBARS" ? (v != 1.0f && v > 0.0f) : (v < 0.0f);
        }

        /// <summary>Direct flag write: no "cheat activated" message, works for one-way cheats too.</summary>
        public static void SetFlag(CheatFlag f, bool on)
        {
            if (!G.Ready) return;
            if (f.Kind == 3)
            {
                if (on) G.Cheat(f.Code); else G.P.WriteFloat(f.Addr, 1.0f);
            }
            else if (f.Kind == 2) G.P.WriteInt32(f.Addr, on ? 1 : 0);
            else
            {
                G.P.WriteByte(f.Addr, (byte)(on ? 1 : 0));
                if (on && f.Code == "AHAIRDRESSERSCAR") G.P.WriteByte(0xA10B82, 0);
                if (on && f.Code == "IWANTITPAINTEDBLACK") G.P.WriteByte(0xA10B26, 0);
            }
        }

        // ---- 类别中文名（载具 / 行人通用）------------------------------------
        public static string KindCn(string kind)
        {
            switch (kind)
            {
                case "car": return "汽车";
                case "boat": return "船";
                case "bike": return "摩托车";
                case "bmx": return "自行车";
                case "trailer": return "拖车";
                case "plane": return "飞机";
                case "heli": return "直升机";
                case "train": return "火车";
                case "civmale": return "平民男";
                case "civfemale": return "平民女";
                case "cop": return "警察";
                case "special": return "特殊";
                case "emergency": return "急救";
                case "fireman": return "消防员";
                case "criminal": return "罪犯";
                case "prostitute": return "妓女";
                case "gang1": return "帮派1";
                case "gang2": return "帮派2";
                case "gang3": return "帮派3";
                case "gang4": return "帮派4";
                case "gang5": return "帮派5";
                case "gang6": return "帮派6";
                case "gang7": return "帮派7";
                case "gang8": return "帮派8";
                case "gang9": return "帮派9";
                default: return kind;
            }
        }

        /// <summary>下拉框里的中文类别 → ide 里的原始类别值（用于筛选）。</summary>
        public static string KindKey(string cn)
        {
            switch (cn)
            {
                case "汽车": return "car";
                case "船": return "boat";
                case "摩托车": return "bike";
                case "自行车": return "bmx";
                case "拖车": return "trailer";
                case "飞机": return "plane";
                case "直升机": return "heli";
                case "火车": return "train";
                case "平民男": return "civmale";
                case "平民女": return "civfemale";
                case "警察": return "cop";
                case "特殊": return "special";
                case "急救": return "emergency";
                case "消防员": return "fireman";
                case "罪犯": return "criminal";
                case "妓女": return "prostitute";
                case "帮派1": return "gang1";
                case "帮派2": return "gang2";
                case "帮派3": return "gang3";
                case "帮派4": return "gang4";
                case "帮派5": return "gang5";
                case "帮派6": return "gang6";
                case "帮派7": return "gang7";
                case "帮派8": return "gang8";
                case "帮派9": return "gang9";
                default: return cn;
            }
        }

        // ---- peds ------------------------------------------------------------
        internal sealed class PedDef
        {
            public int Id; public string Name; public string Kind;
            public PedDef(int id, string name, string kind) { Id = id; Name = name; Kind = kind; }
            public override string ToString() { return Name + "  [" + Id + " " + KindCn(Kind) + "]"; }
        }

        public static List<PedDef> LoadPeds(string gameDir)
        {
            List<PedDef> list = new List<PedDef>();
            HashSet<int> seen = new HashSet<int>();
            string dataDir = Path.Combine(gameDir, "data");
            if (!Directory.Exists(dataDir)) return list;
            string[] kinds = { "civmale", "civfemale", "cop", "special", "emergency", "fireman", "criminal",
                               "gang1", "gang2", "gang3", "gang4", "gang5", "gang6", "gang7", "gang8", "gang9", "prostitute" };
            List<string> files = new List<string>(Directory.GetFiles(dataDir, "*.ide", SearchOption.AllDirectories));
            foreach (string f in files)
            {
                string[] lines;
                try { lines = File.ReadAllLines(f, Encoding.Default); } catch { continue; }
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length < 8 || line[0] == '#' || line[0] == ';') continue;
                    string[] p = line.Split(',');
                    if (p.Length < 5) continue;
                    int id;
                    if (!int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) continue;
                    if (id < 0 || id > 129 || seen.Contains(id)) continue;
                    string kind = p[3].Trim().ToLowerInvariant();
                    if (Array.IndexOf(kinds, kind) < 0) continue;
                    string model = p[1].Trim();
                    if (model.Length == 0) continue;
                    // special01..special21（模型 109-129）是过场专用模型，CREATE_CHAR 会返回 -1
                    // 并在 1-2 秒内把游戏带崩（实测 2026-11-26），不作为可刷行人列出
                    if (model.StartsWith("special", StringComparison.OrdinalIgnoreCase)) continue;
                    string name = char.ToUpperInvariant(model[0]) + model.Substring(1);
                    seen.Add(id);
                    list.Add(new PedDef(id, name, kind));
                }
            }
            list.Sort(delegate(PedDef a, PedDef b) { return a.Id.CompareTo(b.Id); });
            return list;
        }

        // ---- garage ----------------------------------------------------------
        internal sealed class VehDef
        {
            public int Id; public string Name; public string Model; public string Kind;
            public VehDef(int id, string name, string model, string kind) { Id = id; Name = name; Model = model; Kind = kind; }
            public string DisplayName
            {
                get
                {
                    string cn;
                    return CnVehicle.TryGetValue(Model.ToLowerInvariant(), out cn) ? cn : Name;
                }
            }
            public override string ToString()
            {
                return DisplayName + "（" + Model + "）  [" + Id + " " + KindCn(Kind) + "]";
            }
        }

        /// <summary>VC 1.0 全部 107 辆载具的中文显示名（按 .dff 模型名索引）。</summary>
        public static readonly Dictionary<string, string> CnVehicle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "landstal", "陆行者" }, { "idaho", "爱达荷" }, { "stinger", "毒刺" },
            { "linerun", "长途货车" }, { "peren", "万年青" }, { "sentinel", "哨兵" },
            { "rio", "里约快艇" }, { "firetruk", "消防车" }, { "trash", "垃圾车" },
            { "stretch", "加长轿车" }, { "manana", "玛纳纳" }, { "infernus", "地狱火" },
            { "voodoo", "巫毒" }, { "pony", "小马面包车" }, { "mule", "骡子货车" },
            { "cheetah", "猎豹" }, { "ambulan", "救护车" }, { "fbicar", "联邦调查局车" },
            { "moonbeam", "月光面包车" }, { "esperant", "世界语" }, { "taxi", "出租车" },
            { "washing", "华盛顿" }, { "bobcat", "山猫皮卡" }, { "mrwhoop", "冰淇淋车" },
            { "bfinject", "沙滩吉普" }, { "hunter", "猎手武装直升机" }, { "police", "警车" },
            { "enforcer", "警用装甲车" }, { "securica", "运钞车" }, { "banshee", "女妖" },
            { "predator", "掠夺者快艇" }, { "bus", "公交车" }, { "rhino", "犀牛坦克" },
            { "barracks", "运兵车" }, { "cuban", "古巴赫尔墨斯" }, { "chopper", "直升机" },
            { "angel", "天使摩托" }, { "coach", "长途客车" }, { "cabbie", "老式出租车" },
            { "stallion", "种马跑车" }, { "rumpo", "伦波面包车" }, { "rcbandit", "遥控赛车" },
            { "romero", "罗梅罗灵车" }, { "packer", "平板拖车" }, { "sentxs", "哨兵 XS" },
            { "admiral", "海军上将" }, { "squalo", "鲨鱼快艇" }, { "seaspar", "海上麻雀直升机" },
            { "pizzaboy", "披萨摩托" }, { "gangbur", "帮派面包车" }, { "airtrain", "空运客机" },
            { "deaddodo", "渡渡鸟飞机" }, { "speeder", "快艇" }, { "reefer", "冷藏游艇" },
            { "tropic", "热带游艇" }, { "flatbed", "平板货车" }, { "yankee", "洋基卡车" },
            { "caddy", "高尔夫球车" }, { "zebra", "斑马出租车" }, { "topfun", "顶级娱乐厢车" },
            { "skimmer", "水上飞机" }, { "pcj600", "PCJ600 摩托" }, { "faggio", "小踏板摩托" },
            { "freeway", "高速公路摩托" }, { "rcbaron", "遥控男爵飞机" }, { "rcraider", "遥控袭击者直升机" },
            { "glendale", "格伦代尔" }, { "oceanic", "海洋" }, { "sanchez", "桑切斯越野摩托" },
            { "sparrow", "麻雀直升机" }, { "patriot", "爱国者" }, { "lovefist", "爱之拳加长车" },
            { "coastg", "海岸警卫队快艇" }, { "dinghy", "橡皮艇" }, { "hermes", "赫尔墨斯" },
            { "sabre", "军刀" }, { "sabretur", "军刀涡轮" }, { "pheonix", "凤凰" },
            { "walton", "沃尔顿皮卡" }, { "regina", "里贾纳" }, { "comet", "彗星" },
            { "deluxo", "德罗索" }, { "burrito", "墨西哥卷面包车" }, { "spand", "斯潘德快递车" },
            { "marquis", "侯爵游艇" }, { "baggage", "行李搬运车" }, { "kaufman", "考夫曼出租车" },
            { "maverick", "小牛直升机" }, { "vcnmav", "VCN 新闻直升机" }, { "rancher", "牧场车" },
            { "fbiranch", "联邦调查局牧场车" }, { "virgo", "处女座" }, { "greenwoo", "格林伍德" },
            { "jetmax", "古巴喷气快艇" }, { "hotring", "热环赛车" }, { "sandking", "沙滩之王" },
            { "blistac", "布利斯塔紧凑型" }, { "polmav", "警用小牛直升机" }, { "boxville", "箱型车" },
            { "benson", "本森卡车" }, { "mesa", "梅萨越野车" }, { "rcgoblin", "遥控哥布林直升机" },
            { "hotrina", "热环赛车 A" }, { "hotrinb", "热环赛车 B" }, { "bloodra", "血环赛车 A" },
            { "bloodrb", "血环赛车 B" }, { "vicechee", "警用猎豹" },
        };

        /// <summary>按车型 id 取中文标签（刷车日志用；未知车型回退成「模型 id」）。</summary>
        public static string VehicleLabel(int id)
        {
            foreach (VehDef v in _vehCache) if (v.Id == id) return v.DisplayName + "（" + v.Model + "）";
            return "模型 " + id;
        }

        internal static List<VehDef> _vehCache = new List<VehDef>();

        public static List<VehDef> LoadVehicles(string gameDir)
        {
            List<VehDef> list = new List<VehDef>();
            HashSet<int> seen = new HashSet<int>();
            string dataDir = Path.Combine(gameDir, "data");
            if (!Directory.Exists(dataDir)) return list;
            string[] types = { "car", "boat", "bike", "bmx", "trailer", "plane", "heli", "train" };
            List<string> files = new List<string>(Directory.GetFiles(dataDir, "*.ide", SearchOption.AllDirectories));
            foreach (string f in files)
            {
                string[] lines;
                try { lines = File.ReadAllLines(f, Encoding.Default); } catch { continue; }
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length < 8 || line[0] == '#' || line[0] == ';') continue;
                    string[] p = line.Split(',');
                    if (p.Length < 6) continue;
                    int id;
                    if (!int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) continue;
                    string kind = p[3].Trim().ToLowerInvariant();
                    if (Array.IndexOf(types, kind) < 0) continue;
                    // Vice City vehicle ids live in 130..239 (data\default.ide header),
                    // unlike San Andreas where they start at 400.
                    if (id < 100 || id > 400 || seen.Contains(id)) continue;
                    string model = p[1].Trim();
                    string game = p[5].Trim();
                    // deaddodo 是任务用的飞机残骸，00A5 创建会返回失败并把游戏带崩（实测 2026-11-26）
                    if (model.Equals("deaddodo", StringComparison.OrdinalIgnoreCase)) continue;
                    string name = string.IsNullOrEmpty(game) ? model : game;
                    if (name.Length > 1) name = char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant();
                    seen.Add(id);
                    list.Add(new VehDef(id, name, model, kind));
                }
            }
            list.Sort(delegate(VehDef a, VehDef b) { return a.Id.CompareTo(b.Id); });
            _vehCache = list;
            return list;
        }
    }
}
