// Native.cs - Win32 interop, 32-bit target memory access and remote calls.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace VCMod
{
    internal static class Native
    {
        public const uint PROCESS_ALL_ACCESS = 0x1F0FFF;
        public const uint MEM_COMMIT = 0x1000, MEM_RESERVE = 0x2000, MEM_RELEASE = 0x8000;
        public const uint PAGE_EXECUTE_READWRITE = 0x40;
        public const uint CREATE_SUSPENDED = 0x4;

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr read);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr written);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, int size, uint type, uint protect);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool VirtualFreeEx(IntPtr h, IntPtr addr, int size, uint type);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool FlushInstructionCache(IntPtr h, IntPtr addr, IntPtr size);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateRemoteThread(IntPtr h, IntPtr sa, int stack, IntPtr start, IntPtr param, uint flags, out int tid);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")]
        public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern IntPtr SetFocus(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]
        public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")]
        public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vk);

        // 全局热键：低级键盘钩子（F12 被系统保留给调试器，RegisterHotKey 一定失败；钩子不受此限制）
        public const int WH_KEYBOARD_LL = 13;
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        public static void WriteInt32Slot(IntPtr h, IntPtr addr, int v)
        {
            byte[] b = BitConverter.GetBytes(v);
            IntPtr put;
            WriteProcessMemory(h, addr, b, 4, out put);
        }

        public const int VK_NUMPAD0 = 0x60, VK_NUMPAD2 = 0x62, VK_NUMPAD3 = 0x63,
            VK_NUMPAD4 = 0x64, VK_NUMPAD6 = 0x66, VK_NUMPAD8 = 0x68, VK_NUMPAD9 = 0x69;

        public static bool KeyDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
    }

    /// <summary>One attached game process: raw reads/writes plus remote calls.</summary>
    internal sealed class GameProcess
    {
        public IntPtr Handle;
        public int Pid;
        public IntPtr MainWindow;
        private IntPtr _code;      // RWX scratch for the call stub
        private IntPtr _retSlot;   // 4 bytes, receives eax
        public string AttachError = "";

        public bool Attached { get { return Handle != IntPtr.Zero; } }

        public static GameProcess[] FindAll()
        {
            List<GameProcess> list = new List<GameProcess>();
            Process[] all = Process.GetProcesses();
            foreach (Process p in all)
            {
                string n = "";
                try { n = p.ProcessName.ToLowerInvariant(); } catch { }
                if (n == "gta-vc" || n == "gta-vc-silent" || n == "gta-vc_widescreen")
                {
                    GameProcess g = new GameProcess();
                    g.Pid = p.Id;
                    try { g.MainWindow = p.MainWindowHandle; } catch { }
                    list.Add(g);
                }
            }
            return list.ToArray();
        }

        public bool Attach(int pid)
        {
            AttachError = "";
            Detach();
            Pid = pid;
            Handle = Native.OpenProcess(Native.PROCESS_ALL_ACCESS, false, pid);
            if (Handle == IntPtr.Zero)
            {
                AttachError = "打开游戏进程失败（OpenProcess，错误码 " + Marshal.GetLastWin32Error() + "），请以管理员身份运行";
                return false;
            }
            Process p = Process.GetProcessById(pid);
            IntPtr baseAddr = p.MainModule.BaseAddress;
            if (baseAddr.ToInt64() != 0x400000)
            {
                AttachError = "模块基址为 0x" + baseAddr.ToInt64().ToString("X") + "，不是预期的 0x400000（可能不是 GTA VC 1.0）";
                Native.CloseHandle(Handle); Handle = IntPtr.Zero;
                return false;
            }
            _code = Native.VirtualAllocEx(Handle, IntPtr.Zero, 0x1000, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE);
            _retSlot = Native.VirtualAllocEx(Handle, IntPtr.Zero, 0x100, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE);
            if (_code == IntPtr.Zero || _retSlot == IntPtr.Zero)
            {
                AttachError = "申请游戏内存失败（VirtualAllocEx，错误码 " + Marshal.GetLastWin32Error() + "）";
                Detach();
                return false;
            }
            try { MainWindow = p.MainWindowHandle; } catch { MainWindow = IntPtr.Zero; }
            return true;
        }

        public void Detach()
        {
            if (Handle != IntPtr.Zero)
            {
                if (_code != IntPtr.Zero) Native.VirtualFreeEx(Handle, _code, 0, Native.MEM_RELEASE);
                if (_retSlot != IntPtr.Zero) Native.VirtualFreeEx(Handle, _retSlot, 0, Native.MEM_RELEASE);
                Native.CloseHandle(Handle);
            }
            Handle = IntPtr.Zero;
            _code = IntPtr.Zero;
            _retSlot = IntPtr.Zero;
            MainWindow = IntPtr.Zero;
        }

        // ---------------- raw memory ----------------
        public byte[] ReadBytes(uint addr, int size)
        {
            byte[] buf = new byte[size];
            if (!Attached) return buf;
            IntPtr got;
            if (!Native.ReadProcessMemory(Handle, (IntPtr)(int)addr, buf, size, out got)) return new byte[size];
            return buf;
        }

        public bool WriteBytes(uint addr, byte[] data)
        {
            if (!Attached) return false;
            IntPtr put;
            return Native.WriteProcessMemory(Handle, (IntPtr)(int)addr, data, data.Length, out put);
        }

        public int ReadInt32(uint addr) { byte[] b = ReadBytes(addr, 4); return BitConverter.ToInt32(b, 0); }
        public uint ReadUInt32(uint addr) { byte[] b = ReadBytes(addr, 4); return BitConverter.ToUInt32(b, 0); }
        public short ReadInt16(uint addr) { byte[] b = ReadBytes(addr, 2); return BitConverter.ToInt16(b, 0); }
        public ushort ReadUInt16(uint addr) { byte[] b = ReadBytes(addr, 2); return BitConverter.ToUInt16(b, 0); }
        public byte ReadByte(uint addr) { byte[] b = ReadBytes(addr, 1); return b[0]; }
        public float ReadFloat(uint addr) { byte[] b = ReadBytes(addr, 4); return BitConverter.ToSingle(b, 0); }

        public bool WriteInt32(uint addr, int v) { return WriteBytes(addr, BitConverter.GetBytes(v)); }
        public bool WriteUInt32(uint addr, uint v) { return WriteBytes(addr, BitConverter.GetBytes(v)); }
        public bool WriteInt16(uint addr, short v) { return WriteBytes(addr, BitConverter.GetBytes(v)); }
        public bool WriteByte(uint addr, byte v) { return WriteBytes(addr, new byte[] { v }); }
        public bool WriteFloat(uint addr, float v) { return WriteBytes(addr, BitConverter.GetBytes(v)); }

        public bool WriteVector(uint addr, float x, float y, float z)
        {
            byte[] b = new byte[12];
            Array.Copy(BitConverter.GetBytes(x), 0, b, 0, 4);
            Array.Copy(BitConverter.GetBytes(y), 0, b, 4, 4);
            Array.Copy(BitConverter.GetBytes(z), 0, b, 8, 4);
            return WriteBytes(addr, b);
        }

        // ---------------- remote call ----------------
        /// <summary>
        /// Calls a function inside the 32-bit game and returns eax.
        /// thisPtr != 0 puts it in ecx (thiscall). float/bool args are boxed.
        /// </summary>
        public int Call(uint func, uint thisPtr, params object[] args)
        {
            if (!Attached) return 0;
            lock (_callLock)
            {
                List<byte> code = new List<byte>(64);
                code.Add(0x55);                                                     // push ebp
                code.Add(0x89); code.Add(0xE5);                                     // mov ebp, esp
                if (thisPtr != 0) { code.Add(0xB9); AddDword(code, thisPtr); }      // mov ecx, this
                for (int i = args.Length - 1; i >= 0; i--)                          // push args right-to-left
                {
                    code.Add(0x68);                                                 // push imm32
                    AddDword(code, ArgBits(args[i]));
                }
                code.Add(0xB8); AddDword(code, func);                               // mov eax, func
                code.Add(0xFF); code.Add(0xD0);                                     // call eax
                code.Add(0xA3); AddDword(code, (uint)_retSlot.ToInt32());           // mov [retSlot], eax
                code.Add(0x89); code.Add(0xEC);                                     // mov esp, ebp  (convention agnostic:
                code.Add(0x5D);                                                     //   thiscall/stdcall pop their own args,
                code.Add(0xC3);                                                     //   cdecl does not -> restoring esp is safe)

                byte[] bytes = code.ToArray();
                IntPtr w;
                if (!Native.WriteProcessMemory(Handle, _code, bytes, bytes.Length, out w)) return 0;
                Native.WriteInt32Slot(Handle, _retSlot, 0);
                int tid;
                IntPtr th = Native.CreateRemoteThread(Handle, IntPtr.Zero, 0, _code, IntPtr.Zero, 0, out tid);
                if (th == IntPtr.Zero) return 0;
                Native.WaitForSingleObject(th, 5000);
                Native.CloseHandle(th);
                byte[] ret = new byte[4];
                IntPtr got;
                Native.ReadProcessMemory(Handle, _retSlot, ret, 4, out got);
                return BitConverter.ToInt32(ret, 0);
            }
        }

        private readonly object _callLock = new object();

        /// <summary>Calls a function that returns a float in ST0 and returns it.</summary>
        public float CallFloat(uint func, uint thisPtr, params uint[] args)
        {
            if (!Attached) return 0f;
            lock (_callLock)
            {
                List<byte> code = new List<byte>(64);
                code.Add(0x55);                                                     // push ebp
                code.Add(0x89); code.Add(0xE5);                                     // mov ebp, esp
                if (thisPtr != 0) { code.Add(0xB9); AddDword(code, thisPtr); }
                for (int i = args.Length - 1; i >= 0; i--)
                {
                    code.Add(0x68);
                    AddDword(code, args[i]);
                }
                code.Add(0xB8); AddDword(code, func);                               // mov eax, func
                code.Add(0xFF); code.Add(0xD0);                                     // call eax
                code.Add(0xD9); code.Add(0x1D); AddDword(code, (uint)_retSlot.ToInt32());  // fstp dword [retSlot]
                code.Add(0x89); code.Add(0xEC);
                code.Add(0x5D);
                code.Add(0xC3);
                byte[] bytes = code.ToArray();
                IntPtr w;
                if (!Native.WriteProcessMemory(Handle, _code, bytes, bytes.Length, out w)) return 0f;
                Native.WriteInt32Slot(Handle, _retSlot, 0);
                int tid;
                IntPtr th = Native.CreateRemoteThread(Handle, IntPtr.Zero, 0, _code, IntPtr.Zero, 0, out tid);
                if (th == IntPtr.Zero) return 0f;
                Native.WaitForSingleObject(th, 5000);
                Native.CloseHandle(th);
                byte[] ret = new byte[4];
                IntPtr got;
                Native.ReadProcessMemory(Handle, _retSlot, ret, 4, out got);
                return BitConverter.ToSingle(ret, 0);
            }
        }

        private static uint ArgBits(object o)
        {
            if (o is float) return BitConverter.ToUInt32(BitConverter.GetBytes((float)o), 0);
            if (o is bool) return (bool)o ? 1u : 0u;
            if (o is uint) return (uint)o;
            return (uint)Convert.ToInt32(o);
        }

        private static void AddDword(List<byte> l, uint v)
        {
            l.Add((byte)(v & 0xFF)); l.Add((byte)((v >> 8) & 0xFF));
            l.Add((byte)((v >> 16) & 0xFF)); l.Add((byte)((v >> 24) & 0xFF));
        }
    }
}
