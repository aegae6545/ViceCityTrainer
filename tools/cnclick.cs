// cnclick.exe - 给「罪吧汉化」安装器（Smart Install Maker）做按钮点击的小工具
// 用法：cnclick <pid> list          列出可见按钮（物理坐标）
//       cnclick <pid> click "文本"  按文本点击按钮（绝对鼠标事件）
//       cnclick <pid> settext "路径" 给目标文件夹输入框写路径
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

internal static class CnClick
{
    private delegate bool EnumProc(IntPtr h, IntPtr l);

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, string l);

    private struct RECT { public int L, T, R, B; }

    private static IntPtr _form;

    private static IntPtr FindForm(uint pid)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid)
            {
                StringBuilder c = new StringBuilder(128); GetClassName(h, c, 128);
                if (c.ToString() == "obj_Form")
                {
                    StringBuilder t = new StringBuilder(256); GetWindowText(h, t, 256);
                    if (t.ToString().Contains("简体中文化计划")) { found = h; return false; }
                }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static void Activate(IntPtr h)
    {
        uint pid; uint tid = GetWindowThreadProcessId(h, out pid);
        uint cur = GetCurrentThreadId();
        AttachThreadInput(cur, tid, true);
        SetWindowPos(h, (IntPtr)(-1), 0, 0, 0, 0, 0x0003);   // HWND_TOPMOST：防止被其它窗口盖住吃掉点击
        BringWindowToTop(h);
        SetForegroundWindow(h);
        System.Threading.Thread.Sleep(400);
        AttachThreadInput(cur, tid, false);
    }

    private static void ClickPhysical(int x, int y)
    {
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        mouse_event(0x0001, 0, 0, 0, IntPtr.Zero); // relative move 0
        int nx = (int)((long)x * 65535 / Math.Max(1, w - 1));
        int ny = (int)((long)y * 65535 / Math.Max(1, h - 1));
        mouse_event(0x8001, nx, ny, 0, IntPtr.Zero); // MOVE|ABSOLUTE
        System.Threading.Thread.Sleep(120);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        System.Threading.Thread.Sleep(90);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
    }

    private static List<IntPtr> Buttons()
    {
        List<IntPtr> list = new List<IntPtr>();
        EnumChildWindows(_form, delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;
            StringBuilder c = new StringBuilder(128); GetClassName(h, c, 128);
            if (c.ToString() == "obj_BUTTON") list.Add(h);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static string Text(IntPtr h)
    {
        StringBuilder t = new StringBuilder(256); GetWindowText(h, t, 256); return t.ToString();
    }

    public static int Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        if (args.Length < 2) { Console.WriteLine("usage: cnclick <pid> list|click <text>|settext <path>"); return 2; }
        uint pid = uint.Parse(args[0]);
        _form = FindForm(pid);
        if (_form == IntPtr.Zero) { Console.WriteLine("form not found for pid " + pid); return 3; }
        Activate(_form);
        string cmd = args[1].ToLowerInvariant();
        if (cmd == "list")
        {
            foreach (IntPtr b in Buttons())
            {
                RECT r; GetWindowRect(b, out r);
                Console.WriteLine("btn '" + Text(b) + "' at " + r.L + "," + r.T + " " + (r.R - r.L) + "x" + (r.B - r.T) + " hwnd=" + b.ToString("X"));
            }
            return 0;
        }
        if (cmd == "click" && args.Length >= 3)
        {
            string want = args[2];
            foreach (IntPtr b in Buttons())
            {
                if (Text(b) == want)
                {
                    RECT r; GetWindowRect(b, out r);
                    int cx = (r.L + r.R) / 2, cy = (r.T + r.B) / 2;
                    Console.WriteLine("click '" + want + "' at " + cx + "," + cy);
                    ClickPhysical(cx, cy);
                    return 0;
                }
            }
            Console.WriteLine("button not found: " + want);
            return 4;
        }
        if (cmd == "settext" && args.Length >= 3)
        {
            IntPtr edit = IntPtr.Zero;
            EnumChildWindows(_form, delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                StringBuilder c = new StringBuilder(128); GetClassName(h, c, 128);
                if (c.ToString() == "obj_EDIT") { edit = h; return false; }
                return true;
            }, IntPtr.Zero);
            if (edit == IntPtr.Zero) { Console.WriteLine("edit not found"); return 5; }
            SendMessage(edit, 0x000C, IntPtr.Zero, args[2]);
            Console.WriteLine("set text: " + args[2]);
            return 0;
        }
        Console.WriteLine("unknown command");
        return 6;
    }

    private static void Untopmost()
    {
        if (_form != IntPtr.Zero) SetWindowPos(_form, (IntPtr)(-2), 0, 0, 0, 0, 0x0003);
    }
}
