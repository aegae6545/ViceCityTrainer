using System;
using System.Runtime.InteropServices;
using System.Diagnostics;

static class PadSampler
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, int extra);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr read);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    const long PADS0 = 0x7DBCB0;
    const long NEW_MOUSE = 0x94D788;
    const long TEMP_MOUSE = 0x7DD860;
    const long OLD_MOUSE = 0x936908;
    const long MENU_ACTIVE = 0x869668;
    const long ACTIVE_CAM_INDEX = 0x7E46FE;
    const long CAMS_BASE = 0x7E4810;
    const int CAM_SIZE = 0x1CC;
    const int CAM_ALPHA = 0xAC;
    const int CAM_BETA = 0xBC;

    static IntPtr hProc;

    static byte[] Rd(long addr, int size)
    {
        byte[] b = new byte[size]; IntPtr r;
        if (!ReadProcessMemory(hProc, new IntPtr(addr), b, size, out r))
            throw new Exception("Read failed 0x" + addr.ToString("X"));
        return b;
    }
    static float F(long a) { return BitConverter.ToSingle(Rd(a, 4), 0); }
    static short S(long a) { return BitConverter.ToInt16(Rd(a, 2), 0); }
    static byte B(long a) { return Rd(a, 1)[0]; }

    static bool ForceForeground(IntPtr h)
    {
        ShowWindow(h, 9);
        IntPtr fg = GetForegroundWindow();
        uint p; uint fgTid = GetWindowThreadProcessId(fg, out p);
        uint myTid = GetCurrentThreadId();
        bool att = false;
        if (fgTid != 0 && fgTid != myTid) att = AttachThreadInput(myTid, fgTid, true);
        bool ok = SetForegroundWindow(h);
        if (att) AttachThreadInput(myTid, fgTid, false);
        return ok;
    }
    static void Esc() { keybd_event(0x1B, 0, 0, 0); keybd_event(0x1B, 0, 2, 0); }

    static void Main(string[] args)
    {
        var procs = Process.GetProcessesByName("gta-vc");
        if (procs.Length == 0) { Console.WriteLine("gta-vc 没在跑"); return; }
        var p = procs[0];
        hProc = OpenProcess(0x0410, false, p.Id);
        if (hProc == IntPtr.Zero) { Console.WriteLine("OpenProcess 失败"); return; }

        IntPtr prev = GetForegroundWindow();
        IntPtr h = p.MainWindowHandle;
        ForceForeground(h);
        System.Threading.Thread.Sleep(700);
        Console.WriteLine("foreground is game: " + (GetForegroundWindow() == h));
        if (B(MENU_ACTIVE) == 1) { Esc(); System.Threading.Thread.Sleep(600); Console.WriteLine("closed pause menu"); }
        Console.WriteLine("m_bMenuActive = " + B(MENU_ACTIVE));

        int camIdx = B(ACTIVE_CAM_INDEX);
        long cam = CAMS_BASE + camIdx * CAM_SIZE;
        Console.WriteLine("cam idx=" + camIdx + " addr=0x" + cam.ToString("X"));
        float beta0 = F(cam + CAM_BETA), alpha0 = F(cam + CAM_ALPHA);

        double maxRawX = 0, maxRawY = 0, maxTmpX = 0, maxTmpY = 0;
        int maxLx = 0, maxLy = 0, maxRx = 0, maxRy = 0;
        int nRaw = 0, nState = 0;
        var sw = Stopwatch.StartNew();
        int sent = 0;
        long nextInject = 0;
        while (sw.ElapsedMilliseconds < 2000)
        {
            float rx = F(NEW_MOUSE + 0x08), ry = F(NEW_MOUSE + 0x0C);
            float tx = F(TEMP_MOUSE + 0x08), ty = F(TEMP_MOUSE + 0x0C);
            if (Math.Abs(rx) > maxRawX) maxRawX = Math.Abs(rx);
            if (Math.Abs(ry) > maxRawY) maxRawY = Math.Abs(ry);
            if (Math.Abs(tx) > maxTmpX) maxTmpX = Math.Abs(tx);
            if (Math.Abs(ty) > maxTmpY) maxTmpY = Math.Abs(ty);
            if (Math.Abs(rx) > 0.01 || Math.Abs(ry) > 0.01) nRaw++;

            int lx = S(PADS0 + 0), ly = S(PADS0 + 2), rx2 = S(PADS0 + 4), ry2 = S(PADS0 + 6);
            if (Math.Abs(lx) > Math.Abs(maxLx)) maxLx = lx;
            if (Math.Abs(ly) > Math.Abs(maxLy)) maxLy = ly;
            if (Math.Abs(rx2) > Math.Abs(maxRx)) maxRx = rx2;
            if (Math.Abs(ry2) > Math.Abs(maxRy)) maxRy = ry2;
            if (lx != 0 || ly != 0 || rx2 != 0 || ry2 != 0) nState++;

            if (sw.ElapsedMilliseconds >= nextInject && sent < 12)
            {
                mouse_event(0x0001, 40, 0, 0, IntPtr.Zero);
                sent++;
                nextInject = sw.ElapsedMilliseconds + 150;
            }
            System.Threading.Thread.Sleep(5);
        }

        float beta1 = F(cam + CAM_BETA), alpha1 = F(cam + CAM_ALPHA);
        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "mouse inject sent={0}", sent));
        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "raw NewMouse   max|x|={0:F2} max|y|={1:F2} nonzero samples={2}", maxRawX, maxRawY, nRaw));
        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "PCTempMouse    max|x|={0:F2} max|y|={1:F2}", maxTmpX, maxTmpY));
        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "Pads[0].NewState max L=({0},{1}) R=({2},{3}) nonzero samples={4}", maxLx, maxLy, maxRx, maxRy, nState));
        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "camera beta {0:F4} -> {1:F4} (delta {2:F4})   alpha {3:F4} -> {4:F4} (delta {5:F4})",
            beta0, beta1, beta1 - beta0, alpha0, alpha1, alpha1 - alpha0));

        CloseHandle(hProc);
        if (prev != IntPtr.Zero) ForceForeground(prev);
        Console.WriteLine("focus returned");
    }
}
