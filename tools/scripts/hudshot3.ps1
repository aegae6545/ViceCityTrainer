Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class HMem3 {
  [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int a, bool b, int pid);
  [DllImport("kernel32.dll")] public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr written);
  [DllImport("kernel32.dll")] public static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr read);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
}
"@
$p = Get-Process gta-vc
$hp = [HMem3]::OpenProcess(0x1F0FFF, $false, $p.Id)
function Focus {
  [HMem3]::ShowWindow($p.MainWindowHandle, 9) | Out-Null
  [HMem3]::SetWindowPos($p.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 3) | Out-Null
  [HMem3]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
}
function Shot($f) {
  $b = New-Object System.Drawing.Bitmap 1920,1080
  $g = [System.Drawing.Graphics]::FromImage($b)
  $g.CopyFromScreen(0, 0, 0, 0, $b.Size)
  $b.Save($f, [System.Drawing.Imaging.ImageFormat]::Png)
  $g.Dispose(); $b.Dispose()
}
function Wr($v) {
  $buf = [byte[]]@([byte]$v)
  $w = [IntPtr]::Zero
  [HMem3]::WriteProcessMemory($hp, [IntPtr]0xA10B45, $buf, 1, [ref]$w) | Out-Null
}
function RFlag {
  $buf = New-Object byte[] 1
  $r = [IntPtr]::Zero
  [HMem3]::ReadProcessMemory($hp, [IntPtr]0xA10B45, $buf, 1, [ref]$r) | Out-Null
  return $buf[0]
}
$base = "D:\桌面\罪恶都市\工具"
Focus
Start-Sleep -Milliseconds 600
[System.Windows.Forms.SendKeys]::SendWait("{ESC}")
Start-Sleep -Milliseconds 900
$out = & "$base\VCTest.exe" tick 2>&1 | Out-String
$out -match "RUNNING" | Out-Null
"running=" + ($out -match "RUNNING")
"flag now=" + (RFlag)
Shot "$base\_hA.png"
Wr 0; Start-Sleep -Milliseconds 500
"flag after 0=" + (RFlag)
Shot "$base\_hB.png"
Wr 1; Start-Sleep -Milliseconds 500
"flag after 1=" + (RFlag)
Shot "$base\_hC.png"
[HMem3]::SetWindowPos($p.MainWindowHandle, [IntPtr](-2), 0, 0, 0, 0, 3) | Out-Null
"done"

