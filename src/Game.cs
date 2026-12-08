// Game.cs - GTA Vice City 1.0 (gta-vc.exe) addresses and operations.
// Address table taken from the open-source trainers GTAVC-Classic-ModernTrainer
// (game.h) and VCTRNR; every offset there was located in the 1.0 disassembly.
using System;
using System.Collections.Generic;
using System.Threading;

namespace VCMod
{
    internal static partial class G
    {
        // ---- data ------------------------------------------------------------
        public const uint PLAYER_PED_PTR = 0x94AD28;   // Players[0] ped pointer
        public const uint MONEY = 0x94ADC8;
        public const uint MAX_HEALTH = 0x94AE6B;       // unsigned char
        public const uint MAX_ARMOUR = 0x94AE6C;
        public const uint NEVER_TIRED = 0x94AE68;
        public const uint FAST_RELOAD = 0x94AE69;
        public const uint MAX_WANTED_LEVEL = 0x6910D8;
        public const uint MAX_CHAOS_LEVEL = 0x6910DC;
        public const uint CLOCK_HOURS = 0xA10B6B;      // unsigned char
        public const uint CLOCK_MINUTES = 0xA10B92;
        public const uint CLOCK_LAST_TICK = 0xA0FDEC;
        public const uint TIME_MS = 0x974B2C;
        public const uint FORCED_WEATHER = 0xA10A42;   // short, -1 = not forced
        public const uint TIME_SCALE = 0x97F264;       // float
        public const uint PED_DENSITY = 0x694DC0;      // float
        public const uint CAR_DENSITY = 0x686FC8;      // float
        public const uint PHYS_GRAVITY = 0x68F5F0;     // float
        public const uint PED_GRAVITY = 0x6928A8;      // float
        public const uint PAD0 = 0x7DBCB0;             // CPad::Pads[0]
        public const uint MODEL_INFO = 0x92D4C8;       // CModelInfo::ms_modelInfoPtrs
        public const uint STREAM_INFO = 0x94DDD8;      // ms_aInfoForModel, stride 20
        public const uint GAME_WINDOW = 0x7897A4;      // HWND

        // ---- functions -------------------------------------------------------
        public const uint F_FIND_PLAYER_PED = 0x4BC120;
        public const uint F_FIND_PLAYER_VEHICLE = 0x4BC1E0;
        public const uint F_SET_WANTED = 0x4D1F80;      // CWanted::SetWantedLevel(this, level)
        public const uint F_RESET_PURSUIT = 0x4D1D20;   // CWanted::ResetPolicePursuit(this)
        public const uint F_GIVE_WEAPON = 0x4FFA30;     // CPed::GiveWeapon(this, type, ammo, unused)
        public const uint F_CHEAT_CHAR = 0x4ABD20;      // CPad::AddToPCCheatString(this, char)
        public const uint F_SET_CLOCK = 0x487160;       // CClock::SetGameClock(h, m)
        public const uint F_FORCE_WEATHER = 0x57D550;   // CWeather::ForceWeatherNow(type)
        public const uint F_REQUEST_MODEL = 0x40E310;
        public const uint F_LOAD_ALL = 0x40B5F0;
        public const uint F_MODEL_DELETABLE = 0x40AEA0;
        public const uint F_MODEL_TXD_DELETABLE = 0x40ADF0;
        public const uint F_VEHICLE_NEW = 0x5BAB20;
        public const uint F_AUTO_CTOR = 0x59E620;
        public const uint F_BIKE_CTOR = 0x615740;
        public const uint F_BOAT_CTOR = 0x5A6470;
        public const uint F_WORLD_ADD = 0x4DB3F0;
        public const uint F_WORLD_REMOVE = 0x4DB310;  // CWorld::Remove(CEntity*)：把实体从扇区链表里摘下来
        public const uint F_AUTO_FIX = 0x588530;
        public const uint F_BIKE_FIX = 0x609F00;
        public const uint F_INFLICT_DAMAGE = 0x525B20;

        // ---- ped / entity offsets -------------------------------------------
        public const int ENT_RIGHT = 0x04, ENT_FWD = 0x14, ENT_UP = 0x24, ENT_POS = 0x34;
        public const int ENT_STATUS = 0x50, ENT_MODEL = 0x5C;
        public const int PED_HEALTH = 0x354, PED_ARMOUR = 0x358;
        public const int PED_WANTED = 0x5F4, WANTED_LEVEL = 0x20;
        public const int PED_WEAPONS = 0x408, WEAPON_SIZE = 0x18, WEAPON_SLOTS = 10;
        public const int WEAP_TYPE = 0x0, WEAP_CLIP = 0x8, WEAP_TOTAL = 0xC;
        public const int PED_SELECTED = 0x504;   // byte: 当前武器槽（GiveWeapon 里与 slot 比对）
        public const int PED_WEAPON_MODEL = 0x530; // 手上的武器模型号（GiveWeapon 载入后写入）

        // ---- CWeaponInfo 表（data\weapon.dat 载入，静态区 0x782A14，步长 0x64）----
        public const uint WEAPON_INFO = 0x782A14;
        public const int WINFO_SIZE = 0x64;
        public const int WINFO_CLIP = 0x10;      // 弹夹容量
        public const int WINFO_MODEL = 0x54;     // 主模型号
        public const int WINFO_MODEL2 = 0x58;    // 第二模型号（-1 表示无）
        public const int WINFO_SLOT = 0x60;      // 武器槽（与 ped+0x408+i*0x18 的 i 对应）
        public const int PED_STATE = 0x244, PED_DIE = 54, PED_DEAD = 55;
        public const int PED_OBJECTIVE = 0x164;   // eObjective：0x12 = 上车当司机
        public const int PED_MY_VEHICLE = 0x3A8, PED_IN_VEHICLE = 0x3AC;
        public const int PHYS_MOVE = 0x70;   // CPhysical::m_vecMoveSpeed
        public const int VEH_HEALTH = 0x204, VEH_DOORLOCK = 0x230, VEH_TYPE = 0x29C, VEH_DAMAGE = 0x2A0;
        public const int AUTO_FIRE_TIMER = 0x560, BIKE_FIRE_TIMER = 0x494;
        public const int MI_VEHTYPE = 0x3C;   // 0 car, 1 boat, 5 bike

        // ---- helpers ---------------------------------------------------------
        public static GameProcess P;

        public static bool Ready { get { return P != null && P.Attached; } }

        public static uint PlayerPed()
        {
            if (!Ready) return 0;
            uint ped = P.ReadUInt32(PLAYER_PED_PTR);
            // never fall back to a remote FindPlayerPed call: it dereferences the
            // player pointer and crashes the game while a cutscene / menu is up
            return (ped >= 0x10000 && ped <= 0xBFFFFFFF) ? ped : 0;
        }

        public static uint PlayerVehicle()
        {
            if (!Ready) return 0;
            uint ped = PlayerPed();
            if (ped == 0) return 0;
            uint veh = P.ReadUInt32((uint)(ped + PED_MY_VEHICLE));
            return (veh >= 0x10000 && veh <= 0xBFFFFFFF) ? veh : 0;
        }

        public static uint ModelInfo(int model)
        {
            if (!Ready || model < 0 || model > 0x1964) return 0;
            return P.ReadUInt32((uint)(MODEL_INFO + model * 4));
        }

        // ---- player ----------------------------------------------------------
        public const uint HUD_WANTS_DRAW = 0xA10B45;   // CHud::m_Wants_To_Draw_Hud（VC 1.0 US）
        public const uint RADAR_DISPLAY = 0xA10AB6;    // 雷达隐藏标志：0581 参数为 0 时写 1、非 0 时写 0，即 1=隐藏 0=显示（写 1 实测雷达消失）
        public const uint SCRIPT_CMD_COUNTER = 0xA10A66; // ProcessOneCommand 入口 inc word，用来判断脚本 VM 是否在跑

        public static int GetMoney() { return Ready ? P.ReadInt32(MONEY) : 0; }
        public static void SetMoney(int v)
        {
            if (!Ready) return;
            if (v < 0) v = 0;
            if (v > 999999999) v = 999999999;
            P.WriteInt32(MONEY, v);
        }
        public static void AddMoney(int d) { SetMoney(GetMoney() + d); }

        public static float GetHealth()
        {
            uint ped = PlayerPed();
            return ped == 0 ? 0f : P.ReadFloat((uint)(ped + PED_HEALTH));
        }
        public static void SetHealth(float v)
        {
            uint ped = PlayerPed();
            if (ped != 0) P.WriteFloat((uint)(ped + PED_HEALTH), v);
        }
        public static float GetArmour()
        {
            uint ped = PlayerPed();
            return ped == 0 ? 0f : P.ReadFloat((uint)(ped + PED_ARMOUR));
        }
        public static void SetArmour(float v)
        {
            uint ped = PlayerPed();
            if (ped != 0) P.WriteFloat((uint)(ped + PED_ARMOUR), v);
        }
        public static void SetMaxHealth(int v)
        {
            if (!Ready) return;
            if (v < 1) v = 1; if (v > 255) v = 255;
            P.WriteByte(MAX_HEALTH, (byte)v);
        }
        public static int GetMaxHealth() { return Ready ? (int)P.ReadByte(MAX_HEALTH) : 0; }
        public static void SetMaxArmour(int v)
        {
            if (!Ready) return;
            if (v < 1) v = 1; if (v > 255) v = 255;
            P.WriteByte(MAX_ARMOUR, (byte)v);
        }
        public static int GetMaxArmour() { return Ready ? (int)P.ReadByte(MAX_ARMOUR) : 0; }

        public static int GetWanted()
        {
            uint ped = PlayerPed();
            if (ped == 0) return 0;
            uint w = P.ReadUInt32((uint)(ped + PED_WANTED));
            if (w == 0) return 0;
            return P.ReadInt32((uint)(w + WANTED_LEVEL));
        }
        public static void SetWanted(int level)
        {
            uint ped = PlayerPed();
            if (ped == 0) return;
            if (level < 0) level = 0;
            if (level > 6) level = 6;
            // lift the story limit so 5-6 stars stick
            if (level > P.ReadInt32(MAX_WANTED_LEVEL))
            {
                P.WriteInt32(MAX_WANTED_LEVEL, level);
                P.WriteInt32(MAX_CHAOS_LEVEL, 10000);
            }
            // pure memory write: calling CWanted::SetWantedLevel off the game
            // thread walks the cop lists and has crashed the game
            uint w = P.ReadUInt32((uint)(ped + PED_WANTED));
            if (w != 0) P.WriteInt32((uint)(w + WANTED_LEVEL), level);
        }
        public static void ClearWanted()
        {
            SetWanted(0);
        }

        public static bool GetNeverTired() { return Ready && P.ReadByte(NEVER_TIRED) != 0; }
        public static void SetNeverTired(bool on) { if (Ready) P.WriteByte(NEVER_TIRED, (byte)(on ? 1 : 0)); }
        public static bool GetFastReload() { return Ready && P.ReadByte(FAST_RELOAD) != 0; }
        public static void SetFastReload(bool on) { if (Ready) P.WriteByte(FAST_RELOAD, (byte)(on ? 1 : 0)); }

        public static void Suicide()
        {
            uint ped = PlayerPed();
            if (ped == 0) return;
            P.WriteFloat((uint)(ped + PED_ARMOUR), 0f);
            P.WriteFloat((uint)(ped + PED_HEALTH), 0f);
            P.Call(F_INFLICT_DAMAGE, ped, 0, 0, 1.0f, 1, 0);
        }

        // ---- weapons ---------------------------------------------------------
        // CPed::GiveWeapon（0x4FFA30）只往槽里写类型/弹夹/总量，并给模型信息 AddRef，
        // 不会替你把武器模型请求进 streaming。模型不在内存里时，HUD 右上角图标是空白，
        // 手上也没有枪模、开不了火（实测：给予后 CStreaming 状态全是 0；原生作弊码是 1）。
        // 所以给完必须自己 RequestModel + LoadAllRequestedModels。
        public static int PreloadWeaponModels()
        {
            uint ped = PlayerPed();
            if (ped == 0) return 0;
            List<int> models = new List<int>();
            for (int i = 0; i < WEAPON_SLOTS; i++)
            {
                uint w = (uint)(ped + PED_WEAPONS + i * WEAPON_SIZE);
                int type = P.ReadInt32(w + WEAP_TYPE);
                if (type <= 0) continue;
                uint info = WEAPON_INFO + (uint)type * WINFO_SIZE;
                int m1 = P.ReadInt32(info + WINFO_MODEL);
                int m2 = P.ReadInt32(info + WINFO_MODEL2);
                if (m1 >= 0) models.Add(m1);
                if (m2 >= 0) models.Add(m2);
            }
            if (models.Count == 0) return 0;
            // 武器模型由 CWeapon::Initialize 自己 AddRef，不会被 streaming 卸载，不用标可删
            EnsureModels(models.ToArray());
            return models.Count;
        }

        public static void GiveWeapon(int type, int ammo) { GiveWeapon(type, ammo, true); }

        public static void GiveWeapon(int type, int ammo, bool preload)
        {
            uint ped = PlayerPed();
            if (ped == 0) return;
            P.Call(F_GIVE_WEAPON, ped, type, ammo, 0);
            if (preload) PreloadWeaponModels();
        }

        public static int RefillAmmo(int want)
        {
            uint ped = PlayerPed();
            if (ped == 0) return 0;
            int n = 0;
            for (int i = 0; i < WEAPON_SLOTS; i++)
            {
                uint slot = (uint)(ped + PED_WEAPONS + i * WEAPON_SIZE);
                int type = P.ReadInt32(slot + WEAP_TYPE);
                if (type <= 0 || type > 40) continue;
                P.WriteInt32((uint)(slot + WEAP_CLIP), want);
                P.WriteInt32((uint)(slot + WEAP_TOTAL), want);
                n++;
            }
            return n;
        }

        public static void RemoveAllWeapons()
        {
            uint ped = PlayerPed();
            if (ped == 0) return;
            for (int i = 0; i < WEAPON_SLOTS; i++)
            {
                uint slot = (uint)(ped + PED_WEAPONS + i * WEAPON_SIZE);
                P.WriteInt32((uint)(slot + WEAP_STATE), 0);
                P.WriteInt32((uint)(slot + WEAP_TYPE), 0);
            }
            // 选中的槽也要落回 0（拳），否则 SEL 停在已清空的槽上，切枪逻辑没有有效起点
            P.WriteByte((uint)(ped + PED_SELECTED), 0);
        }

        // ---- vehicle ---------------------------------------------------------
        public static float GetVehicleHealth()
        {
            uint v = PlayerVehicle();
            return v == 0 ? -1f : P.ReadFloat((uint)(v + VEH_HEALTH));
        }

        public static void RepairVehicle()
        {
            uint v = PlayerVehicle();
            if (v == 0) return;
            P.WriteFloat((uint)(v + VEH_HEALTH), 1000f);
            int model = P.ReadInt16((uint)(v + ENT_MODEL));
            uint info = ModelInfo(model);
            int type = info == 0 ? 0 : P.ReadInt32((uint)(info + MI_VEHTYPE));
            if (type == 5) { P.WriteInt32((uint)(v + BIKE_FIRE_TIMER), 0); P.Call(F_BIKE_FIX, v); }
            else { P.WriteInt32((uint)(v + AUTO_FIRE_TIMER), 0); P.Call(F_AUTO_FIX, v); }
        }

        public static void SetDoorLock(int v)
        {
            uint veh = PlayerVehicle();
            if (veh != 0) P.WriteInt32((uint)(veh + VEH_DOORLOCK), v);
        }

        public static void BlowUpVehicle()
        {
            uint v = PlayerVehicle();
            if (v == 0) return;
            P.WriteFloat((uint)(v + VEH_HEALTH), 0f);
        }

        // ---- world -----------------------------------------------------------
        public static int GetHour() { return Ready ? (int)P.ReadByte(CLOCK_HOURS) : 0; }
        public static int GetMinute() { return Ready ? (int)P.ReadByte(CLOCK_MINUTES) : 0; }
        public static void SetClock(int h, int m)
        {
            if (!Ready) return;
            // write the two bytes directly; the game's own CClock::Update keeps
            // running from them (calling CClock::SetGameClock off-thread crashed)
            P.WriteByte(CLOCK_HOURS, (byte)(h & 0xFF));
            P.WriteByte(CLOCK_MINUTES, (byte)(m & 0xFF));
            P.WriteUInt32(CLOCK_LAST_TICK, P.ReadUInt32(TIME_MS));
        }
        public static void FreezeClock()
        {
            if (!Ready) return;
            P.WriteUInt32(CLOCK_LAST_TICK, P.ReadUInt32(TIME_MS));
        }

        public static int GetForcedWeather() { return Ready ? (int)P.ReadInt16(FORCED_WEATHER) : -1; }
        public static void ForceWeather(int id)
        {
            if (!Ready) return;
            P.WriteInt16(FORCED_WEATHER, (short)id);
            P.Call(F_FORCE_WEATHER, 0, id);
        }
        public static void ReleaseWeather()
        {
            if (Ready) P.WriteInt16(FORCED_WEATHER, -1);
        }

        public static float GetTimeScale() { return Ready ? P.ReadFloat(TIME_SCALE) : 1f; }
        public static void SetTimeScale(float v) { if (Ready) P.WriteFloat(TIME_SCALE, v); }
        public static float GetPedDensity() { return Ready ? P.ReadFloat(PED_DENSITY) : 1f; }
        public static void SetPedDensity(float v) { if (Ready) P.WriteFloat(PED_DENSITY, v); }
        public static float GetCarDensity() { return Ready ? P.ReadFloat(CAR_DENSITY) : 1f; }
        public static void SetCarDensity(float v) { if (Ready) P.WriteFloat(CAR_DENSITY, v); }
        public static float GetGravity() { return Ready ? P.ReadFloat(PHYS_GRAVITY) : 0.008f; }
        public static void SetGravity(float v) { if (Ready) P.WriteFloat(PHYS_GRAVITY, v); }

        // ---- position --------------------------------------------------------
        public static bool GetPos(out float x, out float y, out float z)
        {
            x = y = z = 0f;
            uint e = PlayerVehicle();
            if (e == 0) e = PlayerPed();
            if (e == 0) return false;
            byte[] b = P.ReadBytes((uint)(e + ENT_POS), 12);
            x = BitConverter.ToSingle(b, 0); y = BitConverter.ToSingle(b, 4); z = BitConverter.ToSingle(b, 8);
            return true;
        }

        public static void SetPos(float x, float y, float z)
        {
            uint veh = PlayerVehicle();
            uint ped = PlayerPed();
            if (veh != 0)
            {
                P.WriteVector((uint)(veh + ENT_POS), x, y, z);
                // stop the car so it doesn't keep its old speed after the jump
                P.WriteVector((uint)(veh + PHYS_MOVE), 0f, 0f, 0f);
            }
            if (ped != 0) P.WriteVector((uint)(ped + ENT_POS), x, y, z);
        }

        // ---- cheats ----------------------------------------------------------
        /// <summary>Types a cheat exactly as the keyboard would, no focus needed.</summary>
        public static void Cheat(string code)
        {
            if (!Ready) return;
            for (int i = 0; i < code.Length; i++)
            {
                P.Call(F_CHEAT_CHAR, PAD0, (int)code[i]);
                Thread.Sleep(8);
            }
        }

        // ---- vehicle spawn ---------------------------------------------------
        /// <summary>
        /// 计算刷车点：参考实体前方 ahead 米，并用 GroundZ 贴地。
        /// 玩家在楼顶/空中时旧实现写 z+2.5 会把车刷在半空，落下/爆炸时游戏容易踩空指针；
        /// 贴地后与游戏自己刷车的落点一致。
        /// </summary>
        private static void SpawnPos(uint refE, float ahead, float lift, out float x, out float y, out float z, out float fx, out float fy)
        {
            byte[] rb = P.ReadBytes((uint)(refE + ENT_POS), 12);
            float px = BitConverter.ToSingle(rb, 0), py = BitConverter.ToSingle(rb, 4), pz = BitConverter.ToSingle(rb, 8);
            rb = P.ReadBytes((uint)(refE + ENT_FWD), 8);
            fx = BitConverter.ToSingle(rb, 0); fy = BitConverter.ToSingle(rb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0f; fy = 1f; } else { fx /= len; fy /= len; }
            x = px + fx * ahead; y = py + fy * ahead;
            float gz;
            z = pz + Math.Max(lift, 1.0f);
            try { if (GroundZ(x, y, pz + 60f, out gz) && Math.Abs(gz - pz) < 80f) z = gz + lift; } catch { }
        }

        public static string SpawnVehicle(int model, bool warpIn)
        {
            if (!Ready) return "未连接游戏";
            // 主线程 SCM 桥可用时，一律让游戏自己走 00A5 CREATE_CAR：
            // 远程线程里 VehicleNew/CWorld::Add 连续刷车会留下坏实体，实测 2026-11-27 08:09
            // 连刷 10 辆后游戏 0xC0000005（模块 unknown / 偏移 0），热键页整页失效。
            if (Scm.Ready && Scm.MainThreadMode) return SpawnVehicleScm(model, warpIn);
            return SpawnVehicle(model, warpIn, false);
        }

        public static string SpawnVehicle(int model, bool warpIn, bool forceCar)
        {
            if (!Ready) return "未连接游戏";
            uint ped = PlayerPed();
            if (ped == 0) return "找不到玩家";
            uint info = ModelInfo(model);
            if (info == 0) return "模型 " + model + " 不存在";
            int type = P.ReadInt32((uint)(info + MI_VEHTYPE));

            uint si = (uint)(STREAM_INFO + model * 20);
            bool keep = (P.ReadByte(si + 1) & 1) != 0;
            P.Call(F_REQUEST_MODEL, 0, model, 1);
            P.Call(F_LOAD_ALL, 0, 0);
            if (P.ReadByte(si) != 1) return "模型未能载入（流式加载状态 " + P.ReadByte(si) + "）";
            if (!keep) { P.Call(F_MODEL_DELETABLE, 0, model); P.Call(F_MODEL_TXD_DELETABLE, 0, model); }

            // 车型编号：0=汽车 1=船 5=摩托（这三类走直接 new 构造，已验证）；
            // 其余（飞机 4 / 火车 / 本安装里读出来 256 这类非常规值）一律交给 SCM 00A5，
            // 让游戏按车型自己分派构造函数——实测按 CAutomobile 的尺寸 new 飞机会当场崩游戏。
            if (!forceCar && type != 0 && type != 1 && type != 5) return SpawnVehicleScm(model, warpIn);

            uint refE = PlayerVehicle();
            if (refE == 0) refE = ped;
            float px, py, pz, fx, fy;
            SpawnPos(refE, type == 5 ? 5.0f : 7.0f, 0.6f, out px, out py, out pz, out fx, out fy);

            uint veh;
            string res = CreateVehicleAt(model, type, px, py, pz, fx, fy, out veh);
            if (veh == 0) return res;
            if (warpIn && type != 1)
            {
                Thread.Sleep(60);
                WarpIntoCar(ped, veh);
            }
            return res;
        }

        /// <summary>按指定位置/朝向用车型自己的构造函数建车并加入世界（原来 SpawnVehicle 内的那一段）。</summary>
        private static string CreateVehicleAt(int model, int type, float px, float py, float pz, float fx, float fy, out uint veh)
        {
            veh = 0;
            int size = type == 5 ? 0x4EC : (type == 1 ? 0x4C0 : 0x5DC);
            uint mem = (uint)P.Call(F_VEHICLE_NEW, 0, size);
            if (mem == 0) return "车辆池已满";
            if (type == 5) veh = (uint)P.Call(F_BIKE_CTOR, mem, model, 1);
            else if (type == 1) veh = (uint)P.Call(F_BOAT_CTOR, mem, model, 1);
            else veh = (uint)P.Call(F_AUTO_CTOR, mem, model, 1);
            if (veh == 0 || veh > 0xBFFFFFFF)
            {
                veh = 0;
                return "创建失败（模型 " + model + "，车型 " + type + "）";
            }

            P.WriteVector((uint)(veh + ENT_RIGHT), fy, -fx, 0f);
            P.WriteVector((uint)(veh + ENT_FWD), fx, fy, 0f);
            P.WriteVector((uint)(veh + ENT_UP), 0f, 0f, 1f);
            P.WriteVector((uint)(veh + ENT_POS), px, py, pz);

            byte st = P.ReadByte((uint)(veh + ENT_STATUS));
            P.WriteByte((uint)(veh + ENT_STATUS), (byte)((st & 7) | 0x20));
            P.WriteInt32((uint)(veh + VEH_DOORLOCK), 1);
            P.Call(F_WORLD_ADD, 0, veh);
            return "已刷出 " + Data.VehicleLabel(model) + " @ 0x" + veh.ToString("X");
        }

        /// <summary>
        /// 「刷车」组作弊码：游戏自带实现把车刷在玩家正前方同一个点，连续点会层层堆叠、落地即爆炸，
        /// 玩家被炸死进入重生流程时引擎偶发 0xC0000005（实测 2026-11-27 07:10:46，THELASTRIDE）。
        /// 这里改为修改器自己按「环形空位」创建同一车型：先正前方 7m，该点 3.5m 内有车就按 45° 换位，
        /// 贴地后加入世界。车型 id 见 Data.CheatVehicleModels。
        /// </summary>
        public static string SpawnCheatVehicle(string code)
        {
            if (!Ready) return "未连接游戏";
            int model;
            if (!Data.CheatVehicleModels.TryGetValue(code, out model)) return "没有对应车型";
            // 统一走 00A5：由游戏主线程按车型构造并加入世界。
            // 远程线程 CreateVehicleAt 连刷多辆会在世界处理阶段踩空指针（0xC0000005 / 偏移 0）。
            return SpawnVehicleScm(model, false);
        }

        /// <summary>用 SCM 00A5 让游戏自己创建任意车型（直升机/飞机/火车只能走这条）。</summary>
        public static string SpawnVehicleScm(int model, bool warpIn)
        {
            if (!Ready) return "未连接游戏";
            uint ped = PlayerPed();
            if (ped == 0) return "找不到玩家";
            if (!EnsurePlayable(1200)) return "玩家死亡/重生中，稍后再试";
            if (ModelInfo(model) == 0) return "模型 " + model + " 不存在";
            if (!EnsureModel(model, false)) return "模型未能载入";
            Scm.Init();
            if (!Scm.Ready) return "脚本系统未就绪，无法创建该车型";
            float x, y, z;
            // 环形找空位（3 圈 × 12 方位，4.5m 内已有车就换位），连续刷车不会叠在同一点
            byte[] pb = P.ReadBytes((uint)(ped + ENT_POS), 12);
            float px = BitConverter.ToSingle(pb, 0), py = BitConverter.ToSingle(pb, 4), pz = BitConverter.ToSingle(pb, 8);
            x = px + 4f; y = py + 4f; z = pz + 2.5f;
            List<uint> cars = AllVehicles();
            bool found = false;
            float[] radii = { 7f, 12f, 17f };
            for (int ring = 0; ring < radii.Length && !found; ring++)
            {
                for (int k = 0; k < 12 && !found; k++)
                {
                    double ang = k * (Math.PI / 6.0);
                    float tx = px + (float)Math.Cos(ang) * radii[ring];
                    float ty = py + (float)Math.Sin(ang) * radii[ring];
                    float gz;
                    if (!GroundZ(tx, ty, pz + 60f, out gz)) continue;
                    if (Math.Abs(gz - pz) > 80f) continue;
                    bool busy = false;
                    foreach (uint v in cars)
                    {
                        float vx = P.ReadFloat((uint)(v + ENT_POS)), vy = P.ReadFloat((uint)(v + ENT_POS + 4));
                        float ddx = vx - tx, ddy = vy - ty;
                        if (ddx * ddx + ddy * ddy < 20.25f) { busy = true; break; }
                    }
                    if (busy) continue;
                    x = tx; y = ty; z = gz + 2.5f; found = true;
                }
            }
            int h = Scm.CreateCar(model, x, y, z);
            uint veh = CarFromHandle(h);
            if (veh == 0) return "创建失败（00A5 未返回有效句柄 h=" + h + " " + Scm.LastError + "）";
            if (warpIn) { Thread.Sleep(120); WarpIntoCar(ped, veh); }
            return "已刷出 " + model + " @ " + veh.ToString("X") + "（" + Math.Round(x) + "," + Math.Round(y) + "）";
        }

        /// <summary>请求并等待模型载入；未载入的模型直接 CREATE_CHAR 会让游戏在渲染时崩溃。</summary>
        public static bool EnsureModel(int model, bool markDeletable = true)
        {
            if (!Ready || model < 0) return false;
            if (ModelInfo(model) == 0) return false;
            uint si = (uint)(STREAM_INFO + model * 20);
            if (P.ReadByte(si) == 1) return true;               // 已载入
            bool keep = (P.ReadByte(si + 1) & 1) != 0;
            P.Call(F_REQUEST_MODEL, 0, model, 1);
            P.Call(F_LOAD_ALL, 0, 0);
            bool ok = P.ReadByte(si) == 1;
            if (markDeletable && !keep) { P.Call(F_MODEL_DELETABLE, 0, model); P.Call(F_MODEL_TXD_DELETABLE, 0, model); }
            return ok;
        }

        /// <summary>批量请求并一次性载入；全部就绪才返回 true（CREATE_PICKUP 用未载入模型会渲染崩溃）。</summary>
        public static bool EnsureModels(int[] models)
        {
            if (!Ready || models == null || models.Length == 0) return false;
            bool any = false;
            foreach (int m in models)
            {
                if (m < 0 || ModelInfo(m) == 0) return false;
                uint si = (uint)(STREAM_INFO + m * 20);
                if (P.ReadByte(si) == 1) continue;
                P.Call(F_REQUEST_MODEL, 0, m, 1);
                any = true;
            }
            if (any) P.Call(F_LOAD_ALL, 0, 0);
            foreach (int m in models)
                if (P.ReadByte((uint)(STREAM_INFO + m * 20)) != 1) return false;
            return true;
        }

        /// <summary>
        /// 把 ped 放进车里。CPed::WarpPedIntoCar 是 thiscall，this=ped。
        /// 关键：该函数只在 ped 的 objective 为 0x12（上车当司机）时才会调用
        /// CVehicle 的司机注册（vehicle+0x1A8 = ped）并完成入车初始化；
        /// objective 为其它值时会写完 m_pVehicle / pedState=50 后提前返回，
        /// 留下「人已经在车里、但没有驾驶权」的半成品状态——表现就是刷车后
        /// 必须下车再上车才能操控载具。所以调用前临时把 objective 置为 0x12，
        /// 调用完还原，等价于游戏自己的进车流程。
        /// </summary>
        public static bool WarpIntoCar(uint ped, uint veh)
        {
            if (!Ready || ped == 0 || veh == 0) return false;
            int obj = P.ReadInt32((uint)(ped + PED_OBJECTIVE));
            P.WriteInt32((uint)(ped + PED_OBJECTIVE), 0x12);
            P.Call(F_WARP_INTO_CAR, ped, veh);
            P.WriteInt32((uint)(ped + PED_OBJECTIVE), obj);
            return PlayerVehicle() == veh;
        }
    }
}
