// Features.cs - the extended feature set: every toggle the trainer offers is
// applied from one 20 ms tick, exactly like a per-frame hook would, but from
// outside the game process.
using System;
using System.Collections.Generic;
using System.Threading;

namespace VCMod
{
    internal static partial class Feat
    {
        // ---- player ---------------------------------------------------------
        public static volatile bool God, ArmourLock, NeverWanted, FastReload;
        public static volatile bool P_Bullet, P_Fire, P_Expl, P_Coll, P_Melee;
        public static volatile bool Invisible, FreezePos, FlyMode, SuperRun, WaterWalk, InfiniteSprint;
        public static volatile bool DebugMode;
        public static volatile int MaxHealth = 100, MaxArmour = 100;
        public static volatile bool MoneyLock; public static volatile int MoneyValue;
        public static volatile bool WantedLock; public static volatile int WantedValue;
        public static volatile float FovValue = 70f; public static volatile bool FovOn;

        // ---- combat ---------------------------------------------------------
        public static volatile bool RapidFire, NoReload, InfiniteAmmo;
        public static volatile bool AimLock, BulletTime;
        public static volatile float BulletTimeScale = 0.25f;
        public static volatile float DamageMult = 1f;
        private static float[] _baseDamage;

        // ---- vehicle --------------------------------------------------------
        public static volatile bool CarGod, CarAutoRepair, CarHeavy, CarKillPeds, CarRainbow;
        public static volatile bool CarInvisible, CarBulletproofTyres, CarNeverFallOffBike, AutoFlip, AutoLockDoors;
        public static volatile bool CarProofs;

        // ---- world ----------------------------------------------------------
        public static volatile bool Genocide, HideRadar, DisableTimers, ClockSpeedOn, FreezeTime;
        public static volatile float ClockSpeed = 1f;

        // ---- bookkeeping ----------------------------------------------------
        private static float _frx, _fry, _frz;
        private static int _colorTick;
        private static uint _lastCar;
        private static bool _carWasLocked;
        private static long _tickCount;

        public static void ClearStates()
        {
            God = ArmourLock = NeverWanted = P_Bullet = P_Fire = P_Expl = P_Coll = P_Melee = false;
            Invisible = FreezePos = FlyMode = SuperRun = WaterWalk = InfiniteSprint = false;
            MoneyLock = WantedLock = RapidFire = NoReload = InfiniteAmmo = AimLock = BulletTime = false;
            CarGod = CarAutoRepair = CarHeavy = CarKillPeds = CarRainbow = false;
            CarInvisible = CarBulletproofTyres = CarNeverFallOffBike = AutoFlip = AutoLockDoors = CarProofs = false;
            Genocide = HideRadar = DisableTimers = ClockSpeedOn = false;
            FovOn = false;
            AirBrake = Nos = SuperJump = RunSpeedOn = false;
            ExplosiveBullets = BurningBullets = OneHitVehicle = false;
            GunTeleport = GunDelete = GunCar = false;
            PierceBullets = AimAlways = false;
            NoPeds = NoCars = false;
            FreezeTime = FreezeTimer = CarMouseLook = false;
            DamageMult = 1f;
        }

        public static void Tick()
        {
            if (!G.Ready) return;
            Scm.PollVm();
            _tickCount++;
            // FOV 是全局相机参数，不依赖玩家实体：放在 me==0 提前返回之前，
            // 否则玩家死亡/重生/暂停期间 tick 直接返回，FOV 写入不会生效（实测 05:33 那次 FAIL）。
            if (FovOn) G.SetFov(FovValue);
            uint me = G.PlayerPed();
            if (me == 0) return;
            uint veh = G.PlayerVehicle();

            // ---------------- player ----------------
            if (God)
            {
                if (G.GetHealth() < MaxHealth - 0.5f) G.SetHealth(MaxHealth);
                if (G.GetArmour() < MaxArmour - 0.5f) G.SetArmour(MaxArmour);
            }
            else if (ArmourLock)
            {
                if (G.GetArmour() < MaxArmour - 0.5f) G.SetArmour(MaxArmour);
            }
            if (MoneyLock && G.GetMoney() != MoneyValue) G.SetMoney(MoneyValue);
            if (NeverWanted && G.GetWanted() > 0) G.ClearWanted();
            if (P_Bullet || P_Fire || P_Expl || P_Coll || P_Melee)
                G.SetProofs(me, P_Bullet, P_Fire, P_Expl, P_Coll, P_Melee);
            if (Invisible) G.SetVisible(me, false);
            if (FreezePos) G.SetPos(_frx, _fry, _frz);   // 无条件回写：按帧写回才能压住物理漂移（实测只写差值>0.01 时 z 会飘 0.3m）
            if (SuperRun) SuperRunTick(me, veh);
            if (FlyMode) FlyKeysTick(me, veh);
            if (WaterWalk && veh == 0) WaterWalkTick(me);

            // ---------------- combat ----------------
            if (RapidFire) G.RapidFire(me);
            if (NoReload) G.NoReload(me, 9999);
            else if (InfiniteAmmo) G.NoReload(me, 9999);
            if (AimLock || AimAlways) AimLockTick(me);
            if (BulletTime) BulletTimeTick(veh);

            // ---------------- vehicle ----------------
            if (veh != 0)
            {
                if (CarGod)
                {
                    G.P.WriteFloat((uint)(veh + G.VEH_HEALTH), 1000f);
                    if (_tickCount % 5 == 0) G.ClearDamage(veh);
                }
                else if (CarAutoRepair)
                {
                    if (G.P.ReadFloat((uint)(veh + G.VEH_HEALTH)) < 1000f) G.ClearDamage(veh);
                }
                if (CarProofs) G.SetProofs(veh, true, true, true, true, true);
                if (CarHeavy) G.SetMass(veh, 18000f);
                if (CarInvisible) G.SetVisible(veh, false);
                if (CarBulletproofTyres) G.SetTyresOk(veh);
                if (CarRainbow) RainbowTick(veh);
                if (AutoFlip && _tickCount % 2 == 0) AutoFlipTick(veh);
                if (CarKillPeds) TouchKillTick(me, veh);
                if (AutoLockDoors) AutoLockTick(veh);
            }
            else _lastCar = 0;

            // ---------------- world ----------------
            if (Genocide) GenocideTick(me, veh);
            if (HideRadar && G.P.ReadByte(G.RADAR_DISPLAY) != 1) G.P.WriteByte(G.RADAR_DISPLAY, 1);
            if (DisableTimers) G.DisableMissionTimers();
            if (FreezeTime) G.FreezeClock();
            if (ClockSpeedOn) G.SetClockSpeed(ClockSpeed);

            // ---------------- 无双 / FLiNG 对齐层 ----------------
            WushuangTick(me, veh);
        }

        // ---------------- helpers ----------------
        private static readonly float[] FlyKeys = new float[6];   // fwd, back, left, right, up, down
        public static void FlyInput(int i) { if (i >= 0 && i < 6) FlyKeys[i] = 1f; }
        public static void FlyRelease(int i) { if (i >= 0 && i < 6) FlyKeys[i] = 0f; }

        public static void FlyMove(uint me, float forward, float strafe, float up)
        {
            if (!G.Ready || me == 0) return;
            byte[] b = G.P.ReadBytes((uint)(me + G.ENT_POS), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            byte[] f = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(f, 0), fy = BitConverter.ToSingle(f, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }
            x += (fx * forward - fy * strafe) * FlySpeed;
            y += (fy * forward + fx * strafe) * FlySpeed;
            z += up * FlySpeed;
            G.SetPos(x, y, z);
            G.SetVelocity(me, 0f, 0f, 0f);
        }

        // 飞行模式：WASD 平移、空格上升、Shift 下降、不按键时悬停
        public static volatile float FlySpeed = 0.55f;
        private static uint _flyEnt;
        private static float _flyZ;

        private static float ReadZ(uint e) { return G.P.ReadFloat((uint)(e + G.ENT_POS + 8)); }

        /// <summary>开启飞行时记下当前高度，之后不按升降键就悬在这里。</summary>
        public static void CaptureFlyPoint()
        {
            uint me = G.PlayerPed();
            if (me == 0) return;
            uint ent = G.PlayerVehicle();
            if (ent == 0) ent = me;
            _flyEnt = ent;
            _flyZ = ReadZ(ent);
        }

        private static void FlyKeysTick(uint me, uint veh)
        {
            uint ent = veh != 0 ? veh : me;
            if (ent != _flyEnt) { _flyEnt = ent; _flyZ = ReadZ(ent); }

            float fwd = 0, str = 0, up = 0;
            if (Native.KeyDown(VK_W)) fwd += 1;
            if (Native.KeyDown(VK_S)) fwd -= 1;
            if (Native.KeyDown(VK_D)) str += 1;
            if (Native.KeyDown(VK_A)) str -= 1;
            if (Native.KeyDown(VK_SPACE)) up += 1;
            if (Native.KeyDown(VK_SHIFT)) up -= 1;
            // 小键盘兼容
            if (Native.KeyDown(Native.VK_NUMPAD8)) fwd += 1;
            if (Native.KeyDown(Native.VK_NUMPAD2)) fwd -= 1;
            if (Native.KeyDown(Native.VK_NUMPAD6)) str += 1;
            if (Native.KeyDown(Native.VK_NUMPAD4)) str -= 1;
            if (Native.KeyDown(Native.VK_NUMPAD9)) up += 1;
            if (Native.KeyDown(Native.VK_NUMPAD3)) up -= 1;

            if (up != 0) _flyZ += up * FlySpeed;

            byte[] b = G.P.ReadBytes((uint)(ent + G.ENT_POS), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4);
            if (fwd != 0 || str != 0)
            {
                byte[] f = G.P.ReadBytes((uint)(ent + G.ENT_FWD), 8);
                float fx = BitConverter.ToSingle(f, 0), fy = BitConverter.ToSingle(f, 4);
                float len = (float)Math.Sqrt(fx * fx + fy * fy);
                if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }
                x += (fx * fwd - fy * str) * FlySpeed;
                y += (fy * fwd + fx * str) * FlySpeed;
            }
            // 每 tick 把 z 钉在 _flyZ：不按键也悬停，不往下掉
            G.P.WriteVector((uint)(ent + G.ENT_POS), x, y, _flyZ);
            G.SetVelocity(ent, 0f, 0f, 0f);
        }

        private static void SuperRunTick(uint me, uint veh)
        {
            // 2026-11-26 修正：原实现 AddVelocity(0,0,0) 是空操作，等于没效果。
            // 现在直接把水平速度拉到 0.9（约 3 倍正常跑步），不叠加、不发散。
            if (veh != 0) return;
            G.RunSpeed(me, 0.9f);
        }

        private static void WaterWalkTick(uint me)
        {
            byte[] b = G.P.ReadBytes((uint)(me + G.ENT_POS), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            uint lvl = G.Alloc(4);
            G.P.WriteFloat(lvl, 0f);
            G.CallRaw(0x5C2BE0, 0,
                BitConverter.ToUInt32(BitConverter.GetBytes(x), 0),
                BitConverter.ToUInt32(BitConverter.GetBytes(y), 0),
                BitConverter.ToUInt32(BitConverter.GetBytes(z), 0), lvl);
            float wl = G.P.ReadFloat(lvl);
            G.Free(lvl);
            if (wl > 0.1f && z < wl + 0.15f && z > wl - 2.0f)
            {
                G.P.WriteFloat((uint)(me + G.ENT_POS + 8), wl + 0.15f);
                G.SetVelocity(me, 0f, 0f, 0f);
            }
        }

        private static void AimLockTick(uint me)
        {
            // AimAlways：不用按右键也锁（静默瞄准的等价实现）；否则只在按住右键时生效
            if (!AimAlways && !G.AimKey()) return;
            uint t = G.NearestPed(80f, true);
            if (t == 0) return;
            byte[] b = G.P.ReadBytes((uint)(t + G.ENT_POS), 12);
            G.AimCameraAt(me, BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8) + 0.65f);
        }

        private static void BulletTimeTick(uint veh)
        {
            bool aim = G.AimKey() && veh == 0 && !G.MenuOpen();
            float want = aim ? BulletTimeScale : 1f;
            float cur = G.GetTimeScale();
            if (Math.Abs(cur - want) > 0.02f) G.SetTimeScale(want);
        }

        private static void RainbowTick(uint veh)
        {
            if (_tickCount % 3 != 0) return;
            _colorTick++;
            int c1 = _colorTick % 95, c2 = (_colorTick / 3) % 95;
            G.SetColors(veh, c1, c2);
        }

        private static void AutoFlipTick(uint veh)
        {
            byte[] up = G.P.ReadBytes((uint)(veh + G.ENT_UP), 12);
            float uz = BitConverter.ToSingle(up, 8);
            if (uz < 0.3f) G.FlipUpright(veh);
        }

        private static void TouchKillTick(uint me, uint veh)
        {
            if (G.Speed(veh) < 0.15f) return;
            foreach (uint p in G.AllPeds())
            {
                if (p == me) continue;
                if (G.Dist(p, veh) > 5.5f) continue;
                if (G.P.ReadFloat((uint)(p + G.PED_HEALTH)) <= 0f) continue;
                // 直接写血为 0：从 20ms 周期线程调 CPed::InflictDamage 会和主线程抢实体，
                // 实体在两次读取之间被回收时会 0xC0000005 / 偏移 0（与「屠杀模式」同一类问题）
                int h = G.PedHandle(p);
                if (h <= 0 || G.PedFromHandle(h) != p) continue;
                G.P.WriteFloat((uint)(p + G.PED_HEALTH), 0f);
            }
        }

        private static void AutoLockTick(uint veh)
        {
            if (veh != _lastCar) { _lastCar = veh; _carWasLocked = false; }
            if (!_carWasLocked)
            {
                G.P.WriteInt32((uint)(veh + G.VEH_DOORLOCK), 2);
                _carWasLocked = true;
            }
        }

        /// <summary>屠杀模式：只做内存收集，然后交给 SCM 桥在主线程删除行人 / 引爆车辆（020B 实测就是
        /// 取载具虚表 +0x80 调一次，和旧 BlowUpVehicle 等价）。以前直接在 20ms 周期任务里调
        /// InflictDamage / 载具虚函数，和游戏主线程并行操作实体池，实测 2026-11-27 01:46 世界页
        /// 0xC0000005 / 偏移 0；改成脚本命令后不再跨线程碰实体。</summary>
        private static void GenocideTick(uint me, uint veh)
        {
            if (_tickCount % 3 != 0) return;
            if (!Scm.Ready || !Scm.VmActive) return;   // 暂停菜单下脚本线程不跑，等恢复后再动手
            int budget = 3;
            foreach (uint p in G.AllPeds())
            {
                if (budget <= 0) break;
                if (p == me) continue;
                if (G.Dist(p, me) > 45f) continue;
                if (G.P.ReadFloat((uint)(p + G.PED_HEALTH)) <= 0f) continue;
                int h = G.PedHandle(p);
                if (h > 0) { Scm.DeletePed(h); budget--; }
            }
            budget = 2;
            foreach (uint v in G.AllVehicles())
            {
                if (budget <= 0) break;
                if (v == veh) continue;
                if (G.Dist(v, me) > 30f) continue;
                int h = G.CarHandle(v);
                if (h > 0) { Scm.RunWait(60, 0x020B, h); budget--; }
            }
        }

        /// <summary>隐藏/恢复雷达：直接写 0xA10AB6。0581 处理函数（0x6379ED）在参数为 0 时写 1、为 1 时写 0，
        /// 即该字节 1=隐藏 0=显示（实测写 1 后小地图消失）。不再远程执行 SCM：远程 ProcessOneCommand
        /// 会和游戏脚本线程抢参数寄存器（0x7D7438 起），实测就是 0xC0000005/偏移 0 的来源。</summary>
        public static void SetRadarHidden(bool hide)
        {
            HideRadar = hide;
            if (!G.Ready) return;
            G.P.WriteByte(G.RADAR_DISPLAY, (byte)(hide ? 1 : 0));
        }

        // ---------------- one shot actions ----------------
        public static string SpawnBodyguards(int model, int count, int weapon)
        {
            uint me = G.PlayerPed();
            if (me == 0) return "找不到玩家";
            if (!G.EnsurePlayable(1200)) return "玩家死亡/重生中，稍后再试";
            if (!G.EnsureModel(model, false)) return "模型 " + model + " 无法载入";
            int meH = G.PedHandle(me);
            if (meH <= 0) return "找不到玩家句柄";   // 01DE 带 -1 句柄会让游戏解引用空指针
            // 先只建人，再统一设属性：CREATE_CHAR 与 01B2/02E2/01DE 交叉执行时，
            // 游戏刚注册的 ped 还没跑过一帧，句柄在属性命令里可能无效（F11 刷 6 个时偶发 0xC0000005）
            List<int> hs = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (G.PlayerPed() != me) break;
                byte[] b = G.P.ReadBytes((uint)(me + G.ENT_POS), 12);
                float px = BitConverter.ToSingle(b, 0), py = BitConverter.ToSingle(b, 4), pz = BitConverter.ToSingle(b, 8);
                double ang = 6.2831853 * i / Math.Max(1, count);
                float x = px + (float)Math.Cos(ang) * 3.0f;
                float y = py + (float)Math.Sin(ang) * 3.0f;
                int h = Scm.CreatePed(21, model, x, y, pz);
                // 脚本 VM 停住（读盘/切场景）时 CREATE_CHAR 必然失败；继续循环只会把
                // UI 线程再堵 N×1.1s，按一次热键要等十几秒。这里直接放弃剩余数量。
                if (h < 0)
                {
                    if (hs.Count == 0) return "刷出失败：" + (Scm.LastError.Length > 0 ? Scm.LastError : "创建人物指令未执行");
                    break;
                }
                uint p = G.PedFromHandle(h);
                if (p == 0) continue;
                if ((int)G.P.ReadInt16((uint)(p + G.ENT_MODEL)) != model)
                {
                    Scm.DeletePed(h);      // 模型对不上：删掉，避免带着错误模型跑 AI
                    continue;
                }
                hs.Add(h);
                Thread.Sleep(40);
            }
            Thread.Sleep(80);
            int made = 0;
            foreach (int h in hs)
            {
                uint p = G.PedFromHandle(h);
                if (p == 0 || G.P.ReadFloat((uint)(p + G.PED_HEALTH)) <= 0f) continue;
                if (weapon > 0) Scm.GiveWeapon(h, weapon, 9999);
                Scm.SetAccuracy(h, 90);
                Scm.SetAsLeader(h, meH);
                made++;
                Thread.Sleep(30);
            }
            return "刷出 " + made + "/" + count + " 个保镖";
        }

        public static string SpawnPedAt(int model, bool hostile, int weapon)
        {
            uint me = G.PlayerPed();
            if (me == 0) return "找不到玩家";
            if (!G.EnsurePlayable(1200)) return "玩家死亡/重生中，稍后再试";
            if (!G.EnsureModel(model, false)) return "模型 " + model + " 无法载入";
            byte[] b = G.P.ReadBytes((uint)(me + G.ENT_POS), 12);
            float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
            int h = Scm.CreatePed(hostile ? 18 : 21, model, x + 6f, y, z);
            if (h < 0) return "刷出失败：" + (Scm.LastError.Length > 0 ? Scm.LastError : "创建人物指令未执行");
            uint p = G.PedFromHandle(h);
            if (p == 0) return "刷出失败（行人池已满或模型未载入）";
            if ((int)G.P.ReadInt16((uint)(p + G.ENT_MODEL)) != model)
            {
                Scm.DeletePed(h);
                return "刷出失败（模型 " + model + " 未被游戏接受）";
            }
            if (weapon > 0) Scm.GiveWeapon(h, weapon, 9999);
            if (hostile) Scm.KillCharObjective(h, G.PedHandle(me));
            return "已刷出，句柄 " + h;
        }

        public enum NearbyAction { Fire, Freeze, Unfreeze, Riot, Delete, Recruit }

        public static string Nearby(NearbyAction act)
        {
            uint me = G.PlayerPed();
            if (me == 0) return "找不到玩家";
            int meH = G.PedHandle(me);
            List<uint> list = new List<uint>();
            foreach (uint p in G.AllPeds())
            {
                if (p == me) continue;
                if (G.P.ReadFloat((uint)(p + G.PED_HEALTH)) <= 0f) continue;
                if (G.Dist(p, me) > 40f) continue;
                list.Add(p);
            }
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                int h = G.PedHandle(list[i]);
                if (h < 0) continue;
                switch (act)
                {
                    case NearbyAction.Fire: Scm.SetOnFire(h); break;
                    case NearbyAction.Freeze: Scm.FreezeChar(h, true); break;
                    case NearbyAction.Unfreeze: Scm.FreezeChar(h, false); break;
                    case NearbyAction.Riot:
                        if (list.Count > 1) Scm.KillCharObjective(h, G.PedHandle(list[(i + 1) % list.Count]));
                        break;
                    case NearbyAction.Delete:
                        {
                            // 收集和删除之间会隔几秒，着火的会烧死、池槽会被复用；旧代码直接按收集时的指针删，
                            // 删到已释放的槽就会 0xC0000005 / 偏移 0（02:26 行人页实测）。删前再验一次。
                            if (G.P.ReadFloat((uint)(list[i] + G.PED_HEALTH)) <= 0f) continue;
                            int hh = G.PedHandle(list[i]);
                            if (hh <= 0 || G.PedFromHandle(hh) != list[i]) continue;
                            Scm.DeletePed(hh);
                        }
                        break;
                    case NearbyAction.Recruit:
                        {
                            // 玩家句柄在死亡/切场景的瞬间可能是 -1，01DE 带 -1 会让游戏解引用空指针
                            // （13:07:52「解散保镖」实测 0xC0000005，整个进程停在 Unhandled Exception）。
                            if (meH <= 0) continue;
                            int hh = G.PedHandle(list[i]);
                            if (hh <= 0 || G.PedFromHandle(hh) != list[i]) continue;
                            if (G.P.ReadFloat((uint)(list[i] + G.PED_HEALTH)) <= 0f) continue;
                            Scm.SetAsLeader(hh, meH);
                        }
                        break;
                }
                n++;
                // 脚本 VM 停住（读盘/切场景/暂停）时后面每一条命令都要白等 1s 以上的超时，
                // 一次「点燃附近 15 人」会把 UI 线程堵十几秒。第一条失败就收手，并说明剩余数量。
                if (Scm.LastError.Length > 0)
                {
                    int skipped = list.Count - n;
                    return "附近 " + n + " 人已处理（" + Scm.LastError + "，剩余 " + skipped + " 人跳过）";
                }
            }
            return "附近 " + n + " 人已处理";
        }

        // ---------------- damage multiplier ----------------
        public static void ApplyDamageMultiplier(float mult)
        {
            if (!G.Ready) return;
            if (_baseDamage == null)
            {
                _baseDamage = new float[41];
                for (int t = 0; t <= 40; t++)
                {
                    uint wi = G.WeaponInfo(t);
                    _baseDamage[t] = wi == 0 ? 0f : G.P.ReadFloat((uint)(wi + G.WI_DAMAGE));
                }
            }
            for (int t = 0; t <= 40; t++)
            {
                uint wi = G.WeaponInfo(t);
                if (wi == 0 || _baseDamage[t] <= 0f) continue;
                G.P.WriteFloat((uint)(wi + G.WI_DAMAGE), _baseDamage[t] * mult);
            }
        }

        // ---------------- freeze position ----------------
        public static void CaptureFreezePoint()
        {
            uint me = G.PlayerPed();
            if (me == 0) return;
            byte[] b = G.P.ReadBytes((uint)(me + G.ENT_POS), 12);
            _frx = BitConverter.ToSingle(b, 0); _fry = BitConverter.ToSingle(b, 4); _frz = BitConverter.ToSingle(b, 8);
        }
    }
}
