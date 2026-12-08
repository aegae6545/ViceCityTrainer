# build.ps1 - 编译修改器与 VCTest（需要 .NET Framework 4.0 的 csc.exe）
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src  = Join-Path $root 'src'
$out  = Join-Path $root 'bin'
$csc  = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $out | Out-Null

$all = Get-ChildItem -LiteralPath $src -Filter *.cs | ForEach-Object { $_.FullName }
$modFiles  = $all | Where-Object { $_ -notlike '*\Test.cs' }
$testFiles = $all | Where-Object { $_ -notmatch '\\(Program|UI|UI2|UI3|UI4|UI5|UI6|Overlay)\.cs$' }

$refs = @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')
$modArgs = @('/nologo', '/platform:x86', '/target:winexe', '/optimize+',
             "/out:$out\罪恶都市全能修改器.exe", "/win32icon:$root\assets\app.ico") + $refs + $modFiles
& $csc @modArgs
if ($LASTEXITCODE -ne 0) { throw '修改器编译失败' }

$tArgs = @('/nologo', '/platform:x86', '/target:exe', '/optimize+',
           '/main:VCMod.TestMain', "/out:$out\VCTest.exe") + $testFiles
& $csc @tArgs
if ($LASTEXITCODE -ne 0) { throw 'VCTest 编译失败' }

Write-Output "OK -> $out"
