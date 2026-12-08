// Test.cs - headless check of the memory layer (32-bit console)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace VCMod
{
    internal static class TestMain
    {
        private static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length >= 2 && args[0] == "ultra")
            {
                string g0 = Ultra.FindGameDir();
                string refDir0 = System.IO.Path.Combine(g0 ?? "", "工具\\_ref\\侠盗无双0.3");
                if (args[1] == "status") Console.WriteLine(Ultra.Status());
                else if (args[1] == "install") Console.WriteLine(Ultra.Install(System.IO.Path.Combine(refDir0, "player.dff"), System.IO.Path.Combine(refDir0, "models\\player.bmp")));
                else if (args[1] == "uninstall") Console.WriteLine(Ultra.Uninstall());
                else Console.WriteLine("ultra status|install|uninstall");
                return;
            }
            GameProcess[] all = GameProcess.FindAll();
            if (all.Length == 0) { Console.WriteLine("NOTFOUND gta-vc.exe"); return; }
            GameProcess p = new GameProcess();
            if (!p.Attach(all[0].Pid)) { Console.WriteLine("ATTACH-FAIL " + p.AttachError); return; }
            G.P = p;
            Console.WriteLine("ATTACHED pid=" + p.Pid + " base=0x400000 ok");

            if (args.Length > 0 && args[0] == "probe") { Probe(); return; }

            // wepinfo [from to] —— 打印静态 CWeaponInfo 表（type/slot/model/model2/clipMax）
            if (args.Length > 0 && args[0] == "wepinfo")
            {
                int f0 = args.Length > 1 ? int.Parse(args[1]) : 0;
                int t0 = args.Length > 2 ? int.Parse(args[2]) : 37;
                for (int t = f0; t <= t0; t++)
                {
                    uint inf = (uint)(G.WEAPON_INFO + t * G.WINFO_SIZE);
                    Console.WriteLine("T" + t
                        + " slot=" + p.ReadInt32((uint)(inf + G.WINFO_SLOT))
                        + " model=" + p.ReadInt32((uint)(inf + G.WINFO_MODEL))
                        + " model2=" + p.ReadInt32((uint)(inf + G.WINFO_MODEL2))
                        + " clipMax=" + p.ReadInt32((uint)(inf + G.WINFO_CLIP)));
                }
                return;
            }

            // wepdump —— 武器槽 + 每把枪对应模型与 streaming 状态
            if (args.Length > 0 && args[0] == "wepdump")
            {
                uint me = G.PlayerPed();
                if (me == 0) { Console.WriteLine("NO-PED"); return; }
                Console.WriteLine("PED=0x" + me.ToString("X")
                    + " SEL=" + (int)p.ReadByte((uint)(me + G.PED_SELECTED))
                    + " CURMODEL=" + p.ReadInt32((uint)(me + G.PED_WEAPON_MODEL))
                    + " INVEH=" + (int)p.ReadByte((uint)(me + G.PED_IN_VEHICLE))
                    + " HP=" + p.ReadFloat((uint)(me + G.PED_HEALTH)));
                for (int i = 0; i < G.WEAPON_SLOTS; i++)
                {
                    uint w = (uint)(me + G.PED_WEAPONS + i * G.WEAPON_SIZE);
                    int type = p.ReadInt32(w + G.WEAP_TYPE);
                    if (type <= 0) { Console.WriteLine("SLOT" + i + " empty"); continue; }
                    uint inf = (uint)(G.WEAPON_INFO + type * G.WINFO_SIZE);
                    int model = p.ReadInt32((uint)(inf + G.WINFO_MODEL));
                    int model2 = p.ReadInt32((uint)(inf + G.WINFO_MODEL2));
                    int st = model < 0 ? -1 : (int)p.ReadByte((uint)(G.STREAM_INFO + model * 20));
                    int st2 = model2 < 0 ? -1 : (int)p.ReadByte((uint)(G.STREAM_INFO + model2 * 20));
                    Console.WriteLine("SLOT" + i + " type=" + type
                        + " state=" + p.ReadInt32(w + 4)
                        + " clip=" + p.ReadInt32(w + G.WEAP_CLIP)
                        + " total=" + p.ReadInt32(w + G.WEAP_TOTAL)
                        + " infoSlot=" + p.ReadInt32((uint)(inf + G.WINFO_SLOT))
                        + " model=" + model + " stream=" + st
                        + " model2=" + model2 + " stream2=" + st2);
                }
                return;
            }

            // wepgive <type> [ammo] —— 走和 UI 按钮同一条 GiveWeapon
            if (args.Length >= 2 && args[0] == "wepgive")
            {
                int t = int.Parse(args[1]);
                int am = args.Length > 2 ? int.Parse(args[2]) : 9999;
                G.GiveWeapon(t, am);
                Console.WriteLine("give type=" + t + " ammo=" + am + " ped=0x" + G.PlayerPed().ToString("X"));
                return;
            }

            // wepclear —— 清空武器槽（UI 的「清空所有武器」同一实现）
            if (args.Length > 0 && args[0] == "wepclear")
            {
                G.RemoveAllWeapons();
                Console.WriteLine("cleared");
                return;
            }

            // wepsel <type> —— 走引擎 SetCurrentWeapon(eWeaponType)（0x4FF8E0）选枪
            if (args.Length >= 2 && args[0] == "wepsel")
            {
                uint me = G.PlayerPed();
                int t = int.Parse(args[1]);
                p.Call(0x4FF8E0, me, t);
                Thread.Sleep(300);
                Console.WriteLine("select type=" + t + " SEL=" + (int)p.ReadByte((uint)(me + G.PED_SELECTED))
                    + " CURMODEL=" + p.ReadInt32((uint)(me + G.PED_WEAPON_MODEL)));
                return;
            }

            // swtest [n] —— 真机切换测试：恢复游戏 → 发 n 次滚轮 → 每次读 SEL
            if (args.Length > 0 && args[0] == "swtest")
            {
                int n = args.Length > 1 ? int.Parse(args[1]) : 3;
                bool ok = G.ResumeGame(4000);
                Console.WriteLine("resume=" + ok + " focused=" + G.GameFocused());
                uint me = G.PlayerPed();
                IntPtr h = G.P.MainWindow;
                for (int i = 0; i < n; i++)
                {
                    Console.WriteLine("  before SEL=" + (int)p.ReadByte((uint)(me + G.PED_SELECTED))
                        + " CURMODEL=" + p.ReadInt32((uint)(me + G.PED_WEAPON_MODEL)));
                    mouse_event(0x0800, 0, 0, 0xFFFFFF88, IntPtr.Zero);   // wheel down (-120)
                    Thread.Sleep(500);
                    Console.WriteLine("  after  SEL=" + (int)p.ReadByte((uint)(me + G.PED_SELECTED))
                        + " CURMODEL=" + p.ReadInt32((uint)(me + G.PED_WEAPON_MODEL)));
                }
                return;
            }

            // clicktest [n] —— 恢复游戏后左键开火 n 次，每次前后读 SEL/CURMODEL（验遥控手雷）
            if (args.Length > 0 && args[0] == "clicktest")
            {
                int n = args.Length > 1 ? int.Parse(args[1]) : 1;
                bool ok = G.ResumeGame(4000);
                Console.WriteLine("resume=" + ok + " focused=" + G.GameFocused());
                uint me = G.PlayerPed();
                for (int i = 0; i < n; i++)
                {
                    Console.WriteLine("  before SEL=" + (int)p.ReadByte((uint)(me + G.PED_SELECTED))
                        + " CURMODEL=" + p.ReadInt32((uint)(me + G.PED_WEAPON_MODEL))
                        + " s9type=" + p.ReadInt32((uint)(me + G.PED_WEAPONS + 9 * G.WEAPON_SIZE))
                        + " s9total=" + p.ReadInt32((uint)(me + G.PED_WEAPONS + 9 * G.WEAPON_SIZE + G.WEAP_TOTAL)));
                    mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
                    Thread.Sleep(90);
                    mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
                    Thread.Sleep(600);
                    Console.WriteLine("  after  SEL=" + (int)p.ReadByte((uint)(me + G.PED_SELECTED))
                        + " CURMODEL=" + p.ReadInt32((uint)(me + G.PED_WEAPON_MODEL))
                        + " s9type=" + p.ReadInt32((uint)(me + G.PED_WEAPONS + 9 * G.WEAPON_SIZE))
                        + " s9total=" + p.ReadInt32((uint)(me + G.PED_WEAPONS + 9 * G.WEAPON_SIZE + G.WEAP_TOTAL)));
                }
                return;
            }

            if (args.Length > 0 && args[0] == "wepreload")
            {
                uint me = G.PlayerPed();
                if (me == 0) { Console.WriteLine("NO-PED"); return; }
                System.Collections.Generic.List<int> models = new System.Collections.Generic.List<int>();
                for (int i = 0; i < G.WEAPON_SLOTS; i++)
                {
                    uint w = (uint)(me + G.PED_WEAPONS + i * G.WEAPON_SIZE);
                    int type = p.ReadInt32(w + G.WEAP_TYPE);
                    if (type <= 0) continue;
                    uint inf = (uint)(G.WEAPON_INFO + type * G.WINFO_SIZE);
                    int m1 = p.ReadInt32((uint)(inf + G.WINFO_MODEL));
                    int m2 = p.ReadInt32((uint)(inf + G.WINFO_MODEL2));
                    if (m1 >= 0) models.Add(m1);
                    if (m2 >= 0) models.Add(m2);
                }
                bool ok = G.EnsureModels(models.ToArray());
                Console.WriteLine("preload n=" + models.Count + " ok=" + ok);
                foreach (int m in models) Console.WriteLine("  model=" + m + " stream=" + p.ReadByte((uint)(G.STREAM_INFO + m * 20)));
                return;
            }

            // setpos <x> <y> <z> —— 直接写玩家坐标（测试把玩家挪出车外）
            if (args.Length >= 4 && args[0] == "setpos")
            {
                G.SetPos(float.Parse(args[1]), float.Parse(args[2]), float.Parse(args[3]));
                System.Threading.Thread.Sleep(600);
                Console.WriteLine("VEH=" + G.PlayerVehicle().ToString("X"));
                return;
            }
            // vkick <hexptr> <idx> —— 调实体虚表第 idx 个函数（诊断用，慎用：调错会带崩游戏）
            // vinuse <hex ptr> —— 该载具池槽是否仍在用
            if (args.Length >= 2 && args[0] == "vinuse")
            {
                uint pv = Convert.ToUInt32(args[1], 16);
                Console.WriteLine("vinuse=" + G.VehicleInUse(pv));
                return;
            }

            // vspawn <model> [warp] —— 走 UI 同一条 SpawnVehicle 路径
            if (args.Length >= 2 && args[0] == "vspawn")
            {
                bool warp = args.Length > 2 && args[2] == "1";
                Console.WriteLine("[vspawn] " + G.SpawnVehicle(int.Parse(args[1]), warp));
                Console.WriteLine("[vspawn] survived");
                return;
            }
            // sctest —— 直接调用整身缩放钩子，看安装结果
            if (args.Length > 0 && args[0] == "sctest")
            {
                bool ok = Hooks.EnsureBodyScale(2f);
                Console.WriteLine("ensure=" + ok + " inst=" + Hooks.Scale.Installed + " target=0x" + Hooks.Scale.Target.ToString("X"));
                System.Threading.Thread.Sleep(600);
                Console.WriteLine("hits=" + Hooks.ScaleHits());
                Hooks.DisableBodyScale();
                Console.WriteLine("after disable inst=" + Hooks.Scale.Installed);
                return;
            }
            // vscm <model> —— 直接用 SCM 00A5 建车（验证 opcode 桥）
            if (args.Length >= 2 && args[0] == "vscm")
            {
                Console.WriteLine("[vscm] " + G.SpawnVehicleScm(int.Parse(args[1]), false));
                Console.WriteLine("[vscm] survived");
                return;
            }
            // vcar <model> —— 强制走汽车构造函数（验证飞机能不能按 CAutomobile 建）
            if (args.Length >= 2 && args[0] == "vcar")
            {
                Console.WriteLine("[vcar] " + G.SpawnVehicle(int.Parse(args[1]), false, true));
                Console.WriteLine("[vcar] survived");
                return;
            }
            // vspec <tank|plane|heli|random> [warp] —— 走 UI 同一条 SpawnSpecial 路径
            if (args.Length >= 2 && args[0] == "vspec")
            {
                bool warp = args.Length > 2 && args[2] == "1";
                Console.WriteLine("[vspec] " + G.SpawnSpecial(args[1], warp));
                Console.WriteLine("[vspec] survived");
                return;
            }
            if (args.Length >= 2 && args[0] == "mtype")
            {
                for (int i = 1; i < args.Length; i++)
                {
                    int m = int.Parse(args[i]);
                    uint inf = G.ModelInfo(m);
                    Console.WriteLine("model=" + m + " info=0x" + inf.ToString("X") + " type=" + (inf == 0 ? -1 : p.ReadInt32((uint)(inf + G.MI_VEHTYPE))));
                }
                return;
            }

            // flags —— 打印 Feat 里所有为 true 的布尔开关（排查「生效功能 N 项」残留）
            if (args.Length > 0 && args[0] == "flags")
            {
                var t = typeof(Feat);
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                {
                    if (f.FieldType == typeof(bool) && (bool)f.GetValue(null)) Console.WriteLine("ON " + f.Name);
                }
                Console.WriteLine("FLAGS-END");
                return;
            }

            // pedspawn <model> [hostile] [keepresident] —— 刷一个指定模型的行人并打印结果
            if (args.Length >= 2 && args[0] == "pedspawn")
            {
                int model = int.Parse(args[1]);
                bool hostile = args.Length > 2 && args[2] == "1";
                bool resident = args.Length > 3 && args[3] == "1";
                Scm.Init();
                Console.WriteLine("[pedspawn] scm=" + Scm.Ready + " model=" + model + " hostile=" + hostile + " resident=" + resident);
                Console.WriteLine("[pedspawn] ensure=" + G.EnsureModel(model, !resident));
                float px, py, pz;
                if (!G.GetPos(out px, out py, out pz)) { Console.WriteLine("[pedspawn] no player"); return; }
                int h = Scm.CreatePed(hostile ? 18 : 21, model, px + 5f, py, pz);
                uint ptr = G.PedFromHandle(h);
                Console.WriteLine("[pedspawn] handle=" + h + " ptr=0x" + ptr.ToString("X")
                    + " model=" + (ptr == 0 ? -1 : (int)p.ReadInt16((uint)(ptr + G.ENT_MODEL))));
                if (ptr != 0) { Console.WriteLine("[pedspawn] hp=" + p.ReadFloat((uint)(ptr + G.PED_HEALTH))); }
                Console.WriteLine("[pedspawn] survived");
                return;
            }

            Dump("初始");
            if (args.Length > 0 && args[0] == "write")
            {
                G.SetMoney(12345678);
                Console.WriteLine("[write] money=" + G.GetMoney());
                G.SetHealth(100f); G.SetArmour(100f);
                uint ped = G.PlayerPed();
                if (ped != 0)
                {
                    Console.WriteLine("[write] health=" + p.ReadFloat((uint)(ped + G.PED_HEALTH))
                        + " armour=" + p.ReadFloat((uint)(ped + G.PED_ARMOUR)));
                }
                G.SetWanted(3);
                Console.WriteLine("[write] wanted=" + G.GetWanted());
                Console.WriteLine("[write] maxhp=" + G.GetMaxHealth() + " maxarmour=" + G.GetMaxArmour());
                G.SetClock(21, 30);
                Console.WriteLine("[write] clock=" + G.GetHour() + ":" + G.GetMinute());
                G.SetNeverTired(true);
                Console.WriteLine("[write] nevertired=" + G.GetNeverTired());
                int n = G.RefillAmmo(9999);
                Console.WriteLine("[write] ammo slots refilled=" + n);
                Console.WriteLine("[call] FindPlayerPed=" + G.PlayerPed().ToString("X"));
                Console.WriteLine("[call] FindPlayerVehicle=" + G.PlayerVehicle().ToString("X"));
            }
            if (args.Length > 0 && args[0] == "cheat")
            {
                string code = args.Length > 1 ? args[1] : "ASPIRINE";
                G.Cheat(code);
                Console.WriteLine("[call] cheat " + code + " sent");
            }
            if (args.Length > 0 && args[0] == "weather")
            {
                G.ForceWeather(4);
                Console.WriteLine("[call] weather forced 4, flag=" + G.GetForcedWeather());
            }
            if (args.Length > 0 && args[0] == "veh")
            {
                int model = args.Length > 1 ? int.Parse(args[1]) : 411;
                Console.WriteLine("[call] spawn " + model + " -> " + G.SpawnVehicle(model, true));
            }
            if (args.Length > 0 && args[0] == "raw")
            {
                Raw(0x400000, 16, "MZ header");
                Raw(0x94AD28, 0xA0, "Players[0] region");
                Raw(0x94AE60, 16, "max hp/armour/flags");
                Raw(0xA10A30, 0x20, "weather region");
                Raw(0xA10B60, 0x40, "clock hours region");
                Raw(0xA10B90, 16, "clock minutes region");
                Raw(0x97F264, 16, "timescale");
            }
            if (args.Length > 0 && args[0] == "find")
            {
                uint ped = (uint)p.Call(G.F_FIND_PLAYER_PED, 0);
                Console.WriteLine("FindPlayerPed -> 0x" + ped.ToString("X"));
                uint veh = (uint)p.Call(G.F_FIND_PLAYER_VEHICLE, 0);
                Console.WriteLine("FindPlayerVehicle -> 0x" + veh.ToString("X"));
                if (ped > 0x10000 && ped < 0xC0000000)
                {
                    Console.WriteLine("ped+0x354 hp = " + p.ReadFloat(ped + 0x354));
                    Console.WriteLine("ped+0x358 ar = " + p.ReadFloat(ped + 0x358));
                    Console.WriteLine("ped+0x34 pos = " + p.ReadFloat(ped + 0x34) + "," + p.ReadFloat(ped + 0x38) + "," + p.ReadFloat(ped + 0x3C));
                    Raw(ped, 0x40, "ped head");
                    Raw(ped + 0x340, 0x40, "ped hp/armour");
                    Raw(ped + 0x3A0, 0x20, "ped my-vehicle");
                    // find every dword in the image that equals the ped pointer
                    Console.WriteLine("--- dwords == ped pointer");
                    int found = 0;
                    for (uint a = 0x400000; a < 0xB00000; a += 4)
                    {
                        byte[] b4 = p.ReadBytes(a, 4);
                        if (BitConverter.ToUInt32(b4, 0) == ped)
                        {
                            Console.WriteLine("  0x" + a.ToString("X"));
                            if (++found > 40) break;
                        }
                    }
                    Console.WriteLine("  found=" + found);
                }
            }
            if (args.Length >= 4 && args[0] == "set")
            {
                float hp = float.Parse(args[1]);
                float ar = float.Parse(args[2]);
                int mo = int.Parse(args[3]);
                G.SetMaxHealth((int)hp); G.SetMaxArmour((int)ar);
                G.SetHealth(hp); G.SetArmour(ar); G.SetMoney(mo);
                Console.WriteLine("set hp=" + G.GetHealth() + " ar=" + G.GetArmour() + " money=" + G.GetMoney());
            }
            if (args.Length >= 2 && args[0] == "hp")
            {
                float v = float.Parse(args[1]);
                G.SetHealth(v);
                Console.WriteLine("hp written=" + v + " read=" + G.GetHealth());
            }
            if (args.Length >= 4 && args[0] == "ammo")
            {
                uint me2 = G.PlayerPed();
                if (me2 != 0)
                {
                    uint slot = (uint)(me2 + G.PED_WEAPONS + int.Parse(args[1]) * G.WEAPON_SIZE);
                    G.P.WriteInt32((uint)(slot + G.WEAP_CLIP), int.Parse(args[2]));
                    G.P.WriteInt32((uint)(slot + G.WEAP_TOTAL), int.Parse(args[3]));
                }
                Console.WriteLine("ammo set slot=" + args[1] + " clip=" + args[2] + " total=" + args[3]);
            }
            if (args.Length > 0 && args[0] == "clrproof")
            {
                uint cv = G.PlayerVehicle();
                if (cv != 0) { G.P.WriteByte((uint)(cv + G.PHYS_FLAGS1), 0); G.P.WriteByte((uint)(cv + G.PHYS_FLAGS2), 0); }
                Console.WriteLine("veh proofs cleared v=0x" + cv.ToString("X"));
            }
            if (args.Length > 0 && args[0] == "vlist")
            {
                int limit = args.Length > 1 ? int.Parse(args[1]) : 10;
                int i = 0;
                foreach (uint v in G.AllVehicles())
                {
                    float vx = G.P.ReadFloat(v + G.ENT_POS), vy = G.P.ReadFloat(v + G.ENT_POS + 4), vz = G.P.ReadFloat(v + G.ENT_POS + 8);
                    Console.WriteLine("VEH" + i + "=0x" + v.ToString("X") + " model=" + G.P.ReadInt32(v + G.ENT_MODEL) + " pos=" + vx.ToString("F1") + "," + vy.ToString("F1") + "," + vz.ToString("F1") + " hp=" + G.P.ReadFloat(v + G.VEH_HEALTH).ToString("F0"));
                    if (++i >= limit) break;
                }
                Console.WriteLine("vlist end " + i);
            }
            if (args.Length >= 2 && args[0] == "vehh")
            {
                uint vv = G.PlayerVehicle();
                if (vv != 0) G.P.WriteFloat((uint)(vv + G.VEH_HEALTH), float.Parse(args[1]));
                Console.WriteLine("veh hp set=" + args[1] + " read=" + (vv != 0 ? G.P.ReadFloat((uint)(vv + G.VEH_HEALTH)) : 0f));
            }
            if (args.Length > 0 && args[0] == "steps")
            {
                Alive("start");
                G.SetMoney(7777777); Alive("money=" + G.GetMoney());
                G.SetHealth(100f); G.SetArmour(100f); Alive("hp=" + G.GetHealth());
                G.SetMaxHealth(150); Alive("maxhp=" + G.GetMaxHealth());
                G.SetClock(22, 15); Alive("clock=" + G.GetHour() + ":" + G.GetMinute());
                G.SetWanted(3); Alive("stars=" + G.GetWanted());
                G.SetWanted(0); Alive("stars0=" + G.GetWanted());
                G.Cheat("ASPIRINE"); Alive("cheat-aspirine hp=" + G.GetHealth());
                G.ForceWeather(4); Alive("weather-flag=" + G.GetForcedWeather());
                Alive("spawn " + G.SpawnVehicle(135, false));
                float bx, by, bz;
                if (G.GetPos(out bx, out by, out bz)) { G.SetPos(bx, by, bz + 3f); Alive("teleport"); }
            }
            if (args.Length > 0 && args[0] == "info")
            {
                Console.WriteLine("peds=" + G.AllPeds().Count + " vehicles=" + G.AllVehicles().Count);
                Console.WriteLine("blips=" + G.GetBlips().Count);
                Console.WriteLine("me=0x" + G.PlayerPed().ToString("X") + " veh=0x" + G.PlayerVehicle().ToString("X"));
                Scm.Init();
                Console.WriteLine("scm ready=" + Scm.Ready + " err=" + Scm.LastError);
                Scm.Shutdown();
            }
            if (args.Length > 0 && args[0] == "scm")
            {
                Scm.Init();
                Console.WriteLine("scm ready=" + Scm.Ready + " err=" + Scm.LastError);
                Alive("pre");
                Scm.DisplayRadar(false);
                Alive("radar-off");
                Scm.DisplayRadar(true);
                Alive("radar-on");
                uint me = G.PlayerPed();
                if (me == 0) { Console.WriteLine("still in menu: ped=0, skip CreatePed"); Alive("no-ped"); }
                else
                {
                float x, y, z; G.GetPos(out x, out y, out z);
                int h = Scm.CreatePed(21, 7, x + 3f, y, z);
                Console.WriteLine("CreatePed handle=" + h + " ptr=0x" + G.PedFromHandle(h).ToString("X"));
                Alive("create-ped");
                if (h >= 0)
                {
                    Scm.GiveWeapon(h, 22, 500);
                    Alive("give-weapon");
                    Scm.SetAsLeader(h, G.PedHandle(me));
                    Alive("set-leader");
                    Scm.DeletePed(h);
                    Alive("delete-ped");
                }
                }
                Scm.Shutdown();
            }
            if (args.Length > 0 && args[0] == "feat")
            {
                uint me = G.PlayerPed();
                Alive("pre");
                G.SetProofs(me, true, true, true, true, true); Alive("proofs");
                G.SetVisible(me, false); Alive("invisible");
                G.SetVisible(me, true); Alive("visible");
                G.SetInfiniteSprint(true); Alive("sprint-patch");
                G.SetInfiniteSprint(false); Alive("sprint-restore");
                G.SetMass(me, 1500f); Alive("mass");
                int ch;
                G.SetWeaponDamageAll(5f, out ch); Console.WriteLine("weapon info changed=" + ch); Alive("damage");
                G.SetWeaponDamageAll(0.2f, out ch); Alive("damage-restore");
                G.SetClockSpeed(2f); Alive("clockspeed");
                G.SetClockSpeed(1f);
                G.SetFov(90f); Alive("fov");
                G.SetFov(70f);
                G.DisableMissionTimers(); Alive("timers");
                float gz; bool ok = G.GroundZ(136f, -820f, 20f, out gz);
                Console.WriteLine("groundZ ok=" + ok + " z=" + gz); Alive("groundz");
                G.TeleportPrecise(136f, -820f, 12f); Alive("teleport-precise");
            }
            if (args.Length > 0 && args[0] == "pos")
            {
                float x, y, z;
                if (G.GetPos(out x, out y, out z)) Console.WriteLine("[read] pos=" + x.ToString("F2") + "," + y.ToString("F2") + "," + z.ToString("F2"));
            }
            if (args.Length > 0 && args[0] == "hook") HookCmd("on");
            if (args.Length > 0 && args[0] == "hookoff") HookCmd("off");
            if (args.Length > 0 && args[0] == "hookstat") HookStat();
            if (args.Length > 0 && args[0] == "hookfix") HookCmd("fix");
            if (args.Length >= 2 && args[0] == "hookmode") HookCmd("mode " + args[1]);
            if (args.Length > 0 && args[0] == "hooklive") HookLive();
            if (args.Length > 0 && args[0] == "hookshot") HookShot();
            if (args.Length > 0 && args[0] == "scmtest") ScmTest();
            if (args.Length > 0 && args[0] == "cavetest") CaveTest();
            if (args.Length > 0 && args[0] == "calltest") CallTest();
            if (args.Length > 0 && args[0] == "stat") StatCmd(args);
            if (args.Length > 0 && args[0] == "mouse") MouseCmd();
            if (args.Length > 0 && args[0] == "mousetest") MouseTest();
            if (args.Length >= 2 && args[0] == "spawnpick") SpawnPick(int.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 15);
            if (args.Length >= 2 && args[0] == "ring")
            {
                uint meR = G.PlayerPed(); float rx, ry, rz; G.GetPos(out rx, out ry, out rz);
                int n0 = 0; foreach (G.PickupInfo pp in G.GetPickupList()) if (G.Dist2(pp.X, pp.Y, pp.Z, rx, ry, rz) < 6f) n0++;
                Console.WriteLine(G.SpawnPickupRing(int.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 5));
                System.Threading.Thread.Sleep(600);
                int n1 = 0; foreach (G.PickupInfo pp in G.GetPickupList()) if (G.Dist2(pp.X, pp.Y, pp.Z, rx, ry, rz) < 6f) n1++;
                Console.WriteLine("nearby pickups " + n0 + " -> " + n1);
                bool a2 = true; try { a2 = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { a2 = false; }
                Console.WriteLine("alive=" + a2);
            }
            if (args.Length > 0 && args[0] == "flytest") FlyTest();
            if (args.Length > 0 && args[0] == "piercetest") PierceTest();
            if (args.Length > 0 && args[0] == "aimtest") AimTest();
            if (args.Length > 0 && args[0] == "scaletest") ScaleTest();
            if (args.Length > 0 && args[0] == "enter")
            {
                uint me0 = G.PlayerPed(); uint v0 = G.NearestVehicle(30f);
                Console.WriteLine("me=0x" + me0.ToString("X") + " nearest=0x" + v0.ToString("X"));
                if (me0 != 0 && v0 != 0) { G.WarpIntoCar(me0, v0); Console.WriteLine("warped in"); }
                System.Threading.Thread.Sleep(500);
                MouseCmd();
            }
            if (args.Length > 0 && args[0] == "enterkey")
            {
                ShowWindow(G.P.MainWindow, 9);
                SetForegroundWindow(G.P.MainWindow);
                System.Threading.Thread.Sleep(600);
                PressKey(0x46);
                System.Threading.Thread.Sleep(1200);
                MouseCmd();
            }
            if (args.Length >= 4 && args[0] == "tp")
            {
                G.TeleportPrecise(float.Parse(args[1]), float.Parse(args[2]), float.Parse(args[3]));
                System.Threading.Thread.Sleep(300);
                MouseCmd();
            }
            if (args.Length > 0 && args[0] == "assetscan")
            {
                List<AssetState> list = Assets.Scan();
                int owned = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    AssetState s = list[i];
                    if (s.Owned) owned++;
                    Console.WriteLine("#" + i + "  " + (s.Owned ? "[有]" : "[无]") + " " + s.Name +
                        "  cur=$" + s.PendingInt + "  max=" + s.Max + "  speed=" + s.Speed +
                        "  slots=" + s.Slots.Count + "  at " + s.X.ToString("F1") + "," + s.Y.ToString("F1") + "," + s.Z.ToString("F1"));
                }
                Console.WriteLine("assets total=" + list.Count + " owned=" + owned + " money=" + G.GetMoney());
            }
            if (args.Length >= 3 && args[0] == "assetpick")
            {
                // 测试用：用 04A6 生成一个资产收益拾取物，验证类型 / 累计字段 / 收取。
                // assetpick <money> <rate> [x y z]
                Scm.Init();
                float x, y, z;
                if (args.Length >= 6)
                {
                    x = float.Parse(args[3]); y = float.Parse(args[4]); z = float.Parse(args[5]);
                }
                else if (!G.GetPos(out x, out y, out z)) { Console.WriteLine("no player pos"); return; }
                else { x += 2.5f; y += 2.5f; }
                int money = int.Parse(args[1]);
                int rate = int.Parse(args[2]);
                int h = Scm.Run(0x04A6, x, y, z, money, rate, new OutLocal(0));
                Console.WriteLine("assetpick handle=" + h + " err=" + Scm.LastError + " at " + x.ToString("F1") + "," + y.ToString("F1") + "," + z.ToString("F1"));
                foreach (G.PickupInfo pi in G.GetPickupList())
                {
                    if (pi.Type != Assets.PICKUP_TYPE_ASSET_MONEY) continue;
                    uint e = (uint)(G.CPICKUPS + pi.Index * G.PICKUP_STRIDE);
                    Console.WriteLine("type16 #" + pi.Index + " at " + pi.X.ToString("F1") + "," + pi.Y.ToString("F1") + "," + pi.Z.ToString("F1") +
                        " cur=" + G.P.ReadFloat((uint)(e + Assets.PK_CURRENT)) +
                        " max=" + G.P.ReadInt32((uint)(e + Assets.PK_MAX)) +
                        " speed=" + G.P.ReadUInt16((uint)(e + Assets.PK_SPEED)) +
                        " obj=0x" + pi.Object.ToString("X"));
                }
            }
            if (args.Length >= 2 && args[0] == "assetcollect")
            {
                List<AssetState> list = Assets.Scan();
                int idx = int.Parse(args[1]);
                if (idx < 0 || idx >= list.Count) { Console.WriteLine("bad idx 0.." + (list.Count - 1)); return; }
                int before = G.GetMoney();
                int got;
                string msg = Assets.Collect(list[idx], out got);
                int after = G.GetMoney();
                Console.WriteLine("assetcollect " + msg + "  money " + before + " -> " + after);
            }
            if (args.Length >= 2 && args[0] == "assetdestroy")
            {
                Scm.Init();
                Scm.Run(0x0215, int.Parse(args[1]));
                Console.WriteLine("assetdestroy handle=" + args[1] + " err=" + Scm.LastError);
            }
            if (args.Length > 0 && args[0] == "assetpoints")
            {
                List<TeleportPoint> ps = Assets.BuildPoints();
                foreach (TeleportPoint pt in ps)
                    Console.WriteLine(pt.Category + " | " + pt.Name + " | " + pt.Note + " | " + pt.X.ToString("F1") + "," + pt.Y.ToString("F1") + "," + pt.Z.ToString("F1"));
                Console.WriteLine("points=" + ps.Count);
            }
            if (args.Length > 0 && args[0] == "pickexport") Console.WriteLine(G.ExportPickups());
            if (args.Length > 0 && args[0] == "pickups") DumpPickups(args.Length > 1 ? int.Parse(args[1]) : 8);
            if (args.Length >= 3 && args[0] == "pickmap") PickMap(int.Parse(args[1]), int.Parse(args[2]));
            if (args.Length > 0 && args[0] == "pickstat") PickStat();
            if (args.Length > 0 && args[0] == "pickcsv") PickCsv();
            if (args.Length >= 2 && args[0] == "gather") GatherCheck(int.Parse(args[1]));
            if (args.Length > 0 && args[0] == "ws") WushuangCheck();
            if (args.Length > 0 && args[0] == "objects") DumpObjects();
            if (args.Length > 0 && args[0] == "pads") DumpPads();
            if (args.Length > 0 && args[0] == "frames") Frames();
            if (args.Length > 0 && args[0] == "headscan") HeadScan();
            if (args.Length > 0 && args[0] == "cruisetest") CruiseTest();
            if (args.Length >= 2 && args[0] == "timerfreeze")
            {
                bool on = args[1] == "1";
                uint fl = G.ONSCREEN_TIMER_BASE + (uint)G.ONSCREEN_TIMER_FROZEN;
                byte disp = G.P.ReadByte(G.ONSCREEN_TIMER_BASE + (uint)G.ONSCREEN_TIMER_DISPLAY);
                byte b0 = G.P.ReadByte(fl);
                bool w = G.P.WriteByte(fl, (byte)(on ? 1 : 0));
                byte b1 = G.P.ReadByte(fl);
                Feat.FreezeTimer = on;
                for (int i = 0; i < 10; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
                byte b2 = G.P.ReadByte(fl);
                Console.WriteLine("timerfreeze=" + args[1] + "  write=" + w + "  " + b0 + " -> " + b1 + " (after ticks " + b2 + ")  display=" + disp + "  addr=0x" + fl.ToString("X"));
            }
            if (args.Length > 0 && args[0] == "missions")
            {
                int done = 0;
                foreach (MissionDef m in Mission.All)
                {
                    bool d = Mission.IsCompleted(m);
                    if (d) done++;
                    Console.WriteLine((d ? "[x] " : "[ ] ") + m.Name + "  script=" + m.Script + "  idx=" + m.Index +
                        "  g=" + m.GlobalOff + " -> " + Mission.ReadGlobal(m.GlobalOff));
                }
                Console.WriteLine("missions total=" + Mission.All.Length + " completed=" + done);
            }
            if (args.Length >= 2 && args[0] == "missiondone")
            {
                int idx = int.Parse(args[1]);
                bool on = args.Length < 3 || args[2] != "0";
                if (idx < 0 || idx >= Mission.All.Length) Console.WriteLine("bad idx 0.." + (Mission.All.Length - 1));
                else
                {
                    MissionDef m = Mission.All[idx];
                    int before = Mission.ReadGlobal(m.GlobalOff);
                    Mission.SetCompleted(m, on);
                    int after = Mission.ReadGlobal(m.GlobalOff);
                    Console.WriteLine("missiondone " + m.Name + " g" + m.GlobalOff + "  " + before + " -> " + after);
                }
            }
            if (args.Length > 0 && args[0] == "threads")
            {
                List<ScriptThreadInfo> ts = Mission.GetThreads();
                foreach (ScriptThreadInfo th in ts)
                    Console.WriteLine(th.ToString() + "  locals=" + string.Join(",", Array.ConvertAll(th.Locals, x => x.ToString())));
                Console.WriteLine("threads=" + ts.Count);
            }
            // curtask —— 检测当前进行中任务（任务体线程）
            if (args.Length > 0 && args[0] == "curtask")
            {
                Console.WriteLine(Mission.CurrentText());
                ScriptThreadInfo ct = Mission.CurrentBodyThread();
                if (ct != null) Console.WriteLine("body=" + ct.Name + " ip=0x" + ct.Ip.ToString("X") + " ptr=0x" + ct.Ptr.ToString("X"));
                return;
            }
            // forcecomplete —— 触发当前任务完成条件
            if (args.Length > 0 && args[0] == "forcecomplete")
            {
                Console.WriteLine(Mission.ForceCompleteCurrent());
                System.Threading.Thread.Sleep(800);
                Console.WriteLine("after: " + Mission.CurrentText());
                Console.WriteLine("onmission g1252=" + Mission.ReadGlobal(Mission.ONMISSION_OFF));
                return;
            }
            // startmission <idx> —— 走 SCM 0417 起一个任务（仅测试用）
            if (args.Length >= 2 && args[0] == "startmission")
            {
                Scm.HookEnabled = true;   // 测试也走游戏主线程，避免远程 ProcessOneCommand 抢脚本状态
                Scm.Init();
                Console.WriteLine("scm ready=" + Scm.Ready + " err=" + Scm.LastError);
                int mk = int.Parse(args[1]);
                int rr = Scm.Run(0x0417, mk);
                System.Threading.Thread.Sleep(1800);
                Console.WriteLine("start_mission(" + mk + ") ret=" + rr + "  " + Mission.CurrentText());
                return;
            }
            // startscript <hexoff> —— 走 SCM 004F 启动一个脚本块（测试用）
            if (args.Length >= 2 && args[0] == "startscript")
            {
                Scm.Init();
                int off = Convert.ToInt32(args[1], 16);
                int rr = Scm.Run(0x004F, off);
                System.Threading.Thread.Sleep(1200);
                Console.WriteLine("start_new_script(0x" + off.ToString("X") + ") ret=" + rr + "  " + Mission.CurrentText());
                foreach (ScriptThreadInfo th in Mission.GetThreads())
                    Console.WriteLine("  " + th);
                return;
            }
            // missionstates —— 打印全部任务状态
            if (args.Length > 0 && args[0] == "missionstates")
            {
                int done = 0, cur = 0, avail = 0, locked = 0;
                foreach (MissionDef m in Mission.All)
                {
                    MissionState st = Mission.GetState(m);
                    if (st == MissionState.Done) done++;
                    else if (st == MissionState.InProgress) cur++;
                    else if (st == MissionState.Available || st == MissionState.Asset) avail++;
                    else locked++;
                    Console.WriteLine(Mission.StatusTag(m) + " " + m.Name + "  " + m.Category + "  " + m.OfferScript +
                        (m.BodyScripts.Length > 0 ? " -> " + m.BodyScripts : "") +
                        (m.HasFlag ? "  g" + m.Flag + "=" + Mission.ReadGlobal(m.Flag) : "  [无标志]"));
                }
                Console.WriteLine("done=" + done + " current=" + cur + " available=" + avail + " locked=" + locked);
                return;
            }
            if (args.Length > 0 && args[0] == "findpass")
            {
                MissionDef mm = null;
                if (args.Length >= 2) mm = Mission.FindByIndex(int.Parse(args[1]));
                else mm = Mission.CurrentMission();
                Console.WriteLine(Mission.DebugFindPass(mm));
                return;
            }
            // safecomplete [idx] —— 安全结算（默认当前任务）
            if (args.Length > 0 && args[0] == "safecomplete")
            {
                MissionDef m = null;
                if (args.Length >= 2) m = Mission.FindByIndex(int.Parse(args[1]));
                else m = Mission.CurrentMission();
                Console.WriteLine(Mission.CompleteMission(m, true));
                System.Threading.Thread.Sleep(1500);
                Console.WriteLine("after: " + Mission.CurrentText());
                Console.WriteLine("onmission=" + Mission.ReadGlobal(Mission.ONMISSION_OFF) +
                    (m != null && m.HasFlag ? " flag g" + m.Flag + "=" + Mission.ReadGlobal(m.Flag) : ""));
                foreach (ScriptThreadInfo th in Mission.GetThreads())
                    if (th.Name.IndexOf("law", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        th.Name.IndexOf("serg", StringComparison.OrdinalIgnoreCase) >= 0)
                        Console.WriteLine("  " + th);
                return;
            }
            if (args.Length > 0 && args[0] == "repaironmission")
            {
                Console.WriteLine(Mission.RepairOnMission());
                Console.WriteLine("onmission=" + Mission.ReadGlobal(Mission.ONMISSION_OFF));
                return;
            }
            if (args.Length > 0 && args[0] == "savefix")
            {
                Console.WriteLine(Mission.RepairSaveOnMission());
                return;
            }
            if (args.Length >= 2 && args[0] == "getglobal")
            {
                int off = Convert.ToInt32(args[1], 16);
                Console.WriteLine("global 0x" + off.ToString("X") + " = " + Mission.ReadGlobal(off) + " (float " + G.P.ReadFloat((uint)(Mission.SCRIPT_SPACE + off)) + ")");
            }
            if (args.Length >= 3 && args[0] == "setglobal")
            {
                int off = Convert.ToInt32(args[1], 16);
                int v = int.Parse(args[2]);
                Mission.WriteGlobal(off, v);
                Console.WriteLine("global 0x" + off.ToString("X") + " <- " + v + " (readback " + Mission.ReadGlobal(off) + ")");
            }
            if (args.Length > 0 && args[0] == "timerinfo")
            {
                TimerInfo ti = Mission.ReadTimer();
                Console.WriteLine("timer: " + ti);
                Console.WriteLine(string.Format("raw slot={0} var=0x{1:X} ms={2} text='{3}' dir={4} frozen={5}",
                    ti.Slot, ti.VarOff, ti.Ms, ti.Text, ti.Direction, Mission.FreezeFlag));
            }
            if (args.Length > 0 && args[0] == "timerflag") Console.WriteLine("frozen=" + Mission.FreezeFlag + " display=" + G.P.ReadByte(Mission.TIMER_BASE + (uint)Mission.TIMER_DISPLAY));
            if (args.Length >= 2 && args[0] == "timermake")
            {
                int ms = int.Parse(args[1]);
                byte[] txt = System.Text.Encoding.ASCII.GetBytes("VCTEST\0");
                Mission.WriteGlobal(0x7F00, ms);
                G.P.WriteUInt32(Mission.TIMER_BASE, 0x7F00);
                G.P.WriteByte(Mission.TIMER_BASE + 0x38, 0);
                G.P.WriteByte(Mission.TIMER_BASE + 0x39, 1);
                G.P.WriteByte(Mission.TIMER_BASE + 0x3A, 0);
                G.P.WriteBytes(Mission.TIMER_BASE + 4, txt);
                Console.WriteLine("timermake " + ms + " -> " + Mission.ReadTimer());
            }
            if (args.Length > 0 && args[0] == "timerclear")
            {
                G.P.WriteUInt32(Mission.TIMER_BASE, 0);
                G.P.WriteByte(Mission.TIMER_BASE + 0xF0, 0);
                G.P.WriteByte(Mission.TIMER_BASE + 0xF1, 0);
                Console.WriteLine("timerclear");
            }
            if (args.Length >= 2 && args[0] == "timerhold")
            {
                int sec = int.Parse(args[1]);
                bool was = Feat.FreezeTimer;
                Feat.FreezeTimer = true;
                for (int i = 0; i < 10; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }   // 抓取当前值
                TimerInfo t1 = Mission.ReadTimer();
                if (!t1.Active) Console.WriteLine("timerhold: 当前没有活动计时器");
                else
                {
                    Feat.TimerSetSeconds(sec);
                    for (int i = 0; i < 10; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
                    TimerInfo t2 = Mission.ReadTimer();
                    System.Threading.Thread.Sleep(800);
                    for (int i = 0; i < 10; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
                    TimerInfo t3 = Mission.ReadTimer();
                    bool alive = false;
                    try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { }
                    Console.WriteLine("timerhold sec=" + sec + "  after_set=" + t2.Ms + "  after_wait=" + t3.Ms +
                        "  frozen=" + Mission.FreezeFlag + "  slot=" + t3.Slot + "  alive=" + alive);
                }
                Feat.FreezeTimer = was;
            }
            if (args.Length >= 2 && args[0] == "timeradd")
            {
                Console.WriteLine(Feat.TimerAddSeconds(int.Parse(args[1])));
                Console.WriteLine("timer: " + Mission.ReadTimer());
            }
            if (args.Length > 0 && args[0] == "blipsdump")
            {
                int n = 0;
                foreach (G.Blip b in G.GetBlips())
                {
                    Console.WriteLine("blip " + (n++) + "  " + b);
                }
                Console.WriteLine("total=" + n);
            }
            if (args.Length > 0 && args[0] == "wp")
            {
                float wx, wy, wz;
                if (!G.GetCoordBlip(out wx, out wy, out wz)) Console.WriteLine("没有坐标类雷达点");
                else
                {
                    float ox, oy, oz; G.GetPos(out ox, out oy, out oz);
                    G.TeleportPrecise(wx, wy, wz + 1f);
                    System.Threading.Thread.Sleep(400);
                    float nx, ny, nz; G.GetPos(out nx, out ny, out nz);
                    Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "wp at {0:F1},{1:F1},{2:F1}; pos {3:F1},{4:F1},{5:F1} -> {6:F1},{7:F1},{8:F1}", wx, wy, wz, ox, oy, oz, nx, ny, nz));
                }
            }
            if (args.Length >= 2 && args[0] == "freecam")
            {
                Feat.FreeCam = args[1] == "1";
                if (!Feat.FreeCam) Feat.EndFreeCam();
                for (int i = 0; i < 25; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
                Console.WriteLine("freecam=" + args[1] + " scm=" + Scm.Ready);
            }
            if (args.Length > 0 && args[0] == "freecamtest")
            {
                Feat.FreeCam = true;
                for (int i = 0; i < 3; i++) { Feat.Tick(); System.Threading.Thread.Sleep(30); }
                Feat.FreeCamNudge(0f, 0f, 8f);
                for (int i = 0; i < 10; i++) { Feat.Tick(); System.Threading.Thread.Sleep(30); }
                Console.WriteLine("freecamtest: nudged +8m up, scm=" + Scm.Ready);
            }
            if (args.Length >= 2 && args[0] == "hud") { byte ho = G.P.ReadByte(G.HUD_WANTS_DRAW); G.P.WriteByte(G.HUD_WANTS_DRAW, (byte)(args[1] == "0" ? 0 : 1)); Console.WriteLine("hud flag 0xA10B45: " + ho + " -> " + G.P.ReadByte(G.HUD_WANTS_DRAW)); }
            if (args.Length >= 2 && args[0] == "headtest") HeadTest(float.Parse(args[1]));
            if (args.Length >= 2 && args[0] == "headon") { Feat.HeadScale = float.Parse(args[1]); for (int i = 0; i < 20; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); } Console.WriteLine("head on " + args[1]); }
            if (args.Length > 0 && args[0] == "headoff") { Feat.HeadScale = 1f; for (int i = 0; i < 20; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); } Console.WriteLine("head off"); }
            if (args.Length > 0 && args[0] == "tick") TickProbe();
            if (args.Length > 0 && args[0] == "scanu") ScanU();
            if (args.Length >= 2 && args[0] == "scanpat") ScanPat(args[1]);
            if (args.Length > 0 && args[0] == "vtdump") VtDump();
            if (args.Length >= 2 && args[0] == "matwrite") MatWrite(float.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 0);
            if (args.Length >= 3 && args[0] == "hex") Raw(uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber), int.Parse(args[2]), "hex");
            if (args.Length > 0 && args[0] == "clump") Clump();
            if (args.Length >= 2 && args[0] == "callfn") Console.WriteLine("callfn 0x" + uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber).ToString("X") + " -> " + G.P.Call(uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber), G.PlayerPed()).ToString("X"));
            if (args.Length > 0 && args[0] == "scanpos") ScanPos(args.Length > 1 ? uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber) : 0x17000000u, args.Length > 2 ? uint.Parse(args[2], System.Globalization.NumberStyles.HexNumber) : 0x18000000u);
            if (args.Length >= 2 && args[0] == "matloop") MatLoop(float.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 5);
            if (args.Length > 0 && args[0] == "scanbone") ScanBone(args.Length > 1 ? uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber) : 0x10000000u, args.Length > 2 ? uint.Parse(args[2], System.Globalization.NumberStyles.HexNumber) : 0x20000000u);
            if (args.Length >= 2 && args[0] == "matrot") MatRot(float.Parse(args[1]));
            if (args.Length >= 3 && args[0] == "hwbpr") HwBp(uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber), int.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : 3);
            if (args.Length >= 1 && args[0] == "scaleslots") ScaleSlots(args.Length > 1 ? float.Parse(args[1]) : 2.0f, args.Length > 2 ? int.Parse(args[2]) : 700);
            if (args.Length >= 2 && args[0] == "scalehold") ScaleHold(int.Parse(args[1]), float.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : 6);
            if (args.Length >= 2 && args[0] == "postslot") PostSlot(int.Parse(args[1]), float.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : 6);
            if (args.Length >= 2 && args[0] == "cavedump") CaveDump(uint.Parse(args[1], System.Globalization.NumberStyles.HexNumber));
            if (args.Length >= 2 && args[0] == "guntest") GunTest(args[1]);
            if (args.Length > 0 && args[0] == "walk") Walk();
            if (args.Length > 0 && args[0] == "walk2") Walk2();
            if (args.Length >= 2 && args[0] == "frames2x") Frames2x(float.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 4000, args.Length > 3 ? int.Parse(args[3]) : 0);
            if (args.Length >= 2 && args[0] == "framescale") FrameScale(float.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 3000);
            if (args.Length >= 2 && args[0] == "frameltm") FrameLtm(float.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 3000);
            Dump("结束");
            p.Detach();
        }

        private static void HookStat()
        {
            byte[] b = G.P.ReadBytes(Hooks.F_DO_BULLET_IMPACT, 8);
            Console.WriteLine("target: " + Hex(b));
            if (b[0] != 0xE9) { Console.WriteLine("hook: 未挂载（原始字节）"); return; }
            int rel = BitConverter.ToInt32(b, 1);
            uint cave = (uint)(Hooks.F_DO_BULLET_IMPACT + 5 + rel);
            int mode = G.P.ReadInt32(cave + 0x300);
            int counter = G.P.ReadInt32(cave + 0x304);
            Console.WriteLine("hook: cave=0x" + cave.ToString("X") + " mode=" + mode + " counter=" + counter);
        }

        private static void HookCmd(string what)
        {
            if (what == "on")
            {
                bool ok = Hooks.EnsureBulletHook();
                Console.WriteLine("install=" + ok + " err=" + Hooks.Bullet.Error);
                Console.WriteLine("status: " + Hooks.Bullet.Status());
                uint t = Hooks.Bullet.Target;
                if (t != 0)
                {
                    byte[] b = G.P.ReadBytes(t, 12);
                    Console.WriteLine("target bytes: " + Hex(b));
                }
                Hooks.Bullet.Uninstall();
                Console.WriteLine("uninstall -> status: " + Hooks.Bullet.Status());
                byte[] r = G.P.ReadBytes(Hooks.F_DO_BULLET_IMPACT, 12);
                Console.WriteLine("restored bytes: " + Hex(r));
            }
            else if (what == "fix")
            {
                // 手写回 CWeapon::DoBulletImpact 的原始前 10 字节（VC 1.0 已知值）
                byte[] orig = new byte[] { 0x53, 0x56, 0x57, 0x55, 0x81, 0xEC, 0xA0, 0x01, 0x00, 0x00 };
                IntPtr w;
                bool ok = Native.WriteProcessMemory(G.P.Handle, (IntPtr)(int)Hooks.F_DO_BULLET_IMPACT, orig, orig.Length, out w);
                Native.FlushInstructionCache(G.P.Handle, (IntPtr)(int)Hooks.F_DO_BULLET_IMPACT, (IntPtr)orig.Length);
                Console.WriteLine("fix=" + ok + " bytes: " + Hex(G.P.ReadBytes(Hooks.F_DO_BULLET_IMPACT, 12)));
            }
            else if (what == "off")
            {
                Hooks.Bullet.Uninstall();
                Console.WriteLine("uninstalled. status: " + Hooks.Bullet.Status());
                byte[] b = G.P.ReadBytes(Hooks.F_DO_BULLET_IMPACT, 12);
                Console.WriteLine("target bytes: " + Hex(b));
            }
            else if (what.StartsWith("mode "))
            {
                int m = int.Parse(what.Substring(5));
                Hooks.Bullet.SetMode(m);
                Console.WriteLine("mode=" + m + " counter=" + G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4) + " status: " + Hooks.Bullet.Status());
            }
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] private static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);

        private static void HookLive()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            if (!Hooks.EnsureBulletHook()) { Console.WriteLine("HOOK-FAIL " + Hooks.Bullet.Error); return; }
            Hooks.Bullet.SetMode(8);
            Console.WriteLine("hook: " + Hooks.Bullet.Status());
            ShowWindow(G.P.MainWindow, 9);
            SetForegroundWindow(G.P.MainWindow);
            System.Threading.Thread.Sleep(1200);
            Scm.Init();
            Console.WriteLine("scm ready=" + Scm.Ready + " err=" + Scm.LastError);
            int cnt0 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            Console.WriteLine("counter0=" + cnt0);

            float x, y, z; G.GetPos(out x, out y, out z);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }

            int meH = G.PedHandle(me);
            int[] types = new int[] { 6, 18 };
            foreach (int t in types)
            {
                int h = Scm.CreatePed(t, 7, x + fx * 12f, y + fy * 12f, z);
                Console.WriteLine("spawn type=" + t + " handle=" + h + " ptr=0x" + G.PedFromHandle(h).ToString("X"));
                if (h >= 0)
                {
                    Scm.GiveWeapon(h, 22, 500);
                    Scm.SetAccuracy(h, 100);
                    Scm.KillCharObjective(h, meH);
                }
            }
            for (int i = 0; i < 12; i++)
            {
                System.Threading.Thread.Sleep(500);
                int c = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
                Console.WriteLine("  t=" + ((i + 1) * 0.5f) + "s counter=" + c);
                if (c > 0) break;
            }
            int cnt1 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            Console.WriteLine("RESULT impacts-seen=" + (cnt1 - cnt0));
            Hooks.Bullet.Uninstall();
            Alive("hooklive");
        }

        private static int AmmoTotal()
        {
            uint me = G.PlayerPed();
            if (me == 0) return 0;
            int sum = 0;
            for (int i = 0; i < G.WEAPON_SLOTS; i++)
            {
                uint slot = (uint)(me + G.PED_WEAPONS + i * G.WEAPON_SIZE);
                int type = G.P.ReadInt32(slot + G.WEAP_TYPE);
                if (type <= 0) continue;
                sum += G.P.ReadInt32(slot + G.WEAP_CLIP) + G.P.ReadInt32(slot + G.WEAP_TOTAL);
            }
            return sum;
        }

        private static void HookShot()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            if (!Hooks.EnsureBulletHook()) { Console.WriteLine("HOOK-FAIL " + Hooks.Bullet.Error); return; }
            Hooks.Bullet.SetMode(0);
            Console.WriteLine("hook: " + Hooks.Bullet.Status());
            Scm.Init();

            ShowWindow(G.P.MainWindow, 9);
            SetForegroundWindow(G.P.MainWindow);
            System.Threading.Thread.Sleep(900);
            if (G.PlayerVehicle() != 0)
            {
                PressKey(0x46);            // F = 上车/下车
                System.Threading.Thread.Sleep(1000);
            }
            Console.WriteLine("veh after exit = 0x" + G.PlayerVehicle().ToString("X"));
            G.GiveWeapon(17, 500);
            System.Threading.Thread.Sleep(500);

            float x, y, z; G.GetPos(out x, out y, out z);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }
            float tx = x + fx * 6f, ty = y + fy * 6f;
            int h = Scm.CreatePed(21, 7, tx, ty, z);
            uint ped = G.PedFromHandle(h);
            Console.WriteLine("target handle=" + h + " ptr=0x" + ped.ToString("X"));
            float hp0 = ped == 0 ? -1f : G.P.ReadFloat((uint)(ped + G.PED_HEALTH));
            G.AimCameraAt(me, tx, ty, z + 0.6f);
            System.Threading.Thread.Sleep(500);

            // 阶段一：mode=0x88，只计数（不发爆炸），验证游戏自己调到这里
            Hooks.Bullet.SetMode(0x88);
            int cnt0 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            int ammo0 = AmmoTotal();
            FireClicks(2);
            System.Threading.Thread.Sleep(700);
            int cnt1 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            int ammo1 = AmmoTotal();
            bool alive1 = true;
            try { alive1 = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive1 = false; }
            Console.WriteLine("phase1 counter " + cnt0 + " -> " + cnt1 + "  ammo " + ammo0 + " -> " + ammo1 + "  alive=" + alive1);
            if (!alive1) { Console.WriteLine("GAME-DIED-IN-CAVE"); return; }

            // 阶段二：mode=1，命中点爆炸
            Hooks.Bullet.SetMode(1);
            G.AimCameraAt(me, tx, ty, z + 0.6f);
            System.Threading.Thread.Sleep(200);
            FireClicks(2);
            System.Threading.Thread.Sleep(900);
            float hp1 = ped == 0 ? -1f : G.P.ReadFloat((uint)(ped + G.PED_HEALTH));
            int cnt2 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            Console.WriteLine("phase2 counter=" + cnt2 + "  target hp " + hp0.ToString("F1") + " -> " + hp1.ToString("F1"));
            Hooks.Bullet.SetMode(0);
            Hooks.Bullet.Uninstall();
            Scm.Shutdown();
            Alive("hookshot");
        }

        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        private static void PressKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            System.Threading.Thread.Sleep(60);
            keybd_event(vk, 0, 2, UIntPtr.Zero);
        }

        private static void FireClicks(int n)
        {
            for (int i = 0; i < n; i++)
            {
                mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
                System.Threading.Thread.Sleep(70);
                mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
                System.Threading.Thread.Sleep(350);
            }
        }



        private static void MouseTest()
        {
            ShowWindow(G.P.MainWindow, 9);
            SetForegroundWindow(G.P.MainWindow);
            System.Threading.Thread.Sleep(600);
            float maxx = 0, maxy = 0; float sumx = 0, sumy = 0; int n = 0;
            DateTime end = DateTime.Now.AddSeconds(2.5);
            int sent = 0;
            while (DateTime.Now < end)
            {
                float dx, dy;
                G.GetMouseDelta(out dx, out dy);
                if (Math.Abs(dx) > maxx) maxx = Math.Abs(dx);
                if (Math.Abs(dy) > maxy) maxy = Math.Abs(dy);
                if (Math.Abs(dx) > 0.001f || Math.Abs(dy) > 0.001f) { sumx += dx; sumy += dy; n++; }
                if (sent < 8 && ((int)(DateTime.Now.TimeOfDay.TotalMilliseconds) % 250) < 20)
                {
                    mouse_event(0x0001, 40, 0, 0, IntPtr.Zero);
                    sent++;
                }
                System.Threading.Thread.Sleep(10);
            }
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "mouse samples={0} maxdx={1:F2} maxdy={2:F2} sumx={3:F1} sumy={4:F1} sent={5}", n, maxx, maxy, sumx, sumy, sent));
            uint cam = G.ActiveCam();
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "cam alpha={0:F4} beta={1:F4} veh=0x{2:X}", G.P.ReadFloat((uint)(cam + G.CAM_ALPHA)), G.P.ReadFloat((uint)(cam + G.CAM_BETA)), G.PlayerVehicle()));
        }

        private static void SpawnPick(int model, int type)
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            int before = G.CountPickups(2);
            Scm.Init();
            Console.WriteLine("scm ready=" + Scm.Ready);
            float x, y, z; G.GetPos(out x, out y, out z);
            int h = Scm.Run(0x0213, model, type, x, y, z);
            System.Threading.Thread.Sleep(500);
            int after = G.CountPickups(2);
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine("create_pickup model=" + model + " type=" + type + " ret=" + h + " count " + before + " -> " + after + " alive=" + alive);
            int shown = 0;
            foreach (G.PickupInfo p in G.GetPickupList())
            {
                if (G.Dist2(p.X, p.Y, p.Z, x, y, z) > 3f) continue;
                Console.WriteLine("  near: " + p);
                if (++shown >= 5) break;
            }
            Scm.Shutdown();
        }

        private static void ScaleTest()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            float r0 = G.AxisLen(me, G.ENT_RIGHT), u0 = G.AxisLen(me, G.ENT_UP);
            Feat.BodyScale = 2.0f;
            for (int i = 0; i < 50; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            float r1 = G.AxisLen(me, G.ENT_RIGHT), u1 = G.AxisLen(me, G.ENT_UP);
            Feat.BodyScale = 1.0f;
            for (int i = 0; i < 50; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            float r2 = G.AxisLen(me, G.ENT_RIGHT), u2 = G.AxisLen(me, G.ENT_UP);
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "axis len base={0:F2}/{1:F2}  scaled={2:F2}/{3:F2}  restored={4:F2}/{5:F2}  alive={6}", r0, u0, r1, u1, r2, u2, alive));
        }

        private static void AimTest()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            Scm.Init();
            float x, y, z; G.GetPos(out x, out y, out z);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }
            // 侧前方 6 米处刷一个敌对行人
            int h = Scm.CreatePed(18, 7, x + fx * 4f - fy * 5f, y + fy * 4f + fx * 5f, z);
            uint ped = G.PedFromHandle(h);
            Scm.KillCharObjective(h, G.PedHandle(me));
            Console.WriteLine("target handle=" + h + " ptr=0x" + ped.ToString("X"));
            uint cam = G.ActiveCam();
            float b0 = G.P.ReadFloat((uint)(cam + G.CAM_BETA));
            bool oldAim = Feat.AimLock;
            Feat.AimLock = false; Feat.AimAlways = true;
            for (int i = 0; i < 20; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            float b1 = G.P.ReadFloat((uint)(cam + G.CAM_BETA));
            Feat.AimAlways = false; Feat.AimLock = oldAim;
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "cam beta {0:F4} -> {1:F4}  (delta {2:F4})", b0, b1, b1 - b0));
            Scm.Shutdown();
        }

        private static void PierceTest()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            float x, y, z; G.GetPos(out x, out y, out z);
            uint org = G.Alloc(12), tgt = G.Alloc(12), col = G.Alloc(0x100), ent = G.Alloc(4);
            for (int i = 0; i < 0x100; i += 4) G.P.WriteInt32(col + (uint)i, 0);
            G.P.WriteVector(org, x, y, z + 1.0f);
            G.P.WriteVector(tgt, x, y + 30.0f, z + 1.0f);
            int r0 = G.P.Call(Hooks.F_PROCESS_LINE, 0, org, tgt, col, ent, 1u, 1u, 1u, 1u, 0u, 0u, 0u);
            Hooks.SetPierceMode(true);
            Hooks.PierceFiring(true);
            int r1 = G.P.Call(Hooks.F_PROCESS_LINE, 0, org, tgt, col, ent, 1u, 1u, 1u, 1u, 0u, 0u, 0u);
            Hooks.PierceFiring(false);
            Hooks.SetPierceMode(false);
            int r2 = G.P.Call(Hooks.F_PROCESS_LINE, 0, org, tgt, col, ent, 1u, 1u, 1u, 1u, 0u, 0u, 0u);
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine("pierce test: baseline(hit?)=" + (r0 & 0xFF) + "  piercing(hit?)=" + (r1 & 0xFF) + "  restored(hit?)=" + (r2 & 0xFF) + "  alive=" + alive);
            G.Free(org); G.Free(tgt); G.Free(col); G.Free(ent);
        }

        private static void HoldKey(byte vk, bool down)
        {
            keybd_event(vk, 0, down ? 0u : 2u, UIntPtr.Zero);
        }

        private static void FlyTest()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            Feat.FlyMode = true;
            Feat.CaptureFlyPoint();
            float x0, y0, z0; G.GetPos(out x0, out y0, out z0);
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "start {0:F2},{1:F2},{2:F2} veh=0x{3:X}", x0, y0, z0, G.PlayerVehicle()));

            HoldKey(0x57, true);                         // W
            for (int i = 0; i < 50; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            HoldKey(0x57, false);
            float x1, y1, z1; G.GetPos(out x1, out y1, out z1);
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "after W 1s   {0:F2},{1:F2},{2:F2}  dz={3:F2}", x1, y1, z1, z1 - z0));

            HoldKey(0x20, true);                         // Space
            for (int i = 0; i < 30; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            HoldKey(0x20, false);
            float x2, y2, z2; G.GetPos(out x2, out y2, out z2);
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "after Space {0:F2},{1:F2},{2:F2}  dz={3:F2}", x2, y2, z2, z2 - z1));

            for (int i = 0; i < 50; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }   // 全松开，悬停
            float x3, y3, z3; G.GetPos(out x3, out y3, out z3);
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "hover 1s     {0:F2},{1:F2},{2:F2}  dz={3:F2}", x3, y3, z3, z3 - z2));
            Feat.FlyMode = false;
        }

        private static void MouseCmd()
        {
            float dx, dy;
            G.GetMouseDelta(out dx, out dy);
            uint cam = G.ActiveCam();
            float a = G.P.ReadFloat((uint)(cam + G.CAM_ALPHA));
            float b = G.P.ReadFloat((uint)(cam + G.CAM_BETA));
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "mouse dx={0:F3} dy={1:F3}   cam alpha={2:F4} beta={3:F4}  veh=0x{4:X}", dx, dy, a, b, G.PlayerVehicle()));
        }

        private static void StatCmd(string[] a)
        {
            Console.WriteLine("kills=" + G.GetStat(G.STAT_PEOPLE_KILLED) + " cars=" + G.GetStat(G.STAT_CARS_EXPLODED) + " hits=" + G.GetStat(G.STAT_BULLETS_HIT));
            if (a.Length >= 3)
            {
                int k = int.Parse(a[1]), c = int.Parse(a[2]);
                G.SetStat(G.STAT_PEOPLE_KILLED, k);
                G.SetStat(G.STAT_CARS_EXPLODED, c);
                Console.WriteLine("written -> kills=" + G.GetStat(G.STAT_PEOPLE_KILLED) + " cars=" + G.GetStat(G.STAT_CARS_EXPLODED));
            }
        }

        private static void CallTest()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            if (!Hooks.EnsureBulletHook()) { Console.WriteLine("HOOK-FAIL " + Hooks.Bullet.Error); return; }
            Scm.Init();

            uint weapon = G.Alloc(0x20);
            uint v1 = G.Alloc(12), v2 = G.Alloc(12), col = G.Alloc(0x100);
            G.P.WriteInt32(weapon + 0, 17);      // CWeapon::m_eWeaponType = colt45
            G.P.WriteInt32(weapon + 4, 0);
            G.P.WriteInt32(weapon + 8, 30);
            G.P.WriteInt32(weapon + 0xC, 500);
            for (int i = 0; i < 0x100; i += 4) G.P.WriteInt32(col + (uint)i, 0);

            float x, y, z; G.GetPos(out x, out y, out z);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }
            float tx = x + fx * 5f, ty = y + fy * 5f;
            int h = Scm.CreatePed(21, 7, tx, ty, z);
            uint ped = G.PedFromHandle(h);
            Console.WriteLine("target handle=" + h + " ptr=0x" + ped.ToString("X"));
            if (ped == 0) { Hooks.Bullet.Uninstall(); return; }
            G.P.WriteVector(v1, x, y, z + 1.0f);
            G.P.WriteVector(v2, tx, ty, z + 1.0f);

            Hooks.Bullet.SetMode(0x88);
            int c0 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            float hp0 = G.P.ReadFloat((uint)(ped + G.PED_HEALTH));
            G.P.Call(Hooks.F_DO_BULLET_IMPACT, weapon, me, ped, v1, v2, col, 0u, 0u);
            System.Threading.Thread.Sleep(500);
            int c1 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            float hp1 = G.P.ReadFloat((uint)(ped + G.PED_HEALTH));
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine("call#1 counter " + c0 + " -> " + c1 + "  hp " + hp0.ToString("F1") + " -> " + hp1.ToString("F1") + "  alive=" + alive);

            if (alive)
            {
                Hooks.Bullet.SetMode(1);
                G.P.Call(Hooks.F_DO_BULLET_IMPACT, weapon, me, ped, v1, v2, col, 0u, 0u);
                System.Threading.Thread.Sleep(700);
                int c2 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
                float hp2 = G.P.ReadFloat((uint)(ped + G.PED_HEALTH));
                try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
                Console.WriteLine("call#2 counter " + c1 + " -> " + c2 + "  hp " + hp1.ToString("F1") + " -> " + hp2.ToString("F1") + "  alive=" + alive);
            }

            Hooks.Bullet.SetMode(0);
            Hooks.Bullet.Uninstall();
            G.Free(weapon); G.Free(v1); G.Free(v2); G.Free(col);
            Scm.Shutdown();
            Alive("calltest");
        }

        /// <summary>
        /// 传送枪/删除枪/车辆枪链路测试：生成目标 → 用 0x40 模式调一次 DoBulletImpact，
        /// 让 cave 记录命中，再由主程序 tick（修改器里开启对应枪）执行。
        /// </summary>
        private static void GunTest(string mode)
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            bool wasInstalled = Hooks.Bullet.Installed;
            if (!Hooks.EnsureBulletHook()) { Console.WriteLine("HOOK-FAIL " + Hooks.Bullet.Error); return; }
            int oldMode = G.P.ReadInt32(Hooks.Bullet.ModeAddr);
            Scm.Init();
            uint weapon = G.Alloc(0x20), v1 = G.Alloc(12), v2 = G.Alloc(12), col = G.Alloc(0x100);
            G.P.WriteInt32(weapon + 0, 17); G.P.WriteInt32(weapon + 4, 0);
            G.P.WriteInt32(weapon + 8, 30); G.P.WriteInt32(weapon + 0xC, 500);
            for (int i = 0; i < 0x100; i += 4) G.P.WriteInt32(col + (uint)i, 0);

            float x, y, z; G.GetPos(out x, out y, out z);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0f; fy = 1f; } else { fx /= len; fy /= len; }
            float tx = x + fx * 6f, ty = y + fy * 6f, tz = z;
            uint target = 0;
            if (mode == "car")
            {
                Console.WriteLine("[guntest] spawn car: " + G.SpawnVehicle(135, false));
                System.Threading.Thread.Sleep(800);
                target = G.NearestVehicle(40f);
                if (target != 0) { tx = G.P.ReadFloat(target + G.ENT_POS); ty = G.P.ReadFloat(target + G.ENT_POS + 4); tz = G.P.ReadFloat(target + G.ENT_POS + 8); }
            }
            else
            {
                int h = Scm.CreatePed(21, 7, tx, ty, tz);
                target = G.PedFromHandle(h);
            }
            if (target == 0) { Console.WriteLine("[guntest] no target"); Hooks.Bullet.SetMode(oldMode); if (!wasInstalled) Hooks.Bullet.Uninstall(); G.Free(weapon); G.Free(v1); G.Free(v2); G.Free(col); Scm.Shutdown(); return; }
            Console.WriteLine("[guntest] mode=" + mode + " target=0x" + target.ToString("X") + " type=" + (G.P.ReadByte(target + 0x44) & 7) + " targetPos=" + tx.ToString("F2") + "," + ty.ToString("F2") + "," + tz.ToString("F2"));
            Console.WriteLine("[guntest] playerPos=" + x.ToString("F2") + "," + y.ToString("F2") + "," + z.ToString("F2") + " flag47=0x" + G.P.ReadByte(target + 0x47).ToString("X2") + " targetHp=" + G.P.ReadFloat(target + G.PED_HEALTH).ToString("F1"));
            G.P.WriteVector(v1, x, y, z + 1.0f);
            G.P.WriteVector(v2, tx, ty, tz + 1.0f);
            int seq0 = Hooks.BulletHitSeq();
            Hooks.Bullet.SetMode(0x40);
            G.P.Call(Hooks.F_DO_BULLET_IMPACT, weapon, me, target, v1, v2, col, 0u, 0u);
            System.Threading.Thread.Sleep(1500);
            int seq1 = Hooks.BulletHitSeq();
            uint ent = Hooks.BulletHitEntity();
            float hx, hy, hz; Hooks.BulletHitPoint(out hx, out hy, out hz);
            Console.WriteLine("[guntest] seq " + seq0 + " -> " + seq1 + " recEnt=0x" + ent.ToString("X") + " point=" + hx.ToString("F2") + "," + hy.ToString("F2") + "," + hz.ToString("F2"));
            float px, py, pz; G.GetPos(out px, out py, out pz);
            Console.WriteLine("[guntest] after: playerPos=" + px.ToString("F2") + "," + py.ToString("F2") + "," + pz.ToString("F2") + " targetFlag47=0x" + G.P.ReadByte(target + 0x47).ToString("X2") + " targetHp=" + G.P.ReadFloat(target + G.PED_HEALTH).ToString("F1"));
            if (mode == "car")
            {
                float vx = G.P.ReadFloat(target + G.ENT_POS), vy = G.P.ReadFloat(target + G.ENT_POS + 4), vz = G.P.ReadFloat(target + G.ENT_POS + 8);
                float dx = vx - px, dy = vy - py, dz = vz - pz;
                Console.WriteLine("[guntest] carPos=" + vx.ToString("F2") + "," + vy.ToString("F2") + "," + vz.ToString("F2") + " distToPlayer=" + Math.Sqrt(dx * dx + dy * dy + dz * dz).ToString("F2"));
            }
            Hooks.Bullet.SetMode(oldMode);
            if (!wasInstalled) Hooks.Bullet.Uninstall();
            G.Free(weapon); G.Free(v1); G.Free(v2); G.Free(col);
            Scm.Shutdown();
            Alive("guntest");
        }

        private static void CaveTest()
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            if (!Hooks.EnsureBulletHook()) { Console.WriteLine("HOOK-FAIL " + Hooks.Bullet.Error); return; }
            Hooks.Bullet.SetMode(0);
            Scm.Init();
            Console.WriteLine("cave=0x" + Hooks.Bullet.Cave.ToString("X") + " modeAddr=0x" + Hooks.Bullet.ModeAddr.ToString("X"));

            float x, y, z; G.GetPos(out x, out y, out z);
            byte[] fb = G.P.ReadBytes((uint)(me + G.ENT_FWD), 8);
            float fx = BitConverter.ToSingle(fb, 0), fy = BitConverter.ToSingle(fb, 4);
            float len = (float)Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.01f) { fx = 0; fy = 1; } else { fx /= len; fy /= len; }
            float tx = x + fx * 4f, ty = y + fy * 4f;
            int h = Scm.CreatePed(21, 7, tx, ty, z);
            uint ped = G.PedFromHandle(h);
            uint pt = G.Alloc(12);
            G.P.WriteVector(pt, tx, ty, z + 0.4f);
            Console.WriteLine("target handle=" + h + " ptr=0x" + ped.ToString("X") + " pt=0x" + pt.ToString("X"));
            float hp0 = ped == 0 ? -1f : G.P.ReadFloat((uint)(ped + G.PED_HEALTH));

            // 阶段一：只计数
            Hooks.Bullet.SetMode(0x88);
            int c0 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            G.P.Call(Hooks.Bullet.Cave, 0, me, ped, pt, pt, 0u, 0u, 0u);
            System.Threading.Thread.Sleep(200);
            int c1 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            Console.WriteLine("stage1 counter " + c0 + " -> " + c1);

            // 阶段二：计数 + 爆炸
            Hooks.Bullet.SetMode(0x89);
            G.P.Call(Hooks.Bullet.Cave, 0, me, ped, pt, pt, 0u, 0u, 0u);
            System.Threading.Thread.Sleep(900);
            int c2 = G.P.ReadInt32(Hooks.Bullet.ModeAddr + 4);
            float hp1 = ped == 0 ? -1f : G.P.ReadFloat((uint)(ped + G.PED_HEALTH));
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine("stage2 counter " + c1 + " -> " + c2 + "  hp " + hp0.ToString("F1") + " -> " + hp1.ToString("F1") + "  alive=" + alive);

            Hooks.Bullet.SetMode(0);
            Hooks.Bullet.Uninstall();
            G.Free(pt);
            Scm.Shutdown();
            Alive("cavetest");
        }

        private static void ScmTest()
        {
            Scm.Init();
            Console.WriteLine("scm ready=" + Scm.Ready + " cmd=0x" + Scm.CmdAddr.ToString("X") + " script=0x" + Scm.ScriptAddr.ToString("X"));
            TryPed("before-hook");
            bool ok = Hooks.EnsureBulletHook();
            Console.WriteLine("install=" + ok + " err=" + Hooks.Bullet.Error + " cave=0x" + Hooks.Bullet.Cave.ToString("X"));
            Scm.Shutdown(); Scm.Init();
            Console.WriteLine("scm2 cmd=0x" + Scm.CmdAddr.ToString("X"));
            TryPed("after-hook");
            Hooks.Bullet.SetMode(0);
            for (int i = 0; i < 4; i++)
            {
                System.Threading.Thread.Sleep(1000);
                bool alive = false;
                try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { }
                Console.WriteLine("alive t=" + (i + 1) + "s " + alive);
                if (!alive) break;
            }
            Hooks.Bullet.Uninstall();
            Scm.Shutdown();
        }

        private static void TryPed(string tag)
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine(tag + " no ped"); return; }
            float x, y, z; G.GetPos(out x, out y, out z);
            int h = Scm.CreatePed(21, 7, x + 2f, y, z);
            Console.WriteLine(tag + " CreatePed handle=" + h);
            if (h >= 0) { Scm.DeletePed(h); Console.WriteLine(tag + " deleted"); }
        }

        private static void GatherCheck(int kind)
        {
            int moved;
            Console.WriteLine(G.GatherPickups(kind, out moved));
            Console.WriteLine("weapons=" + G.CountPickups(0) + " packages=" + G.CountPickups(1));
            int shown = 0;
            foreach (G.PickupInfo p in G.GetPickupList())
            {
                bool want = (kind == 0 && p.KindName == "武器")
                         || (kind == 1 && p.KindName == "包裹")
                         || (kind == 2 && (p.KindName == "武器" || p.KindName == "包裹"));
                if (!want) continue;
                float ox = 0, oy = 0, oz = 0;
                if (p.Object != 0)
                {
                    ox = G.P.ReadFloat((uint)(p.Object + G.ENT_POS));
                    oy = G.P.ReadFloat((uint)(p.Object + G.ENT_POS + 4));
                    oz = G.P.ReadFloat((uint)(p.Object + G.ENT_POS + 8));
                }
                Console.WriteLine(string.Format("  #{0} {1} struct=({2:F1},{3:F1},{4:F1}) object=({5:F1},{6:F1},{7:F1})",
                    p.Index, p.KindName, p.X, p.Y, p.Z, ox, oy, oz));
                if (++shown >= 3) break;
            }
        }

        private static void WushuangCheck()
        {
            uint me = G.PlayerPed(); uint veh = G.PlayerVehicle();
            Console.WriteLine("me=0x" + me.ToString("X") + " veh=0x" + veh.ToString("X"));
            Console.WriteLine("pickups: weapons=" + G.CountPickups(0) + " packages=" + G.CountPickups(1) + " all=" + G.GetPickupList().Count);
            if (veh != 0)
            {
                float x, y, z;
                G.GetVelocity(veh, out x, out y, out z);
                Console.WriteLine(string.Format("veh speed before = {0:F3}", Math.Sqrt(x * x + y * y)));
                bool ok = G.NosPush(veh, 0.10f, 2.0f);
                System.Threading.Thread.Sleep(50);
                G.GetVelocity(veh, out x, out y, out z);
                Console.WriteLine(string.Format("nos push={0}  veh speed after = {1:F3}", ok, Math.Sqrt(x * x + y * y)));
                Alive("nos");
            }
            Console.WriteLine("bring: " + G.BringVehicle()); Alive("bring");
            int moved;
            Console.WriteLine("gather weapons: " + G.GatherPickups(0, out moved)); Alive("gather-w");
            Console.WriteLine("gather packages: " + G.GatherPickups(1, out moved)); Alive("gather-p");
        }

        private static void PickCsv()
        {
            for (int i = 0; i < 336; i++)
            {
                byte[] b = G.P.ReadBytes((uint)(0x945D30 + i * 0x34), 0x34);
                Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0},{1:F2},{2:F2},{3:F2},{4},{5}", i, BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4),
                    BitConverter.ToSingle(b, 8), BitConverter.ToUInt16(b, 0x22), BitConverter.ToUInt16(b, 0x2E)));
            }
        }

        private static void PickMap(int from, int to)
        {
            uint baseA = 0x945D30; int size = 0x34;
            for (int i = from; i <= to && i < 336; i++)
            {
                byte[] b = G.P.ReadBytes((uint)(baseA + i * size), size);
                float x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8);
                string tail = "";
                for (int o = 0x10; o < size; o += 4) tail += BitConverter.ToUInt32(b, o).ToString("X8") + " ";
                Console.WriteLine(string.Format("{0,3} {1,8:F1} {2,8:F1} {3,6:F1} type={4} m22={5} m24={6} | {7}", i, x, y, z,
                    BitConverter.ToUInt16(b, 0x2E), BitConverter.ToUInt16(b, 0x22), BitConverter.ToUInt16(b, 0x24), tail));
            }
        }

        private static void PickStat()
        {
            uint baseA = 0x945D30; int size = 0x34;
            for (int o = 0x0C; o < size; o += 2)
            {
                System.Collections.Generic.Dictionary<int, int> c = new System.Collections.Generic.Dictionary<int, int>();
                for (int i = 0; i < 336; i++)
                {
                    byte[] b = G.P.ReadBytes((uint)(baseA + i * size), size);
                    int v = BitConverter.ToUInt16(b, o);
                    if (!c.ContainsKey(v)) c[v] = 0;
                    c[v]++;
                }
                if (c.Count <= 12)
                {
                    string s = "";
                    foreach (System.Collections.Generic.KeyValuePair<int, int> kv in c) s += kv.Key + "x" + kv.Value + " ";
                    Console.WriteLine(string.Format("+0x{0:X2} u16 distinct={1}: {2}", o, c.Count, s));
                }
            }
        }

        private static void DumpPickups(int n)
        {
            // CPickups array: 336 entries x 0x34 at 0x945D30 (VC 1.0)
            uint baseA = 0x945D30; int count = 336, size = 0x34;
            int live = 0; int shown = 0;
            for (int i = 0; i < count; i++)
            {
                uint e = (uint)(baseA + i * size);
                byte[] b = G.P.ReadBytes(e, size);
                int model = BitConverter.ToInt32(b, 0x22);
                byte type = b[0x2E]; byte removed = b[0x2F];
                bool isLive = model > 0 && removed == 0;
                if (isLive) live++;
                if (isLive && shown < n)
                {
                    Console.WriteLine(string.Format("#{0} model={1} type={2} removed={3}", i, model, type, removed));
                    Console.WriteLine("   " + Hex(b));
                    for (int o = 0; o + 12 <= size; o += 4)
                    {
                        float x = BitConverter.ToSingle(b, o), y = BitConverter.ToSingle(b, o + 4), z = BitConverter.ToSingle(b, o + 8);
                        if (Math.Abs(x) > 1 && Math.Abs(x) < 2000 && Math.Abs(y) > 1 && Math.Abs(y) < 2000 && z > -50 && z < 400)
                            Console.WriteLine(string.Format("   cand pos @+0x{0:X2} = {1:F2},{2:F2},{3:F2}", o, x, y, z));
                    }
                    shown++;
                }
            }
            Console.WriteLine("live=" + live + "/" + count);
        }

        private static void DumpObjects()
        {
            uint pool = G.P.ReadUInt32(0x94DBE0);
            Console.WriteLine("object pool=0x" + pool.ToString("X"));
            if (pool == 0) return;
            uint objs = G.P.ReadUInt32(pool + 0); uint flags = G.P.ReadUInt32(pool + 4); int sz = G.P.ReadInt32(pool + 8);
            Console.WriteLine("objs=0x" + objs.ToString("X") + " flags=0x" + flags.ToString("X") + " size=" + sz);
            byte[] f = G.P.ReadBytes(flags, Math.Min(sz, 4000));
            int n = 0;
            for (int i = 0; i < f.Length && n < 10; i++)
            {
                if ((f[i] & 0x80) != 0) continue;
                uint o = (uint)(objs + i * 0x1A8);
                int model = G.P.ReadInt16(o + 0x5C);
                float x = G.P.ReadFloat(o + 0x34), y = G.P.ReadFloat(o + 0x38), z = G.P.ReadFloat(o + 0x3C);
                Console.WriteLine(string.Format("obj slot {0} model={1} pos={2:F1},{3:F1},{4:F1}", i, model, x, y, z));
                n++;
            }
        }

        private static void DumpPads()
        {
            // CPad::Pads[0] block - dump two controller states for offset mapping
            Raw(0x7DBCB0, 0x80, "CPad[0]");
        }

        // ---- B2 缩放探针 ----------------------------------------------------
        private static float ReadF(uint a) { return G.P.ReadFloat(a); }

        private static float VecLen(uint a)
        {
            float x = G.P.ReadFloat(a), y = G.P.ReadFloat(a + 4), z = G.P.ReadFloat(a + 8);
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        /// <summary>扫 m_apFrames 里每个 AnimBlendFrameData 的两个帧指针，按 dz 排序找头骨（头骨 dz 最大）。</summary>
        /// <summary>只缩头骨的自检：找到 BONE_head 帧，开大头跑 0.8 秒，读回矩阵长度。</summary>
        /// <summary>自动巡航自检：在真实载具上跑一遍 tick 用的同一套速度写入，看速度字段是否到位。</summary>
        private static void CruiseTest()
        {
            uint v = G.PlayerVehicle();
            if (v == 0) { v = G.NearestVehicle(30f); Console.WriteLine("不在车上，用最近的车测：0x" + v.ToString("X")); }
            if (v == 0) { Console.WriteLine("附近没车"); return; }
            float s0 = G.Speed(v);
            byte[] cf = G.P.ReadBytes((uint)(v + G.ENT_FWD), 8);
            float cfx = BitConverter.ToSingle(cf, 0), cfy = BitConverter.ToSingle(cf, 4);
            float cl = (float)Math.Sqrt(cfx * cfx + cfy * cfy);
            if (cl < 0.01f) { cfx = 0; cfy = 1; } else { cfx /= cl; cfy /= cl; }
            G.SetVelocity(v, cfx * 0.35f, cfy * 0.35f, 0f);
            float s1 = G.Speed(v);
            float x0, y0, z0; G.GetPos(out x0, out y0, out z0);
            Feat.Cruise = true; Feat.CruiseSpeed = 0.35f;
            for (int i = 0; i < 50; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            Feat.Cruise = false;
            float x1, y1, z1; G.GetPos(out x1, out y1, out z1);
            float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
            float moved = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "cruise: speed {0:F3} -> {1:F3} (0.35 expected)  moved {2:F1} m  alive={3}", s0, s1, moved, alive));
        }

        private static void HeadTest(float k)
        {
            uint me = G.PlayerPed();
            if (me == 0) { Console.WriteLine("no ped"); return; }
            uint hf = G.FindHeadFrame(me);
            uint vt = G.P.ReadUInt32(me);
            uint fn = vt >= 0x10000 && vt <= 0xBFFFFFFF ? G.P.ReadUInt32(vt + 12 * 4) : 0;
            Console.WriteLine("head frame=0x" + hf.ToString("X") + "  k=" + k + "  vt=0x" + vt.ToString("X") + " fn=0x" + fn.ToString("X"));
            if (hf == 0) { Console.WriteLine("找不到头骨帧"); return; }
            float l0 = G.AxisLen(hf, 0x10);
            float b0 = G.AxisLen(me, G.ENT_RIGHT);
            Feat.BodyScale = 1f;
            Feat.HeadScale = k;
            for (int i = 0; i < 40; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            float l1 = G.AxisLen(hf, 0x10);
            float b1 = G.AxisLen(me, G.ENT_RIGHT);
            int hits = Hooks.ScaleHits();
            Console.WriteLine("scale installed=" + Hooks.Scale.Installed + " target=0x" + Hooks.Scale.Target.ToString("X") + " err=" + Hooks.Scale.Error);
            Feat.HeadScale = 1f;
            for (int i = 0; i < 30; i++) { Feat.Tick(); System.Threading.Thread.Sleep(20); }
            float l2 = G.AxisLen(hf, 0x10);
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "head len {0:F2} -> {1:F2} -> {2:F2}  body {3:F2} -> {4:F2}  hits={5} alive={6}", l0, l1, l2, b0, b1, hits, alive));
        }

        private static void HeadScan()
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0（还没进世界）"); return; }
            float pz = ReadF(ped + 0x3C);
            Console.WriteLine("ped=0x" + ped.ToString("X") + "  pz=" + pz.ToString("F2"));
            var list = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 18; i++)
            {
                uint p = G.P.ReadUInt32((uint)(ped + 0x1A8 + i * 4));
                if (p < 0x10000 || p > 0xBFFFFFFF) continue;
                for (int half = 0; half < 2; half++)
                {
                    uint fr = G.P.ReadUInt32((uint)(p + 0x10 + half * 0x18));
                    int id = G.P.ReadInt32((uint)(p + 0x14 + half * 0x18));
                    if (fr < 0x10000 || fr > 0xBFFFFFFF) continue;
                    float fz = ReadF(fr + 0x40 + 8);
                    float lz = ReadF(fr + 0x80 + 8);
                    float lr = VecLen(fr + 0x10);
                    list.Add(string.Format("slot{0}.{1} id={2,3} frame=0x{3:X} dz={4,7:F3} ltmz={5,7:F3} len={6:F3}", i, half, id, fr, fz - pz, lz - pz, lr));
                }
            }
            foreach (string s in list) Console.WriteLine("  " + s);
        }

        private static void Frames()
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[frames] ped=0x" + ped.ToString("X"));
            if (ped == 0) { Console.WriteLine("ped=0（还没进世界）"); return; }
            float px = ReadF(ped + 0x34), py = ReadF(ped + 0x38), pz = ReadF(ped + 0x3C);
            Console.WriteLine(string.Format("ped pos = {0:F2},{1:F2},{2:F2}", px, py, pz));
            Console.WriteLine("ped matrix lengths: right=" + VecLen(ped + 0x04).ToString("F3")
                + " fwd=" + VecLen(ped + 0x14).ToString("F3")
                + " up=" + VecLen(ped + 0x24).ToString("F3"));
            uint rw = G.P.ReadUInt32(ped + 0x4C);
            Console.WriteLine("m_pRwObject(0x4C)=0x" + rw.ToString("X"));
            Raw(ped + 0x1A8, 0x4C, "m_apFrames[18]");
            int found = 0;
            for (uint off = 0; off < 0x800; off += 4)
            {
                uint v = G.P.ReadUInt32(ped + off);
                if (v < 0x10000 || v > 0xBFFFFFFF) continue;
                float lr = VecLen(v + 0x10), lf = VecLen(v + 0x20), lu = VecLen(v + 0x30);
                if (lr > 0.9f && lr < 1.1f && lf > 0.9f && lf < 1.1f && lu > 0.9f && lu < 1.1f)
                {
                    float fx = ReadF(v + 0x40), fy = ReadF(v + 0x44), fz = ReadF(v + 0x48);
                    uint parent = G.P.ReadUInt32(v + 0x94);
                    Console.WriteLine(string.Format("  [0x{0:X3}] -> 0x{1:X} frame pos=({2:F2},{3:F2},{4:F2}) dz={5:F2} parent=0x{6:X}",
                        off, v, fx, fy, fz, fz - pz, parent));
                    found++;
                }
            }
            Console.WriteLine("frame-like pointers found=" + found);
        }

        /// <summary>用 CTimer::m_snTimeInMilliseconds 是否前进判断「游戏是否在跑」（暂停时停走）。</summary>
        private static void TickProbe()
        {
            uint ped = G.PlayerPed();
            int m0 = G.GetMinute(), h0 = G.GetHour();
            uint t0 = G.P.ReadUInt32(G.TIME_MS);
            uint l0 = G.P.ReadUInt32(G.CLOCK_LAST_TICK);
            Thread.Sleep(1500);
            int m1 = G.GetMinute(), h1 = G.GetHour();
            uint t1 = G.P.ReadUInt32(G.TIME_MS);
            uint l1 = G.P.ReadUInt32(G.CLOCK_LAST_TICK);
            long dt = (long)t1 - (long)t0;
            bool running = dt > 500 && dt < 100000;
            Console.WriteLine("[tick] clock " + h0 + ":" + m0 + " -> " + h1 + ":" + m1 + "  timeMs " + t0 + " -> " + t1 + " (dt=" + dt + ")  clockLast " + l0 + " -> " + l1 + "  ped=0x" + ped.ToString("X"));
            Console.WriteLine("[tick] verdict=" + (running ? "RUNNING" : "PAUSED"));
        }

        /// <summary>扫 exe 里所有 "mov reg,[ecx+0x4C]" 编码，列出地址与函数首部供人工核对。</summary>
        private static void ScanU()
        {
            uint start = 0x401000, end = 0x6F0000;
            int chunk = 0x10000;
            int hits = 0;
            for (uint a = start; a < end; a += (uint)(chunk - 8))
            {
                byte[] b = G.P.ReadBytes(a, chunk);
                for (int i = 0; i + 7 < b.Length; i++)
                {
                    bool hit = false;
                    if (b[i] == 0x8B && (b[i + 1] & 0xC7) == 0x41 && b[i + 2] == 0x4C) hit = true;          // mov r32,[ecx+4C]
                    else if (b[i] == 0x8B && (b[i + 1] & 0xC7) == 0x81 && b[i + 2] == 0x4C && b[i + 3] == 0 && b[i + 4] == 0 && b[i + 5] == 0) hit = true;  // disp32
                    else if (b[i] == 0x83 && b[i + 1] == 0x79 && b[i + 2] == 0x4C) hit = true;              // cmp dword [ecx+4C],imm8
                    else if (b[i] == 0x39 && (b[i + 1] & 0xC7) == 0x41 && b[i + 2] == 0x4C) hit = true;     // cmp [ecx+4C],r32
                    if (!hit) continue;
                    uint addr = a + (uint)i;
                    Console.WriteLine("--- hit @0x" + addr.ToString("X") + "  " + Hex(new byte[] { b[i], b[i + 1], b[i + 2], b[i + 3] }));
                    hits++;
                }
            }
            Console.WriteLine("scanu hits=" + hits);
        }

        /// <summary>在 exe 代码段扫指定字节串（分组间允许用点号分隔），打印命中地址与周边字节。</summary>
        private static void ScanPat(string hex)
        {
            string clean = hex.Replace(" ", "").Replace("-", "");
            if (clean.Length < 2 || (clean.Length & 1) != 0) { Console.WriteLine("字节串格式不对"); return; }
            byte[] pat = new byte[clean.Length / 2];
            for (int i = 0; i < pat.Length; i++) pat[i] = Convert.ToByte(clean.Substring(i * 2, 2), 16);
            uint start = 0x401000, end = 0x6F0000;
            int chunk = 0x10000, hits = 0;
            for (uint a = start; a < end; a += (uint)(chunk - pat.Length))
            {
                byte[] b = G.P.ReadBytes(a, chunk);
                for (int i = 0; i + pat.Length <= b.Length; i++)
                {
                    bool ok = true;
                    for (int j = 0; j < pat.Length; j++) if (b[i + j] != pat[j]) { ok = false; break; }
                    if (!ok) continue;
                    uint addr = a + (uint)i;
                    Console.WriteLine("--- hit @0x" + addr.ToString("X") + "  " + Hex(new byte[] { }));
                    Raw(addr, 48, "ctx");
                    hits++;
                    if (hits >= 12) { Console.WriteLine("scanpat hits=" + hits + " (capped)"); return; }
                }
            }
            Console.WriteLine("scanpat hits=" + hits);
        }

        private static void VtDump()
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[vtdump] ped=0x" + ped.ToString("X"));
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint vt = G.P.ReadUInt32(ped);
            Console.WriteLine("vtable=0x" + vt.ToString("X"));
            for (int i = 0; i < 0x60; i++)
            {
                uint fn = G.P.ReadUInt32((uint)(vt + i * 4));
                if (fn < 0x401000 || fn > 0xBFFFFF) { Console.WriteLine("  [" + i + "] 0x" + fn.ToString("X")); continue; }
                byte[] h = G.P.ReadBytes(fn, 8);
                Console.WriteLine("  [" + i + "] 0x" + fn.ToString("X") + "  " + Hex(h));
            }
        }

        /// <summary>把 ped 矩阵三条基向量按 k 缩放（写一次），采样看游戏多久覆盖。</summary>
        private static void MatWrite(float k, int mode)
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[matwrite] ped=0x" + ped.ToString("X") + " k=" + k);
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint[] bas = new uint[] { ped + 0x04, ped + 0x14, ped + 0x24 };
            for (int i = 0; i < 3; i++)
            {
                float x = ReadF(bas[i]), y = ReadF(bas[i] + 4), z = ReadF(bas[i] + 8);
                G.P.WriteVector(bas[i], x * k, y * k, z * k);
            }
            Console.WriteLine("written; lengths now " + VecLen(bas[0]).ToString("F3") + "/" + VecLen(bas[1]).ToString("F3") + "/" + VecLen(bas[2]).ToString("F3"));
            int[] waits = new int[] { 5, 30, 60, 200, 500 };
            foreach (int w in waits)
            {
                Thread.Sleep(w);
                Console.WriteLine("  +" + w + "ms: " + VecLen(bas[0]).ToString("F3") + "/" + VecLen(bas[1]).ToString("F3") + "/" + VecLen(bas[2]).ToString("F3"));
            }
            if (mode == 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = ReadF(bas[i]), y = ReadF(bas[i] + 4), z = ReadF(bas[i] + 8);
                    G.P.WriteVector(bas[i], x / k, y / k, z / k);
                }
                Console.WriteLine("restored; lengths " + VecLen(bas[0]).ToString("F3") + "/" + VecLen(bas[1]).ToString("F3") + "/" + VecLen(bas[2]).ToString("F3"));
            }
        }

        private static string Hex(byte[] b)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("X2")).Append(' ');
            return sb.ToString();
        }

        /// <summary>dump ped 的 clump（m_pRwObject）与 AnimBlendFrameData 结构，寻找 RwFrame 指针。</summary>
        private static void Clump()
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint rw = G.P.ReadUInt32(ped + 0x4C);
            Console.WriteLine("m_pRwObject=0x" + rw.ToString("X"));
            if (rw < 0x10000 || rw > 0xBFFFFFFF) { Console.WriteLine("不是指针"); return; }
            Raw(rw, 0x80, "clump");
            for (int i = 0; i < 18; i++)
            {
                uint f = G.P.ReadUInt32((uint)(ped + 0x1A8 + i * 4));
                if (f < 0x10000 || f > 0xBFFFFFFF) continue;
                Console.WriteLine("---- m_apFrames[" + i + "] = 0x" + f.ToString("X"));
                Raw(f, 0x40, "AnimBlendFrameData[" + i + "]");
                if (i >= 6) break;
            }
        }

        /// <summary>20ms 循环把 ped 矩阵基向量归一化到 k（幂等），持续 seconds 秒后恢复 1.0。</summary>
        private static void MatLoop(float k, int seconds)
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[matloop] ped=0x" + ped.ToString("X") + " k=" + k + " sec=" + seconds);
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint[] bas = new uint[] { ped + 0x04, ped + 0x14, ped + 0x24 };
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            int writes = 0;
            while (DateTime.UtcNow < end)
            {
                for (int i = 0; i < 3; i++)
                {
                    float l = VecLen(bas[i]);
                    if (l < 0.0001f) continue;
                    float f = k / l;
                    if (Math.Abs(f - 1f) < 0.001f) continue;
                    float x = ReadF(bas[i]), y = ReadF(bas[i] + 4), z = ReadF(bas[i] + 8);
                    G.P.WriteVector(bas[i], x * f, y * f, z * f);
                    writes++;
                }
                Thread.Sleep(20);
            }
            for (int i = 0; i < 3; i++)
            {
                float l = VecLen(bas[i]);
                if (l < 0.0001f) continue;
                float f = 1f / l;
                float x = ReadF(bas[i]), y = ReadF(bas[i] + 4), z = ReadF(bas[i] + 8);
                G.P.WriteVector(bas[i], x * f, y * f, z * f);
            }
            Console.WriteLine("[matloop] done writes=" + writes + " restored lengths=" + VecLen(bas[0]).ToString("F3") + "/" + VecLen(bas[1]).ToString("F3") + "/" + VecLen(bas[2]).ToString("F3"));
        }

        // ---- 硬件断点：找出谁在读实体矩阵 ----
        [DllImport("kernel32.dll")] private static extern bool DebugActiveProcess(int pid);
        [DllImport("kernel32.dll")] private static extern bool DebugActiveProcessStop(int pid);
        [DllImport("kernel32.dll")] private static extern bool WaitForDebugEvent(IntPtr ev, uint ms);
        [DllImport("kernel32.dll")] private static extern bool ContinueDebugEvent(int pid, int tid, uint status);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(uint access, bool inherit, int tid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] private static extern uint SuspendThread(IntPtr h);
        [DllImport("kernel32.dll")] private static extern uint ResumeThread(IntPtr h);
        [DllImport("kernel32.dll")] private static extern bool GetThreadContext(IntPtr h, IntPtr ctx);
        [DllImport("kernel32.dll")] private static extern bool SetThreadContext(IntPtr h, IntPtr ctx);

        private const int CTX_SIZE = 0x2CC;
        private const uint DBG_CONTINUE = 0x00010002;
        private const uint DBG_EXCEPTION_NOT_HANDLED = 0x80010001;

        private static bool SetHwBpOnThread(int tid, uint addr, uint dr7)
        {
            IntPtr h = OpenThread(0x1FFFFF, false, tid);
            if (h == IntPtr.Zero) { Console.WriteLine("  [bp] OpenThread(" + tid + ") 失败 " + Marshal.GetLastWin32Error()); return false; }
            IntPtr ctx = Marshal.AllocHGlobal(CTX_SIZE);
            for (int i = 0; i < CTX_SIZE; i++) Marshal.WriteByte(ctx, i, 0);
            Marshal.WriteInt32(ctx, 0, 0x00010010);          // CONTEXT_DEBUG_REGISTERS
            bool ok = false;
            if (GetThreadContext(h, ctx))
            {
                if (dr7 != 0)
                {
                    Marshal.WriteInt32(ctx, 4, (int)addr);    // Dr0
                    Marshal.WriteInt32(ctx, 0x18, (int)dr7);
                }
                else Marshal.WriteInt32(ctx, 0x18, 0);
                ok = SetThreadContext(h, ctx);
                if (!ok) Console.WriteLine("  [bp] SetThreadContext(" + tid + ") 失败 " + Marshal.GetLastWin32Error());
            }
            else Console.WriteLine("  [bp] GetThreadContext(" + tid + ") 失败 " + Marshal.GetLastWin32Error());
            Marshal.FreeHGlobal(ctx);
            CloseHandle(h);
            return ok;
        }

        /// <summary>硬件断点挂在 addr 上（mode 3=读写 1=只写），收集触发指令与调用方。</summary>
        private static void HwBp(uint addr, int ms, int mode)
        {
            uint dr7 = mode == 1 ? 0x000C0001u : 0x000F0001u;   // L0=1, LEN0=4, RW0=写/读写
            IntPtr ev = Marshal.AllocHGlobal(256);
            var seen = new System.Collections.Generic.Dictionary<uint, string>();
            var order = new System.Collections.Generic.List<uint>();
            bool attached = DebugActiveProcess(G.P.Pid);
            Console.WriteLine("[hwbpr] addr=0x" + addr.ToString("X") + " DebugActiveProcess=" + attached);
            if (!attached) { Console.WriteLine("DebugActiveProcess 失败: " + Marshal.GetLastWin32Error()); return; }
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            int events = 0, steps = 0;
            IntPtr ctx = Marshal.AllocHGlobal(CTX_SIZE);
            while (DateTime.UtcNow < end && order.Count < 24)
            {
                if (!WaitForDebugEvent(ev, 50)) continue;
                events++;
                uint code = (uint)Marshal.ReadInt32(ev, 0);
                int pid = Marshal.ReadInt32(ev, 4);
                int tid = Marshal.ReadInt32(ev, 8);
                if (code == 3)            // CREATE_THREAD_DEBUG_EVENT
                {
                    bool armed = SetHwBpOnThread(tid, addr, dr7);
                    Console.WriteLine("  [bp] thread " + tid + " armed=" + armed);
                    ContinueDebugEvent(pid, tid, DBG_CONTINUE);
                }
                else if (code == 1)       // EXCEPTION_DEBUG_EVENT
                {
                    uint exCode = (uint)Marshal.ReadInt32(ev, 12);
                    uint exAddr = (uint)Marshal.ReadInt32(ev, 24);
                    if (exCode == 0x80000004 || exCode == 0x80000003)
                    {
                        steps++;
                        string callers = StackCallers(tid, ctx);
                        string cur;
                        if (seen.TryGetValue(exAddr, out cur)) seen[exAddr] = cur + " | " + callers;
                        else { seen[exAddr] = callers; order.Add(exAddr); }
                        ContinueDebugEvent(pid, tid, DBG_CONTINUE);
                    }
                    else
                    {
                        Console.WriteLine("  异常 code=0x" + exCode.ToString("X") + " addr=0x" + exAddr.ToString("X"));
                        ContinueDebugEvent(pid, tid, DBG_EXCEPTION_NOT_HANDLED);
                    }
                }
                else
                {
                    ContinueDebugEvent(pid, tid, DBG_CONTINUE);
                }
            }
            Marshal.FreeHGlobal(ctx);
            // 清断点
            System.Diagnostics.Process gp = System.Diagnostics.Process.GetProcessById(G.P.Pid);
            foreach (System.Diagnostics.ProcessThread t in gp.Threads)
            {
                int tid = t.Id;
                IntPtr h = OpenThread(0x1FFFFF, false, tid);
                if (h == IntPtr.Zero) continue;
                SuspendThread(h);
                IntPtr ctx2 = Marshal.AllocHGlobal(CTX_SIZE);
                for (int i = 0; i < CTX_SIZE; i++) Marshal.WriteByte(ctx2, i, 0);
                Marshal.WriteInt32(ctx2, 0, 0x00010010);
                if (GetThreadContext(h, ctx2)) { Marshal.WriteInt32(ctx2, 0x18, 0); SetThreadContext(h, ctx2); }
                Marshal.FreeHGlobal(ctx2);
                ResumeThread(h);
                CloseHandle(h);
            }
            DebugActiveProcessStop(G.P.Pid);
            Marshal.FreeHGlobal(ev);
            Console.WriteLine("[hwbpr] events=" + events + " steps=" + steps + " unique=" + order.Count);
            for (int i = 0; i < order.Count; i++)
            {
                uint eip = order[i];
                uint back = eip > 16 ? eip - 16 : eip;
                Console.WriteLine("  EIP 0x" + eip.ToString("X") + "  callers: " + seen[eip]);
                Raw(back, 40, "eip-16");
            }
        }

        /// <summary>取线程 Esp 上的前几个返回地址（去重）作为调用方线索。</summary>
        private static string StackCallers(int tid, IntPtr ctx)
        {
            IntPtr h = OpenThread(0x1FFFFF, false, tid);
            if (h == IntPtr.Zero) return "?";
            string r = "?";
            for (int i = 0; i < CTX_SIZE; i++) Marshal.WriteByte(ctx, i, 0);
            Marshal.WriteInt32(ctx, 0, 0x0001003F);   // 全部寄存器（含控制）
            if (GetThreadContext(h, ctx))
            {
                uint esp = (uint)Marshal.ReadInt32(ctx, 0xC4);
                byte[] b = new byte[16];
                IntPtr got;
                if (Native.ReadProcessMemory(G.P.Handle, (IntPtr)(int)esp, b, 16, out got))
                {
                    uint a0 = BitConverter.ToUInt32(b, 0), a1 = BitConverter.ToUInt32(b, 4), a2 = BitConverter.ToUInt32(b, 8);
                    r = "0x" + a0.ToString("X") + ",0x" + a1.ToString("X") + ",0x" + a2.ToString("X");
                }
            }
            CloseHandle(h);
            return r;
        }

        /// <summary>收集 clump 下所有骨架帧（基向量单位），可只取指定序号的一个。</summary>
        private static System.Collections.Generic.List<uint> CollectFrames(uint ped, out uint clump)
        {
            clump = G.P.ReadUInt32(ped + 0x4C);
            var list = new System.Collections.Generic.List<uint>();
            if (clump < 0x10000) return list;
            var seen = new System.Collections.Generic.HashSet<uint>();
            var q = new System.Collections.Generic.Queue<uint>();
            q.Enqueue(clump); seen.Add(clump);
            int visited = 0;
            while (q.Count > 0 && visited < 4000)
            {
                uint node = q.Dequeue(); visited++;
                float lr = VecLen(node + 0x10), lf = VecLen(node + 0x20), lu = VecLen(node + 0x30);
                if (Ok(lr) && Ok(lf) && Ok(lu) && lr > 0.9f && lr < 1.1f && lf > 0.9f && lf < 1.1f && lu > 0.9f && lu < 1.1f)
                    list.Add(node);
                for (uint off = 0; off < 0x200; off += 4)
                {
                    uint v = G.P.ReadUInt32(node + off);
                    if (v < 0x00100000 || v > 0xBFFFFFFF) continue;
                    if (seen.Contains(v)) continue;
                    if (seen.Count > 20000) break;
                    seen.Add(v); q.Enqueue(v);
                }
            }
            return list;
        }

        /// <summary>把所有骨架帧的 modelling 基向量按 k 缩放（index>=0 时只缩一个），保持 ms 后还原。</summary>
        private static void Frames2x(float k, int ms, int index)
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint clump;
            var fr = CollectFrames(ped, out clump);
            Console.WriteLine("[frames2x] ped=0x" + ped.ToString("X") + " clump=0x" + clump.ToString("X") + " frames=" + fr.Count + " k=" + k + " index=" + index);
            if (fr.Count == 0) return;
            var targets = new System.Collections.Generic.List<uint>();
            if (index >= 0 && index < fr.Count) targets.Add(fr[index]);
            else targets.AddRange(fr);
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            int writes = 0;
            while (DateTime.UtcNow < end)
            {
                for (int t = 0; t < targets.Count; t++)
                {
                    uint b = targets[t] + 0x10;
                    for (int i = 0; i < 3; i++)
                    {
                        uint a = b + (uint)(i * 0x10);
                        float l = VecLen(a);
                        if (l < 0.0001f) continue;
                        float f = k / l;
                        if (Math.Abs(f - 1f) < 0.002f) continue;
                        G.P.WriteVector(a, ReadF(a) * f, ReadF(a + 4) * f, ReadF(a + 8) * f);
                        writes++;
                    }
                }
                Thread.Sleep(20);
            }
            for (int t = 0; t < targets.Count; t++)
            {
                uint b = targets[t] + 0x10;
                for (int i = 0; i < 3; i++)
                {
                    uint a = b + (uint)(i * 0x10);
                    float l = VecLen(a);
                    if (l < 0.0001f) continue;
                    float f = 1f / l;
                    G.P.WriteVector(a, ReadF(a) * f, ReadF(a + 4) * f, ReadF(a + 8) * f);
                }
            }
            Console.WriteLine("[frames2x] writes=" + writes + " 还原 right len=" + VecLen(fr[0] + 0x10).ToString("F3"));
        }

        /// <summary>从 clump 出发 BFS，列出所有帧结构（含局部坐标的骨骼帧）。</summary>
        private static void Walk2()
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            float px = ReadF(ped + 0x34), py = ReadF(ped + 0x38), pz = ReadF(ped + 0x3C);
            uint clump = G.P.ReadUInt32(ped + 0x4C);
            Console.WriteLine(string.Format("[walk2] ped=0x{0:X} pos={1:F2},{2:F2},{3:F2} clump=0x{4:X}", ped, px, py, pz, clump));
            if (clump < 0x10000) return;
            var seen = new System.Collections.Generic.HashSet<uint>();
            var q = new System.Collections.Generic.Queue<uint>();
            q.Enqueue(clump); seen.Add(clump);
            int visited = 0, frames = 0;
            while (q.Count > 0 && visited < 4000)
            {
                uint node = q.Dequeue(); visited++;
                float lr = VecLen(node + 0x10), lf = VecLen(node + 0x20), lu = VecLen(node + 0x30);
                if (Ok(lr) && Ok(lf) && Ok(lu) && lr > 0.9f && lr < 1.1f && lf > 0.9f && lf < 1.1f && lu > 0.9f && lu < 1.1f)
                {
                    float x = ReadF(node + 0x40), y = ReadF(node + 0x44), z = ReadF(node + 0x48);
                    if (Ok(x) && Ok(y) && Ok(z))
                    {
                        Console.WriteLine(string.Format("  frame 0x{0:X} pos=({1:F2},{2:F2},{3:F2}) d=({4:F2},{5:F2},{6:F2}) parent=0x{7:X}",
                            node, x, y, z, x - px, y - py, z - pz, G.P.ReadUInt32(node + 0x94)));
                        frames++;
                    }
                }
                for (uint off = 0; off < 0x200; off += 4)
                {
                    uint v = G.P.ReadUInt32(node + off);
                    if (v < 0x00100000 || v > 0xBFFFFFFF) continue;
                    if (seen.Contains(v)) continue;
                    if (seen.Count > 20000) break;
                    seen.Add(v); q.Enqueue(v);
                }
            }
            Console.WriteLine("[walk2] visited=" + visited + " queued=" + seen.Count + " frames=" + frames);
        }

        /// <summary>从 ped 出发 BFS，返回第一个「基向量单位 + 坐标在玩家附近」的帧地址（= 矩阵前 0x10 的基址）。</summary></summary>
        private static uint FindFrame(uint ped)
        {
            float px = ReadF(ped + 0x34), py = ReadF(ped + 0x38), pz = ReadF(ped + 0x3C);
            var seen = new System.Collections.Generic.HashSet<uint>();
            var q = new System.Collections.Generic.Queue<uint>();
            q.Enqueue(ped); seen.Add(ped);
            int visited = 0;
            while (q.Count > 0 && visited < 1500)
            {
                uint node = q.Dequeue(); visited++;
                float lr = VecLen(node + 0x10), lf = VecLen(node + 0x20), lu = VecLen(node + 0x30);
                float x = ReadF(node + 0x40), y = ReadF(node + 0x44), z = ReadF(node + 0x48);
                if (Ok(lr) && Ok(lf) && Ok(lu) && Ok(x) && Ok(y) && Ok(z)
                    && lr > 0.9f && lr < 1.1f && lf > 0.9f && lf < 1.1f && lu > 0.9f && lu < 1.1f)
                {
                    float dx = x - px, dy = y - py, dz = z - pz;
                    if (dx * dx + dy * dy + dz * dz < 9f) return node;
                }
                for (uint off = 0; off < 0x120; off += 4)
                {
                    uint v = G.P.ReadUInt32(node + off);
                    if (v < 0x00100000 || v > 0xBFFFFFFF) continue;
                    if (seen.Contains(v)) continue;
                    if (seen.Count > 4000) break;
                    seen.Add(v); q.Enqueue(v);
                }
            }
            return 0;
        }

        /// <summary>直接对 ped 的根帧矩阵做 20ms 幂等缩放，采样看游戏是否覆盖。</summary>
        private static void FrameScale(float k, int ms)
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint fr = FindFrame(ped);
            Console.WriteLine("[framescale] ped=0x" + ped.ToString("X") + " frame=0x" + fr.ToString("X") + " k=" + k);
            if (fr == 0) { Console.WriteLine("没找到帧"); return; }
            uint m = fr + 0x10;
            Console.WriteLine("  初始 len=" + VecLen(m).ToString("F3") + "/" + VecLen(m + 0x10).ToString("F3") + "/" + VecLen(m + 0x20).ToString("F3"));
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            int writes = 0; float minL = 99f, maxL = 0f;
            while (DateTime.UtcNow < end)
            {
                for (int i = 0; i < 3; i++)
                {
                    uint a = m + (uint)(i * 0x10);
                    float l = VecLen(a);
                    if (l < 0.0001f) continue;
                    float f = k / l;
                    if (Math.Abs(f - 1f) > 0.001f)
                    {
                        G.P.WriteVector(a, ReadF(a) * f, ReadF(a + 4) * f, ReadF(a + 8) * f);
                        writes++;
                    }
                }
                float l0 = VecLen(m);
                if (l0 < minL) minL = l0;
                if (l0 > maxL) maxL = l0;
                Thread.Sleep(20);
            }
            Console.WriteLine("  期间 right 长度 min=" + minL.ToString("F3") + " max=" + maxL.ToString("F3") + " writes=" + writes);
            // 还原
            for (int i = 0; i < 3; i++)
            {
                uint a = m + (uint)(i * 0x10);
                float l = VecLen(a);
                if (l < 0.0001f) continue;
                float f = 1f / l;
                G.P.WriteVector(a, ReadF(a) * f, ReadF(a + 4) * f, ReadF(a + 8) * f);
            }
            Console.WriteLine("  还原后 len=" + VecLen(m).ToString("F3") + "/" + VecLen(m + 0x10).ToString("F3") + "/" + VecLen(m + 0x20).ToString("F3"));
        }

        /// <summary>同时缩放根帧的 modelling(+0x10) 与内嵌 LTM(+0x50) 两份矩阵，判定渲染读的是哪份。</summary>
        private static void FrameLtm(float k, int ms)
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint fr = FindFrame(ped);
            Console.WriteLine("[frameltm] ped=0x" + ped.ToString("X") + " frame=0x" + fr.ToString("X") + " k=" + k);
            if (fr == 0) { Console.WriteLine("没找到帧"); return; }
            uint[] mats = new uint[] { fr + 0x10, fr + 0x50 };
            Console.WriteLine("  初始 modelling=" + VecLen(fr + 0x10).ToString("F3") + " ltm=" + VecLen(fr + 0x50).ToString("F3"));
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            int writes = 0;
            while (DateTime.UtcNow < end)
            {
                foreach (uint m in mats)
                    for (int i = 0; i < 3; i++)
                    {
                        uint a = m + (uint)(i * 0x10);
                        float l = VecLen(a);
                        if (l < 0.0001f) continue;
                        float f = k / l;
                        if (Math.Abs(f - 1f) > 0.001f)
                        {
                            G.P.WriteVector(a, ReadF(a) * f, ReadF(a + 4) * f, ReadF(a + 8) * f);
                            writes++;
                        }
                    }
                Thread.Sleep(20);
            }
            Console.WriteLine("  writes=" + writes + " modelling=" + VecLen(fr + 0x10).ToString("F3") + " ltm=" + VecLen(fr + 0x50).ToString("F3"));
            foreach (uint m in mats)
                for (int i = 0; i < 3; i++)
                {
                    uint a = m + (uint)(i * 0x10);
                    float l = VecLen(a);
                    if (l < 0.0001f) continue;
                    float f = 1f / l;
                    G.P.WriteVector(a, ReadF(a) * f, ReadF(a + 4) * f, ReadF(a + 8) * f);
                }
            Console.WriteLine("  还原后 modelling=" + VecLen(fr + 0x10).ToString("F3") + " ltm=" + VecLen(fr + 0x50).ToString("F3"));
        }

        /// <summary>从 ped 出发 BFS 指针，找基向量单位、坐标在玩家附近的矩阵结构（骨骼/根帧）。</summary>
        private static void Walk()
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            float px = ReadF(ped + 0x34), py = ReadF(ped + 0x38), pz = ReadF(ped + 0x3C);
            Console.WriteLine(string.Format("[walk] ped=0x{0:X} pos={1:F2},{2:F2},{3:F2}", ped, px, py, pz));
            var seen = new System.Collections.Generic.HashSet<uint>();
            var q = new System.Collections.Generic.Queue<uint>();
            q.Enqueue(ped); seen.Add(ped);
            int visited = 0;
            while (q.Count > 0 && visited < 1500)
            {
                uint node = q.Dequeue(); visited++;
                // 检查 node 自身是不是帧：+0x10 起三条单位基，+0x40 是坐标
                float lr = VecLen(node + 0x10), lf = VecLen(node + 0x20), lu = VecLen(node + 0x30);
                float x = ReadF(node + 0x40), y = ReadF(node + 0x44), z = ReadF(node + 0x48);
                if (Ok(lr) && Ok(lf) && Ok(lu) && Ok(x) && Ok(y) && Ok(z)
                    && lr > 0.9f && lr < 1.1f && lf > 0.9f && lf < 1.1f && lu > 0.9f && lu < 1.1f)
                {
                    float dx = x - px, dy = y - py, dz = z - pz;
                    if (dx * dx + dy * dy + dz * dz < 9f)
                        Console.WriteLine(string.Format("  frame? 0x{0:X} pos=({1:F2},{2:F2},{3:F2}) dz={4:F2} parent=0x{5:X}",
                            node, x, y, z, dz, G.P.ReadUInt32(node + 0x94)));
                }
                // 展开前 0x120 字节里的指针
                for (uint off = 0; off < 0x120; off += 4)
                {
                    uint v = G.P.ReadUInt32(node + off);
                    if (v < 0x00100000 || v > 0xBFFFFFFF) continue;
                    if (seen.Contains(v)) continue;
                    if (seen.Count > 4000) break;
                    seen.Add(v); q.Enqueue(v);
                }
            }
            Console.WriteLine("[walk] visited=" + visited + " queued=" + seen.Count);
        }

        /// <summary>在 vtable 指定槽位上挂缩放钩子并保持 seconds 秒，期间采样基向量长度。</summary>
        private static void ScaleHold(int slot, float scale, int seconds)
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[scalehold] ped=0x" + ped.ToString("X") + " slot=" + slot + " scale=" + scale + " sec=" + seconds);
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint vt = G.P.ReadUInt32(ped);
            uint fn = G.P.ReadUInt32((uint)(vt + slot * 4));
            byte[] head = G.P.ReadBytes(fn, 5);
            string headHex = Hex(head);
            if (!Hooks.EnsureScaleHookAt(fn, scale)) { Console.WriteLine("安装失败：" + Hooks.Scale.Error); return; }
            Console.WriteLine("已挂 0x" + fn.ToString("X") + " cave=0x" + Hooks.Scale.Cave.ToString("X") + " 原字节=" + headHex);
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            DateTime t0 = DateTime.UtcNow;
            int n = 0;
            while (DateTime.UtcNow < end)
            {
                float lr = VecLen(ped + 0x04), lf = VecLen(ped + 0x14), lu = VecLen(ped + 0x24);
                uint clump = G.P.ReadUInt32(ped + 0x4C);
                uint frame = (clump > 0x10000 && clump < 0xBFFFFFFF) ? G.P.ReadUInt32(clump + 4) : 0;
                float fl = frame != 0 ? VecLen(frame + 0x10) : 0;
                if (n % 5 == 0)
                    Console.WriteLine(string.Format("  t={0:F1}s hits={1} ent={2:F3}/{3:F3}/{4:F3} frameRight={5:F3}", (DateTime.UtcNow - t0).TotalSeconds, Hooks.ScaleHits(), lr, lf, lu, fl));
                n++;
                Thread.Sleep(120);
            }
            Hooks.Scale.Uninstall();
            byte[] after = G.P.ReadBytes(fn, 5);
            Console.WriteLine("卸载后原字节=" + Hex(after) + " 还原=" + (Hex(after) == headHex) + " hits=" + Hooks.ScaleHits());
        }

        /// <summary>离线 dump 缩放 cave 的机器码，用于核对崩溃偏移。</summary>
        private static void CaveDump(uint target)
        {
            byte[] head = G.P.ReadBytes(target, 32);
            int stolen = CodeHook.StealLength(head, 5);
            Console.WriteLine("[cavedump] target=0x" + target.ToString("X") + " stolen=" + stolen + " head=" + Hex(head));
            if (stolen <= 0) return;
            byte[] st = new byte[stolen];
            Array.Copy(head, st, stolen);
            byte[] code = Hooks.ScaleCaveBytes(0x40000000u, 0x40000300u, st, target);
            Console.WriteLine("cave len=" + code.Length);
            for (int i = 0; i < code.Length; i += 16)
            {
                string line = "";
                for (int j = 0; j < 16 && i + j < code.Length; j++) line += code[i + j].ToString("X2") + " ";
                Console.WriteLine(i.ToString("X4") + "  " + line);
            }
        }

        /// <summary>后置钩子试验：先跑完整原函数，再缩放实体矩阵 + clump 根帧矩阵，采样看是否保持。</summary>
        private static void PostSlot(int slot, float scale, int seconds)
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[postslot] ped=0x" + ped.ToString("X") + " slot=" + slot + " scale=" + scale + " sec=" + seconds);
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            uint vt = G.P.ReadUInt32(ped);
            uint fn = G.P.ReadUInt32((uint)(vt + slot * 4));
            byte[] head = G.P.ReadBytes(fn, 16);
            string headHex = Hex(head);
            if (!Hooks.EnsurePostHookAt(fn, scale)) { Console.WriteLine("安装失败：" + Hooks.Post.Error); return; }
            Console.WriteLine("已挂 0x" + fn.ToString("X") + " cave=0x" + Hooks.Post.Cave.ToString("X") + " 改后原字节=" + Hex(G.P.ReadBytes(fn, 8)));
            DateTime t0 = DateTime.UtcNow;
            DateTime end = t0.AddSeconds(seconds);
            int n = 0;
            while (DateTime.UtcNow < end)
            {
                uint clump = G.P.ReadUInt32(ped + 0x4C);
                uint frame = (clump > 0x10000 && clump < 0xBFFFFFFF) ? G.P.ReadUInt32(clump + 4) : 0;
                float fr10 = frame != 0 ? VecLen(frame + 0x10) : 0;
                float fr50 = frame != 0 ? VecLen(frame + 0x50) : 0;
                if (n % 4 == 0)
                    Console.WriteLine(string.Format("  t={0:F1}s hits={1} ent={2:F3}/{3:F3}/{4:F3} frame={5:F3}/{6:F3}",
                        (DateTime.UtcNow - t0).TotalSeconds, Hooks.PostHits(), VecLen(ped + 0x04), VecLen(ped + 0x14), VecLen(ped + 0x24), fr10, fr50));
                n++;
                Thread.Sleep(120);
            }
            Hooks.Post.Uninstall();
            bool alive = true;
            try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
            Console.WriteLine("卸载后原字节=" + Hex(G.P.ReadBytes(fn, 8)) + " 还原=" + (Hex(G.P.ReadBytes(fn, 16)) == headHex) + " alive=" + alive);
        }

        /// <summary>逐个试 vtable 7..18 的虚函数：入口挂缩放钩子，看谁被玩家 ped 调用。</summary>
        private static void ScaleSlots(float scale, int ms)
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[scaleslots] ped=0x" + ped.ToString("X") + " scale=" + scale);
            if (ped == 0) { Console.WriteLine("ped=0（未进世界）"); return; }
            uint vt = G.P.ReadUInt32(ped);
            Console.WriteLine("vtable=0x" + vt.ToString("X"));
            for (int slot = 7; slot <= 18; slot++)
            {
                uint fn = G.P.ReadUInt32((uint)(vt + slot * 4));
                if (fn < 0x401000 || fn > 0x6FFFFF) { Console.WriteLine("  [" + slot + "] 0x" + fn.ToString("X") + " 非代码"); continue; }
                byte[] head = G.P.ReadBytes(fn, 5);
                string headHex = Hex(head);
                bool ok = Hooks.EnsureScaleHookAt(fn, scale);
                if (!ok)
                {
                    Console.WriteLine("  [" + slot + "] 0x" + fn.ToString("X") + " 安装失败：" + Hooks.Scale.Error + "  head=" + headHex);
                    continue;
                }
                int hits = 0; float maxLen = 0f;
                DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
                while (DateTime.UtcNow < end)
                {
                    float l = VecLen(ped + 0x04);
                    if (l > maxLen) maxLen = l;
                    Thread.Sleep(4);
                }
                hits = Hooks.ScaleHits();
                Hooks.Scale.Uninstall();
                byte[] after = G.P.ReadBytes(fn, 5);
                bool restored = Hex(after) == headHex;
                Console.WriteLine(string.Format("  [{0}] 0x{1:X} 搬{2}字节 hits={3} maxLen={4:F3} 还原={5}",
                    slot, fn, Hooks.Scale.Original == null ? 0 : Hooks.Scale.Original.Length, hits, maxLen, restored));
                bool alive = true;
                try { alive = !System.Diagnostics.Process.GetProcessById(G.P.Pid).HasExited; } catch { alive = false; }
                if (!alive) { Console.WriteLine("GAME-DIED at slot " + slot); return; }
            }
        }

        /// <summary>把 ped 矩阵的 right/fwd 绕 Z 旋转 deg 度（写一次，用于判定渲染是否用这份矩阵）。</summary>
        private static void MatRot(float deg)
        {
            uint ped = G.PlayerPed();
            Console.WriteLine("[matrot] ped=0x" + ped.ToString("X") + " deg=" + deg);
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            double rad = deg * Math.PI / 180.0;
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            uint r = ped + 0x04, f = ped + 0x14;
            float rx = ReadF(r), ry = ReadF(r + 4), rz = ReadF(r + 8);
            float fx = ReadF(f), fy = ReadF(f + 4), fz = ReadF(f + 8);
            G.P.WriteVector(r, rx * c - ry * s, rx * s + ry * c, rz);
            G.P.WriteVector(f, fx * c - fy * s, fx * s + fy * c, fz);
            Console.WriteLine("rotated; right now " + ReadF(r).ToString("F3") + "," + ReadF(r + 4).ToString("F3") + "," + ReadF(r + 8).ToString("F3"));
        }

        /// <summary>在堆里找基向量长 1、坐标在玩家附近 3 米的矩阵块（骨骼/根帧）。</summary>
        private static bool Ok(float f) { return !float.IsNaN(f) && !float.IsInfinity(f) && Math.Abs(f) < 10000f; }

        private static void ScanBone(uint from, uint to)
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            float px = ReadF(ped + 0x34), py = ReadF(ped + 0x38), pz = ReadF(ped + 0x3C);
            Console.WriteLine(string.Format("[scanbone] ped pos={0:F2},{1:F2},{2:F2} range 0x{3:X}-0x{4:X}", px, py, pz, from, to));
            int chunk = 0x100000, hits = 0;
            for (uint a = from; a < to; a += (uint)chunk)
            {
                byte[] b = G.P.ReadBytes(a, chunk);
                for (int i = 0; i + 0x40 <= b.Length; i += 4)
                {
                    float r0 = BitConverter.ToSingle(b, i), r1 = BitConverter.ToSingle(b, i + 4), r2 = BitConverter.ToSingle(b, i + 8);
                    if (!Ok(r0) || !Ok(r1) || !Ok(r2)) continue;
                    float lr = (float)Math.Sqrt(r0 * r0 + r1 * r1 + r2 * r2);
                    if (lr < 0.95f || lr > 1.05f) continue;
                    float f0 = BitConverter.ToSingle(b, i + 0x10), f1 = BitConverter.ToSingle(b, i + 0x14), f2 = BitConverter.ToSingle(b, i + 0x18);
                    if (!Ok(f0) || !Ok(f1) || !Ok(f2)) continue;
                    if (Math.Abs(f0 * r0 + f1 * r1 + f2 * r2) > 0.02f) continue;   // 正交
                    float u0 = BitConverter.ToSingle(b, i + 0x20), u1 = BitConverter.ToSingle(b, i + 0x24), u2 = BitConverter.ToSingle(b, i + 0x28);
                    if (!Ok(u0) || !Ok(u1) || !Ok(u2)) continue;
                    float lu = (float)Math.Sqrt(u0 * u0 + u1 * u1 + u2 * u2);
                    if (lu < 0.95f || lu > 1.05f) continue;
                    float x = BitConverter.ToSingle(b, i + 0x30), y = BitConverter.ToSingle(b, i + 0x34), z = BitConverter.ToSingle(b, i + 0x38);
                    if (!Ok(x) || !Ok(y) || !Ok(z)) continue;
                    float dx = x - px, dy = y - py, dz = z - pz;
                    if (dx * dx + dy * dy + dz * dz > 9f) continue;
                    Console.WriteLine(string.Format("  matrix@0x{0:X} pos=({1:F2},{2:F2},{3:F2}) dz={4:F2}", a + (uint)i, x, y, z, dz));
                    hits++;
                    if (hits > 60) { Console.WriteLine("  ... (capped)"); goto done; }
                }
            }
        done:
            Console.WriteLine("scanbone hits=" + hits);
        }

        /// <summary>在堆里搜十二字节等于 ped 坐标的位置，再用基向量长度判断是不是渲染矩阵。</summary>
        private static void ScanPos(uint from, uint to)
        {
            uint ped = G.PlayerPed();
            if (ped == 0) { Console.WriteLine("ped=0"); return; }
            byte[] tgt = G.P.ReadBytes((uint)(ped + 0x34), 12);
            Console.WriteLine(string.Format("[scanpos] ped 0x{0:X} pos={1:F3},{2:F3},{3:F3} range 0x{4:X}-0x{5:X}",
                ped, BitConverter.ToSingle(tgt, 0), BitConverter.ToSingle(tgt, 4), BitConverter.ToSingle(tgt, 8), from, to));
            int chunk = 0x100000;
            int hits = 0;
            for (uint a = from; a < to; a += (uint)chunk)
            {
                byte[] b = G.P.ReadBytes(a, chunk);
                for (int i = 0; i + 12 <= b.Length; i += 4)
                {
                    if (b[i] != tgt[0] || b[i + 1] != tgt[1] || b[i + 2] != tgt[2] || b[i + 3] != tgt[3]) continue;
                    if (b[i + 4] != tgt[4] || b[i + 5] != tgt[5] || b[i + 6] != tgt[6] || b[i + 7] != tgt[7]) continue;
                    if (b[i + 8] != tgt[8] || b[i + 9] != tgt[9] || b[i + 10] != tgt[10] || b[i + 11] != tgt[11]) continue;
                    uint at = a + (uint)i;
                    uint m = at - 0x30;
                    float lr = VecLen(m), lf = VecLen(m + 0x10), lu = VecLen(m + 0x20);
                    Console.WriteLine(string.Format("  pos@0x{0:X}  matrix@0x{1:X} len={2:F3}/{3:F3}/{4:F3}", at, m, lr, lf, lu));
                    if (hits < 6) Raw(m, 0x40, "candidate");
                    hits++;
                }
            }
            Console.WriteLine("scanpos hits=" + hits);
        }

        private static void Alive(string tag)
        {
            bool ok = false;
            try { System.Diagnostics.Process pr = System.Diagnostics.Process.GetProcessById(G.P.Pid); ok = !pr.HasExited; }
            catch { ok = false; }
            uint ped = ok ? G.PlayerPed() : 0;
            Console.WriteLine("[alive] " + tag + "  process=" + ok + " ped=0x" + ped.ToString("X"));
            if (!ok) { Console.WriteLine("GAME-DIED"); Environment.Exit(9); }
        }

        private static void Raw(uint addr, int len, string tag)
        {
            byte[] b = G.P.ReadBytes(addr, len);
            Console.WriteLine("--- " + tag + " @0x" + addr.ToString("X") + " (" + len + " bytes)");
            for (int i = 0; i < len; i += 16)
            {
                string hex = "";
                string asc = "";
                for (int j = 0; j < 16 && i + j < len; j++)
                {
                    hex += b[i + j].ToString("X2") + " ";
                    byte c = b[i + j];
                    asc += (c >= 32 && c < 127) ? ((char)c).ToString() : ".";
                }
                Console.WriteLine((addr + i).ToString("X8") + "  " + hex.PadRight(48) + " " + asc);
            }
        }

        // probe：一次性输出可机器解析的状态快照（实测用）
        private static void Probe()
        {
            uint ped = G.PlayerPed();
            uint veh = G.PlayerVehicle();
            float x = 0, y = 0, z = 0; G.GetPos(out x, out y, out z);
            Console.WriteLine("PED=0x" + ped.ToString("X"));
            Console.WriteLine("VEH=0x" + veh.ToString("X"));
            Console.WriteLine("HP=" + G.GetHealth().ToString("F2"));
            Console.WriteLine("AR=" + G.GetArmour().ToString("F2"));
            Console.WriteLine("MAXHP=" + G.GetMaxHealth());
            Console.WriteLine("MAXARMOUR=" + G.GetMaxArmour());
            Console.WriteLine("MONEY=" + G.GetMoney());
            Console.WriteLine("WANTED=" + G.GetWanted());
            Console.WriteLine("POS=" + x.ToString("F2") + "," + y.ToString("F2") + "," + z.ToString("F2"));
            Console.WriteLine("SPEED=" + (ped != 0 ? G.Speed(ped) : 0f).ToString("F3"));
            Console.WriteLine("VEHH=" + (veh != 0 ? G.P.ReadFloat((uint)(veh + G.VEH_HEALTH)) : 0f).ToString("F1"));
            Console.WriteLine("VEHMASS=" + (veh != 0 ? G.P.ReadFloat((uint)(veh + 0xB8)) : 0f).ToString("F1"));
            Console.WriteLine("VEHVIS=" + (veh != 0 ? ((G.P.ReadByte((uint)(veh + G.ENT_FLAGS_52)) & G.ENT_VISIBLE_BIT) != 0 ? 1 : 0) : -1));
            Console.WriteLine("VEHPROOFS=" + (veh != 0 ? G.P.ReadByte((uint)(veh + G.PHYS_FLAGS1)).ToString("X2") + "/" + G.P.ReadByte((uint)(veh + G.PHYS_FLAGS2)).ToString("X2") : "-"));
            Console.WriteLine("DOORLOCK=" + (veh != 0 ? G.P.ReadByte((uint)(veh + G.VEH_DOORLOCK)) : -1));
            Console.WriteLine("CLOCK=" + G.GetHour() + ":" + G.GetMinute());
            Console.WriteLine("TIMESCALE=" + G.GetTimeScale().ToString("F3"));
            Console.WriteLine("MSPERMIN=" + G.P.ReadInt32(G.MS_PER_GAME_MINUTE));
            Console.WriteLine("PEDDEN=" + G.GetPedDensity().ToString("F3"));
            Console.WriteLine("CARDEN=" + G.GetCarDensity().ToString("F3"));
            Console.WriteLine("GRAV=" + G.GetGravity().ToString("F4"));
            Console.WriteLine("FOV=" + G.P.ReadFloat(G.DRAW_FOV).ToString("F1"));
            Console.WriteLine("WEATHER=" + G.GetForcedWeather());
            Console.WriteLine("HUD=" + G.P.ReadByte(G.HUD_WANTS_DRAW));
            Console.WriteLine("RADAR=" + G.P.ReadByte(G.RADAR_DISPLAY));
            Console.WriteLine("SPRINT=" + G.P.ReadByte(G.INFINITE_RUN_SITE).ToString("X2"));
            Console.WriteLine("NEVERTIRED=" + G.P.ReadByte(G.NEVER_TIRED));
            Console.WriteLine("FASTRELOAD=" + G.P.ReadByte(G.FAST_RELOAD));
            Console.WriteLine("KNOCKOFF=" + G.P.ReadByte(G.KNOCK_OFF_RIDER).ToString("X2"));
            if (ped != 0)
            {
                Console.WriteLine("PROOFS=" + G.P.ReadByte((uint)(ped + G.PHYS_FLAGS1)).ToString("X2"));
                Console.WriteLine("PROOFS2=" + G.P.ReadByte((uint)(ped + G.PHYS_FLAGS2)).ToString("X2"));
                Console.WriteLine("VISIBLE=" + ((G.P.ReadByte((uint)(ped + G.ENT_FLAGS_52)) & G.ENT_VISIBLE_BIT) != 0 ? 1 : 0));
                for (int i = 0; i < G.WEAPON_SLOTS; i++)
                {
                    uint w = (uint)(ped + G.PED_WEAPONS + i * G.WEAPON_SIZE);
                    int type = G.P.ReadInt32(w + G.WEAP_TYPE);
                    if (type <= 0) continue;
                    Console.WriteLine("WEAPON" + i + "=" + type + "," + G.P.ReadInt32(w + G.WEAP_CLIP) + "," + G.P.ReadInt32(w + G.WEAP_TOTAL));
                }
            }
            Console.WriteLine("PEDS=" + G.AllPeds().Count);
            Console.WriteLine("VEHICLES=" + G.AllVehicles().Count);
            Console.WriteLine("PICKUPW=" + G.CountPickups(0));
            Console.WriteLine("PICKUPP=" + G.CountPickups(1));
            Console.WriteLine("STATKILLS=" + G.GetStat(G.STAT_PEOPLE_KILLED));
            Console.WriteLine("STATCARS=" + G.GetStat(G.STAT_CARS_EXPLODED));
            Console.WriteLine("STATHITS=" + G.GetStat(G.STAT_BULLETS_HIT));
            Console.WriteLine("BLIPS=" + G.GetBlips().Count);
            Console.WriteLine("TIMERS=" + G.P.ReadInt32(G.FRENZY_TIME_LIMIT));
            Console.WriteLine("TIMERFROZEN=" + G.P.ReadByte(G.ONSCREEN_TIMER_BASE + (uint)G.ONSCREEN_TIMER_FROZEN));
            if (ped != 0)
            {
                float ax = G.P.ReadFloat((uint)(ped + G.ENT_RIGHT));
                float ay = G.P.ReadFloat((uint)(ped + G.ENT_RIGHT + 4));
                float az = G.P.ReadFloat((uint)(ped + G.ENT_RIGHT + 8));
                Console.WriteLine("AXIS=" + Math.Sqrt(ax * ax + ay * ay + az * az).ToString("F3"));
                Console.WriteLine("PEDMODEL=" + G.P.ReadInt16((uint)(ped + G.ENT_MODEL)));
                uint pvt = G.P.ReadUInt32(ped);
                Console.WriteLine("PEDVT=0x" + pvt.ToString("X") + " FN12=0x" + (pvt < 0x10000 ? 0 : G.P.ReadUInt32(pvt + 48)).ToString("X"));
            }
            try { Console.WriteLine("SCALEHOOK=" + (Hooks.Scale != null && Hooks.Scale.Installed ? 1 : 0) + "," + Hooks.ScaleHits()); }
            catch { Console.WriteLine("SCALEHOOK=-"); }
            if (veh != 0) Console.WriteLine("VEHCOLOR=" + G.P.ReadByte((uint)(veh + 0x1A0)) + "/" + G.P.ReadByte((uint)(veh + 0x1A1)));
            // 0x4FE4C0 是玩家 ped 虚表槽 12（每帧渲染入口）；整身缩放钩子会把它改成 jmp
            byte[] pb = G.P.ReadBytes(0x4FE4C0, 5);
            Console.WriteLine("PATCH4FE=" + BitConverter.ToString(pb).Replace("-", ""));
            Console.WriteLine("PROBE-END");
        }

        private static void Dump(string tag)
        {
            uint ped = G.PlayerPed();
            uint veh = G.PlayerVehicle();
            float x, y, z; G.GetPos(out x, out y, out z);
            Console.WriteLine("[" + tag + "] ped=0x" + ped.ToString("X") + " veh=0x" + veh.ToString("X")
                + " money=" + G.GetMoney() + " hp=" + G.GetHealth().ToString("F1")
                + " ar=" + G.GetArmour().ToString("F1")
                + " stars=" + G.GetWanted()
                + " clock=" + G.GetHour() + ":" + G.GetMinute()
                + " pos=" + x.ToString("F1") + "," + y.ToString("F1") + "," + z.ToString("F1"));
        }
    }
}
