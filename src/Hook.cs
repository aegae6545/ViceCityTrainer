// Hook.cs - 外部进程的代码洞（inline hook）引擎。
// 做法：在游戏里 VirtualAllocEx 一块 RWX，写一段机器码（cave），
// 把目标函数前 N 字节改成 jmp cave；cave 里先干活，再执行被搬走的原指令，
// 最后 jmp 回目标函数 + N。卸载时把原字节写回。
// 目前挂的是 CWeapon::DoBulletImpact（0x5CEE60），用于：
//   bit0 爆炸子弹、bit1 燃烧弹（小半径爆炸）、bit2 子弹命中载具直接清零血量。
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VCMod
{
    /// <summary>极简 x86 机器码拼装器：只支持本文件用到的指令。</summary>
    internal sealed class Asm
    {
        public readonly List<byte> B = new List<byte>();
        private readonly Dictionary<string, int> _labels = new Dictionary<string, int>();
        private readonly List<KeyValuePair<int, string>> _fix = new List<KeyValuePair<int, string>>();

        public int Pos { get { return B.Count; } }
        public void Label(string n) { _labels[n] = B.Count; }
        public void Emit(params byte[] b) { B.AddRange(b); }
        public void Bytes(byte[] b) { B.AddRange(b); }
        public void Dword(uint v)
        {
            B.Add((byte)(v & 0xFF)); B.Add((byte)((v >> 8) & 0xFF));
            B.Add((byte)((v >> 16) & 0xFF)); B.Add((byte)((v >> 24) & 0xFF));
        }
        /// <summary>0F 8x rel32</summary>
        public void Jcc32(byte cond, string label)
        {
            B.Add(0x0F); B.Add(cond);
            _fix.Add(new KeyValuePair<int, string>(B.Count, label));
            Dword(0);
        }
        public void Jmp32(string label)
        {
            B.Add(0xE9);
            _fix.Add(new KeyValuePair<int, string>(B.Count, label));
            Dword(0);
        }
        public void Call32(string label)
        {
            B.Add(0xE8);
            _fix.Add(new KeyValuePair<int, string>(B.Count, label));
            Dword(0);
        }
        public byte[] Build()
        {
            foreach (KeyValuePair<int, string> f in _fix)
            {
                int target;
                if (!_labels.TryGetValue(f.Value, out target)) throw new Exception("汇编标签未定义: " + f.Value);
                int rel = target - (f.Key + 4);
                byte[] r = BitConverter.GetBytes(rel);
                for (int i = 0; i < 4; i++) B[f.Key + i] = r[i];
            }
            return B.ToArray();
        }
    }

    internal sealed class CodeHook
    {
        public uint Target;
        public uint Cave;
        public int Stolen;
        public byte[] Original;
        public bool Installed;
        public string Error = "";
        public string Name = "";
        private uint _modeAddr;

        public uint ModeAddr { get { return _modeAddr; } }

        private static int ModRmLen(byte[] c, int i)
        {
            // i 指向 modrm
            if (i >= c.Length) return -1;
            byte m = c[i];
            int mod = m >> 6, rm = m & 7;
            int len = 1;
            if (mod != 3 && rm == 4)
            {
                if (i + len >= c.Length) return -1;
                byte sib = c[i + len];
                len++;
                if (mod == 0 && (sib & 7) == 5) len += 4;
            }
            if (mod == 1) len += 1;
            else if (mod == 2) len += 4;
            else if (mod == 0 && rm == 5) len += 4;
            return len;
        }

        /// <summary>返回指令长度；遇到分支/未知指令返回 -1。</summary>
        public static int InsnLen(byte[] c, int i)
        {
            if (i >= c.Length) return -1;
            byte op = c[i];
            if (op == 0xE8 || op == 0xE9 || op == 0xEB) return -1;                 // call/jmp rel
            if (op >= 0x70 && op <= 0x7F) return -1;                               // jcc rel8
            if (op == 0x0F && i + 1 < c.Length && c[i + 1] >= 0x80 && c[i + 1] <= 0x8F) return -1;
            switch (op)
            {
                case 0x50: case 0x51: case 0x52: case 0x53: case 0x54: case 0x55: case 0x56: case 0x57:
                case 0x58: case 0x59: case 0x5A: case 0x5B: case 0x5C: case 0x5D: case 0x5E: case 0x5F:
                case 0x90: case 0x98: case 0x99: case 0x9C: case 0x9D: case 0xCC:
                    return 1;
                case 0x6A: return 2;                                               // push imm8
                case 0x68: return 5;                                               // push imm32
                case 0xA1: case 0xA3: return 5;                                    // mov moffs
                case 0xB0: case 0xB1: case 0xB2: case 0xB3: case 0xB4: case 0xB5:
                case 0xB6: case 0xB7: return 2;
                case 0xB8: case 0xB9: case 0xBA: case 0xBB: case 0xBC: case 0xBD:
                case 0xBE: case 0xBF: return 5;
                case 0x83: return 3;                                               // grp1 imm8
                case 0x81: return 6;                                               // grp1 imm32
                case 0xC7: { int m = ModRmLen(c, i + 1); return m < 0 ? -1 : 1 + m + 4; }
                case 0xC6: { int m = ModRmLen(c, i + 1); return m < 0 ? -1 : 1 + m + 1; }
                case 0x80: return 3;
                case 0x8B: case 0x89: case 0x8A: case 0x88: case 0x8D: case 0x03: case 0x2B:
                case 0x33: case 0x3B: case 0x85: case 0x87: case 0x2D: case 0x25: case 0x0B:
                case 0x23: case 0x1B: case 0x13: case 0x0F: case 0xFF: case 0xFE: case 0xD1:
                case 0xD3: case 0xC1: case 0xF7:
                    if (op == 0x0F) { int m0 = ModRmLen(c, i + 2); return m0 < 0 ? -1 : 2 + m0; }
                    { int m = ModRmLen(c, i + 1); return m < 0 ? -1 : 1 + m; }
                case 0x66: // 16 位前缀：按后一个操作码真实长度算（ProcessOneCommand 入口是 66 FF 05 disp32）
                    {
                        if (i + 2 >= c.Length) return -1;
                        byte op2 = c[i + 1];
                        if (op2 == 0xFF || op2 == 0xFE || op2 == 0x81 || op2 == 0x83 || op2 == 0x85)
                        {
                            int m2 = ModRmLen(c, i + 2);
                            return m2 < 0 ? -1 : 2 + m2;
                        }
                        return -1;
                    }
                default:
                    return -1;
            }
        }

        public static int StealLength(byte[] code, int min)
        {
            int pos = 0;
            for (int guard = 0; guard < 16; guard++)
            {
                int n = InsnLen(code, pos);
                if (n <= 0) return -1;
                pos += n;
                if (pos >= min) return pos;
            }
            return -1;
        }

        /// <summary>安装挂载；caveBuilder(caveAddr, modeAddr, stolenBytes) 返回整段 cave。</summary>
        public bool Install(GameProcess p, string name, uint target, int minBytes,
            Func<uint, uint, byte[], byte[]> caveBuilder)
        {
            Error = ""; Name = name;
            if (!p.Attached) { Error = "未连接"; return false; }
            if (Installed) return true;
            byte[] head = p.ReadBytes(target, 32);
            int stolen = StealLength(head, minBytes);
            if (stolen < 0) { Error = "函数头无法安全搬迁（含跳转/未知指令）"; return false; }
            byte[] orig = new byte[stolen];
            Array.Copy(head, orig, stolen);

            uint cave = (uint)Native.VirtualAllocEx(p.Handle, IntPtr.Zero, 0x400,
                Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE).ToInt32();
            if (cave == 0) { Error = "申请游戏内存失败"; return false; }
            uint modeAddr = cave + 0x300;

            byte[] code = caveBuilder(cave, modeAddr, orig);
            IntPtr w;
            if (!Native.WriteProcessMemory(p.Handle, (IntPtr)(int)cave, code, code.Length, out w))
            {
                Native.VirtualFreeEx(p.Handle, (IntPtr)(int)cave, 0, Native.MEM_RELEASE);
                Error = "写代码洞失败"; return false;
            }
            Native.WriteInt32Slot(p.Handle, (IntPtr)(int)modeAddr, 0);
            // 把原字节和长度存在 cave 尾部，供下一次进程启动时自愈
            IntPtr w2;
            Native.WriteProcessMemory(p.Handle, (IntPtr)(int)(cave + 0x200), orig, orig.Length, out w2);
            Native.WriteInt32Slot(p.Handle, (IntPtr)(int)(cave + 0x210), orig.Length);

            byte[] patch = new byte[stolen];
            patch[0] = 0xE9;
            byte[] rel = BitConverter.GetBytes((int)(cave - (target + 5)));
            for (int i = 0; i < 4; i++) patch[1 + i] = rel[i];
            for (int i = 5; i < stolen; i++) patch[i] = 0x90;
            if (!Native.WriteProcessMemory(p.Handle, (IntPtr)(int)target, patch, patch.Length, out w))
            {
                Native.VirtualFreeEx(p.Handle, (IntPtr)(int)cave, 0, Native.MEM_RELEASE);
                Error = "写目标函数失败"; return false;
            }
            Native.FlushInstructionCache(p.Handle, (IntPtr)(int)target, (IntPtr)stolen);

            // 回读校验
            byte[] chk = p.ReadBytes(target, stolen);
            if (chk[0] != 0xE9)
            {
                Native.VirtualFreeEx(p.Handle, (IntPtr)(int)cave, 0, Native.MEM_RELEASE);
                Error = "回读校验失败"; return false;
            }

            Target = target; Cave = cave; Stolen = stolen; Original = orig;
            _modeAddr = modeAddr; Installed = true;
            return true;
        }

        /// <summary>目标已经挂着我们的旧 jmp（上个进程遗留）时，从 cave 尾部把原字节恢复并释放 cave。</summary>
        public static bool CleanupStale(GameProcess p, uint target)
        {
            if (!p.Attached) return false;
            byte[] b = p.ReadBytes(target, 5);
            if (b[0] != 0xE9) return false;
            int rel = BitConverter.ToInt32(b, 1);
            long caveL = (long)target + 5 + rel;
            if (caveL < 0x10000 || caveL > 0xBFFFFFFF) return false;
            uint cave = (uint)caveL;
            int len = p.ReadInt32(cave + 0x210);
            if (len < 5 || len > 32) return false;
            byte[] orig = p.ReadBytes(cave + 0x200, len);
            for (int i = 0; i < len; i++) if (orig[i] == 0 && i == 0) return false;
            IntPtr w;
            if (!Native.WriteProcessMemory(p.Handle, (IntPtr)(int)target, orig, len, out w)) return false;
            Native.FlushInstructionCache(p.Handle, (IntPtr)(int)target, (IntPtr)len);
            Native.VirtualFreeEx(p.Handle, (IntPtr)(int)cave, 0, Native.MEM_RELEASE);
            return true;
        }

        public void SetMode(int bits)
        {
            if (!Installed || !G.Ready) return;
            Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)_modeAddr, bits);
        }

        public int GetMode()
        {
            if (!Installed || !G.Ready) return 0;
            return G.P.ReadInt32(_modeAddr);
        }

        public void Uninstall()
        {
            if (!Installed) return;
            try
            {
                if (G.Ready && G.P.Attached)
                {
                    IntPtr w;
                    Native.WriteProcessMemory(G.P.Handle, (IntPtr)(int)Target, Original, Original.Length, out w);
                    Native.FlushInstructionCache(G.P.Handle, (IntPtr)(int)Target, (IntPtr)Original.Length);
                    Native.VirtualFreeEx(G.P.Handle, (IntPtr)(int)Cave, 0, Native.MEM_RELEASE);
                }
            }
            catch { }
            Installed = false; Cave = 0; _modeAddr = 0;
        }

        public string Status()
        {
            if (!Installed) return "未挂载" + (Error.Length > 0 ? "（" + Error + "）" : "");
            return string.Format("已挂载 @0x{0:X} → 代码洞 0x{1:X}（搬 {2} 字节，模式 {3}）",
                Target, Cave, Stolen, GetMode());
        }
    }

    internal static class Hooks
    {
        public const uint F_DO_BULLET_IMPACT = 0x5CEE60;   // CWeapon::DoBulletImpact
        public const uint F_TRIGGER_EXPLOSION = 0x4D82D0;  // CWorld::TriggerExplosion(point,radius,visDist,entity,bool)
        public const uint F_PROCESS_LINE = 0x4D92D0;       // CWorld::ProcessLineOfSight(origin,target,colPoint,entity,buildings,...)
        public const uint F_PROCESS_ONE_COMMAND = 0x44FBE0; // CRunningScript::ProcessOneCommand

        public static readonly CodeHook Bullet = new CodeHook();
        public static readonly CodeHook Pierce = new CodeHook();
        public static readonly CodeHook Scale = new CodeHook();
        public static readonly CodeHook Post = new CodeHook();
        public static readonly CodeHook Script = new CodeHook();

        /// <summary>重新连接后清掉旧状态（旧进程的 cave 已经没了）。</summary>
        public static void Reset()
        {
            Bullet.Installed = false; Bullet.Cave = 0;
            Pierce.Installed = false; Pierce.Cave = 0;
            Scale.Installed = false; Scale.Cave = 0;
            Post.Installed = false; Post.Cave = 0;
            Script.Installed = false; Script.Cave = 0;
        }

        /// <summary>
        /// 挂 ProcessOneCommand 入口：主线程每跑一条游戏脚本命令就检查一次排队标志，
        /// 有命令就用我们的假脚本调一次（走 tramp，不重入钩子），再继续原流程。
        /// 这样 SCM 命令只在游戏脚本线程里执行，不会再和它抢 ScriptParams 全局参数槽。
        /// mode+0：0=空闲 1=主程序已排队 2=主线程正在执行；mode+4：假脚本指针。
        /// </summary>
        public static bool EnsureScriptHook()
        {
            if (Script.Installed) return true;
            if (!G.Ready) return false;
            CodeHook.CleanupStale(G.P, F_PROCESS_ONE_COMMAND);
            return Script.Install(G.P, "ProcessOneCommand", F_PROCESS_ONE_COMMAND, 7,
                delegate(uint cave, uint mode, byte[] stolen)
                {
                    Asm a = new Asm();
                    a.Emit(0x60);                                             // pushad
                    a.Emit(0x80, 0x3D); a.Dword(mode); a.Emit(0x00);          // cmp byte [mode],0
                    a.Jcc32(0x84, "done");                                    // je done
                    a.Emit(0xC6, 0x05); a.Dword(mode); a.Emit(0x02);          // mov byte [mode],2
                    a.Emit(0x8B, 0x0D); a.Dword(mode + 4);                    // mov ecx,[mode+4]
                    a.Call32("tramp");                                        // 执行排队命令
                    a.Emit(0xC6, 0x05); a.Dword(mode); a.Emit(0x00);          // mov byte [mode],0
                    a.Label("done");
                    a.Emit(0x61);                                             // popad
                    a.Bytes(stolen);
                    int jp = a.Pos;
                    a.Emit(0xE9); a.Dword((uint)((int)(F_PROCESS_ONE_COMMAND + (uint)stolen.Length) - (int)(cave + (uint)jp + 5)));
                    // 可调用入口：搬走的原指令 + 跳回函数体
                    a.Label("tramp");
                    a.Bytes(stolen);
                    jp = a.Pos;
                    a.Emit(0xE9); a.Dword((uint)((int)(F_PROCESS_ONE_COMMAND + (uint)stolen.Length) - (int)(cave + (uint)jp + 5)));
                    return a.Build();
                });
        }

        public static bool EnsureBulletHook()
        {
            if (Bullet.Installed) return true;
            if (!G.Ready) return false;
            CodeHook.CleanupStale(G.P, F_DO_BULLET_IMPACT);
            return Bullet.Install(G.P, "DoBulletImpact", F_DO_BULLET_IMPACT, 5,
                delegate(uint cave, uint mode, byte[] stolen)
                {
                    Asm a = new Asm();
                    a.Emit(0x60);                                             // pushad
                    a.Emit(0x8B, 0x3D); a.Dword(mode);                        // mov edi,[mode]
                    a.Emit(0xF7, 0xC7, 0x80, 0x00, 0x00, 0x00);               // test edi,0x80 (测试模式)
                    a.Jcc32(0x84, "notest");
                    a.Emit(0xC7, 0x05); a.Dword(mode + 8); a.Dword(1);        // mov dword [mode+8],1
                    a.Label("notest");
                    a.Emit(0xF7, 0xC7, 0x08, 0x00, 0x00, 0x00);               // test edi,8  (调试计数)
                    a.Jcc32(0x84, "nodebug");
                    a.Emit(0xA1); a.Dword(mode + 4);                          // mov eax,[mode+4]
                    a.Emit(0x40);                                             // inc eax
                    a.Emit(0xA3); a.Dword(mode + 4);                          // mov [mode+4],eax
                    a.Label("nodebug");
                    a.Emit(0xA1); a.Dword(G.PLAYER_PED_PTR);                  // mov eax,[player ped]
                    a.Emit(0x3B, 0x44, 0x24, 0x24);                           // cmp eax,[esp+0x24] (arg1 pFiringEntity)
                    a.Jcc32(0x85, "end");                                     // jne end
                    a.Emit(0x8B, 0x5C, 0x24, 0x28);                           // mov ebx,[esp+0x28] (arg2 pCollideEntity)
                    a.Emit(0x85, 0xDB);                                       // test ebx,ebx
                    a.Jcc32(0x84, "end");                                     // je end
                    a.Emit(0x85, 0xFF);                                       // test edi,edi
                    a.Jcc32(0x84, "end");                                     // je end

                    // bit6(0x40): 记录命中点与命中实体，供主程序 tick 读取（传送枪/删除枪/车辆枪）
                    a.Emit(0xF7, 0xC7, 0x40, 0x00, 0x00, 0x00);               // test edi,0x40
                    a.Jcc32(0x84, "norec");
                    a.Emit(0x8B, 0x74, 0x24, 0x30);                           // mov esi,[esp+0x30] (vecEnd)
                    a.Emit(0x8B, 0x0E); a.Emit(0x89, 0x0D); a.Dword(mode + 0x20);        // x → [mode+0x20]
                    a.Emit(0x8B, 0x4E, 0x04); a.Emit(0x89, 0x0D); a.Dword(mode + 0x24); // y
                    a.Emit(0x8B, 0x4E, 0x08); a.Emit(0x89, 0x0D); a.Dword(mode + 0x28); // z
                    a.Emit(0x89, 0x1D); a.Dword(mode + 0x1C);                 // mov [mode+0x1C],ebx (entity)
                    a.Emit(0x8B, 0x0D); a.Dword(mode + 0x18);                 // mov ecx,[mode+0x18]
                    a.Emit(0x41);                                             // inc ecx
                    a.Emit(0x89, 0x0D); a.Dword(mode + 0x18);                 // mov [mode+0x18],ecx
                    a.Label("norec");

                    // bit2: 子弹命中载具 → 血量清零
                    a.Emit(0xF7, 0xC7, 0x04, 0x00, 0x00, 0x00);               // test edi,4
                    a.Jcc32(0x84, "vehdone");
                    a.Emit(0x0F, 0xBF, 0x53, 0x5C);                           // movsx edx,word [ebx+0x5C] 模型号
                    a.Emit(0x81, 0xFA, 0x82, 0x00, 0x00, 0x00);               // cmp edx,130
                    a.Jcc32(0x82, "vehdone");                                 // jb
                    a.Emit(0x81, 0xFA, 0xEF, 0x00, 0x00, 0x00);               // cmp edx,239
                    a.Jcc32(0x87, "vehdone");                                 // ja
                    a.Emit(0xC7, 0x83, 0x04, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);  // mov dword [ebx+0x204],0
                    a.Label("vehdone");

                    // bit0/bit1: 在命中点放爆炸
                    a.Emit(0xF7, 0xC7, 0x03, 0x00, 0x00, 0x00);               // test edi,3
                    a.Jcc32(0x84, "end");
                    a.Emit(0x8B, 0x74, 0x24, 0x30);                           // mov esi,[esp+0x30] (arg4 vecEnd)
                    a.Emit(0x6A, 0x00);                                       // push 0  processVehicleBombTimer
                    a.Emit(0x53);                                             // push ebx (entity)
                    a.Emit(0x68); a.Dword(0x41F00000);                        // push 30.0f visibleDistance
                    a.Emit(0xBA); a.Dword(0x40400000);                        // mov edx, 3.0f radius
                    a.Emit(0xF7, 0xC7, 0x01, 0x00, 0x00, 0x00);               // test edi,1
                    a.Jcc32(0x85, "radius");                                  // jne radius
                    a.Emit(0xBA); a.Dword(0x3F4CCCCD);                        // mov edx, 0.8f
                    a.Label("radius");
                    a.Emit(0x52);                                             // push edx
                    a.Emit(0x56);                                             // push esi (point)
                    a.Emit(0xBA); a.Dword(F_TRIGGER_EXPLOSION);               // mov edx, TriggerExplosion
                    a.Emit(0xFF, 0xD2);                                       // call edx
                    a.Emit(0x83, 0xC4, 0x14);                                 // add esp,20
                    a.Label("end");
                    a.Emit(0x61);                                             // popad
                    a.Emit(0x83, 0x3D); a.Dword(mode + 8); a.Emit(0x00);      // cmp dword [mode+8],0
                    a.Jcc32(0x85, "testret");
                    a.Bytes(stolen);                                          // 原指令
                    int jmpPos = a.Pos;                                       // 相对 jmp 回目标+N
                    int back = (int)(F_DO_BULLET_IMPACT + (uint)stolen.Length) - (int)(cave + (uint)jmpPos + 5);
                    a.Emit(0xE9);
                    a.Dword((uint)back);
                    a.Label("testret");
                    a.Emit(0xC7, 0x05); a.Dword(mode + 8); a.Dword(0);        // mov dword [mode+8],0
                    a.Emit(0xC2, 0x1C, 0x00);                                 // ret 0x1C (7 个参数)
                    return a.Build();
                });
        }

        public static void SetBulletMode(bool explosive, bool burning, bool oneHitVehicle, bool record)
        {
            int bits = (explosive ? 1 : 0) | (burning ? 2 : 0) | (oneHitVehicle ? 4 : 0) | (record ? 0x40 : 0);
            bool want = bits != 0;
            if (want)
            {
                if (!EnsureBulletHook()) return;
                Bullet.SetMode(bits);
            }
            else if (Bullet.Installed)
            {
                Bullet.Uninstall();
            }
        }

        /// <summary>cave 记录的命中序号（每次玩家子弹命中 +1）。</summary>
        public static int BulletHitSeq()
        {
            if (!Bullet.Installed || !G.Ready) return 0;
            return G.P.ReadInt32(Bullet.ModeAddr + 0x18);
        }

        /// <summary>cave 记录的命中实体指针（可为 0）。</summary>
        public static uint BulletHitEntity()
        {
            if (!Bullet.Installed || !G.Ready) return 0;
            return G.P.ReadUInt32(Bullet.ModeAddr + 0x1C);
        }

        /// <summary>cave 记录的命中点坐标。</summary>
        public static void BulletHitPoint(out float x, out float y, out float z)
        {
            x = y = z = 0f;
            if (!Bullet.Installed || !G.Ready) return;
            x = G.P.ReadFloat(Bullet.ModeAddr + 0x20);
            y = G.P.ReadFloat(Bullet.ModeAddr + 0x24);
            z = G.P.ReadFloat(Bullet.ModeAddr + 0x28);
        }

        public static void UninstallAll()
        {
            Bullet.Uninstall();
            Pierce.Uninstall();
            Scale.Uninstall();
            Script.Uninstall();
        }

        // ---------------- 身体缩放候选钩子 ----------------
        // 挂在任意候选函数入口：当 ecx==玩家 ped 时把 +0x04/+0x14/+0x24 三条基向量
        // 幂等缩放到 [mode+0x10]（不管当前长度多少，归一化后乘目标值），再执行原指令跳回。
        public static bool EnsureScaleHookAt(uint target, float scale)
        {
            if (Scale.Installed)
            {
                if (Scale.Target == target) { SetScaleValue(scale); return true; }
                Scale.Uninstall();
            }
            if (!G.Ready) return false;
            CodeHook.CleanupStale(G.P, target);
            bool ok = Scale.Install(G.P, "scale@" + target.ToString("X"), target, 5,
                delegate(uint cave, uint mode, byte[] stolen)
                {
                    return ScaleCaveBytes(cave, mode, stolen, target);
                });
            if (ok) SetScaleValue(scale);
            return ok;
        }

        /// <summary>生成缩放 cave；公开供离线 dump 校验。</summary>
        public static byte[] ScaleCaveBytes(uint cave, uint mode, byte[] stolen, uint target)
        {
                    Asm a = new Asm();
                    a.Emit(0x60);                                             // pushad
                    a.Emit(0x8B, 0x74, 0x24, 0x18);                           // mov esi,[esp+0x18] (ecx)
                    a.Emit(0xA1); a.Dword(G.PLAYER_PED_PTR);                  // mov eax,[player ped]
                    a.Emit(0x85, 0xC0);                                       // test eax,eax
                    a.Jcc32(0x84, "end");
                    a.Emit(0x3B, 0xF0);                                       // cmp esi,eax
                    a.Jcc32(0x85, "end");
                    a.Emit(0xF3, 0x0F, 0x10, 0x1D); a.Dword(mode + 0x10);     // movss xmm3,[mode+0x10]
                    a.Emit(0x0F, 0xC6, 0xDB, 0x00);                           // shufps xmm3,xmm3,0
                    a.Emit(0xF3, 0x0F, 0x10, 0x25); a.Dword(mode + 0x14);     // movss xmm4,[mode+0x14] eps
                    a.Emit(0x0F, 0xC6, 0xE4, 0x00);                           // shufps xmm4,xmm4,0
                    // 只缩 clump 根帧 modelling：渲染前引擎会按 modelling 重算 LTM，实体矩阵不动（不干扰碰撞/相机）
                    a.Emit(0x8B, 0x46, 0x4C);                                 // mov eax,[esi+0x4C]
                    a.Emit(0x85, 0xC0); a.Jcc32(0x84, "nofr");
                    a.Emit(0x80, 0x38, 0x02); a.Jcc32(0x85, "nofr");          // cmp byte [eax],2 (rpCLUMP) ; jne
                    a.Emit(0x8B, 0x40, 0x04);                                 // mov eax,[eax+4]
                    a.Emit(0x85, 0xC0); a.Jcc32(0x84, "nofr");
                    EmitScaleVec(a, 0x40, 0x10, "f0");
                    EmitScaleVec(a, 0x40, 0x20, "f1");
                    EmitScaleVec(a, 0x40, 0x30, "f2");
                    a.Label("nofr");
                    // 大头（只缩头骨）：mode+0x1C 非 0 时，按 mode+0x18 缩放 [mode+0x20] 指向的帧
                    a.Emit(0x83, 0x3D); a.Dword(mode + 0x1C); a.Emit(0x00);   // cmp dword [mode+0x1C],0
                    a.Jcc32(0x84, "nohd");
                    a.Emit(0xA1); a.Dword(mode + 0x20);                       // mov eax,[mode+0x20]
                    a.Emit(0x85, 0xC0); a.Jcc32(0x84, "nohd");               // test eax,eax ; je
                    a.Emit(0xF3, 0x0F, 0x10, 0x1D); a.Dword(mode + 0x18);     // movss xmm3,[mode+0x18]
                    a.Emit(0x0F, 0xC6, 0xDB, 0x00);                           // shufps xmm3,xmm3,0
                    EmitScaleVec(a, 0x40, 0x10, "h0");
                    EmitScaleVec(a, 0x40, 0x20, "h1");
                    EmitScaleVec(a, 0x40, 0x30, "h2");
                    a.Label("nohd");
                    a.Emit(0xA1); a.Dword(mode + 4);                          // mov eax,[mode+4]
                    a.Emit(0x40);                                             // inc eax
                    a.Emit(0xA3); a.Dword(mode + 4);                          // mov [mode+4],eax
                    a.Label("end");
                    a.Emit(0x61);                                             // popad
                    a.Bytes(stolen);
                    int jmpPos = a.Pos;
                    int back = (int)(target + (uint)stolen.Length) - (int)(cave + (uint)jmpPos + 5);
                    a.Emit(0xE9); a.Dword((uint)back);
                    return a.Build();
        }

        public static void SetScaleValue(float scale)
        {
            if (!Scale.Installed || !G.Ready) return;
            G.P.WriteFloat(Scale.ModeAddr + 0x10, scale);
            G.P.WriteFloat(Scale.ModeAddr + 0x14, 0.000001f);
        }

        /// <summary>大头：k=1 或 frame=0 时关；否则每帧把该帧 modelling 缩放到 k。</summary>
        public static void SetHeadScale(float k, uint frame)
        {
            if (!Scale.Installed || !G.Ready) return;
            G.P.WriteFloat(Scale.ModeAddr + 0x18, k);
            Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)(Scale.ModeAddr + 0x1C), (k != 1f && frame != 0) ? 1 : 0);
            Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)(Scale.ModeAddr + 0x20), (int)frame);
        }

        /// <summary>生成「把 [reg+off] 的 16 字节向量幂等缩放到 xmm3」的机器码；reg 用 modrm 0x46=esi / 0x40=eax。</summary>
        private static void EmitScaleVec(Asm a, byte modrmBase, byte off, string tag)
        {
            string skip = "sk" + tag;
            a.Emit(0x0F, 0x10, modrmBase, off);      // movups xmm0,[reg+off]
            a.Emit(0x0F, 0x28, 0xC8);                // movaps xmm1,xmm0
            a.Emit(0x0F, 0x59, 0xC9);                // mulps xmm1,xmm1
            a.Emit(0x0F, 0x28, 0xD1);                // movaps xmm2,xmm1
            a.Emit(0x0F, 0xC6, 0xD2, 0x4E);          // shufps xmm2,xmm2,0x4E
            a.Emit(0x0F, 0x58, 0xCA);                // addps xmm1,xmm2
            a.Emit(0x0F, 0x28, 0xD1);                // movaps xmm2,xmm1
            a.Emit(0x0F, 0xC6, 0xD2, 0xB1);          // shufps xmm2,xmm2,0xB1
            a.Emit(0x0F, 0x58, 0xCA);                // addps xmm1,xmm2
            a.Emit(0x0F, 0x51, 0xC9);                // sqrtps xmm1,xmm1
            a.Emit(0x0F, 0x2F, 0xCC);                // comiss xmm1,xmm4
            a.Jcc32(0x86, skip);                     // jbe skip
            a.Emit(0x0F, 0x5E, 0xC1);                // divps xmm0,xmm1
            a.Emit(0x0F, 0x59, 0xC3);                // mulps xmm0,xmm3
            a.Emit(0x0F, 0x11, modrmBase, off);      // movups [reg+off],xmm0
            a.Label(skip);
        }

        public static int ScaleHits()
        {
            if (!Scale.Installed || !G.Ready) return 0;
            return G.P.ReadInt32(Scale.ModeAddr + 4);
        }

        /// <summary>
        /// 整身缩放：取玩家 ped 的虚表槽位 12（实测评测为每帧渲染路径入口，0x4FE4C0），
        /// 在该函数入口把 clump 根帧 modelling 三轴幂等缩放到 k。实体矩阵不动。
        /// </summary>
        public static bool EnsureBodyScale(float k)
        {
            if (!G.Ready) return false;
            if (k < 0.1f) k = 0.1f;
            uint ped = G.PlayerPed();
            if (ped == 0) return false;
            uint vt = G.P.ReadUInt32(ped);
            if (vt < 0x10000 || vt > 0xBFFFFFFF) return false;
            uint fn = G.P.ReadUInt32(vt + 12 * 4);
            if (fn < 0x401000 || fn > 0x6FFFFF) return false;
            return EnsureScaleHookAt(fn, k);
        }

        /// <summary>关掉整身缩放（卸钩并回写原字节）。</summary>
        public static void DisableBodyScale()
        {
            if (Scale.Installed) Scale.Uninstall();
        }

        /// <summary>
        /// 后置钩子：把目标函数搬进 cave，先以原参数调用完整原函数（thiscall，ecx=this），
        /// 返回后再对「玩家 ped 的实体矩阵 + clump 根帧 modelling/LTM」做幂等缩放。
        /// 这样缩放发生在游戏把 entity matrix 同步到帧之后，渲染会看到放大后的矩阵。
        /// </summary>
        public static bool EnsurePostHookAt(uint target, float scale)
        {
            if (Post.Installed)
            {
                if (Post.Target == target) { SetPostScaleValue(scale); return true; }
                Post.Uninstall();
            }
            if (!G.Ready) return false;
            CodeHook.CleanupStale(G.P, target);
            bool ok = Post.Install(G.P, "post@" + target.ToString("X"), target, 5,
                delegate(uint cave, uint mode, byte[] stolen)
                {
                    Asm a = new Asm();
                    a.Emit(0x60);                                             // pushad
                    a.Emit(0x8B, 0xF1);                                       // mov esi,ecx (this)
                    a.Emit(0xA1); a.Dword(G.PLAYER_PED_PTR);                  // mov eax,[player ped]
                    a.Emit(0x85, 0xC0);                                       // test eax,eax
                    a.Jcc32(0x84, "orig");
                    a.Emit(0x3B, 0xF0);                                       // cmp esi,eax
                    a.Jcc32(0x85, "orig");
                    // 是玩家 ped：先跑完整原函数
                    a.Emit(0x83, 0xEC, 0x0C);                                 // sub esp,12 （对齐）
                    a.Emit(0x8B, 0xCE);                                       // mov ecx,esi
                    a.Call32("tramp");
                    a.Emit(0x83, 0xC4, 0x0C);                                 // add esp,12
                    // k 广播到 xmm3
                    a.Emit(0xF3, 0x0F, 0x10, 0x1D); a.Dword(mode + 0x10);     // movss xmm3,[mode+0x10]
                    a.Emit(0x0F, 0xC6, 0xDB, 0x00);                           // shufps xmm3,xmm3,0
                    // 实体矩阵三向量
                    a.Emit(0x8D, 0x7E, 0x04); a.Call32("scalev");             // lea edi,[esi+4]
                    a.Emit(0x8D, 0x7E, 0x14); a.Call32("scalev");
                    a.Emit(0x8D, 0x7E, 0x24); a.Call32("scalev");
                    // clump 根帧 modelling(+0x10) 与 LTM(+0x50)
                    a.Emit(0x8B, 0x46, 0x4C);                                 // mov eax,[esi+0x4C]
                    a.Emit(0x85, 0xC0); a.Jcc32(0x84, "done");
                    a.Emit(0x80, 0x38, 0x02); a.Jcc32(0x85, "done");          // cmp byte [eax],2 ; jne
                    a.Emit(0x8B, 0x40, 0x04);                                 // mov eax,[eax+4] frame
                    a.Emit(0x85, 0xC0); a.Jcc32(0x84, "done");
                    a.Emit(0x8D, 0xB8, 0x10, 0x00, 0x00, 0x00);               // lea edi,[eax+0x10]
                    a.Call32("scalev");
                    a.Emit(0x8D, 0xB8, 0x20, 0x00, 0x00, 0x00);               // lea edi,[eax+0x20]
                    a.Call32("scalev");
                    a.Emit(0x8D, 0xB8, 0x30, 0x00, 0x00, 0x00);               // lea edi,[eax+0x30]
                    a.Call32("scalev");
                    a.Emit(0x8D, 0xB8, 0x50, 0x00, 0x00, 0x00);               // lea edi,[eax+0x50]
                    a.Call32("scalev");
                    a.Emit(0x8D, 0xB8, 0x60, 0x00, 0x00, 0x00);               // lea edi,[eax+0x60]
                    a.Call32("scalev");
                    a.Emit(0x8D, 0xB8, 0x70, 0x00, 0x00, 0x00);               // lea edi,[eax+0x70]
                    a.Call32("scalev");
                    a.Emit(0xA1); a.Dword(mode + 4);                          // mov eax,[mode+4]
                    a.Emit(0x40);
                    a.Emit(0xA3); a.Dword(mode + 4);                          // mov [mode+4],eax
                    a.Jmp32("done");
                    a.Label("orig");
                    a.Emit(0x83, 0xEC, 0x0C);
                    a.Emit(0x8B, 0xCE);
                    a.Call32("tramp");
                    a.Emit(0x83, 0xC4, 0x0C);
                    a.Label("done");
                    a.Emit(0x61);                                             // popad
                    a.Emit(0xC3);                                             // ret thiscall
                    a.Label("scalev");
                    a.Emit(0x0F, 0x10, 0x07);                                 // movups xmm0,[edi]
                    a.Emit(0x0F, 0x28, 0xC8);                                 // movaps xmm1,xmm0
                    a.Emit(0x0F, 0x59, 0xC9);                                 // mulps xmm1,xmm1
                    a.Emit(0x0F, 0x28, 0xD1);                                 // movaps xmm2,xmm1
                    a.Emit(0x0F, 0xC6, 0xD2, 0x4E);                           // shufps xmm2,xmm2,0x4E
                    a.Emit(0x0F, 0x58, 0xCA);                                 // addps xmm1,xmm2
                    a.Emit(0x0F, 0x28, 0xD1);                                 // movaps xmm2,xmm1
                    a.Emit(0x0F, 0xC6, 0xD2, 0xB1);                           // shufps xmm2,xmm2,0xB1
                    a.Emit(0x0F, 0x58, 0xCA);                                 // addps xmm1,xmm2
                    a.Emit(0x0F, 0x51, 0xC9);                                 // sqrtps xmm1,xmm1
                    a.Emit(0xF3, 0x0F, 0x10, 0x25); a.Dword(mode + 0x14);     // movss xmm4,[mode+0x14] epsilon
                    a.Emit(0x0F, 0xC6, 0xE4, 0x00);                           // shufps xmm4,xmm4,0
                    a.Emit(0x0F, 0x2F, 0xCC);                                 // comiss xmm1,xmm4
                    a.Jcc32(0x86, "skipv");                                   // jbe skipv (len<=eps 或 NaN 不写)
                    a.Emit(0x0F, 0x5E, 0xC1);                                 // divps xmm0,xmm1
                    a.Emit(0x0F, 0x59, 0xC3);                                 // mulps xmm0,xmm3
                    a.Emit(0x0F, 0x11, 0x07);                                 // movups [edi],xmm0
                    a.Label("skipv");
                    a.Emit(0xC3);                                             // ret
                    a.Label("tramp");
                    a.Bytes(stolen);
                    int jmpPos = a.Pos;
                    int back = (int)(target + (uint)stolen.Length) - (int)(cave + (uint)jmpPos + 5);
                    a.Emit(0xE9); a.Dword((uint)back);
                    return a.Build();
                });
            if (ok) SetPostScaleValue(scale);
            return ok;
        }

        public static void SetPostScaleValue(float scale)
        {
            if (!Post.Installed || !G.Ready) return;
            G.P.WriteFloat(Post.ModeAddr + 0x10, scale);
            G.P.WriteFloat(Post.ModeAddr + 0x14, 0.000001f);
        }

        public static int PostHits()
        {
            if (!Post.Installed || !G.Ready) return 0;
            return G.P.ReadInt32(Post.ModeAddr + 4);
        }

        /// <summary>穿墙弹：挂 CWorld::ProcessLineOfSight，开火时强制 buildings=false + 穿透检测。</summary>
        public static bool EnsurePierceHook()
        {
            if (Pierce.Installed) return true;
            if (!G.Ready) return false;
            CodeHook.CleanupStale(G.P, F_PROCESS_LINE);
            return Pierce.Install(G.P, "ProcessLineOfSight", F_PROCESS_LINE, 5,
                delegate(uint cave, uint mode, byte[] stolen)
                {
                    Asm a = new Asm();
                    a.Emit(0x60);                                             // pushad
                    a.Emit(0xA1); a.Dword(mode);                              // mov eax,[mode]
                    a.Emit(0x85, 0xC0);                                       // test eax,eax
                    a.Jcc32(0x84, "end");
                    a.Emit(0x83, 0x3D); a.Dword(mode + 0x10); a.Emit(0x00);   // cmp dword [mode+0x10],0
                    a.Jcc32(0x84, "end");
                    a.Emit(0xC7, 0x44, 0x24, 0x34, 0x00, 0x00, 0x00, 0x00);   // mov dword [esp+0x34],0  buildings=false
                    a.Emit(0xC7, 0x44, 0x24, 0x50, 0x01, 0x00, 0x00, 0x00);   // mov dword [esp+0x50],1  shootThrough=true
                    a.Label("end");
                    a.Emit(0x61);                                             // popad
                    a.Bytes(stolen);
                    int jmpPos = a.Pos;
                    int back = (int)(F_PROCESS_LINE + (uint)stolen.Length) - (int)(cave + (uint)jmpPos + 5);
                    a.Emit(0xE9); a.Dword((uint)back);
                    return a.Build();
                });
        }

        public static void SetPierceMode(bool on)
        {
            if (on)
            {
                if (!EnsurePierceHook()) return;
                Pierce.SetMode(1);
            }
            else if (Pierce.Installed) Pierce.Uninstall();
        }

        /// <summary>开火标志：只在鼠标左键按着的时候改参数，避免影响 AI/相机的 LOS。</summary>
        public static void PierceFiring(bool firing)
        {
            if (!Pierce.Installed || !G.Ready) return;
            Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)(Pierce.ModeAddr + 0x10), firing ? 1 : 0);
        }
    }
}
