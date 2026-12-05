// Scm.cs - runs one game script command at a time inside the game process.
// Same mechanism the community DLL trainer uses: a fake CRunningScript is
// pointed at a command buffer and CRunningScript::ProcessOneCommand runs it.
// The only difference is that our buffers live in the game's own memory,
// because the script pointer has to be reachable from the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace VCMod
{
    /// <summary>Marks a parameter as "write the result into local N".</summary>
    internal sealed class OutLocal
    {
        public readonly int Index;
        public OutLocal(int i) { Index = i; }
    }

    /// <summary>SCM 的 8 字节字符串参数（GXT key 等）。</summary>
    internal sealed class ScmText
    {
        public readonly string Value;
        public ScmText(string s) { Value = s ?? ""; }
    }

    internal static class Scm
    {
        public const uint F_PROCESS_ONE_COMMAND = 0x44FBE0;
        public const uint SCRIPT_SPACE = 0x821280;

        private static uint _cmd;      // command bytes
        private static uint _script;   // fake CRunningScript
        private static bool _ready;
        private static bool _mainThread;   // 是否已挂上 ProcessOneCommand 钩子（命令改由游戏主线程执行）
        /// <summary>只有修改器自己的进程装钩子；VCTest 等外部工具仍走远程调用，避免两个进程抢同一个 cave。</summary>
        public static bool HookEnabled = false;
        /// <summary>游戏脚本 VM 是否在跑（暂停菜单时为 false）。由 20ms 周期任务调用 PollVm 刷新。</summary>
        private static volatile bool _vmActive = true;
        private static ushort _lastCounter;
        private static int _sameCount;
        private static bool _counterInit;
        public static string LastError = "";

        public static bool Ready { get { return _ready && G.Ready; } }
        public static bool MainThreadMode { get { return _mainThread; } }
        public static uint CmdAddr { get { return _cmd; } }
        public static uint ScriptAddr { get { return _script; } }

        /// <summary>Allocates the game-side buffers. Call after every (re)attach.</summary>
        public static void Init()
        {
            _ready = false;
            LastError = "";
            if (!G.Ready) { LastError = "未连接"; return; }
            _cmd = G.Alloc(0x400);
            _script = G.Alloc(0x200);
            if (_cmd == 0 || _script == 0) { LastError = "申请游戏内存失败"; return; }
            _ready = true;
            // 把命令执行搬到游戏主线程：远程线程直接调 ProcessOneCommand 会和游戏脚本线程
            // 抢 ScriptParams（0x7D7438 起），实测会 0xC0000005 / 偏移 0（隐藏雷达、自由相机）。
            _mainThread = HookEnabled && Hooks.EnsureScriptHook();
            if (HookEnabled && !_mainThread) LastError = "主线程钩子未装上，退回远程线程";
            _counterInit = false; _vmActive = true; _sameCount = 0;
        }

        public static void Shutdown()
        {
            if (!G.Ready) return;
            if (_cmd != 0) G.Free(_cmd);
            if (_script != 0) G.Free(_script);
            _cmd = 0; _script = 0; _ready = false;
        }

        /// <summary>20ms 周期调用：用脚本命令计数器判断游戏脚本线程是否在跑（暂停菜单时不动）。</summary>
        public static void PollVm()
        {
            if (!_ready || !G.Ready) return;
            ushort c = ReadCounter();
            if (!_counterInit) { _counterInit = true; _lastCounter = c; return; }
            if (c != _lastCounter) { _lastCounter = c; _sameCount = 0; _vmActive = true; }
            else if (++_sameCount >= 10) _vmActive = false;   // 连续 200ms 不动才判定暂停，避开暂停/恢复的临界帧
        }

        private static ushort ReadCounter()
        {
            byte[] b = G.P.ReadBytes(G.SCRIPT_CMD_COUNTER, 2);
            if (b == null || b.Length < 2) return 0;
            return (ushort)(b[0] | (b[1] << 8));
        }

        /// <summary>再等一段确认脚本计数器完全停住（暂停/加载），停住才允许远程执行。</summary>
        private static bool WaitVmStopped(int ms)
        {
            ushort last = ReadCounter();
            int stable = 0;
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Thread.Sleep(20);
                ushort c = ReadCounter();
                if (c != last) { last = c; stable = 0; }
                else if (++stable >= 10) { _vmActive = false; return true; }
            }
            if (stable >= 10) { _vmActive = false; return true; }
            _vmActive = true;
            return false;
        }

        public static bool VmActive { get { return _vmActive; } }

        /// <summary>轮询等脚本计数器动一次（游戏从暂停/加载恢复）；等到返回 true。</summary>
        private static bool WaitVmActive(int ms)
        {
            if (!_ready || !G.Ready) return false;
            ushort last = G.ScriptCounter();
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Thread.Sleep(50);
                if (G.ScriptCounter() != last) { _vmActive = true; return true; }
            }
            return false;
        }

        /// <summary>Builds and runs one command; returns local 0 (or the value of the first Out).</summary>
        public static int Run(int opcode, params object[] args)
        {
            return RunImpl(250, true, opcode, args);
        }

        /// <summary>运行一条带 8 字节字符串参数的 SCM 指令（如 0318 set_latest_mission_passed）。</summary>
        public static int RunText(int opcode, string text)
        {
            return RunImpl(250, true, opcode, new object[] { new ScmText(text) });
        }

        /// <summary>运行一条 字符串 + 若干整数 的 SCM 指令（如 01E3 M_PASS 文本）。</summary>
        public static int RunTextNumber(int opcode, string text, params object[] args)
        {
            object[] all = new object[args.Length + 1];
            all[0] = new ScmText(text);
            Array.Copy(args, 0, all, 1, args.Length);
            return RunImpl(250, true, opcode, all);
        }

        /// <summary>同 Run，但最多等 waitMs 毫秒；周期任务用短超时，且不退回远程执行。</summary>
        public static int RunWait(int waitMs, int opcode, params object[] args)
        {
            return RunImpl(waitMs, false, opcode, args);
        }

        private static int RunImpl(int waitMs, bool allowRemote, int opcode, object[] args)
        {
            if (!Ready) return -1;
            // UI 发起的命令：先确认游戏脚本 VM 在跑（失焦/暂停菜单时计数器会停），必要时 Esc 关菜单。
            // 暂停时远程执行 CREATE_CHAR/CREATE_CAR 是实测 0xC0000005（偏移 0）的来源，绝不能走。
            if (allowRemote)
            {
                G.ResumeGame(900);
                // 刚切页签、或游戏正从暂停菜单恢复时，脚本计数器可能还要约 1 秒才开始动。
                // 旧实现只做一次 80ms 采样，会把本可执行的命令误判成「脚本线程暂停」直接放弃
                // （实测 12:35 / 12:39 的「刷出这辆车」失败）。这里最多再等 1.2s，并补一次唤醒。
                if (!_vmActive && !WaitVmActive(1200))
                {
                    G.ResumeGame(600);
                    WaitVmActive(800);
                }
            }
            // 后台周期任务和 UI 线程都会走这里；命令缓冲是共用的，必须串行，
            // 否则两条命令的内容会互相覆盖，ProcessOneCommand 解析出错会直接把游戏带崩。
            lock (_runLock)
            {
                return RunLocked(opcode, args, waitMs, allowRemote);
            }
        }

        private static readonly object _runLock = new object();

        private static int RunLocked(int opcode, object[] args, int waitMs, bool allowRemote)
        {
            LastError = "";   // 每条命令从干净状态开始，调用方靠它判断本条是否失败
            List<byte> b = new List<byte>(64);
            b.Add((byte)(opcode & 0xFF));
            b.Add((byte)((opcode >> 8) & 0xFF));
            int firstOut = -1;
            foreach (object a in args)
            {
                if (a is OutLocal)
                {
                    b.Add(0x03);
                    int idx = ((OutLocal)a).Index;
                    b.Add((byte)(idx & 0xFF));
                    b.Add((byte)(idx >> 8));
                    if (firstOut < 0) firstOut = idx;
                }
                else if (a is float)
                {
                    b.Add(0x06);
                    AddDword(b, BitConverter.ToUInt32(BitConverter.GetBytes((float)a), 0));
                }
                else if (a is bool)
                {
                    b.Add(0x01);
                    AddDword(b, (bool)a ? 1u : 0u);
                }
                else if (a is ScmText)
                {
                    byte[] s = new byte[8];
                    byte[] src = Encoding.ASCII.GetBytes(((ScmText)a).Value);
                    Array.Copy(src, s, Math.Min(8, src.Length));
                    b.AddRange(s);
                }
                else
                {
                    b.Add(0x01);
                    AddDword(b, (uint)Convert.ToInt32(a));
                }
            }
            b.Add(0x00); b.Add(0x00); b.Add(0x00); b.Add(0x00);   // stray end marker

            byte[] cmd = b.ToArray();
            // 暂停时（脚本 VM 停住）绝不再退回远程线程执行：远程 ProcessOneCommand 与游戏
            // 脚本线程抢 ScriptParams / 实体池，实测会 0xC0000005（偏移 0）。
            // 只有主线程钩子都没装上（_mainThread=false）时才保留远程调用作为最后手段。
            bool doRemote = !_mainThread;
            if (!doRemote && !_vmActive) { LastError = "游戏脚本线程暂停（切回游戏后再试）"; return -1; }
            if (!doRemote)
            {
                uint mode = Hooks.Script.ModeAddr;
                // 上一条还没跑完（游戏停在菜单/加载时会出现）就直接放弃，别覆盖缓冲
                if (!WaitIdle(mode, waitMs)) { LastError = "游戏脚本线程忙碌（切回游戏或关闭菜单后重试）"; return -1; }
                if (!G.P.WriteBytes(_cmd, cmd)) { LastError = "写命令失败"; return -1; }
                if (!WriteScript()) { LastError = "写脚本结构失败"; return -1; }
                Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)(mode + 4), (int)_script);
                Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)mode, 1);       // 交给主线程钩子
                if (WaitIdle(mode, waitMs)) return ReadOut(firstOut);
                int st = G.P.ReadInt32(mode);
                if (st == 1)
                {
                    // 没被主线程领取：先撤销排队，避免 mode 卡在 1 把后续命令全堵死。
                    // 不再退回远程执行——暂停/加载时远程跑 SCM 会与游戏脚本线程抢状态，实测崩溃。
                    Native.WriteInt32Slot(G.P.Handle, (IntPtr)(int)mode, 0);
                    LastError = "游戏脚本线程忙（命令已撤销，切回游戏后重试）";
                    return -1;
                }
                else if (st == 0) return ReadOut(firstOut);
                else { LastError = "命令正在执行中"; return -1; }
            }
            // 远程执行：脚本 VM 停着（暂停菜单/加载）时是安全的；钩子装不上时也只能走这里
            if (!G.P.WriteBytes(_cmd, cmd)) { LastError = "写命令失败"; return -1; }
            if (!WriteScript()) { LastError = "写脚本结构失败"; return -1; }
            G.P.Call(F_PROCESS_ONE_COMMAND, _script);
            return ReadOut(firstOut);
        }

        private static int ReadOut(int firstOut)
        {
            // 没有 Out 参数的命令（如 020B 引爆载具）返回 0，别拿局部变量槽里的 -1 当失败
            if (firstOut < 0) return 0;
            return G.P.ReadInt32((uint)(_script + 0x30 + firstOut * 4));
        }

        /// <summary>等排队的命令被游戏主线程跑完（mode 回到 0）；超时返回 false。</summary>
        private static bool WaitIdle(uint mode, int waitMs)
        {
            if (G.P.ReadInt32(mode) == 0) return true;
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < waitMs)
            {
                Thread.Sleep(1);
                if (G.P.ReadInt32(mode) == 0) return true;
            }
            return false;
        }

        /// <summary>把假 CRunningScript 结构写进游戏内存（名字、指令指针、16 个局部变量）。</summary>
        private static bool WriteScript()
        {
            byte[] sc = new byte[0x100];
            // name at +0x08, instruction pointer at +0x10 (offset into ScriptSpace),
            // locals at +0x30 (start at -1 like the game does)
            byte[] name = System.Text.Encoding.ASCII.GetBytes("vctrain");
            Array.Copy(name, 0, sc, 8, name.Length);
            int ip = unchecked((int)(_cmd - SCRIPT_SPACE));
            Array.Copy(BitConverter.GetBytes(ip), 0, sc, 0x10, 4);
            for (int i = 0; i < 16; i++) Array.Copy(BitConverter.GetBytes(-1), 0, sc, 0x30 + i * 4, 4);
            return G.P.WriteBytes(_script, sc);
        }

        private static void AddDword(List<byte> l, uint v)
        {
            l.Add((byte)(v & 0xFF)); l.Add((byte)((v >> 8) & 0xFF));
            l.Add((byte)((v >> 16) & 0xFF)); l.Add((byte)((v >> 24) & 0xFF));
        }

        // ---------------- opcode helpers (VC 1.0 opcode numbers) ----------------
        // Only opcodes taken from the community trainer are used; each one is
        // listed with its script name so the intent is checkable.
        public const int OP_CREATE_CHAR = 0x009A;
        public const int OP_DELETE_CHAR = 0x009B;
        public const int OP_SET_CHAR_COORD = 0x00A1;
        public const int OP_SET_CAR_COORD = 0x00A6;
        public const int OP_CREATE_CAR = 0x00A5;
        public const int OP_GIVE_WEAPON = 0x01B2;
        public const int OP_SET_CHAR_ACCURACY = 0x02E2;
        public const int OP_SET_CHAR_AS_LEADER = 0x01DE;
        public const int OP_SET_CHAR_OBJ_KILL_CHAR = 0x01CB;
        public const int OP_MARK_NO_LONGER_NEEDED = 0x01C2;
        public const int OP_CHAR_ON_FIRE = 0x0326;
        public const int OP_FREEZE_CHAR = 0x04D7;
        public const int OP_DISPLAY_RADAR = 0x0581;
        public const int OP_CAN_BURST_TYRES = 0x053F;

        public static int CreatePed(int pedType, int model, float x, float y, float z)
        {
            return Run(OP_CREATE_CHAR, pedType, model, x, y, z, new OutLocal(0));
        }
        public static void DeletePed(int handle) { Run(OP_DELETE_CHAR, handle); }

        /// <summary>00A5 CREATE_CAR：由游戏按车型自己分派构造函数，飞机/直升机/火车只能走这条路。</summary>
        public static int CreateCar(int model, float x, float y, float z)
        {
            return Run(OP_CREATE_CAR, model, x, y, z, new OutLocal(0));
        }
        public static void SetPedCoords(int handle, float x, float y, float z) { Run(OP_SET_CHAR_COORD, handle, x, y, z); }
        public static void GiveWeapon(int pedHandle, int weapon, int ammo) { Run(OP_GIVE_WEAPON, pedHandle, weapon, ammo); }
        public static void SetAccuracy(int pedHandle, int acc) { Run(OP_SET_CHAR_ACCURACY, pedHandle, acc); }
        public static void SetAsLeader(int pedHandle, int leaderHandle) { Run(OP_SET_CHAR_AS_LEADER, pedHandle, leaderHandle); }
        public static void KillCharObjective(int pedHandle, int targetHandle) { Run(OP_SET_CHAR_OBJ_KILL_CHAR, pedHandle, targetHandle); }
        public static void MarkNoLongerNeeded(int handle) { Run(OP_MARK_NO_LONGER_NEEDED, handle); }
        public static void SetOnFire(int pedHandle) { Run(OP_CHAR_ON_FIRE, pedHandle); }
        public static void FreezeChar(int pedHandle, bool frozen) { Run(OP_FREEZE_CHAR, pedHandle, frozen); }
        public static void DisplayRadar(bool on) { Run(OP_DISPLAY_RADAR, on); }
        public static void CanBurstTyres(int carHandle, bool can) { Run(OP_CAN_BURST_TYRES, carHandle, can); }
    }
}
