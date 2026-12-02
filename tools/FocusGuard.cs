// 罪恶都市 · 焦点护卫 (FocusGuard)
// 作用：GTA VC 全屏时被其它程序抢焦点 / 被系统最小化时，自动把游戏窗口恢复并拉回前台，
//       同时把抢占者的进程名、窗口标题、时间写进日志，便于定位真凶。
// 编译：csc /nologo /platform:x86 /target:winexe /out:..\FocusGuard.exe FocusGuard.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class Program
{
    const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
    const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    delegate void WinEventDelegate(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint ms);

    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr hmod, WinEventDelegate cb, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string cls, string title);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr read);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, int size, uint prot, out uint old);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static string _dir;
    static string _logPath;
    static string _cfgPath;
    static string _offPath;
    static string _logMode = "1";
    static string _mode = "blocklist";      // blocklist | any
    static int _delayMs = 150;
    static int _maxPerMinute = 8;
    static int _frameLimitIndex = 4;        // 4 = 60fps（VC 帧档位：1=30 2=40 3=50 4=60 5=75 6=100 7=120 8=144）
    static int _menuNudgeUnused;   // 保留字段位置，避免改配置时惊慌
    static List<string> _block = new List<string>();
    static List<string> _allow = new List<string>();   // 允许名单：这些进程抢到前台不算「抢占」
    static IntPtr _game = IntPtr.Zero;
    static uint _gamePid = 0;
    static DateTime _lastGameFg = DateTime.MinValue;
    static readonly Queue<DateTime> _recent = new Queue<DateTime>();
    static readonly object _gate = new object();
    static WinEventDelegate _cb;

    static void Log(string s)
    {
        if (_logMode == "0") return;
        try
        {
            lock (_gate)
            {
                File.AppendAllText(_logPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "\t" + s + "\r\n", Encoding.UTF8);
            }
        }
        catch { }
    }

    static void LoadConfig()
    {
        _block.Clear();
        string[] defaults = { "qq", "qqex", "weixin", "wechat", "wechatappex", "nvidia overlay",
                              "nvcontainer", "searchapp", "shellexperiencehost",
                              "startmenuexperiencehost", "textinputhost", "gamebar",
                              "xboxgamebarwidgets", "yourphone", "phoneexperiencehost" };
        _block.AddRange(defaults);
        // 2026-11-28：允许名单。mode=any 时下列进程拿到前台不再拉回游戏，避免
        // Alt+Tab 到桌面/任务切换（explorer）、点修改器窗口、切 IDE 时被反复抢回去。
        string[] allowDefaults = { "explorer", "idle", "gta-vc", "罪恶都市全能修改器",
                                   "qoder", "trae", "devenv", "code", "pwsh", "powershell",
                                   "windowsterminal", "cmd" };
        _allow.AddRange(allowDefaults);
        if (File.Exists(_cfgPath))
        {
            foreach (string raw in File.ReadAllLines(_cfgPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "mode": _mode = v.ToLowerInvariant(); break;
                    case "restore_delay_ms": int.TryParse(v, out _delayMs); break;
                    case "max_restores_per_minute": int.TryParse(v, out _maxPerMinute); break;
                    case "frame_limit_index": int.TryParse(v, out _frameLimitIndex); break;
                    case "menu_nudge": _menuNudgeUnused = 0; break;
                    case "log": _logMode = v; break;
                    case "blocklist":
                        _block.Clear();
                        foreach (string p in v.Split(','))
                            if (p.Trim().Length > 0) _block.Add(p.Trim().ToLowerInvariant());
                        break;
                    case "allowlist":
                        _allow.Clear();
                        foreach (string p in v.Split(','))
                            if (p.Trim().Length > 0) _allow.Add(p.Trim().ToLowerInvariant());
                        break;
                }
            }
        }
        else
        {
            File.WriteAllText(_cfgPath,
                "; 罪恶都市 焦点护卫配置\r\n" +
                "; mode=blocklist：只在抢占者命中 blocklist 时抢回；mode=any：任何抢占都抢回\r\n" +
                "mode=blocklist\r\n" +
                "; 检测到最小化后等待多少毫秒再拉回\r\n" +
                "restore_delay_ms=150\r\n" +
                "max_restores_per_minute=8\r\n" +
                "; 帧率档位：1=30 2=40 3=50 4=60 5=75 6=100 7=120 8=144，0=不改动\r\n" +
                "frame_limit_index=4\r\n" +
                "log=1\r\n" +
                "; 允许名单：抢到前台也不拉回游戏的进程（exe 名，小写，不含 .exe）\r\n" +
                "allowlist=" + string.Join(",", allowDefaults) + "\r\n" +
                "; 抢占名单：进程名（小写，不含 .exe），逗号分隔\r\n" +
                "blocklist=" + string.Join(",", defaults) + "\r\n", Encoding.UTF8);
        }
        if (_logMode == "") _logMode = "1";
    }

    static bool Blocked(string procName)
    {
        string p = (procName ?? "").ToLowerInvariant();
        if (Allowed(p)) return false;                 // 允许名单优先，mode=any 也放行
        if (_mode == "any") return true;
        foreach (string b in _block)
            if (p == b || p.StartsWith(b)) return true;
        return false;
    }

    static bool Allowed(string procName)
    {
        string p = (procName ?? "").ToLowerInvariant();
        foreach (string a in _allow)
            if (a.Length > 0 && (p == a || p.StartsWith(a))) return true;
        return false;
    }

    static string ProcOf(IntPtr h)
    {
        if (h == IntPtr.Zero) return "?";
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        try { return Process.GetProcessById((int)pid).ProcessName; } catch { return "pid" + pid; }
    }

    static string Describe(IntPtr h)
    {
        if (h == IntPtr.Zero) return "hwnd=0";
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        var t = new StringBuilder(300);
        GetWindowTextW(h, t, 300);
        var c = new StringBuilder(200);
        GetClassNameW(h, c, 200);
        string proc = "?";
        try { proc = Process.GetProcessById((int)pid).ProcessName; } catch { }
        return "pid=" + pid + " proc=" + proc + " class=" + c + " title=" + t;
    }

    static void FocusGame()
    {
        try { ShowWindow(_game, 9); } catch { }              // SW_RESTORE
        IntPtr fg = GetForegroundWindow();
        uint fgPid;
        uint fgTid = GetWindowThreadProcessId(fg, out fgPid);
        uint myTid = GetCurrentThreadId();
        bool attached = false;
        try
        {
            if (fgTid != 0 && fgTid != myTid) attached = AttachThreadInput(myTid, fgTid, true);
            SetForegroundWindow(_game);
        }
        finally
        {
            if (attached) AttachThreadInput(myTid, fgTid, false);
        }
        Thread.Sleep(80);
        EnsureGameFocus();
        ResumeIfPaused();
    }

    // 失焦会让 VC 弹暂停菜单（脚本 VM 停止）。恢复前台后补一个 Enter 回到游戏，
    // 否则用户/自动化看到的是菜单，修改器刷人刷车全部失败。
    const long SCRIPT_COUNTER = 0xA10A66;
    const long PLAYER_PTR = 0x94AD28;
    static void ResumeIfPaused()
    {
        if (_game == IntPtr.Zero || _gamePid == 0) return;
        IntPtr h = IntPtr.Zero;
        try
        {
            h = OpenProcess(0x0410, false, (int)_gamePid);
            if (h == IntPtr.Zero) return;
            byte[] ped = new byte[4], c1 = new byte[2], c2 = new byte[2];
            IntPtr got;
            if (!ReadProcessMemory(h, new IntPtr(PLAYER_PTR), ped, 4, out got)) return;
            if (BitConverter.ToUInt32(ped, 0) == 0) return;      // 菜单/加载：不要按 Enter
            if (!ReadProcessMemory(h, new IntPtr(SCRIPT_COUNTER), c1, 2, out got)) return;
            Thread.Sleep(140);
            if (!ReadProcessMemory(h, new IntPtr(SCRIPT_COUNTER), c2, 2, out got)) return;
            if (c1[0] == c2[0] && c1[1] == c2[1])
            {
                keybd_event(0x0D, 0, 0, UIntPtr.Zero);            // Enter = 继续
                Thread.Sleep(50);
                keybd_event(0x0D, 0, 2, UIntPtr.Zero);
                Thread.Sleep(220);
                Log("focus: paused -> Enter sent");
            }
        }
        finally { if (h != IntPtr.Zero) CloseHandle(h); }
    }

    // VC 的鼠标视角靠“每帧把光标拉回窗口屏幕中心”来产生相对位移（SilentPatch 的 ResetMousePos）。
    // 而 ResetMousePos 只在它的 bGameInFocus 为 true 时才回中，bGameInFocus 只由 WM_SETFOCUS/WM_KILLFOCUS 驱动；
    // 程序化把窗口拉回前台时这个消息可能丢，于是光标顶到屏幕边缘后相对位移恒为 0，鼠标就“看不见”了。
    // 所以在游戏当前就是前台时，主动补一发 WM_SETFOCUS。
    const uint WM_SETFOCUS = 0x0007;
    static void EnsureGameFocus()
    {
        if (_game == IntPtr.Zero) return;
        if (GetForegroundWindow() != _game) return;
        try
        {
            SendMessageW(_game, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
            Log("focus: WM_SETFOCUS sent");
        }
        catch (Exception e) { Log("focus: " + e.Message); }
    }

    static void TryRestore(string reason, IntPtr thief)
    {
        if (_game == IntPtr.Zero) return;
        if (File.Exists(_offPath)) { Log("SKIP(off) " + reason); return; }
        DateTime now = DateTime.Now;
        lock (_gate)
        {
            while (_recent.Count > 0 && (now - _recent.Peek()).TotalSeconds > 60) _recent.Dequeue();
            if (_recent.Count >= _maxPerMinute) { Log("SKIP(ratelimit) " + reason); return; }
            _recent.Enqueue(now);
        }
        ThreadPool.QueueUserWorkItem(delegate
        {
            if (_delayMs > 0) Thread.Sleep(_delayMs);
            FocusGame();
            Thread.Sleep(120);
            bool ok = GetForegroundWindow() == _game && !IsIconic(_game);
            Log((ok ? "RESTORED" : "RESTORE_FAILED") + " reason=" + reason + " thief={" + Describe(thief) + "}");
        });
    }

    static void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint ms)
    {
        if (idObject != 0 || _game == IntPtr.Zero) return;
        if (ev == EVENT_SYSTEM_FOREGROUND)
        {
            if (hwnd == _game)
            {
                _lastGameFg = DateTime.Now;
                ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(150); EnsureGameFocus(); });
                return;
            }
            string proc = ProcOf(hwnd);
            Log("FG_OTHER " + Describe(hwnd));
            bool recent = (DateTime.Now - _lastGameFg).TotalMilliseconds < 2500;
            if (recent && !IsIconic(_game) && Allowed(proc))
                Log("SKIP(allow) foreground proc=" + proc);
            else if (recent && !IsIconic(_game) && Blocked(proc))
                TryRestore("foreground-steal", hwnd);
        }
        else if (ev == EVENT_SYSTEM_MINIMIZESTART && hwnd == _game)
        {
            IntPtr thief = GetForegroundWindow();
            string proc = ProcOf(thief);
            Log("GAME_MINIMIZED thief={" + Describe(thief) + "}");
            if (Allowed(proc)) Log("SKIP(allow) minimize proc=" + proc);
            else if (Blocked(proc)) TryRestore("minimize", thief);
        }
    }

    // 启动时校正两个偏好：字幕开关=开；帧率档位=60fps（VC 引擎帧率耦合，144fps 下鼠标视角发飘）
    // CMenuManager @0x869630：+0x18 亮度、+0x1C 视距(float)、+0x20 字幕、+0x25 帧率档位（VC 1.0）
    // 先校验相邻字段合理才写，避免版本不符时写坏内存
    static void EnsurePrefs()
    {
        const int MenuBase = 0x869630;
        const int OffBrightness = 0x18;
        const int OffLod = 0x1C;
        const int OffSubtitles = 0x20;
        const int OffFrameLimit = 0x25;
        IntPtr h = IntPtr.Zero;
        try
        {
            h = OpenProcess(0x0438, false, (int)_gamePid);
            if (h == IntPtr.Zero) { Log("subtitles: OpenProcess failed err=" + Marshal.GetLastWin32Error()); return; }
            byte[] head = new byte[0x30];
            IntPtr got;
            if (!ReadProcessMemory(h, new IntPtr(MenuBase), head, head.Length, out got))
            {
                Log("subtitles: ReadProcessMemory failed err=" + Marshal.GetLastWin32Error());
                return;
            }
            int brightness = BitConverter.ToInt32(head, OffBrightness);
            float lod = BitConverter.ToSingle(head, OffLod);
            if (brightness < 0 || brightness > 1023 || lod < 0.5f || lod > 3.0f)
            {
                Log("subtitles: sanity check failed (brightness=" + brightness + " lod=" + lod + "), skip");
                return;
            }
            byte cur = head[OffSubtitles];
            if (cur == 1) { Log("subtitles: already ON"); }
            else if (cur > 1) { Log("subtitles: unexpected value " + cur + ", skip"); }
            else
            {
                uint old;
                VirtualProtectEx(h, new IntPtr(MenuBase + OffSubtitles), 1, 0x40, out old);
                IntPtr wrote;
                bool ok = WriteProcessMemory(h, new IntPtr(MenuBase + OffSubtitles), new byte[] { 1 }, 1, out wrote);
                int err = Marshal.GetLastWin32Error();
                VirtualProtectEx(h, new IntPtr(MenuBase + OffSubtitles), 1, old, out old);
                if (!ok) { Log("subtitles: WriteProcessMemory failed err=" + err); }
                else
                {
                    byte[] back = new byte[1];
                    ReadProcessMemory(h, new IntPtr(MenuBase + OffSubtitles), back, 1, out got);
                    Log("subtitles: " + cur + " -> " + back[0] + (back[0] == 1 ? " (OK)" : " (FAIL)"));
                }
            }

            if (_frameLimitIndex > 0 && _frameLimitIndex <= 8)
            {
                byte lim = head[OffFrameLimit];
                if (lim == _frameLimitIndex) Log("framelimit: already " + lim);
                else if (lim > 8) Log("framelimit: unexpected value " + lim + ", skip");
                else
                {
                    uint old2;
                    VirtualProtectEx(h, new IntPtr(MenuBase + OffFrameLimit), 1, 0x40, out old2);
                    IntPtr wrote2;
                    bool ok2 = WriteProcessMemory(h, new IntPtr(MenuBase + OffFrameLimit), new byte[] { (byte)_frameLimitIndex }, 1, out wrote2);
                    int err2 = Marshal.GetLastWin32Error();
                    VirtualProtectEx(h, new IntPtr(MenuBase + OffFrameLimit), 1, old2, out old2);
                    if (!ok2) { Log("framelimit: WriteProcessMemory failed err=" + err2); }
                    else
                    {
                        byte[] back2 = new byte[1];
                        ReadProcessMemory(h, new IntPtr(MenuBase + OffFrameLimit), back2, 1, out got);
                        Log("framelimit: " + lim + " -> " + back2[0] + (back2[0] == _frameLimitIndex ? " (60fps, OK)" : " (FAIL)"));
                    }
                }
            }
        }
        catch (Exception e) { Log("subtitles: " + e.Message); }
        finally { if (h != IntPtr.Zero) CloseHandle(h); }
    }

    static IntPtr FindGameWindow(uint pid)
    {
        // 主窗口类名固定为 "Grand theft auto 3"
        IntPtr h = FindWindowW("Grand theft auto 3", null);
        if (h == IntPtr.Zero) return IntPtr.Zero;
        uint wpid;
        GetWindowThreadProcessId(h, out wpid);
        return wpid == pid ? h : IntPtr.Zero;
    }

    [STAThread]
    static void Main()
    {
        _dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        _logPath = Path.Combine(_dir, "焦点护卫.log");
        _cfgPath = Path.Combine(_dir, "focus_guard.ini");
        _offPath = Path.Combine(_dir, "focus_guard.off");
        LoadConfig();
        bool first;
        using (new Mutex(true, "GTAVC_FocusGuard_Single", out first))
        {
            if (!first) return;                     // 已有实例在跑，本实例直接退
            Log("=== guard start mode=" + _mode + " delay=" + _delayMs + " allow=[" + string.Join(",", _allow.ToArray()) + "] block=[" + string.Join(",", _block.ToArray()) + "] ===");
            while (true)
            {
                Process gameProc = null;
                while (gameProc == null)
                {
                    var list = Process.GetProcessesByName("gta-vc");
                    if (list.Length > 0) gameProc = list[0];
                    else Thread.Sleep(500);
                }
                _gamePid = (uint)gameProc.Id;
                Log("game process found pid=" + _gamePid);
                try
                {
                    ServeGame(gameProc);
                }
                catch (Exception e)
                {
                    Log("serve error: " + e.Message);
                }
                _game = IntPtr.Zero;
                _gamePid = 0;
                Log("=== game exited, back to waiting ===");
                Thread.Sleep(1000);
            }
        }
    }

    static void ServeGame(Process gameProc)
    {
        _game = IntPtr.Zero;
        _lastGameFg = DateTime.MinValue;
        int waited = 0;
        while (_game == IntPtr.Zero && waited < 120000)
        {
            _game = FindGameWindow(_gamePid);
            if (_game == IntPtr.Zero) { Thread.Sleep(250); waited += 250; }
        }
        if (_game == IntPtr.Zero)
        {
            Log("game window not found in 120s, back to waiting");
            return;
        }
        Log("game window hwnd=0x" + _game.ToInt64().ToString("X"));
        Thread.Sleep(1200);
        EnsurePrefs();
        if (GetForegroundWindow() == _game) EnsureGameFocus();

        _cb = new WinEventDelegate(OnWinEvent);
        IntPtr h1 = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _cb, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        IntPtr h2 = SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZESTART, IntPtr.Zero, _cb, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        Log("hooks fg=0x" + h1.ToInt64().ToString("X") + " min=0x" + h2.ToInt64().ToString("X"));

        while (!gameProc.HasExited)
        {
            Thread.Sleep(500);
            // 窗口句柄重建（切换分辨率 / 重启前端）时重新抓
            if (FindWindowW("Grand theft auto 3", null) != _game)
            {
                IntPtr again = FindGameWindow(_gamePid);
                if (again != IntPtr.Zero && again != _game)
                {
                    _game = again;
                    Log("game window re-acquired hwnd=0x" + _game.ToInt64().ToString("X"));
                }
            }
        }
        UnhookWinEvent(h1);
        UnhookWinEvent(h2);
    }
}
