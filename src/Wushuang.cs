// Wushuang.cs - 侠盗无双 0.3 / FLiNG 版修改器的功能对齐层：
// 空中刹车、NOS、空中飞车、超级跳、超级速度、拾取物聚拢（武器/包裹）、
// 载具召唤与瞬移、一键作弊开关。
// 全部走外部进程：内存读写 + 周期任务，不注入 DLL。
using System;
using System.Collections.Generic;
using System.Threading;

namespace VCMod
{
    internal static partial class G
    {
        // ---- 拾取物表（CPickups，VC 1.0 实机核对）--------------------------
        // 每个 0x34 字节：+0x00 坐标 xyz，+0x10 CObject 指针，
        // +0x22 uint16 模型，+0x2E uint16 类型。
        public const uint CPICKUPS = 0x945D30;
        public const int PICKUP_STRIDE = 0x34, PICKUP_SLOTS = 336;
        public const int PK_POS = 0x00, PK_OBJECT = 0x10, PK_MODEL = 0x22, PK_TYPE = 0x2E;
        public const int PK_REMOVED = 0x2F;      // bRemoved：+0x2E 是 uint16 时这一位会把已移除的槽读成 256
        public const int PK_TYPE_WEAPON = 15, PK_TYPE_PACKAGE = 6;
        public const int PK_MODEL_PACKAGE = 410;
        public const int PK_WEAPON_MODEL_MIN = 259, PK_WEAPON_MODEL_MAX = 294;

        internal sealed class PickupInfo
        {
            public int Index, Model, Type;
            public float X, Y, Z;
            public uint Object;
            public string KindName
            {
                get
                {
                    if (Type == 0) return "空";
                    if (Type == PK_TYPE_PACKAGE) return "包裹";
                    if (Type == PK_TYPE_WEAPON && Model >= PK_WEAPON_MODEL_MIN && Model <= PK_WEAPON_MODEL_MAX) return "武器";
                    if (Type == PK_TYPE_WEAPON) return "道具";
                    return "其它";
                }
            }
            public override string ToString()
            {
                return string.Format("#{0} {1} 模型{2} 类型{3} ({4:F0},{5:F0},{6:F0})",
                    Index, KindName, Model, Type, X, Y, Z);
            }
        }

        public static List<PickupInfo> GetPickupList()
        {
            List<PickupInfo> list = new List<PickupInfo>();
            if (!Ready) return list;
            for (int i = 0; i < PICKUP_SLOTS; i++)
            {
                uint e = (uint)(CPICKUPS + i * PICKUP_STRIDE);
                byte[] b = P.ReadBytes(e, PICKUP_STRIDE);
                PickupInfo p = new PickupInfo();
                p.Index = i;
                p.X = BitConverter.ToSingle(b, PK_POS);
                p.Y = BitConverter.ToSingle(b, PK_POS + 4);
                p.Z = BitConverter.ToSingle(b, PK_POS + 8);
                p.Object = BitConverter.ToUInt32(b, PK_OBJECT);
                p.Model = BitConverter.ToUInt16(b, PK_MODEL);
                p.Type = b[PK_TYPE];
                bool removed = b[PK_REMOVED] != 0;
                if (p.Type == 0 || removed) continue;
                if (p.Object < 0x10000 || p.Object > 0xBFFFFFFF) p.Object = 0;
                list.Add(p);
            }
            return list;
        }

        /// <summary>两点距离（纯坐标，不用读内存）。</summary>
        public static float Dist2(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = ax - bx, dy = ay - by, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>把实体真正“挪”到新坐标：CWorld::Remove 摘出扇区链表 → 改写矩阵位置 → CWorld::Add 重新登记。
        /// 只改 +0x34 里的坐标而不摘链表的话，渲染用的扇区链表还指着旧位置，物件就地“透明”了（拾取逻辑读拾取物表，所以能捡）。</summary>
        private static void MoveEntity(uint e, float x, float y, float z)
        {
            if (e == 0) return;
            P.Call(F_WORLD_REMOVE, 0, e);
            P.WriteVector((uint)(e + ENT_POS), x, y, z);
            P.WriteVector((uint)(e + PHYS_MOVE), 0f, 0f, 0f);
            P.Call(F_WORLD_ADD, 0, e);
        }

        public static int CountPickups(int kind)
        {
            int n = 0;
            foreach (PickupInfo p in GetPickupList())
            {
                if (kind == 0 && p.KindName == "武器") n++;
                else if (kind == 1 && p.KindName == "包裹") n++;
                else if (kind == 2 && (p.KindName == "武器" || p.KindName == "包裹")) n++;
            }
            return n;
        }

        /// <summary>把现有的武器/包裹拾取物搬到玩家面前，排成 10 列网格。</summary>
        public static string GatherPickups(int kind, out int moved)
        {
            moved = 0;
            if (!Ready) return "未连接";
            uint me = PlayerPed();
            if (me == 0) return "找不到玩家（读档或开新档后再用）";
            float px, py, pz;
            if (!GetPos(out px, out py, out pz)) return "读不到坐标";

            byte[] rb = P.ReadBytes((uint)(me + ENT_RIGHT), 12);
            byte[] fb = P.ReadBytes((uint)(me + ENT_FWD), 12);
            float rx = BitConverter.ToSingle(rb, 0), ry = BitConverter.ToSingle(rb, 4);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float rl = (float)Math.Sqrt(rx * rx + ry * ry);
            float fl = (float)Math.Sqrt(fx * fx + fy * fy);
            if (rl < 0.01f) { rx = 1f; ry = 0f; } else { rx /= rl; ry /= rl; }
            if (fl < 0.01f) { fx = 0f; fy = 1f; } else { fx /= fl; fy /= fl; }

            List<PickupInfo> list = GetPickupList();
            int idx = 0, verify = 0;
            float chkX = 0f, chkY = 0f, chkZ = 0f; uint chkAddr = 0; int chkIndex = -1;
            foreach (PickupInfo p in list)
            {
                bool want = (kind == 0 && p.KindName == "武器")
                         || (kind == 1 && p.KindName == "包裹")
                         || (kind == 2 && (p.KindName == "武器" || p.KindName == "包裹"));
                if (!want) continue;
                int col = idx % 10, row = idx / 10;
                float fwd = 3.0f + row * 1.5f;
                float right = (col - 4.5f) * 1.5f;
                float x = px + fx * fwd + rx * right;
                float y = py + fy * fwd + ry * right;
                float z = pz + 0.7f;
                uint e = (uint)(CPICKUPS + p.Index * PICKUP_STRIDE);
                P.WriteVector((uint)(e + PK_POS), x, y, z);
                MoveEntity(p.Object, x, y, z);
                moved++;
                idx++;
                if (chkIndex < 0) { chkIndex = p.Index; chkAddr = e; chkX = x; chkY = y; chkZ = z; }
                if (idx >= 300) break;
            }
            // 读回第一个搬过的点，确认写入生效（与目标坐标比对）
            if (chkAddr != 0)
            {
                float x = P.ReadFloat((uint)(chkAddr + PK_POS));
                float y = P.ReadFloat((uint)(chkAddr + PK_POS + 4));
                float z = P.ReadFloat((uint)(chkAddr + PK_POS + 8));
                if (Math.Abs(x - chkX) < 0.02f && Math.Abs(y - chkY) < 0.02f && Math.Abs(z - chkZ) < 0.02f) verify = 1;
            }
            string what = kind == 0 ? "武器" : (kind == 1 ? "包裹" : "武器+包裹");
            return string.Format("已把 {0} 个{1}拾取物搬到玩家前方（首个 #{2} 回读校验{3}）",
                moved, what, chkIndex, verify == 1 ? "通过" : "失败");
        }

        /// <summary>鼠标相对位移（CMouseControllerState：+0x08 float x，+0x0C float y）。</summary>
        public static bool GetMouseDelta(out float dx, out float dy)
        {
            dx = dy = 0f;
            if (!Ready) return false;
            byte[] b = P.ReadBytes(NEW_MOUSE_STATE + 8, 8);
            dx = BitConverter.ToSingle(b, 0);
            dy = BitConverter.ToSingle(b, 4);
            return true;
        }

        /// <summary>按 reVC Bones.h 的 BONE_head=5，在 m_apFrames 里找头骨帧指针。</summary>
        public static uint FindHeadFrame(uint ped)
        {
            if (!Ready || ped == 0) return 0;
            for (int i = 0; i < 18; i++)
            {
                uint p = P.ReadUInt32((uint)(ped + 0x1A8 + i * 4));
                if (p < 0x10000 || p > 0xBFFFFFFF) continue;
                for (int half = 0; half < 2; half++)
                {
                    int id = P.ReadInt32((uint)(p + 0x14 + half * 0x18));
                    if (id != 5) continue;                       // BONE_head
                    uint fr = P.ReadUInt32((uint)(p + 0x10 + half * 0x18));
                    if (fr >= 0x10000 && fr <= 0xBFFFFFFF) return fr;
                }
            }
            return 0;
        }

        /// <summary>缩放实体的矩阵三轴（right/fwd/up），先归一化再乘系数，可反复调用。</summary>
        public static void SetEntityScale(uint e, float k)
        {
            if (!Ready || e == 0) return;
            ScaleVec((uint)(e + ENT_RIGHT), k);
            ScaleVec((uint)(e + ENT_FWD), k);
            ScaleVec((uint)(e + ENT_UP), k);
        }

        private static void ScaleVec(uint addr, float k)
        {
            byte[] b = P.ReadBytes(addr, 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            float len = (float)Math.Sqrt(x * x + y * y + z * z);
            if (len < 0.001f) return;
            P.WriteVector(addr, x / len * k, y / len * k, z / len * k);
        }

        public static float AxisLen(uint e, int off)
        {
            if (!Ready) return 0f;
            byte[] b = P.ReadBytes((uint)(e + off), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        // ---- 速度 / 悬停 ----------------------------------------------------
        public static void GetVelocity(uint e, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            if (!Ready || e == 0) return;
            byte[] b = P.ReadBytes((uint)(e + PHYS_MOVE), 12);
            x = BitConverter.ToSingle(b, 0);
            y = BitConverter.ToSingle(b, 4);
            z = BitConverter.ToSingle(b, 8);
        }

        /// <summary>把水平速度拉升到目标值（不改垂直速度）。</summary>
        public static void RunSpeed(uint e, float target)
        {
            if (!Ready || e == 0) return;
            float vx, vy, vz;
            GetVelocity(e, out vx, out vy, out vz);
            float sp = (float)Math.Sqrt(vx * vx + vy * vy);
            if (sp < 0.03f || sp > target) return;
            float k = target / sp;
            P.WriteVector((uint)(e + PHYS_MOVE), vx * k, vy * k, vz);
        }

        /// <summary>沿载具朝向补速度（NOS），带总速上限。</summary>
        public static bool NosPush(uint veh, float add, float cap)
        {
            if (!Ready || veh == 0) return false;
            float vx, vy, vz;
            GetVelocity(veh, out vx, out vy, out vz);
            float sp = (float)Math.Sqrt(vx * vx + vy * vy);
            if (sp > cap) return false;
            byte[] f = P.ReadBytes((uint)(veh + ENT_FWD), 8);
            float fx = BitConverter.ToSingle(f, 0), fy = BitConverter.ToSingle(f, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) return false;
            fx /= len; fy /= len;
            P.WriteVector((uint)(veh + PHYS_MOVE), vx + fx * add, vy + fy * add, vz);
            return true;
        }

        public static void HoldEntity(uint e, float x, float y, float z)
        {
            if (!Ready || e == 0) return;
            P.WriteVector((uint)(e + ENT_POS), x, y, z);
            P.WriteVector((uint)(e + PHYS_MOVE), 0f, 0f, 0f);
        }

        /// <summary>把最近的载具（或正在开的车）拉到玩家面前。</summary>
        public static string BringVehicle()
        {
            if (!Ready) return "未连接";
            uint me = PlayerPed();
            if (me == 0) return "找不到玩家";
            if (PlayerVehicle() != 0) return "你正在车里，拉车只对步行状态生效";
            uint v = NearestVehicle(150f);
            if (v == 0) return "附近 150 米内没有车";
            float px, py, pz;
            if (!GetPos(out px, out py, out pz)) return "读不到坐标";
            byte[] f = P.ReadBytes((uint)(me + ENT_FWD), 8);
            float fx = BitConverter.ToSingle(f, 0), fy = BitConverter.ToSingle(f, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0f; fy = 1f; } else { fx /= len; fy /= len; }
            P.WriteVector((uint)(v + ENT_POS), px + fx * 4f, py + fy * 4f, pz + 0.5f);
            P.WriteVector((uint)(v + PHYS_MOVE), 0f, 0f, 0f);
            FlipUpright(v);
            return "已把载具 0x" + v.ToString("X") + " 拉到面前";
        }

        /// <summary>传送到当前载具旁边（步行时用）。</summary>
        public static string WarpToVehicle()
        {
            if (!Ready) return "未连接";
            uint me = PlayerPed();
            if (me == 0) return "找不到玩家";
            if (PlayerVehicle() != 0) return "你已经在车里";
            uint v = NearestVehicle(200f);
            if (v == 0) return "附近没有车";
            byte[] b = P.ReadBytes((uint)(v + ENT_POS), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            SetPos(x + 2.0f, y, z + 1.0f);
            return "已传送到载具旁";
        }

        // ---- 拾取物清单导出 --------------------------------------------------
        public static string ExportPickups()
        {
            if (!Ready) return "未连接";
            List<PickupInfo> list = GetPickupList();
            string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pickups.csv");
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("index,kind,model,type,x,y,z,object");
                foreach (PickupInfo p in list)
                    sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4:F2},{5:F2},{6:F2},0x{7:X}", p.Index, p.KindName, p.Model, p.Type, p.X, p.Y, p.Z, p.Object));
                System.IO.File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
                return "已导出 " + list.Count + " 条到 " + path;
            }
            catch (Exception ex) { return "导出失败：" + ex.Message; }
        }

        // ---- CStats 读写（VC 1.0 地址） ---------------------------------------
        public const uint STAT_PEOPLE_KILLED = 0x978794;   // int
        public const uint STAT_CARS_EXPLODED = 0xA0D388;   // int
        public const uint STAT_BULLETS_HIT = 0x9B6CD4;     // int

        public static int GetStat(uint addr) { return Ready ? P.ReadInt32(addr) : 0; }
        public static void SetStat(uint addr, int v) { if (Ready) P.WriteInt32(addr, v < 0 ? 0 : v); }

        /// <summary>用 SCM 0213 CREATE_PICKUP 在脚边刷拾取物（kind 0=武器，1=包裹）。</summary>
        public static string SpawnPickupRing(int kind, int count)
        {
            if (!Ready) return "未连接";
            uint me = PlayerPed();
            if (me == 0) return "找不到玩家";
            if (!EnsurePlayable(1200)) return "玩家死亡/重生中，稍后再试";
            float x, y, z;
            if (!GetPos(out x, out y, out z)) return "读不到坐标";
            // 先搬现有的：世界里的武器/包裹拾取物本来就够（35/100）。新建要走 CREATE_PICKUP，
            // 对象池吃紧时会建出空对象、渲染直接 0xC0000005 / 偏移 0（02:55 无双页实测）。
            int moved = 0;
            foreach (PickupInfo p in GetPickupList())
            {
                bool want = (kind == 0 && p.KindName == "武器") || (kind == 1 && p.KindName == "包裹");
                if (!want) continue;
                if (moved >= count) break;
                float ang = 6.2831853f * moved / Math.Max(1, count);
                // 环半径 3.2m：1.8m 会落在玩家拾取半径内，一刷出来就被捡走
                float px = x + (float)Math.Cos(ang) * 3.2f;
                float py = y + (float)Math.Sin(ang) * 3.2f;
                float pz = z + 0.35f;
                uint e = (uint)(CPICKUPS + p.Index * PICKUP_STRIDE);
                P.WriteVector((uint)(e + PK_POS), px, py, pz);
                MoveEntity(p.Object, px, py, pz);
                moved++;
            }
            // 不够才补建（正常世界走不到这里，留作兜底）
            if (moved < count)
            {
                if (!Scm.Ready) Scm.Init();
                if (!Scm.Ready) return "脚本桥不可用：" + Scm.LastError;
                int[] models = new int[count - moved];
                for (int i = 0; i < models.Length; i++) models[i] = kind == 0 ? 259 + ((moved + i) % 36) : 410;
                if (!EnsureModels(models)) return "拾取物模型未能全部载入，已取消（避免渲染崩溃）";
                for (int i = 0; i < models.Length; i++)
                {
                    int type = kind == 0 ? 15 : 6;
                    float ang = 6.2831853f * (moved + i) / Math.Max(1, count);
                    float px = x + (float)Math.Cos(ang) * 3.2f;
                    float py = y + (float)Math.Sin(ang) * 3.2f;
                    Scm.Run(0x0213, models[i], type, px, py, z + 0.3f);
                }
                moved = count;
            }
            return "已刷出 " + moved + " 个" + (kind == 0 ? "武器" : "包裹") + "拾取物（脚边一环）";
        }

        // ---- 快速召唤 --------------------------------------------------------
        private static List<Data.VehDef> _vehCache;

        public static List<Data.VehDef> Vehicles()
        {
            if (_vehCache == null) _vehCache = Data.LoadVehicles(AppDomain.CurrentDomain.BaseDirectory);
            return _vehCache;
        }

        public static int FindVehicleByName(string[] keys)
        {
            foreach (Data.VehDef v in Vehicles())
            {
                string n = v.Name.ToLowerInvariant();
                foreach (string k in keys) if (n.IndexOf(k) >= 0) return v.Id;
            }
            return 0;
        }

        public static string SpawnSpecial(string what, bool warp)
        {
            int model = 0;
            if (what == "tank") model = FindVehicleByName(new string[] { "rhino" });
            else if (what == "plane") model = FindVehicleByName(new string[] { "skimmer", "dodo", "airtrain" });
            else if (what == "heli") model = FindVehicleByName(new string[] { "maverick", "hunter", "sparrow", "seasparrow" });
            else if (what == "random")
            {
                List<Data.VehDef> all = Vehicles();
                List<int> cars = new List<int>();
                foreach (Data.VehDef v in all) if (v.Kind == "car") cars.Add(v.Id);
                if (cars.Count > 0) model = cars[new Random().Next(cars.Count)];
            }
            if (model == 0) return "没有找到对应的车型";
            // 飞机/直升机（在 ide 里被标成 car/boat）和随机车一律走 00A5：
            // 按 CAutomobile 的尺寸 new 非常规车型会踩内存，实测会把游戏带崩。
            if (what == "plane" || what == "heli" || what == "random") return G.SpawnVehicleScm(model, warp);
            return G.SpawnVehicle(model, warp);
        }
    }

    internal static partial class Feat
    {
        // ---- 无双 / FLiNG 对齐开关 -------------------------------------------
        public static volatile bool AirBrake;       // 空中刹车（按住空格悬停）
        public static volatile bool Nos;            // 按住 Shift 加速
        public static volatile bool SuperJump;      // 起跳加成
        public static volatile bool RunSpeedOn;     // 超级速度（步行为主）
        public static volatile bool ExplosiveBullets, BurningBullets, OneHitVehicle;
        public static volatile bool PierceBullets, AimAlways;
        public static volatile bool GunTeleport, GunDelete, GunCar;
        public static volatile float BodyScale = 1f;   // 体型缩放（1 = 原大）
        public static volatile float HeadScale = 1f;   // 纯大头：只缩头骨帧（1 = 原大）
        public static volatile bool NoPeds, NoCars;
        public static volatile bool HideHud;            // 隐藏 HUD（CHud::m_Wants_To_Draw_Hud）
        public static volatile bool Cruise;             // 自动巡航（定速前进）
        public static volatile float CruiseSpeed = 0.35f;
        public static volatile bool FreeCam;            // 自由相机（SCM 015F/0160 固定相机）
        public static volatile bool FreezeTimer;        // 冻结任务计时器（COnscreenTimer::m_bTimerFeezed）
        private static bool _timerFrozen;
        // 冻结时把计时器变量本身也按住：即使游戏某条路径清掉冻结位/计时器换槽，数值也不会继续走
        private static bool _holdTimerInit;
        private static uint _holdTimerVar;
        private static int _holdTimerMs;
        public static volatile float FreeCamSpeed = 0.8f;
        private static bool _freeInited;
        private static float _fcx, _fcy, _fcz, _fcyaw, _fcpitch;
        private static bool _hudHidden;
        public static volatile bool HotkeysEnabled;   // 全局热键总开关，默认关
        public static volatile bool CarMouseLook;     // 车内鼠标拖拽视角
        public static volatile float CarMouseSens = 0.0035f;
        public static volatile float NosPower = 0.10f, NosCap = 2.0f;
        public static volatile float RunSpeedValue = 0.9f;
        public static volatile float JumpPower = 0.42f;

        private static bool _hovOn, _hovVehOk;
        private static uint _hovVeh;
        private static float _hovX, _hovY, _hovZ;
        private static bool _jumpBoosted;
        private static int _lastBulletBits = -1;

        public const int VK_SHIFT = 0x10, VK_SPACE = 0x20, VK_W = 0x57, VK_A = 0x41, VK_S = 0x53, VK_D = 0x44;

        /// <summary>关自由相机：0164 jumpcut，让游戏相机接管。</summary>
        public static void EndFreeCam()
        {
            _freeInited = false;
            if (!Scm.Ready) Scm.Init();
            if (Scm.Ready) Scm.Run(0x0164);
        }

        /// <summary>测试用：把自由相机位置直接推一段偏移。</summary>
        public static void FreeCamNudge(float dx, float dy, float dz)
        {
            _fcx += dx; _fcy += dy; _fcz += dz;
        }

        // ---- 任务计时器 ----------------------------------------------------
        public static TimerInfo CurrentTimer() { return Mission.ReadTimer(); }

        /// <summary>把当前屏幕计时器加/减秒数；冻结中同步更新按住的数值。</summary>
        public static string TimerAddSeconds(int sec)
        {
            TimerInfo t = Mission.ReadTimer();
            if (!t.Active) return "当前没有任务计时器（进任务/比赛后再用）";
            int ms = t.Ms + sec * 1000;
            if (ms < 0) ms = 0;
            Mission.WriteTimerMs(t.VarOff, ms);
            if (_holdTimerInit && _holdTimerVar == t.VarOff) _holdTimerMs = ms;
            return "计时器 " + TimerInfo.FormatMs(ms) + "（" + (sec >= 0 ? "+" : "") + sec + " 秒）";
        }

        /// <summary>把当前屏幕计时器设为指定秒数。</summary>
        public static string TimerSetSeconds(int sec)
        {
            TimerInfo t = Mission.ReadTimer();
            if (!t.Active) return "当前没有任务计时器（进任务/比赛后再用）";
            int ms = Math.Max(0, sec) * 1000;
            Mission.WriteTimerMs(t.VarOff, ms);
            if (_holdTimerInit && _holdTimerVar == t.VarOff) _holdTimerMs = ms;
            return "计时器设为 " + TimerInfo.FormatMs(ms);
        }

        /// <summary>冻结期间按住计时器变量（每 20ms 写回一次）。</summary>
        private static void HoldTimerTick()
        {
            TimerInfo t = Mission.ReadTimer();
            if (!t.Active)
            {
                _holdTimerInit = false;
                _holdTimerVar = 0;
                return;
            }
            if (!_holdTimerInit || _holdTimerVar != t.VarOff)
            {
                _holdTimerVar = t.VarOff;
                _holdTimerMs = t.Ms;
                _holdTimerInit = true;
                return;
            }
            if (t.Ms != _holdTimerMs) Mission.WriteTimerMs(t.VarOff, _holdTimerMs);
        }

        private static void FreeCamTick(uint me)
        {
            if (!Scm.Ready) Scm.Init();
            if (!Scm.Ready) return;
            if (!_freeInited)
            {
                float px, py, pz;
                if (!G.GetPos(out px, out py, out pz)) return;
                _fcx = px; _fcy = py; _fcz = pz + 2.0f;
                _fcyaw = 0f; _fcpitch = -0.15f;
                _freeInited = true;
            }
            float dx, dy;
            if (G.GetMouseDelta(out dx, out dy))
            {
                _fcyaw -= dx * 0.05f;
                _fcpitch -= dy * 0.05f;
                if (_fcpitch > 1.2f) _fcpitch = 1.2f;
                if (_fcpitch < -1.2f) _fcpitch = -1.2f;
            }
            float fwd = 0, str = 0, up = 0;
            if (Native.KeyDown(VK_W)) fwd += 1;
            if (Native.KeyDown(VK_S)) fwd -= 1;
            if (Native.KeyDown(VK_D)) str += 1;
            if (Native.KeyDown(VK_A)) str -= 1;
            if (Native.KeyDown(VK_SPACE)) up += 1;
            if (Native.KeyDown(VK_SHIFT)) up -= 1;
            float sp = FreeCamSpeed;
            _fcx += (float)(Math.Sin(_fcyaw) * fwd - Math.Cos(_fcyaw) * str) * sp;
            _fcy += (float)(Math.Cos(_fcyaw) * fwd + Math.Sin(_fcyaw) * str) * sp;
            _fcz += up * sp * 0.6f;
            float tx = _fcx + (float)(Math.Sin(_fcyaw) * Math.Cos(_fcpitch));
            float ty = _fcy + (float)(Math.Cos(_fcyaw) * Math.Cos(_fcpitch));
            float tz = _fcz + (float)Math.Sin(_fcpitch);
            Scm.RunWait(12, 0x015F, _fcx, _fcy, _fcz);
            Scm.RunWait(12, 0x0160, tx, ty, tz, 2);
        }

        internal static void WushuangTick(uint me, uint veh)
        {
            // 空中刹车 / 悬停：按住空格把载具钉在原地，WASD 平移
            if (AirBrake && veh != 0 && Native.KeyDown(VK_SPACE))
            {
                if (!_hovOn || !_hovVehOk || _hovVeh != veh)
                {
                    byte[] b = G.P.ReadBytes((uint)(veh + G.ENT_POS), 12);
                    _hovX = BitConverter.ToSingle(b, 0);
                    _hovY = BitConverter.ToSingle(b, 4);
                    _hovZ = BitConverter.ToSingle(b, 8);
                    _hovOn = true; _hovVehOk = true; _hovVeh = veh;
                }
                float fwd = 0f, str = 0f;
                if (Native.KeyDown(VK_W)) fwd += 1f;
                if (Native.KeyDown(VK_S)) fwd -= 1f;
                if (Native.KeyDown(VK_D)) str += 1f;
                if (Native.KeyDown(VK_A)) str -= 1f;
                if (fwd != 0f || str != 0f)
                {
                    byte[] f = G.P.ReadBytes((uint)(veh + G.ENT_FWD), 8);
                    float fx = BitConverter.ToSingle(f, 0), fy = BitConverter.ToSingle(f, 4);
                    float len = (float)Math.Sqrt(fx * fx + fy * fy);
                    if (len < 0.01f) { fx = 0f; fy = 1f; } else { fx /= len; fy /= len; }
                    _hovX += (fx * fwd - fy * str) * 0.35f;
                    _hovY += (fy * fwd + fx * str) * 0.35f;
                }
                G.HoldEntity(veh, _hovX, _hovY, _hovZ);
                return;      // 悬停时不再叠加下面的逻辑
            }
            _hovOn = false;

            // NOS：按住 Shift 沿车头方向补速度
            if (Nos && veh != 0 && Native.KeyDown(VK_SHIFT))
                G.NosPush(veh, NosPower, NosCap);

            // 超级跳：检测到向上速度时补一记冲量，一次起跳只加一次
            if (SuperJump && veh == 0)
            {
                float vx, vy, vz;
                G.GetVelocity(me, out vx, out vy, out vz);
                if (vz > 0.02f && !_jumpBoosted)
                {
                    G.AddVelocity(me, 0f, 0f, JumpPower);
                    _jumpBoosted = true;
                }
                else if (vz <= 0.001f) _jumpBoosted = false;
            }

            // 超级速度：步行时把水平速度拉到设定值
            if (RunSpeedOn && veh == 0) G.RunSpeed(me, RunSpeedValue);

            // 子弹特效（代码洞 hook）：只在开关变化时同步一次；三把枪靠 bit6 让 cave 记录命中
            bool guns = GunTeleport || GunDelete || GunCar;
            int bits = (ExplosiveBullets ? 1 : 0) | (BurningBullets ? 2 : 0) | (OneHitVehicle ? 4 : 0) | (guns ? 0x40 : 0);
            if (bits != _lastBulletBits)
            {
                _lastBulletBits = bits;
                Hooks.SetBulletMode(ExplosiveBullets, BurningBullets, OneHitVehicle, guns);
            }
            if (guns) HandleGunHit(me);

            // 穿墙弹：开火时才把 LOS 的 buildings 关掉，平时不动
            if (PierceBullets)
            {
                Hooks.SetPierceMode(true);
                Hooks.PierceFiring(G.FireKey());
            }
            else Hooks.SetPierceMode(false);

            // 无行人 / 无交通
            if (NoPeds) G.SetPedDensity(0f);
            if (NoCars) G.SetCarDensity(0f);

            // 隐藏 HUD：写 CHud::m_Wants_To_Draw_Hud（0xA10B45），关掉时写回 1
            if (HideHud)
            {
                if (G.P.ReadByte(G.HUD_WANTS_DRAW) != 0) G.P.WriteByte(G.HUD_WANTS_DRAW, 0);
                _hudHidden = true;
            }
            else if (_hudHidden)
            {
                G.P.WriteByte(G.HUD_WANTS_DRAW, 1);
                _hudHidden = false;
            }

            // 冻结任务计时器：双层冻结
            // 1) 写 CUserDisplay::OnscnTimer + 0xF1（m_bTimerFeezed），引擎自己的倒计时逻辑停走；
            // 2) 把当前计时器变量（ScriptSpace + 槽内偏移）的值按住并每 20ms 写回，
            //    防止脚本/任务切换把冻结位清掉、或计时器换了槽位后继续倒计。
            if (FreezeTimer)
            {
                if (G.P.ReadByte(G.ONSCREEN_TIMER_BASE + (uint)G.ONSCREEN_TIMER_FROZEN) == 0)
                    G.P.WriteByte(G.ONSCREEN_TIMER_BASE + (uint)G.ONSCREEN_TIMER_FROZEN, 1);
                HoldTimerTick();
                _timerFrozen = true;
            }
            else if (_timerFrozen)
            {
                G.P.WriteByte(G.ONSCREEN_TIMER_BASE + (uint)G.ONSCREEN_TIMER_FROZEN, 0);
                _holdTimerInit = false;
                _holdTimerVar = 0;
                _timerFrozen = false;
            }

            // 自由相机：用 SCM 015F/0160 把相机钉到自己的坐标上，WASD 平移、鼠标转视角
            if (FreeCam) FreeCamTick(me);

            // 自动巡航：有车时每 tick 把速度拉到「车头方向 * CruiseSpeed」
            if (Cruise && veh != 0)
            {
                byte[] cf = G.P.ReadBytes((uint)(veh + G.ENT_FWD), 8);
                float cfx = BitConverter.ToSingle(cf, 0), cfy = BitConverter.ToSingle(cf, 4);
                float cl = (float)Math.Sqrt(cfx * cfx + cfy * cfy);
                if (cl < 0.01f) { cfx = 0; cfy = 1; } else { cfx /= cl; cfy /= cl; }
                G.SetVelocity(veh, cfx * CruiseSpeed, cfy * CruiseSpeed, 0f);
            }

            // 体型缩放：钩 player ped 的每帧渲染入口，缩放 clump 根帧 modelling（实体矩阵不动，不影响碰撞/相机）
            if (Math.Abs(BodyScale - 1f) > 0.01f || Math.Abs(HeadScale - 1f) > 0.01f)
            {
                bool body = Math.Abs(BodyScale - 1f) > 0.01f;
                bool head = Math.Abs(HeadScale - 1f) > 0.01f;
                Hooks.EnsureBodyScale(body ? BodyScale : 1f);
                uint hf = head ? G.FindHeadFrame(me) : 0;
                Hooks.SetHeadScale(head ? HeadScale : 1f, hf);
            }
            else Hooks.DisableBodyScale();

            // 车内鼠标拖拽视角：把鼠标位移加到相机 Beta/Alpha 上
            if (CarMouseLook && veh != 0)
            {
                float dx, dy;
                G.GetMouseDelta(out dx, out dy);
                if (Math.Abs(dx) > 0.001f || Math.Abs(dy) > 0.001f)
                {
                    uint cam = G.ActiveCam();
                    float beta = G.P.ReadFloat((uint)(cam + G.CAM_BETA)) + dx * CarMouseSens;
                    float alpha = G.P.ReadFloat((uint)(cam + G.CAM_ALPHA)) - dy * CarMouseSens;
                    if (alpha < -1.0f) alpha = -1.0f;
                    if (alpha > 0.6f) alpha = 0.6f;
                    G.P.WriteFloat((uint)(cam + G.CAM_BETA), beta);
                    G.P.WriteFloat((uint)(cam + G.CAM_ALPHA), alpha);
                }
            }
        }

        /// <summary>传送枪 / 删除枪 / 车辆枪：读 cave 记录的命中点与实体，在主程序里执行。</summary>
        private static int _lastHitSeq;
        private static void HandleGunHit(uint me)
        {
            int seq = Hooks.BulletHitSeq();
            if (seq == _lastHitSeq) return;
            _lastHitSeq = seq;
            uint ent = Hooks.BulletHitEntity();
            float x, y, z;
            Hooks.BulletHitPoint(out x, out y, out z);
            if (x == 0f && y == 0f && z == 0f) return;

            if (GunTeleport) G.TeleportPrecise(x, y, z + 0.6f);

            if (ent != 0 && ent != me)
            {
                int model = G.P.ReadInt16(ent + 0x5C);
                if (GunDelete)
                {
                    if (model >= 130 && model <= 239) G.P.WriteFloat(ent + 0x204, 0f);      // 载具：血清零 → 爆炸
                    else if (model >= 0 && model <= 125) G.P.WriteFloat(ent + G.PED_HEALTH, 0f); // 人：击杀
                }
                if (GunCar && model >= 130 && model <= 239) PullVehicleToPlayer(ent, me);
            }
        }

        /// <summary>车辆枪：把命中的载具拉到玩家前方 5 米。</summary>
        private static void PullVehicleToPlayer(uint veh, uint me)
        {
            float px, py, pz;
            G.GetPos(out px, out py, out pz);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0f; fy = 1f; } else { fx /= len; fy /= len; }
            G.P.WriteVector((uint)(veh + G.ENT_POS), px + fx * 5f, py + fy * 5f, pz + 0.5f);
        }

        public static string GatherPickups(int kind)
        {
            int moved;
            return G.GatherPickups(kind, out moved);
        }

        public static string SpawnPickupRing(int kind, int count)
        {
            return G.SpawnPickupRing(kind, count);
        }

        /// <summary>重新连接/断开时调用：丢弃旧进程的 hook 状态。</summary>
        public static void ResetHookState()
        {
            _lastBulletBits = -1;
            Hooks.Reset();
        }
    }
}
