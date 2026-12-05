// GameExtras.cs - the low level pieces the extended feature set needs:
// allocations inside the game, pools, entity flag edits, vtable calls,
// camera aiming, blips and pickups, and the few static code patches.
using System;
using System.Collections.Generic;
using System.Threading;

namespace VCMod
{
    internal static partial class G
    {
        // ---- extra addresses ------------------------------------------------
        public const uint PED_POOL = 0x97F2AC;
        public const uint VEHICLE_POOL = 0xA0FDE4;
        public const uint OBJECT_POOL = 0x94DBE0;
        public const int POOL_OBJECTS = 0x0, POOL_FLAGS = 0x4, POOL_SIZE = 0x8;
        public const int PED_POOL_STRIDE = 0x6D8, VEHICLE_POOL_STRIDE = 0x5DC;
        public const int PHYS_FLAGS1 = 0x52, PHYS_FLAGS2 = 0x53;
        public const int ENT_FLAGS_52 = 0x52, ENT_VISIBLE_BIT = 0x04;
        public const int ENT_STATIC_BIT = 0x04;
        public const int WI_RANGE = 0x04, WI_FIRE_RATE = 0x08, WI_DAMAGE = 0x14, WI_CLIP = 0x10;
        public const int WEAP_TIMER = 0x10, WEAP_STATE = 0x4;
        public const int BIKE_TYRES = 0x32C;
        public const uint F_WEAPON_INFO = 0x5D5710;
        public const uint F_CALC_SCREEN = 0x5778B0;
        public const uint F_GROUND_Z3D = 0x4D53A0;
        public const uint F_GROUND_Z = 0x4D5540;
        public const uint F_LOAD_SCENE = 0x40AF60;
        public const uint F_COL_STORE_LOAD = 0x62A140;
        public const uint F_LOAD_SCENE_COL = 0x40AF30;
        public const uint F_WARP_INTO_CAR = 0x4EF8B0;
        public const uint F_UPDATE_RW = 0x4DF8F0;
        public const uint MS_PER_GAME_MINUTE = 0x97F2B4;
        public const uint FRENZY_TIME_LIMIT = 0x974BE0;
        public const uint DRAW_FOV = 0x696658;
        public const uint RADAR_TRACE = 0x7D7D38;
        public const uint PICKUP_ARRAY = 0x945D30;
        public const int RADAR_COUNT = 75, RADAR_SIZE = 0x38;
        public const int BLIP_TYPE = 0x04, BLIP_HANDLE = 0x08, BLIP_POS = 0x18, BLIP_INUSE = 0x27, BLIP_SPRITE = 0x34;
        public const int PICKUP_COUNT = 336, PICKUP_SIZE = 0x34;
        public const int PICKUP_MODEL = 0x22, PICKUP_TYPE = 0x2E, PICKUP_REMOVED = 0x2F;
        public const uint ACTIVE_CAM_INDEX = 0x7E46FE, CAMS_BASE = 0x7E4810;
        public const int CAM_SIZE = 0x1CC, CAM_ALPHA = 0xAC, CAM_BETA = 0xBC;
        public const int CAM_MODE = 0x0C;
        public const uint NEW_MOUSE_STATE = 0x94D788;
        public const uint KNOCK_OFF_RIDER = 0x613920;
        public const uint INFINITE_RUN_SITE = 0x537327;   // 文件偏移 0x136F27 的 0x75 (jne) -> 0xEB (jmp)

        // ---- game-side scratch memory --------------------------------------
        private static readonly List<uint> _allocs = new List<uint>();

        public static uint Alloc(int size)
        {
            if (!Ready) return 0;
            uint a = (uint)Native.VirtualAllocEx(P.Handle, IntPtr.Zero, size,
                Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE).ToInt32();
            if (a != 0) _allocs.Add(a);
            return a;
        }

        public static void Free(uint addr)
        {
            if (!Ready || addr == 0) return;
            Native.VirtualFreeEx(P.Handle, (IntPtr)(int)addr, 0, Native.MEM_RELEASE);
            _allocs.Remove(addr);
        }

        public static void FreeAll()
        {
            if (Ready) foreach (uint a in _allocs.ToArray()) Free(a);
            _allocs.Clear();
        }

        /// <summary>Call with raw dwords (so pointers can be passed).</summary>
        public static int CallRaw(uint func, uint thisPtr, params uint[] args)
        {
            object[] o = new object[args.Length];
            for (int i = 0; i < args.Length; i++) o[i] = args[i];
            return P.Call(func, thisPtr, o);
        }

        public static void CallVirtual(uint entity, int index, params uint[] args)
        {
            if (!Ready || entity == 0) return;
            uint vt = P.ReadUInt32(entity);
            if (vt == 0) return;
            uint fn = P.ReadUInt32((uint)(vt + index * 4));
            if (fn == 0) return;
            if (args.Length == 0) P.Call(fn, entity);
            else CallRaw(fn, entity, args);
        }

        // ---- input ----------------------------------------------------------
        /// <summary>把游戏拉回前台并关掉失焦暂停菜单。UI 按钮要在游戏运行态执行 SCM/实体操作时调用，
        /// 避免暂停状态下退回远程线程执行 CREATE_CHAR / CREATE_CAR（实测会 0xC0000005 / 偏移 0）。</summary>
        public static bool ResumeGame(int ms)
        {
            if (!Ready) return false;
            // 主菜单/读档/开场过场时人物还不存在。这时发 Esc/Enter 会直接点中前台菜单
            // （实测：在主菜单点任务页的「一键完成结算」会触发「开始游戏」）。
            if (PlayerPed() == 0) return false;
            IntPtr h = P.MainWindow;
            if (h == IntPtr.Zero) return false;
            try { Native.ShowWindowAsync(h, 9); } catch { }
            if (Native.GetForegroundWindow() != h)
            {
                // 只 attach 游戏线程不够：Windows 的前台锁看的是“当前前台线程”，
                // 修改器在前台时 SetForegroundWindow 会被拒，后面 Esc 还是发给修改器。
                IntPtr fg = Native.GetForegroundWindow();
                uint pidF, pidG;
                uint tidF = Native.GetWindowThreadProcessId(fg, out pidF);
                uint tidG = Native.GetWindowThreadProcessId(h, out pidG);
                uint cur = Native.GetCurrentThreadId();
                Native.AttachThreadInput(cur, tidF, true);
                Native.AttachThreadInput(cur, tidG, true);
                Native.BringWindowToTop(h);
                Native.SetForegroundWindow(h);
                Native.SetFocus(h);
                Native.AttachThreadInput(cur, tidG, false);
                Native.AttachThreadInput(cur, tidF, false);
            }
            // SilentPatch 的 bGameInFocus 只吃 WM_SETFOCUS；程序化抢回前台时这条消息会丢，
            // 不补的话游戏仍认为没焦点，Esc 也不生效（焦点护卫已验证同一做法）。
            Native.SendMessage(h, 0x0007, IntPtr.Zero, IntPtr.Zero);
            // 暂停菜单开着时前端脚本仍在跑，脚本计数器不会停，下面按计数器判定的 ESC/Enter
            // 不会触发，菜单会一直挡着（实测：暂停菜单里点「修复鼠标视角」拿不到相机）。
            // 这里先按一次 ESC 把暂停菜单关掉。
            if (MenuOpen())
            {
                Native.keybd_event(0x1B, 0x01, 0, UIntPtr.Zero);
                Thread.Sleep(80);
                Native.keybd_event(0x1B, 0x01, 2, UIntPtr.Zero);
                Thread.Sleep(450);
            }
            int waited = 0;
            ushort last = ScriptCounter();
            int stable = 0;
            while (waited < ms)
            {
                Thread.Sleep(120); waited += 120;
                ushort c = ScriptCounter();
                if (c != last) return true;                 // VM 在跑，命令可走主线程
                if (++stable >= 2)                          // 连续 240ms 不动：多半是失焦暂停/菜单
                {
                    // 先 ESC：暂停菜单/子菜单一般直接关；不行再 Enter（暂停菜单「继续」）
                    Native.keybd_event(0x1B, 0x01, 0, UIntPtr.Zero);
                    Thread.Sleep(50);
                    Native.keybd_event(0x1B, 0x01, 2, UIntPtr.Zero);
                    Thread.Sleep(280); waited += 330;
                    if (ScriptCounter() != last) return true;
                    Native.keybd_event(0x0D, 0x1C, 0, UIntPtr.Zero);
                    Thread.Sleep(50);
                    Native.keybd_event(0x0D, 0x1C, 2, UIntPtr.Zero);
                    Thread.Sleep(250); waited += 300;
                    stable = 0;
                }
            }
            return false;
        }

        /// <summary>游戏脚本命令计数器（ProcessOneCommand 入口 inc word）：判断脚本 VM 是否在跑。</summary>
        public static ushort ScriptCounter()
        {
            if (!Ready) return 0;
            byte[] b = P.ReadBytes(SCRIPT_CMD_COUNTER, 2);
            if (b == null || b.Length < 2) return 0;
            return (ushort)(b[0] | (b[1] << 8));
        }

        /// <summary>玩家是否处于可操作状态（实体有效且生命 > 0）。死亡/重生窗口不要刷人刷车。</summary>
        public static bool PlayerUsable()
        {
            if (!Ready) return false;
            uint p = PlayerPed();
            return p != 0 && GetHealth() > 0f;
        }

        /// <summary>玩家不可用时先把游戏从暂停菜单里拉起来（Wasted 画面也需要游戏在跑才会重生），
        /// 再判断一次；仍然不可用才让调用方返回「死亡/重生中」。ped 为 0（菜单/加载）时不动键盘。</summary>
        public static bool EnsurePlayable(int ms)
        {
            if (!Ready) return false;
            if (PlayerUsable()) return true;
            if (PlayerPed() == 0) return false;
            ResumeGame(ms);
            return PlayerUsable();
        }

        public static bool Gas() { return Ready && P.ReadInt16(PAD0 + 0x20) != 0; }
        public static bool Brake() { return Ready && P.ReadInt16(PAD0 + 0x1C) != 0; }
        public static bool ExitKey() { return Ready && P.ReadInt16(PAD0 + 0x1E) != 0; }
        public static bool FireKey() { return Ready && P.ReadByte(NEW_MOUSE_STATE) != 0; }
        public static bool AimKey() { return Ready && P.ReadByte(NEW_MOUSE_STATE + 1) != 0; }
        public static bool MenuOpen() { return Ready && P.ReadByte(0x869668) != 0; }
        public static bool GameFocused() { return Native.GetForegroundWindow() == P.MainWindow; }

        // ---- pools ----------------------------------------------------------
        private struct PoolInfo { public uint Objs; public uint Flags; public int Size; public int Stride; }

        private static PoolInfo ReadPool(uint poolPtrAddr, int stride)
        {
            PoolInfo pi = new PoolInfo();
            uint pool = P.ReadUInt32(poolPtrAddr);
            if (pool == 0) return pi;
            pi.Objs = P.ReadUInt32((uint)(pool + POOL_OBJECTS));
            pi.Flags = P.ReadUInt32((uint)(pool + POOL_FLAGS));
            pi.Size = P.ReadInt32((uint)(pool + POOL_SIZE));
            pi.Stride = stride;
            return pi;
        }

        public static List<uint> AllPeds()
        {
            List<uint> list = new List<uint>();
            if (!Ready) return list;
            PoolInfo pi = ReadPool(PED_POOL, PED_POOL_STRIDE);
            if (pi.Objs == 0 || pi.Size <= 0 || pi.Size > 20000) return list;
            byte[] flags = P.ReadBytes(pi.Flags, pi.Size);
            for (int i = 0; i < pi.Size; i++)
            {
                if ((flags[i] & 0x80) != 0) continue;
                list.Add((uint)(pi.Objs + i * pi.Stride));
            }
            return list;
        }

        public static List<uint> AllVehicles()
        {
            List<uint> list = new List<uint>();
            if (!Ready) return list;
            PoolInfo pi = ReadPool(VEHICLE_POOL, VEHICLE_POOL_STRIDE);
            if (pi.Objs == 0 || pi.Size <= 0 || pi.Size > 20000) return list;
            byte[] flags = P.ReadBytes(pi.Flags, pi.Size);
            for (int i = 0; i < pi.Size; i++)
            {
                if ((flags[i] & 0x80) != 0) continue;
                list.Add((uint)(pi.Objs + i * pi.Stride));
            }
            return list;
        }

        public static int PedHandle(uint ped)
        {
            if (!Ready || ped == 0) return -1;
            PoolInfo pi = ReadPool(PED_POOL, PED_POOL_STRIDE);
            if (pi.Objs == 0) return -1;
            int idx = (int)(ped - pi.Objs) / pi.Stride;
            if (idx < 0 || idx >= pi.Size) return -1;
            byte id = P.ReadByte((uint)(pi.Flags + idx));
            return (idx << 8) | id;
        }

        public static uint PedFromHandle(int h)
        {
            if (!Ready || h < 0) return 0;
            PoolInfo pi = ReadPool(PED_POOL, PED_POOL_STRIDE);
            if (pi.Objs == 0) return 0;
            int idx = h >> 8;
            if (idx < 0 || idx >= pi.Size) return 0;
            byte id = P.ReadByte((uint)(pi.Flags + idx));
            if ((id & 0x7F) != (h & 0xFF)) return 0;      // slot reused by someone else
            return (uint)(pi.Objs + idx * pi.Stride);
        }

        public static uint CarFromHandle(int h)        {
            if (!Ready || h < 0) return 0;
            PoolInfo pi = ReadPool(VEHICLE_POOL, VEHICLE_POOL_STRIDE);
            if (pi.Objs == 0) return 0;
            int idx = h >> 8;
            if (idx < 0 || idx >= pi.Size) return 0;
            byte id = P.ReadByte((uint)(pi.Flags + idx));
            if ((id & 0x7F) != (h & 0xFF)) return 0;
            return (uint)(pi.Objs + idx * pi.Stride);
        }

        /// <summary>指针指向的载具槽是否仍在用（0x80 位为释放标记）。</summary>
        public static bool VehicleInUse(uint veh)
        {
            if (!Ready || veh == 0) return false;
            PoolInfo pi = ReadPool(VEHICLE_POOL, VEHICLE_POOL_STRIDE);
            if (pi.Objs == 0 || veh < pi.Objs) return false;
            int idx = (int)(veh - pi.Objs) / pi.Stride;
            if (idx < 0 || idx >= pi.Size) return false;
            byte id = P.ReadByte((uint)(pi.Flags + idx));
            return (id & 0x80) == 0;
        }

        public static int CarHandle(uint veh)
        {
            if (!Ready || veh == 0) return -1;
            PoolInfo pi = ReadPool(VEHICLE_POOL, VEHICLE_POOL_STRIDE);
            if (pi.Objs == 0) return -1;
            int idx = (int)(veh - pi.Objs) / pi.Stride;
            if (idx < 0 || idx >= pi.Size) return -1;
            byte id = P.ReadByte((uint)(pi.Flags + idx));
            return (idx << 8) | id;
        }

        public static float Dist(uint a, uint b)
        {
            byte[] pa = P.ReadBytes((uint)(a + ENT_POS), 12);
            byte[] pb = P.ReadBytes((uint)(b + ENT_POS), 12);
            float dx = BitConverter.ToSingle(pa, 0) - BitConverter.ToSingle(pb, 0);
            float dy = BitConverter.ToSingle(pa, 4) - BitConverter.ToSingle(pb, 4);
            float dz = BitConverter.ToSingle(pa, 8) - BitConverter.ToSingle(pb, 8);
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static uint NearestPed(float maxDist, bool hostileOnly)
        {
            uint me = PlayerPed();
            if (me == 0) return 0;
            uint best = 0; float bd = maxDist;
            foreach (uint p in AllPeds())
            {
                if (p == me) continue;
                float hp = P.ReadFloat((uint)(p + PED_HEALTH));
                if (hp <= 0f) continue;
                if (hostileOnly)
                {
                    int obj = P.ReadInt32((uint)(p + 0x164));
                    int st = P.ReadInt32((uint)(p + PED_STATE));
                    bool after = (obj == 8 || obj == 9) && P.ReadUInt32((uint)(p + 0x16C)) == me;
                    bool fighting = st == 0x10 || st == 0x11 || st == 0x16;
                    int type = P.ReadInt32((uint)(p + 0x3D4));
                    bool cop = type == 6 || (type >= 7 && type <= 15) || type == 18;
                    if (!after && !fighting && !cop) continue;
                }
                float d = Dist(p, me);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        public static uint NearestVehicle(float maxDist)
        {
            uint me = PlayerPed();
            if (me == 0) return 0;
            uint best = 0; float bd = maxDist;
            foreach (uint v in AllVehicles())
            {
                float d = Dist(v, me);
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        // ---- entity flags ---------------------------------------------------
        public static void SetVisible(uint e, bool visible)
        {
            if (!Ready || e == 0) return;
            byte f = P.ReadByte((uint)(e + ENT_FLAGS_52));
            if (visible) f = (byte)(f | ENT_VISIBLE_BIT);
            else f = (byte)(f & ~ENT_VISIBLE_BIT);
            P.WriteByte((uint)(e + ENT_FLAGS_52), f);
        }

        public static void SetProofs(uint e, bool bullet, bool fire, bool expl, bool collision, bool melee)
        {
            if (!Ready || e == 0) return;
            byte f1 = P.ReadByte((uint)(e + PHYS_FLAGS1));
            if (expl) f1 = (byte)(f1 | 0x02); else f1 = (byte)(f1 & ~0x02);
            P.WriteByte((uint)(e + PHYS_FLAGS1), f1);
            byte f2 = P.ReadByte((uint)(e + PHYS_FLAGS2));
            f2 = (byte)(bullet ? (f2 | 0x02) : (f2 & ~0x02));
            f2 = (byte)(fire ? (f2 | 0x04) : (f2 & ~0x04));
            f2 = (byte)(collision ? (f2 | 0x08) : (f2 & ~0x08));
            f2 = (byte)(melee ? (f2 | 0x10) : (f2 & ~0x10));
            P.WriteByte((uint)(e + PHYS_FLAGS2), f2);
        }

        public static void SetMass(uint e, float mass) { if (Ready && e != 0) P.WriteFloat((uint)(e + 0xB8), mass); }

        public static void SetVelocity(uint e, float x, float y, float z)
        {
            if (Ready && e != 0) P.WriteVector((uint)(e + PHYS_MOVE), x, y, z);
        }

        public static void AddVelocity(uint e, float x, float y, float z)
        {
            if (!Ready || e == 0) return;
            byte[] b = P.ReadBytes((uint)(e + PHYS_MOVE), 12);
            P.WriteVector((uint)(e + PHYS_MOVE),
                BitConverter.ToSingle(b, 0) + x,
                BitConverter.ToSingle(b, 4) + y,
                BitConverter.ToSingle(b, 8) + z);
        }

        public static float Speed(uint e)
        {
            if (!Ready || e == 0) return 0f;
            byte[] b = P.ReadBytes((uint)(e + PHYS_MOVE), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        public static void RemoveEntity(uint e) { CallVirtual(e, 1); }

        public static void BlowUpVehicle(uint v)
        {
            if (!Ready || v == 0) return;
            uint vt = P.ReadUInt32(v);
            if (vt == 0) return;
            uint fn = P.ReadUInt32((uint)(vt + 0x80));
            if (fn != 0) CallRaw(fn, v, 0);
        }

        public static void FlipUpright(uint v)
        {
            if (!Ready || v == 0) return;
            byte[] f = P.ReadBytes((uint)(v + ENT_FWD), 8);
            float fx = BitConverter.ToSingle(f, 0), fy = BitConverter.ToSingle(f, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0f; fy = 1f; } else { fx /= len; fy /= len; }
            P.WriteVector((uint)(v + ENT_RIGHT), fy, -fx, 0f);
            P.WriteVector((uint)(v + ENT_FWD), fx, fy, 0f);
            P.WriteVector((uint)(v + ENT_UP), 0f, 0f, 1f);
            P.WriteVector((uint)(v + PHYS_MOVE), 0f, 0f, 0f);
        }

        public static void InflictDamage(uint ped, float dmg)
        {
            if (!Ready || ped == 0) return;
            CallRaw(F_INFLICT_DAMAGE, ped, 0, 0, BitConverter.ToUInt32(BitConverter.GetBytes(dmg), 0), 1, 0);
        }

        // ---- weapons --------------------------------------------------------
        public static uint WeaponInfo(int type)
        {
            if (!Ready) return 0;
            return (uint)P.Call(F_WEAPON_INFO, 0, type);
        }

        /// <summary>Scales every weapon's damage (the table is global: everyone's guns).</summary>
        public static void SetWeaponDamageAll(float mult, out int changed)
        {
            changed = 0;
            if (!Ready) return;
            for (int t = 0; t <= 40; t++)
            {
                uint wi = WeaponInfo(t);
                if (wi == 0) continue;
                float baseDmg = P.ReadFloat((uint)(wi + WI_DAMAGE));
                if (baseDmg <= 0f) continue;
                P.WriteFloat((uint)(wi + WI_DAMAGE), baseDmg * mult);
                changed++;
                if (baseDmg > 5000f) break;      // already scaled once
            }
        }

        public static void RapidFire(uint ped)
        {
            if (!Ready || ped == 0) return;
            for (int i = 0; i < WEAPON_SLOTS; i++)
            {
                uint slot = (uint)(ped + PED_WEAPONS + i * WEAPON_SIZE);
                int type = P.ReadInt32(slot + WEAP_TYPE);
                if (type <= 0) continue;
                if (type == 13 || type == 34) continue;      // 遥控手雷/起爆器不碰，避免把引爆状态机写乱
                P.WriteInt32((uint)(slot + WEAP_TIMER), 0);
                P.WriteInt32((uint)(slot + WEAP_STATE), 1);
            }
        }

        /// <summary>锁定弹药：只补弹夹/备弹，不碰 m_eWeaponState（1 = FIRING，每 20ms 强写会让武器状态机循环在开火中）；
        /// 遥控手雷(13)/起爆器(34) 跳过：起爆器只要存量弹药 > 0，引擎每帧强制持握，武器切换会被锁死。</summary>
        public static void NoReload(uint ped, int ammo)
        {
            if (!Ready || ped == 0) return;
            for (int i = 0; i < WEAPON_SLOTS; i++)
            {
                uint slot = (uint)(ped + PED_WEAPONS + i * WEAPON_SIZE);
                int type = P.ReadInt32(slot + WEAP_TYPE);
                if (type <= 0) continue;
                if (type == 13 || type == 34) continue;
                P.WriteInt32((uint)(slot + WEAP_CLIP), ammo);
                P.WriteInt32((uint)(slot + WEAP_TOTAL), ammo);
            }
        }

        // ---- vehicle extras -------------------------------------------------
        public static void SetColors(uint veh, int c1, int c2)
        {
            if (!Ready || veh == 0) return;
            P.WriteByte((uint)(veh + 0x1A0), (byte)(c1 & 0xFF));
            P.WriteByte((uint)(veh + 0x1A1), (byte)(c2 & 0xFF));
        }

        public static void SetTyresOk(uint veh)
        {
            if (!Ready || veh == 0) return;
            // CDamageManager at VEH_DAMAGE: wheels at +5..+8, panels +0x14, doors +9..E
            for (int i = 5; i <= 8; i++) P.WriteByte((uint)(veh + VEH_DAMAGE + i), 0);
            P.WriteInt32((uint)(veh + BIKE_TYRES), 0);
        }

        public static void ClearDamage(uint veh)
        {
            if (!Ready || veh == 0) return;
            P.WriteByte((uint)(veh + VEH_DAMAGE + 4), 0);         // engine
            SetTyresOk(veh);
            for (int i = 9; i <= 0x0E; i++) P.WriteByte((uint)(veh + VEH_DAMAGE + i), 0);   // doors
            P.WriteInt32((uint)(veh + VEH_DAMAGE + 0x10), 0);     // lights
            P.WriteInt32((uint)(veh + VEH_DAMAGE + 0x14), 0);     // panels
            P.WriteFloat((uint)(veh + VEH_HEALTH), 1000f);
        }

        public static void VehicleJump(uint veh)
        {
            if (!Ready || veh == 0) return;
            byte[] p = P.ReadBytes((uint)(veh + ENT_POS), 12);
            P.WriteFloat((uint)(veh + ENT_POS + 8), BitConverter.ToSingle(p, 8) + 1.6f);
            AddVelocity(veh, 0f, 0f, 0.32f);
        }

        public static void Boost(uint veh, float power)
        {
            if (!Ready || veh == 0) return;
            // 已经炸毁的残骸不要再补速度：玩家死亡卡在车里时，对残骸写速度会和游戏回收并发，
            // 实测 2026-11-27 07:41:54「无双 → 立即加速」触发 0xC0000005（偏移 0）。
            if (P.ReadFloat((uint)(veh + VEH_HEALTH)) <= 0f) return;
            byte[] f = P.ReadBytes((uint)(veh + ENT_FWD), 12);
            AddVelocity(veh, BitConverter.ToSingle(f, 0) * power,
                BitConverter.ToSingle(f, 4) * power, BitConverter.ToSingle(f, 8) * power);
        }

        // ---- world ----------------------------------------------------------
        public static void SetClockSpeed(float mult)
        {
            if (!Ready) return;
            uint perMin = (uint)Math.Max(10.0, 1000.0 / Math.Max(0.05, mult));
            P.WriteUInt32(MS_PER_GAME_MINUTE, perMin);
        }

        public const uint ONSCREEN_TIMER_BASE = 0x9B6CF8;   // CUserDisplay::OnscnTimer
        public const int ONSCREEN_TIMER_DISPLAY = 0xF0;    // m_bDisplay
        public const int ONSCREEN_TIMER_FROZEN = 0xF1;     // m_bTimerFeezed

        public static void DisableMissionTimers()
        {
            if (Ready) P.WriteInt32(FRENZY_TIME_LIMIT, -1);
        }

        public static void SetFov(float deg)
        {
            if (Ready) P.WriteFloat(DRAW_FOV, deg);
        }

        public static uint ActiveCam()
        {
            byte idx = P.ReadByte(ACTIVE_CAM_INDEX);
            return (uint)(CAMS_BASE + idx * CAM_SIZE);
        }

        /// <summary>Turns the third person camera towards a world point.</summary>
        public static void AimCameraAt(uint me, float tx, float ty, float tz)
        {
            if (!Ready || me == 0) return;
            byte[] b = P.ReadBytes((uint)(me + ENT_POS), 12);
            float dx = tx - BitConverter.ToSingle(b, 0);
            float dy = ty - BitConverter.ToSingle(b, 4);
            float dz = tz - BitConverter.ToSingle(b, 8);
            float flat = (float)Math.Sqrt(dx * dx + dy * dy);
            float beta = (float)Math.Atan2(-dx, dy);          // engine's round angle
            float alpha = (float)Math.Atan2(dz, flat);
            uint cam = ActiveCam();
            P.WriteFloat((uint)(cam + CAM_BETA), beta);
            P.WriteFloat((uint)(cam + CAM_ALPHA), Math.Max(-1.0f, Math.Min(0.6f, -alpha)));
        }

        // ---- teleport -------------------------------------------------------
        public static bool GroundZ(float x, float y, float z, out float gz)
        {
            gz = z;
            if (!Ready) return false;
            uint flag = Alloc(1);
            P.WriteByte(flag, 0);
            float rz = P.CallFloat(F_GROUND_Z3D, 0,
                BitConverter.ToUInt32(BitConverter.GetBytes(x), 0),
                BitConverter.ToUInt32(BitConverter.GetBytes(y), 0),
                BitConverter.ToUInt32(BitConverter.GetBytes(z), 0), flag);
            bool found = P.ReadByte(flag) != 0;
            Free(flag);
            if (found) gz = rz;
            return found;
        }

        /// <summary>Teleport with collision loading, like the game's own script teleport.</summary>
        public static void TeleportPrecise(float x, float y, float z)
        {
            if (!Ready) return;
            uint xy = Alloc(12);
            P.WriteVector(xy, x, y, z);
            CallRaw(F_COL_STORE_LOAD, 0, xy);
            CallRaw(F_LOAD_SCENE_COL, 0, xy);
            Thread.Sleep(30);
            bool found = false;
            float gz = z;
            try { found = GroundZ(x, y, z + 1.0f, out gz); } catch { }
            if (found && Math.Abs(gz - z) < 8.0f) z = gz + 1.0f;
            SetPos(x, y, z);
            Free(xy);
        }

        // ---- blips / pickups -------------------------------------------------
        internal sealed class Blip
        {
            public int Index; public int Type; public int Sprite; public float X, Y, Z;
            public override string ToString()
            {
                return string.Format("#{0} 类型{1} 图标{2}{3}  ({4:F0},{5:F0})", Index, Type, Sprite, SpriteName(Sprite), X, Y);
            }
        }

        /// <summary>VC 雷达图标编号 → 中文名（eRadarSprite 顺序）。</summary>
        public static string SpriteName(int s)
        {
            switch (s)
            {
                case 2: return "（地图标记）";
                case 4: return "（艾弗里房产）";
                case 6: return "（科特斯）";
                case 7: return "（迪亚兹）";
                case 12: return "（船厂）";
                case 13: return "（马里布俱乐部）";
                case 14: return "（古巴人）";
                case 15: return "（电影厂）";
                case 16: return "（武器店）";
                case 17: return "（海地人）";
                case 18: return "（五金店）";
                case 19: return "（存档点/安全屋）";
                case 20: return "（脱衣舞店）";
                case 21: return "（冰淇淋厂）";
                case 22: return "（出租车公司）";
                case 23: return "（爱之拳）";
                case 24: return "（印刷厂）";
                case 25: return "（房产）";
                case 26: return "（阳光车行）";
                case 27: return "（喷漆店）";
                case 28: return "（T 恤店）";
                case 29: return "（汤米）";
                case 30: return "（电话）";
                case 31: return "（电台）";
                default: return "";
            }
        }

        public static List<Blip> GetBlips()
        {
            List<Blip> list = new List<Blip>();
            if (!Ready) return list;
            for (int i = 0; i < RADAR_COUNT; i++)
            {
                uint e = RADAR_TRACE + (uint)(i * RADAR_SIZE);
                if (P.ReadByte((uint)(e + BLIP_INUSE)) == 0) continue;
                Blip b = new Blip();
                b.Index = i;
                b.Type = P.ReadInt32((uint)(e + BLIP_TYPE));
                b.Sprite = P.ReadInt32((uint)(e + BLIP_SPRITE));
                b.X = P.ReadFloat((uint)(e + BLIP_POS));
                b.Y = P.ReadFloat((uint)(e + BLIP_POS + 4));
                b.Z = P.ReadFloat((uint)(e + BLIP_POS + 8));
                if (Math.Abs(b.X) < 1f && Math.Abs(b.Y) < 1f) continue;
                list.Add(b);
            }
            return list;
        }

        /// <summary>找一个坐标类雷达点（type=4，BLIP_COORD）：优先地图标记图标（sprite=2），否则第一个。</summary>
        public static bool GetCoordBlip(out float x, out float y, out float z)
        {
            x = y = z = 0f;
            Blip best = null;
            foreach (Blip b in GetBlips())
            {
                if (b.Type != 4) continue;
                if (b.Sprite == 2) { best = b; break; }
                if (best == null) best = b;
            }
            if (best == null) return false;
            x = best.X; y = best.Y; z = best.Z;
            return true;
        }

        internal sealed class Pickup
        {
            public int Index; public int Model; public int Type; public float X, Y, Z;
            public override string ToString()
            {
                return string.Format("#{0} 模型{1} 类型{2}  ({3:F0},{4:F0})", Index, Model, Type, X, Y);
            }
        }

        public static List<Pickup> GetPickups()
        {
            List<Pickup> list = new List<Pickup>();
            if (!Ready) return list;
            // 2026-11-26 实机核对后的真实布局：
            // +0x00 xyz / +0x22 uint16 模型 / +0x2E uint16 类型（0 = 空槽）
            foreach (PickupInfo pi in GetPickupList())
            {
                Pickup p = new Pickup();
                p.Index = pi.Index; p.Model = pi.Model; p.Type = pi.Type;
                p.X = pi.X; p.Y = pi.Y; p.Z = pi.Z;
                list.Add(p);
            }
            return list;
        }

        // ---- static code patches -------------------------------------------
        private static bool _sprintPatched, _bikePatched;
        private static byte _sprintOrig = 0x75, _bikeOrig = 0x00;

        public static void SetInfiniteSprint(bool on)
        {
            if (!Ready) return;
            if (on && !_sprintPatched)
            {
                _sprintOrig = P.ReadByte(INFINITE_RUN_SITE);
                P.WriteByte(INFINITE_RUN_SITE, 0xEB);
                _sprintPatched = true;
            }
            else if (!on && _sprintPatched)
            {
                P.WriteByte(INFINITE_RUN_SITE, _sprintOrig);
                _sprintPatched = false;
            }
        }

        public static void SetNeverFallOffBike(bool on)
        {
            if (!Ready) return;
            if (on && !_bikePatched)
            {
                _bikeOrig = P.ReadByte(KNOCK_OFF_RIDER);
                P.WriteByte(KNOCK_OFF_RIDER, 0xC3);      // ret: KnockOffRider does nothing
                _bikePatched = true;
            }
            else if (!on && _bikePatched)
            {
                P.WriteByte(KNOCK_OFF_RIDER, _bikeOrig);
                _bikePatched = false;
            }
        }

        public static void RestorePatches()
        {
            SetInfiniteSprint(false);
            SetNeverFallOffBike(false);
        }
    }
}
