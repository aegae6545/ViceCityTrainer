// Mission.cs - 任务层：完成标志、任务体线程检测、结算、状态修复、屏幕计时器。
// 数据来源：data\main.scm 全量反汇编（2026-12-04 重新生成，见 MissionData.cs）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VCMod
{
    internal enum MissionState
    {
        Done,        // 已完成
        InProgress,  // 进行中
        Available,   // 任务点已出现/可接
        Asset,       // 资产购买点
        Locked       // 任务点线程不在
    }

    internal sealed class MissionDef
    {
        public readonly string Name;        // 中文名
        public readonly string English;     // 英文名
        public readonly string OfferScript; // offer 脚本名（如 LAW1）
        public readonly string BodyScripts; // 任务体线程名，多个用 | 分隔
        public readonly int Index;          // start_mission 编号
        public readonly int Flag;           // 完成标志字节偏移，-1 = 无
        public readonly string Gxt;         // GXT key（如 LAW_1）
        public readonly int Reward;         // 结算奖金
        public readonly int[] NextScripts;  // 结算后要启动的 offer 脚本偏移
        public readonly string Category;    // 主线 / 资产 / 支线
        public readonly int PassStart;      // 结算段在 main.scm 的文件偏移
        public readonly string PassSig;     // 结算段前 40 字节（十六进制），运行时内存扫描用
        public readonly string PassGlobals; // 结算段会写的全局：off=val;...

        public MissionDef(string name, string english, string offer, string bodies,
                          int index, int flag, string gxt, int reward, int[] next, string category,
                          int passStart, string passSig, string passGlobals)
        {
            Name = name; English = english; OfferScript = offer; BodyScripts = bodies;
            Index = index; Flag = flag; Gxt = gxt; Reward = reward; NextScripts = next; Category = category;
            PassStart = passStart; PassSig = passSig; PassGlobals = passGlobals;
        }

        public bool HasNativePass { get { return PassSig != null && PassSig.Length >= 32; } }

        public int GlobalOff { get { return Flag; } }       // 兼容旧代码
        public string Script { get { return OfferScript; } }
        public bool HasFlag { get { return Flag >= 0; } }
        public string[] BodyNames
        {
            get
            {
                if (string.IsNullOrEmpty(BodyScripts)) return new string[0];
                return BodyScripts.Split('|');
            }
        }

        public override string ToString()
        {
            return Mission.StatusTag(this) + " " + Name + "  (" + OfferScript + ")";
        }
    }

    internal sealed class ScriptThreadInfo
    {
        public uint Ptr;
        public string Name;
        public int Ip;
        public int[] Locals = new int[16];
        public override string ToString()
        {
            return Name + "  ip=0x" + Ip.ToString("X") + "  @" + Ptr.ToString("X");
        }
    }

    internal sealed class TimerInfo
    {
        public bool Active;
        public int Slot;
        public uint VarOff;
        public string Text = "";
        public int Ms;
        public int Direction;
        public override string ToString()
        {
            if (!Active) return "无活动计时器";
            return (Text.Length > 0 ? Text + "  " : "") + FormatMs(Ms) + "  (槽" + Slot + " 变量偏移 0x" + VarOff.ToString("X") + ")";
        }
        public static string FormatMs(int ms)
        {
            if (ms < 0) ms = 0;
            int total = ms / 1000;
            int m = total / 60, s = total % 60;
            return m.ToString("D2") + ":" + s.ToString("D2");
        }
    }

    internal static class Mission
    {
        public const uint SCRIPT_SPACE = 0x821280;
        public const uint ACTIVE_SCRIPTS = 0x975338;    // CTheScripts::pActiveScripts
        public const uint TIMER_BASE = 0x9B6CF8;        // CUserDisplay::OnscnTimer
        public const int TIMER_STRIDE = 0x3C;
        public const int TIMER_SLOTS = 4;
        public const int TIMER_VAR = 0x00;
        public const int TIMER_TEXT = 0x04;
        public const int TIMER_ACTIVE = 0x38;
        public const int TIMER_DIR = 0x39;
        public const int TIMER_DISPLAY = 0xF0;
        public const int TIMER_FROZEN = 0xF1;

        /// <summary>$ONMISSION 的全局变量字节偏移（main.scm 里 0180 的参数 1252）。</summary>
        public const int ONMISSION_OFF = 1252;
        /// <summary>SCM 里现成的 004E terminate_this_script 指令位置。</summary>
        public const int END_THREAD_OFF = 0x0B0BE;
        /// <summary>SCM 里现成的 00D8 mission_has_finished + 004E end_thread 清理桩。</summary>
        public const int CLEANUP_OFF = 0x2F91F;

        public static MissionDef[] All { get { return MissionData.All; } }

        // ---- 全局变量 ----------------------------------------------------
        public static int ReadGlobal(int off)
        {
            if (!G.Ready) return 0;
            return G.P.ReadInt32((uint)(SCRIPT_SPACE + (uint)off));
        }
        public static void WriteGlobal(int off, int v)
        {
            if (G.Ready) G.P.WriteInt32((uint)(SCRIPT_SPACE + (uint)off), v);
        }

        public static bool IsCompleted(MissionDef m)
        {
            return m != null && m.HasFlag && ReadGlobal(m.Flag) == 1;
        }
        public static void SetCompleted(MissionDef m, bool done)
        {
            if (m == null || !m.HasFlag) return;
            WriteGlobal(m.Flag, done ? 1 : 0);
        }

        // ---- 活动脚本线程 ------------------------------------------------
        public static List<ScriptThreadInfo> GetThreads()
        {
            List<ScriptThreadInfo> list = new List<ScriptThreadInfo>();
            if (!G.Ready) return list;
            uint p = G.P.ReadUInt32(ACTIVE_SCRIPTS);
            HashSet<uint> seen = new HashSet<uint>();
            for (int i = 0; i < 128 && p >= 0x10000 && p <= 0xBFFFFFFF; i++)
            {
                if (!seen.Add(p)) break;
                byte[] probe = G.P.ReadBytes(p, 4);
                if (probe == null || probe.Length < 4) break;
                uint next = BitConverter.ToUInt32(probe, 0);
                ScriptThreadInfo t = new ScriptThreadInfo();
                t.Ptr = p;
                byte[] nb = G.P.ReadBytes((uint)(p + 0x08), 8);
                if (nb != null)
                {
                    int n = Array.IndexOf(nb, (byte)0);
                    if (n < 0) n = 8;
                    t.Name = Encoding.ASCII.GetString(nb, 0, n);
                }
                t.Ip = G.P.ReadInt32((uint)(p + 0x10));
                for (int j = 0; j < 16; j++)
                    t.Locals[j] = G.P.ReadInt32((uint)(p + 0x30 + j * 4));
                list.Add(t);
                p = next;
            }
            return list;
        }

        public static ScriptThreadInfo FindThread(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (ScriptThreadInfo t in GetThreads())
                if (string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        public static void SetLocal(ScriptThreadInfo t, int idx, int value)
        {
            if (!G.Ready || t == null || idx < 0 || idx > 15) return;
            G.P.WriteInt32((uint)(t.Ptr + 0x30 + idx * 4), value);
        }

        // ---- 任务识别 ----------------------------------------------------
        public static MissionDef FindByOffer(string offer)
        {
            foreach (MissionDef m in All)
                if (string.Equals(m.OfferScript, offer, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        public static MissionDef FindByIndex(int idx)
        {
            foreach (MissionDef m in All) if (m.Index == idx) return m;
            return null;
        }

        /// <summary>活动线程名命中任务体表 → 该任务正在跑。</summary>
        public static ScriptThreadInfo FindBodyThread(MissionDef m)
        {
            if (m == null || !G.Ready) return null;
            foreach (ScriptThreadInfo t in GetThreads())
                foreach (string bn in m.BodyNames)
                    if (bn.Length > 0 && string.Equals(t.Name, bn, StringComparison.OrdinalIgnoreCase))
                        return t;
            return null;
        }

        /// <summary>一次取活动线程名集合（任务页刷新用，避免每行都重读线程链）。</summary>
        public static HashSet<string> ActiveNames()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ScriptThreadInfo t in GetThreads()) set.Add(t.Name);
            return set;
        }

        public static MissionDef CurrentMission(HashSet<string> active)
        {
            if (active == null || active.Count == 0) return null;
            foreach (MissionDef m in All)
                foreach (string bn in m.BodyNames)
                    if (bn.Length > 0 && active.Contains(bn)) return m;
            return null;
        }

        public static MissionDef CurrentMission()
        {
            if (!G.Ready) return null;
            return CurrentMission(ActiveNames());
        }

        public static ScriptThreadInfo CurrentBodyThread()
        {
            MissionDef m = CurrentMission();
            return m == null ? null : FindBodyThread(m);
        }

        public static string CurrentText()
        {
            if (!G.Ready) return "当前任务：未连接";
            List<ScriptThreadInfo> ts = GetThreads();
            foreach (MissionDef m in All)
                foreach (string bn in m.BodyNames)
                {
                    if (bn.Length == 0) continue;
                    foreach (ScriptThreadInfo t in ts)
                        if (string.Equals(t.Name, bn, StringComparison.OrdinalIgnoreCase))
                            return "当前任务：" + m.Name + "（" + t.Name + " ip=0x" + t.Ip.ToString("X") + "）";
                }
            int on = ReadGlobal(ONMISSION_OFF);
            if (on != 0 && IntroActive()) return "当前任务：开场/读档过场中（intro 线程在跑）";
            if (on != 0) return "当前任务：未识别（$ONMISSION=1，任务启动中或卡住）";
            return "当前任务：无（不在任务里）";
        }

        public static MissionState GetState(MissionDef m, HashSet<string> active)
        {
            if (m == null) return MissionState.Locked;
            if (m.HasFlag && ReadGlobal(m.Flag) == 1) return MissionState.Done;
            if (active != null)
            {
                foreach (string bn in m.BodyNames)
                    if (bn.Length > 0 && active.Contains(bn)) return MissionState.InProgress;
                if (active.Contains(m.OfferScript))
                    return m.Category == "资产" ? MissionState.Asset : MissionState.Available;
            }
            return MissionState.Locked;
        }

        public static MissionState GetState(MissionDef m)
        {
            return GetState(m, ActiveNames());
        }

        public static string StatusTag(MissionState st)
        {
            switch (st)
            {
                case MissionState.Done: return "[已完成]";
                case MissionState.InProgress: return "[进行中]";
                case MissionState.Asset: return "[资产]";
                case MissionState.Available: return "[可接取]";
                default: return "[锁定]";
            }
        }

        public static string StatusTag(MissionDef m)
        {
            return StatusTag(GetState(m));
        }

        public static string StatusTag(MissionDef m, HashSet<string> active)
        {
            return StatusTag(GetState(m, active));
        }

        public static string StateColorKey(MissionDef m)
        {
            return GetState(m).ToString();
        }

        // ---- 结算（原生） ------------------------------------------------
        // 旧版合成结算漏掉任务结算段里的全局写（例如 LAW3 的 g3468=1），还会提前
        // start_new_script 下一个任务点，导致“多出来一个不该出现的任务”，进任务后黑屏。
        // 这里改成：找到任务自己的结算段，在任务线程里压返回地址后跳过去，让游戏自己
        // 跑 00D8/奖金/后续任务，等同正常通关。
        private static byte[] HexToBytes(string hex)
        {
            if (string.IsNullOrEmpty(hex) || (hex.Length & 1) != 0) return new byte[0];
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++)
                b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return b;
        }

        private static int IndexOf(byte[] hay, byte[] needle, int start)
        {
            if (hay == null || needle == null || needle.Length == 0) return -1;
            int end = hay.Length - needle.Length;
            for (int i = Math.Max(0, start); i <= end; i++)
            {
                bool ok = true;
                for (int j = 0; j < needle.Length; j++)
                    if (hay[i + j] != needle[j]) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        /// <summary>在脚本空间里找一段字节；多个命中取离 preferred 最近的那个。</summary>
        private static int FindInScriptSpace(byte[] needle, int preferred)
        {
            const int CHUNK = 0x10000;
            const int OVERLAP = 0x80;
            const int SIZE = 0x160000;
            int best = -1, bestDist = int.MaxValue;
            HashSet<int> seen = new HashSet<int>();
            for (int off = 0; off < SIZE; off += CHUNK)
            {
                int size = Math.Min(CHUNK + OVERLAP, SIZE - off);
                if (size < needle.Length) break;
                byte[] buf = G.P.ReadBytes((uint)(SCRIPT_SPACE + (uint)off), size);
                int idx = IndexOf(buf, needle, 0);
                while (idx >= 0)
                {
                    int abs = off + idx;
                    if (seen.Add(abs))
                    {
                        int d = Math.Abs(abs - preferred);
                        if (d < bestDist) { bestDist = d; best = abs; }
                    }
                    idx = IndexOf(buf, needle, idx + 1);
                }
            }
            return best;
        }

        private static bool PushReturn(ScriptThreadInfo th, int ret)
        {
            int sp = G.P.ReadUInt16((uint)(th.Ptr + 0x2C));
            if (sp < 0 || sp > 3) return false;                    // 留 2 格给结算段自己的 gosub
            if (!G.P.WriteInt32((uint)(th.Ptr + 0x14 + sp * 4), ret)) return false;
            return G.P.WriteInt16((uint)(th.Ptr + 0x2C), (short)(sp + 1));
        }

        private static string CompleteMissionNative(MissionDef m, ScriptThreadInfo th)
        {
            int oldIp = th.Ip;
            int oldSp = G.P.ReadUInt16((uint)(th.Ptr + 0x2C));
            bool pushed = false;
            byte[] sig = HexToBytes(m.PassSig);
            int pass = FindInScriptSpace(sig, oldIp);
            if (pass < 0) return m.Name + "：没找到原生结算代码（签名不匹配）";

            // 关键：任务线程栈里本来就有返回地址（mission 主流程的调用点）。
            // 结算段跑完 return 回到那里，游戏才会做真正的 mission cleanup / 启动下一个任务。
            // 千万不要自己压 00D8+004E：那会绕过主流程，留下 $ONMISSION=1（上一版就是这个错误）。
            if (oldSp == 0)
            {
                int cleanup = FindInScriptSpace(new byte[] { 0xD8, 0x00, 0x4E, 0x00 }, pass);
                if (cleanup >= 0 && PushReturn(th, cleanup)) pushed = true;
            }

            if (!G.P.WriteInt32((uint)(th.Ptr + 0x10), pass))
            {
                if (pushed) G.P.WriteInt16((uint)(th.Ptr + 0x2C), (short)oldSp);
                return m.Name + "：写入结算地址失败";
            }
            try { G.ResumeGame(1200); } catch { }

            for (int i = 0; i < 30; i++)
            {
                System.Threading.Thread.Sleep(150);
                if (m.HasFlag && ReadGlobal(m.Flag) == 1)
                {
                    System.Threading.Thread.Sleep(500);
                    return "原生结算完成：" + m.Name + "；标志 g" + m.Flag + "=1；" + CurrentText();
                }
            }
            // 没跑起来就还原 IP/栈，避免把任务线程弄坏
            G.P.WriteInt32((uint)(th.Ptr + 0x10), oldIp);
            if (pushed) G.P.WriteInt16((uint)(th.Ptr + 0x2C), (short)oldSp);
            return m.Name + "：已跳转到结算代码，但 5 秒内没看到完成标志；已还原线程 IP";
        }

        public static string DebugFindPass(MissionDef m)
        {
            if (!G.Ready) return "未连接游戏";
            if (m == null) return "没有任务";
            ScriptThreadInfo th = FindBodyThread(m);
            if (th == null) return m.Name + "：任务体线程不在";
            int pass = FindInScriptSpace(HexToBytes(m.PassSig), th.Ip);
            int cleanup = pass >= 0 ? FindInScriptSpace(new byte[] { 0xD8, 0x00, 0x4E, 0x00 }, pass) : -1;
            return m.Name + "：threadIp=0x" + th.Ip.ToString("X") +
                   " pass=0x" + pass.ToString("X") + " cleanup=0x" + cleanup.ToString("X") +
                   " sig=" + m.PassSig.Substring(0, Math.Min(24, m.PassSig.Length));
        }

        public static string CompleteMission(MissionDef m, bool settlement)
        {
            if (!G.Ready) return "未连接游戏";
            if (m == null) return "先在列表里选一个任务";
            // 先只读地确认任务体线程在，再决定要不要把游戏拉回前台。
            // 之前是先 ResumeGame 再检查：在游戏主菜单点这个按钮时，ResumeGame 会
            // 发 Esc/Enter，可能直接点中主菜单的「开始游戏 / 读取游戏」。
            ScriptThreadInfo th = FindBodyThread(m);
            if (th == null)
            {
                if (m.HasFlag && ReadGlobal(m.Flag) == 1)
                    return m.Name + "：已经完成，不需要重复结算";
                return m.Name + "：不在进行中，不能结算。请先进入任务点触发任务，再点一键完成。";
            }
            if (!m.HasNativePass)
                return m.Name + "：没有原生结算数据（资产/支线/开场电话），请在游戏里完成。";
            try { G.ResumeGame(900); } catch { }
            th = FindBodyThread(m);                 // 唤醒后重新读一次，线程可能已经结束
            if (th == null)
                return m.Name + "：任务线程在唤醒时结束了，没有执行结算";
            return CompleteMissionNative(m, th);
        }

        /// <summary>开场/读档过场线程还在跑。此时 $ONMISSION=1 是正常状态，不是卡住。</summary>
        public static bool IntroActive()
        {
            return FindThread("intro") != null;
        }

        public static string ForceCompleteCurrent()
        {
            MissionDef m = CurrentMission();
            if (m == null)
                return RepairOnMission();
            return CompleteMission(m, true);
        }

        /// <summary>清掉卡住的 $ONMISSION（不在任务里但值为 1）。</summary>
        public static string RepairOnMission()
        {
            if (!G.Ready) return "未连接游戏";
            if (G.PlayerPed() == 0) return "人物还没出现（主菜单/读档中），不能写游戏内存";
            MissionDef m = CurrentMission();
            int on = ReadGlobal(ONMISSION_OFF);
            if (m != null)
                return "当前任务「" + m.Name + "」正在跑，$ONMISSION=" + on + "，不需要修复";
            if (on == 0) return "$ONMISSION 已经是 0，无需修复";
            // 新游戏开场、读档过场期间 ONMISSION 本来就是 1，且没有任务体线程。
            // 这时候写 0 会打断游戏自己的过场/任务初始化流程。
            if (IntroActive())
                return "开场/读档过场还在跑（intro 线程在），$ONMISSION=" + on + " 是正常状态，不修复";
            WriteGlobal(ONMISSION_OFF, 0);
            return "已修复：$ONMISSION " + on + " → 0（没有任务体线程，任务点可以重新触发）";
        }

        // ---- 存档修复 ----------------------------------------------------
        /// <summary>
        /// 离线修复存档：清卡住的 $ONMISSION，并按已完成任务的结算段补齐漏写的全局
        /// （例如 LAW3 结算段的 g3468=1；旧版只写完成标志，LAW4 就会带病出现）。
        /// 只改这些变量，改前自动备份。
        /// </summary>
        public static string RepairSaveOnMission()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "GTA Vice City User Files");
            // 这个汉化版实际读 .sv，.b 是兼容副本；用户也可能用 2/3/4... 号槽。
            // 之前写死 GTAVCsf1：换槽位后按钮看起来“没反应”，就是这个原因。
            string[] files = Directory.Exists(dir) ? Directory.GetFiles(dir, "GTAVCsf*") : new string[0];
            byte[] sig = { 0x02, 0x00, 0x01, 0x20, 0x86, 0x00, 0x00, 0x6D };   // main.scm 头部
            StringBuilder result = new StringBuilder();
            int handled = 0;
            foreach (string p in files)
            {
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".sv" && ext != ".b") continue;   // 跳过 .bak_ / .keep / user_backup
                handled++;
                try
                {
                    byte[] d = File.ReadAllBytes(p);
                    int baseOff = FindBytes(d, sig);
                    if (baseOff < 0) { result.AppendLine(Path.GetFileName(p) + "：存档头未识别，跳过"); continue; }
                    int off = baseOff + ONMISSION_OFF;
                    if (off + 4 > d.Length) continue;

                    bool changed = false;
                    string onText = "";
                    int oldOn = BitConverter.ToInt32(d, off);
                    if (oldOn != 0)
                    {
                        Array.Copy(BitConverter.GetBytes(0), 0, d, off, 4);
                        changed = true;
                        onText = "$ONMISSION " + oldOn + "→0";
                    }

                    int fixedGlobals = 0;
                    foreach (MissionDef m in All)
                    {
                        if (!m.HasFlag || string.IsNullOrEmpty(m.PassGlobals)) continue;
                        int flagOff = baseOff + m.Flag;
                        if (flagOff + 4 > d.Length) continue;
                        if (BitConverter.ToInt32(d, flagOff) != 1) continue;   // 只修已完成任务
                        foreach (string pair in m.PassGlobals.Split(';'))
                        {
                            int eq = pair.IndexOf('=');
                            if (eq <= 0) continue;
                            int go, gv;
                            if (!int.TryParse(pair.Substring(0, eq), out go)) continue;
                            if (!int.TryParse(pair.Substring(eq + 1), out gv)) continue;
                            if (gv == 0) continue;          // 0 不是“缺失”，不写
                            int po = baseOff + go;
                            if (po + 4 > d.Length) continue;
                            // 只补“还是 0（从没写过）”的结算全局。
                            // 旧实现只要值不等就覆盖：像 BAR5 的 g4004=2 是剧情阶段变量，
                            // 后期已经推进到 3/4 时点一次修复会被打回 2，直接把存档改坏。
                            if (BitConverter.ToInt32(d, po) == 0)
                            {
                                Array.Copy(BitConverter.GetBytes(gv), 0, d, po, 4);
                                fixedGlobals++;
                                changed = true;
                            }
                        }
                    }

                    string name = Path.GetFileName(p);
                    if (!changed)
                    {
                        result.AppendLine(name + "：无需修复");
                        continue;
                    }
                    string bak = p + ".bak_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(p, bak, true);
                    File.WriteAllBytes(p, d);
                    result.Append(name + "：已修复");
                    if (onText.Length > 0) result.Append(" " + onText);
                    if (fixedGlobals > 0) result.Append("，补齐缺失结算全局 " + fixedGlobals + " 个");
                    result.AppendLine("（备份 " + Path.GetFileName(bak) + "）");
                }
                catch (Exception ex)
                {
                    result.AppendLine(Path.GetFileName(p) + " 修复失败：" + ex.Message);
                }
            }
            if (handled == 0) return "没找到可识别的存档（GTAVCsf*.sv / .b）";
            return result.ToString().Trim();
        }

        private static int FindBytes(byte[] data, byte[] pat)
        {
            for (int i = 0; i <= data.Length - pat.Length; i++)
            {
                bool ok = true;
                for (int j = 0; j < pat.Length; j++)
                    if (data[i + j] != pat[j]) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        // ---- 屏幕任务计时器 ----------------------------------------------
        public static TimerInfo ReadTimer()
        {
            TimerInfo best = null;
            if (!G.Ready) return new TimerInfo();
            for (int i = 0; i < TIMER_SLOTS; i++)
            {
                uint e = TIMER_BASE + (uint)(i * TIMER_STRIDE);
                uint varOff = G.P.ReadUInt32(e + (uint)TIMER_VAR);
                if (varOff == 0) continue;
                TimerInfo t = new TimerInfo();
                t.Active = true;
                t.Slot = i;
                t.VarOff = varOff;
                byte[] tb = G.P.ReadBytes(e + (uint)TIMER_TEXT, 0x34);
                if (tb != null)
                {
                    int n = Array.IndexOf(tb, (byte)0);
                    if (n < 0) n = tb.Length;
                    t.Text = Encoding.ASCII.GetString(tb, 0, n).Trim();
                }
                t.Ms = G.P.ReadInt32((uint)(SCRIPT_SPACE + varOff));
                t.Direction = G.P.ReadByte(e + (uint)TIMER_DIR);
                if (best == null || t.Slot < best.Slot) best = t;
            }
            return best ?? new TimerInfo();
        }

        public static void WriteTimerMs(uint varOff, int ms)
        {
            if (!G.Ready || varOff == 0) return;
            if (ms < 0) ms = 0;
            G.P.WriteInt32((uint)(SCRIPT_SPACE + varOff), ms);
        }

        public static bool FreezeFlag
        {
            get { return G.Ready && G.P.ReadByte(TIMER_BASE + (uint)TIMER_FROZEN) != 0; }
            set { if (G.Ready) G.P.WriteByte(TIMER_BASE + (uint)TIMER_FROZEN, (byte)(value ? 1 : 0)); }
        }
    }
}
