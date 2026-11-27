param(
    [switch]$SubtitlesOn,
    [switch]$NoWait,
    [int]$FpsSeconds = 3
)

$src = @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

public class GameMem
{
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr read);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, int size, uint prot, out uint old);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr h);

    static IntPtr Open()
    {
        var p = Process.GetProcessesByName("gta-vc");
        if (p.Length == 0) throw new Exception("gta-vc.exe 没有在运行");
        IntPtr h = OpenProcess(0x0438, false, p[0].Id);
        if (h == IntPtr.Zero) throw new Exception("OpenProcess 失败: " + Marshal.GetLastWin32Error());
        return h;
    }

    public static byte[] Read(long addr, int size)
    {
        IntPtr h = Open();
        byte[] b = new byte[size]; IntPtr r;
        bool ok = ReadProcessMemory(h, new IntPtr(addr), b, size, out r);
        int err = Marshal.GetLastWin32Error();
        CloseHandle(h);
        if (!ok) throw new Exception("ReadProcessMemory 失败: " + err);
        return b;
    }

    public static void Write(long addr, byte[] data)
    {
        IntPtr h = Open();
        uint old;
        VirtualProtectEx(h, new IntPtr(addr), data.Length, 0x40, out old);
        IntPtr w;
        bool ok = WriteProcessMemory(h, new IntPtr(addr), data, data.Length, out w);
        int err = Marshal.GetLastWin32Error();
        VirtualProtectEx(h, new IntPtr(addr), data.Length, old, out old);
        CloseHandle(h);
        if (!ok) throw new Exception("WriteProcessMemory 失败: " + err);
    }
}
'@
Add-Type -TypeDefinition $src -Language CSharp

$MENU = 0x869630
$FRAME = 0xA0D898
$MOUSE_ASSOC = 0x9B5EA4

try {
    $m = [GameMem]::Read($MENU, 0x30)
} catch {
    Write-Host ("[x] " + $_.Exception.Message) -ForegroundColor Red
    Write-Host "    先启动游戏（启动游戏.bat），再跑这个。"
    exit 1
}

$brightness = [BitConverter]::ToInt32($m, 0x18)
$lod = [BitConverter]::ToSingle($m, 0x1C)
$sub = $m[0x20]; $leg = $m[0x21]; $wide = $m[0x22]; $vsync = $m[0x23]
$vsd = $m[0x24]; $fml = $m[0x25]; $aud3d = $m[0x26]; $spk = $m[0x27]
$dma = $m[0x28]; $sfx = $m[0x29]; $mus = $m[0x2A]; $radio = $m[0x2B]; $stereo = $m[0x2C]

Write-Host "==== GTA VC 运行状态 ====" -ForegroundColor Cyan
$p = Get-Process gta-vc
$hval = [int64]$p.MainWindowHandle
$mini = if ($p.MainWindowHandle -eq 0) { "是" } else { "否" }
Write-Host ("进程: pid=" + $p.Id + "  窗口=0x" + $hval.ToString("X") + "  最小化=" + $mini)
Write-Host ""
Write-Host "---- 显示 / 字幕（CMenuManager @0x869630）----"
Write-Host ("字幕 SUBTITLES      : {0}" -f $(if ($sub -ne 0) { "开 (1)" } else { "关 (0)  <-- 开场动画没字幕就是这个" }))
Write-Host ("地图图例 LEGENDS    : {0}" -f $leg)
Write-Host ("宽屏 WIDESCREEN     : {0}" -f $wide)
Write-Host ("垂直同步 VSYNC      : {0} / 显示设置里 {1}" -f $vsync, $vsd)
Write-Host ("帧限制 FRAMELIMITER : {0}" -f $fml)
Write-Host ("亮度                : {0}   视距 LOD: {1}" -f $brightness, [Math]::Round($lod, 3))
Write-Host ""
Write-Host "---- 音频 ----"
Write-Host ("SFX={0} 音乐={1} 电台={2} 扬声器={3} 3D音频={4} DMA={5} 立体声/单声道={6}" -f $sfx, $mus, $radio, $spk, $aud3d, $dma, $stereo)
Write-Host ""

$assoc = [GameMem]::Read($MOUSE_ASSOC, 1)[0]
Write-Host ("---- 鼠标 ----")
Write-Host ("m_bMouseAssociated : {0}" -f $assoc)
Write-Host ""

Write-Host ("---- 帧率（{0} 秒采样 CTimer::m_FrameCounter）----" -f $FpsSeconds)
$f1 = [BitConverter]::ToUInt32([GameMem]::Read($FRAME, 4), 0)
Start-Sleep -Seconds $FpsSeconds
$f2 = [BitConverter]::ToUInt32([GameMem]::Read($FRAME, 4), 0)
$delta = [int64]($f2 - $f1)
if ($delta -le 0) {
    Write-Host "帧计数器没有推进：游戏在后台 / 暂停 / 正在过场，请切进游戏跑动起来再测。" -ForegroundColor Yellow
} else {
    $fps = [Math]::Round($delta / $FpsSeconds, 1)
    Write-Host ("帧数 {0} / {1}s  => 约 {2} FPS" -f $delta, $FpsSeconds, $fps) -ForegroundColor Green
    if ($fps -gt 90) {
        Write-Host "高于 90：VC 是 30fps 时代的老引擎，高帧率会让鼠标视角/物理发飘，建议把游戏帧率压到 60 以内。" -ForegroundColor Yellow
    }
}
Write-Host ""

if ($SubtitlesOn) {
    $before = [GameMem]::Read($MENU + 0x20, 1)[0]
    [GameMem]::Write($MENU + 0x20, [byte[]]@(1))
    $after = [GameMem]::Read($MENU + 0x20, 1)[0]
    Write-Host ("字幕开关写入: {0} -> {1}" -f $before, $after) -ForegroundColor Green
    if ($after -eq 1) { Write-Host "已打开。进游戏看开场/过场字幕；游戏正常退出后会把这项写回 gta_vc.set。" }
}

Write-Host ""
if (-not $NoWait) {
    Write-Host "按任意键关闭..."
    try { [void][Console]::ReadKey($true) } catch { }
}
