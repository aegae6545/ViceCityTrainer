Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class FCFoc {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
}
"@
$p = Get-Process gta-vc
$base = "D:\桌面\罪恶都市\工具"
function Focus {
  [FCFoc]::ShowWindow($p.MainWindowHandle, 9) | Out-Null
  [FCFoc]::SetWindowPos($p.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 3) | Out-Null
  [FCFoc]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
}
function Shot($f) {
  $b = New-Object System.Drawing.Bitmap 1920,1080
  $g = [System.Drawing.Graphics]::FromImage($b)
  $g.CopyFromScreen(0, 0, 0, 0, $b.Size)
  $b.Save($f, [System.Drawing.Imaging.ImageFormat]::Png)
  $g.Dispose(); $b.Dispose()
}
Focus
Start-Sleep -Milliseconds 600
$ok = $false
for ($i = 0; $i -lt 4; $i++) {
  $out = & "$base\VCTest.exe" tick 2>&1 | Out-String
  if ($out -match "RUNNING") { $ok = $true; break }
  [System.Windows.Forms.SendKeys]::SendWait("{ESC}")
  Start-Sleep -Milliseconds 900
  Focus
}
"running=$ok"
Shot "$base\_fc0.png"
& "$base\VCTest.exe" freecamtest 2>&1 | Select-String "freecamtest"
Start-Sleep -Milliseconds 700
Shot "$base\_fc1.png"
& "$base\VCTest.exe" freecam 0 2>&1 | Select-String "freecam="
[FCFoc]::SetWindowPos($p.MainWindowHandle, [IntPtr](-2), 0, 0, 0, 0, 3) | Out-Null
"done"
