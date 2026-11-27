Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class CFoc {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
}
"@
$p = Get-Process gta-vc
$base = "D:\桌面\罪恶都市\工具"
function Focus {
  [CFoc]::ShowWindow($p.MainWindowHandle, 9) | Out-Null
  [CFoc]::SetWindowPos($p.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 3) | Out-Null
  [CFoc]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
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
& "$base\VCTest.exe" enter 2>&1 | Select-String "warped|nearest|me="
Start-Sleep -Milliseconds 600
& "$base\VCTest.exe" cruisetest 2>&1 | Select-String "cruise|不在"
[CFoc]::SetWindowPos($p.MainWindowHandle, [IntPtr](-2), 0, 0, 0, 0, 3) | Out-Null
"done"
