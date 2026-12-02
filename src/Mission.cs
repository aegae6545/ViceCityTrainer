// Mission.cs - 任务层：完成标志（全局变量）、运行中的脚本线程/局部条件变量、
// 屏幕任务计时器（CUserDisplay::OnscnTimer）读写与冻结保持。
// 数据来源：data\main.scm 全量反汇编（2026-11-30），
// 每个 mission offer 脚本里 "if gNNN == 1 -> terminate" 的全局量就是完成标志。
using System;
using System.Collections.Generic;

namespace VCMod
{
    internal sealed class MissionDef
    {
        public readonly string Name;     // 显示名（missions.txt 顺序）
        public readonly string Script;   // offer 脚本名（main.scm 里的 script_name）
        public readonly int Index;       // start_mission 编号
        public readonly int GlobalOff;   // 完成标志：ScriptSpace 内的字节偏移

        public MissionDef(string name, string script, int index, int globalOff)
        {
            Name = name; Script = script; Index = index; GlobalOff = globalOff;
        }
        public override string ToString()
        {
            bool done = Mission.IsCompleted(this);
            return (done ? "[已完成] " : "[未完]   ") + Name + "  (" + Script + "  g" + GlobalOff + ")";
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

        // ---- 任务完成标志（58 个有全局标志的任务）-------------------------
        public static readonly MissionDef[] All = new MissionDef[]
        {
            new MissionDef("老朋友", "HOT", 2, 888),
            new MissionDef("派对", "LAW1", 3, 896),
            new MissionDef("后巷斗殴", "LAW2", 4, 900),
            new MissionDef("陪审团之怒", "LAW3", 5, 904),
            new MissionDef("暴动", "LAW4", 6, 908),
            new MissionDef("叛徒", "GEN1", 7, 916),
            new MissionDef("商场枪战", "GEN2", 8, 920),
            new MissionDef("守护天使", "GEN3", 9, 924),
            new MissionDef("遵命，长官！", "GEN4", 10, 928),
            new MissionDef("全员上甲板！", "GEN5", 11, 932),
            new MissionDef("追逐", "BAR1", 12, 940),
            new MissionDef("金边 '86", "BAR2", 13, 944),
            new MissionDef("最快的船", "BAR3", 14, 948),
            new MissionDef("供给与需求", "BAR4", 15, 952),
            new MissionDef("除掉他", "BAR5", 16, 956),
            new MissionDef("死牢", "KEN1", 17, 968),
            new MissionDef("四号铁杆", "SER1", 18, 976),
            new MissionDef("破坏者", "SER2", 19, 980),
            new MissionDef("廉价暗杀", "SER3", 20, 984),
            new MissionDef("无路可逃？", "BANK1", 21, 992),
            new MissionDef("神枪手", "BANK2", 22, 996),
            new MissionDef("车手", "BANK3", 23, 1000),
            new MissionDef("大买卖", "BANK4", 24, 1004),
            new MissionDef("军火贩子", "PHI1", 25, 1016),
            new MissionDef("西贡烈酒", "PHI2", 26, 1020),
            new MissionDef("招募行动", "PORN1", 27, 1028),
            new MissionDef("假阳具渡渡鸟", "PORN2", 28, 1032),
            new MissionDef("玛莎的丑照", "PORN3", 29, 1036),
            new MissionDef("G 点聚光灯", "PORN4", 30, 1040),
            new MissionDef("敲诈勒索", "PRO1", 31, 1064),
            new MissionDef("酒吧斗殴", "PRO2", 32, 1068),
            new MissionDef("警察地盘", "PRO3", 33, 1072),
            new MissionDef("和盘托出", "COU1", 34, 1088),
            new MissionDef("干掉信使", "COU2", 35, 1092),
            new MissionDef("击毙收债人", "FIN1", 51, 1076),
            new MissionDef("与朋友保持亲近…", "FIN2", 52, 1080),
            new MissionDef("合金钢轮", "BIK1", 53, 1100),
            new MissionDef("惹怒大佬", "BIK2", 54, 1104),
            new MissionDef("五花大绑", "BIK3", 55, 1108),
            new MissionDef("特技船挑战", "CUB1", 56, 1116),
            new MissionDef("炮灰", "CUB2", 57, 1120),
            new MissionDef("海上交火", "CUB3", 58, 1124),
            new MissionDef("特洛伊巫毒", "CUB4", 59, 1128),
            new MissionDef("巫毒争夺", "HAT1", 60, 1136),
            new MissionDef("投弹！", "HAT2", 61, 1140),
            new MissionDef("恶战", "HAT3", 62, 1144),
            new MissionDef("爱情药水", "ROC1", 63, 1152),
            new MissionDef("变态杀手", "ROC2", 64, 1156),
            new MissionDef("宣传巡演", "ROC3", 65, 1160),
            new MissionDef("公路猎杀", "ASSIN_1", 67, 1192),
            new MissionDef("做掉妻子", "ASSIN_2", 68, 1196),
            new MissionDef("汽车自杀", "ASSIN_3", 69, 1200),
            new MissionDef("登机盘查", "ASSIN_4", 70, 1204),
            new MissionDef("了结残局", "ASSIN_5", 71, 1208),
            new MissionDef("贵宾", "TWAR1", 72, 1232),
            new MissionDef("友好竞争", "TWAR2", 73, 1236),
            new MissionDef("出租车末日", "TWAR3", 74, 1240),
            new MissionDef("分销", "ICE1", 83, 1348),
        };

        // ---- 全局变量（ScriptSpace + 字节偏移）---------------------------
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
            return ReadGlobal(m.GlobalOff) == 1;
        }
        public static void SetCompleted(MissionDef m, bool done)
        {
            WriteGlobal(m.GlobalOff, done ? 1 : 0);
        }

        // ---- 活动脚本线程（CRunningScript 链表）--------------------------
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
                    t.Name = System.Text.Encoding.ASCII.GetString(nb, 0, n);
                }
                t.Ip = G.P.ReadInt32((uint)(p + 0x10));
                for (int j = 0; j < 16; j++)
                    t.Locals[j] = G.P.ReadInt32((uint)(p + 0x30 + j * 4));
                list.Add(t);
                p = next;
            }
            return list;
        }

        public static void SetLocal(ScriptThreadInfo t, int idx, int value)
        {
            if (!G.Ready || t == null || idx < 0 || idx > 15) return;
            G.P.WriteInt32((uint)(t.Ptr + 0x30 + idx * 4), value);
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
                    t.Text = System.Text.Encoding.ASCII.GetString(tb, 0, n).Trim();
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

        // ---- 「破坏者」（Demolition Man / SER2）救援 --------------------------
        // 依据 2026-12-01 对 SERG3 任务脚本（0x07A03D-0x07FD4E）的全量反汇编：
        //   · g13564      任务阶段：0=过场/未开始，1=遥控直升机操控阶段（0x07B48F 置 1）
        //   · g13584/88/92/96  四个爆破点是否已放好炸弹（0x07F3AB 起逐个置 1）
        //   · 0x07D376 检查四个变量全为 1 → 跳引爆演出（0x07D505 起）
        //   · 0x07F249 结算子程序：g980=1、奖励 $1000、M_PASS、progress_made+1
        // 所以外部只需要把四个"爆破点已放置"变量置 1，任务自己会跑完引爆与结算，
        // 不需要改脚本指针（改 IP 会跳过实体清理和结算调用，风险高）。
        public const string DEMO_BODY_SCRIPT = "SERG3";
        public const int DEMO_PHASE = 13564;
        public const int DEMO_BOMB_1 = 13584;
        public const int DEMO_BOMB_2 = 13588;
        public const int DEMO_BOMB_3 = 13592;
        public const int DEMO_BOMB_4 = 13596;
        public const int DEMO_COMPLETE_FLAG = 980;   // SER2 完成标志（offer 脚本检查 g980 == 1）

        public static ScriptThreadInfo FindThread(string name)
        {
            foreach (ScriptThreadInfo t in GetThreads())
                if (string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        /// <summary>任务页显示的当前任务识别文本（目前只认破坏者线程 SERG3）。</summary>
        public static string DemoStateText()
        {
            if (!G.Ready) return "当前任务：未连接游戏";
            if (FindThread(DEMO_BODY_SCRIPT) == null) return "当前任务：--";
            int phase = G.P.ReadInt32((uint)(SCRIPT_SPACE + (uint)DEMO_PHASE));
            return phase == 1 ? "当前任务：破坏者（遥控直升机）· 操控中"
                              : "当前任务：破坏者（遥控直升机）· 过场/未就绪（阶段 " + phase + "）";
        }

        /// <summary>窄标签用的短文本。</summary>
        public static string DemoStateShort()
        {
            if (!G.Ready) return "当前：未连接";
            if (FindThread(DEMO_BODY_SCRIPT) == null) return "当前：--";
            int phase = G.P.ReadInt32((uint)(SCRIPT_SPACE + (uint)DEMO_PHASE));
            return phase == 1 ? "当前：破坏者·操控中" : "当前：破坏者·过场";
        }

        /// <summary>把四个爆破点标记为已放炸弹，让任务自己的 0x07D376 检查通过，走原生引爆与结算。</summary>
        public static string CompleteDemolitionMan()
        {
            if (!G.Ready) return "未连接游戏";
            if (FindThread(DEMO_BODY_SCRIPT) == null)
                return "没检测到「破坏者」任务线程（SERG3）：先接任务，进入遥控直升机阶段再点";
            int phase = G.P.ReadInt32((uint)(SCRIPT_SPACE + (uint)DEMO_PHASE));
            if (phase != 1)
                return "任务还没进入遥控阶段（阶段 " + phase + "）：等过场结束、能操控飞机后再点";
            int[] offs = { DEMO_BOMB_1, DEMO_BOMB_2, DEMO_BOMB_3, DEMO_BOMB_4 };
            foreach (int off in offs) G.P.WriteInt32((uint)(SCRIPT_SPACE + (uint)off), 1);
            int ready = 0;
            foreach (int off in offs) if (G.P.ReadInt32((uint)(SCRIPT_SPACE + (uint)off)) == 1) ready++;
            if (ready != 4) return "写入失败：只确认了 " + ready + "/4 个爆破点";
            return "已标记 4 个爆破点就位；游戏下一步会自己走引爆→通过结算（奖励 $1000、g980=1）。等几秒看任务完成提示。";
        }

        /// <summary>保底：只写完成标志，不走任务结算（无奖励、无引爆演出）。</summary>
        public static string MarkDemolitionManDone()
        {
            if (!G.Ready) return "未连接游戏";
            WriteGlobal(DEMO_COMPLETE_FLAG, 1);
            int got = ReadGlobal(DEMO_COMPLETE_FLAG);
            return got == 1 ? "已直接写完成标志 g980=1（不发奖励、不走引爆演出；任务点会消失）"
                            : "写完成标志失败（读回 " + got + "）";
        }
    }
}
