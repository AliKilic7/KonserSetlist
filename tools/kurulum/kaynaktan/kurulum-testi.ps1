<#
.SYNOPSIS
    Küçük kurulum dosyasını gerçekten kurar, uygulamayı açar, ekran görüntüsü alır ve kaldırır (CI için).
#>
param([switch]$GeciciSdk)
$ErrorActionPreference = 'Stop'
$kok = Resolve-Path (Join-Path $PSScriptRoot '..\..\..')
$rapor = Join-Path $kok 'kurulum-testi'
New-Item -ItemType Directory $rapor -Force | Out-Null
if (Get-ChildItem env: | Where-Object Name -like 'DevExpress*') { throw 'Bu test lisans anahtarı olmadan çalışmalı.' }
if ($GeciciSdk) { $env:CALBAKALIM_GECICI_SDK = '1' }

# DevExpress paketleri için en fazla geçici alanı da ölç.
$calisma = Join-Path $env:LOCALAPPDATA 'CBKurulum'
$sure = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process (Join-Path $kok 'release\CalBakalim-Kurulum.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', "/LOG=`"$rapor\setup.log`"" -PassThru
$null = $p.Handle
$enFazla = 0
while (-not $p.WaitForExit(20000)) {
    $boyut = (Get-ChildItem $calisma -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
    if ($boyut -gt $enFazla) { $enFazla = $boyut }
    if ($sure.Elapsed.TotalMinutes -gt 30) { $p.Kill($true); throw 'Kurulum 30 dakikada bitmedi.' }
}
Copy-Item "$env:TEMP\CalBakalim-kurulum.log" $rapor -ErrorAction SilentlyContinue
if ($p.ExitCode -ne 0) { Get-Content "$rapor\setup.log" -Tail 60; throw "Kurulum $($p.ExitCode) koduyla bitti." }
Write-Host "Kurulum $([math]::Round($sure.Elapsed.TotalMinutes, 1)) dakika sürdü; geçici alan en fazla $([math]::Round($enFazla / 1GB, 2)) GB."
Select-String "$rapor\setup.log" -Pattern 'DX10\d\d|ADIM:' | ForEach-Object Line | Select-Object -Unique -First 20
if (Test-Path $calisma) { throw 'Geçici klasör silinmedi.' }

$app = Join-Path $env:LOCALAPPDATA 'Programs\Cal Bakalim'
Write-Host "Kurulu boyut: $([math]::Round((Get-ChildItem $app -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)) MB; exe sürümü $((Get-Item "$app\CalBakalim.exe").VersionInfo.ProductVersion)"
if (-not (Test-Path ([Environment]::GetFolderPath('Programs') + '\Çal Bakalım\Çal Bakalım.lnk'))) { throw 'Başlat menüsü kısayolu yok.' }

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class Pencereler {
  delegate bool D(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(D d, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public static List<string> Listele(uint pid) { var r = new List<string>();
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { var s = new StringBuilder(300); GetWindowText(h, s, 300); r.Add(h + " '" + s + "'"); } return true; }, IntPtr.Zero); return r; }
}
'@
function Goruntu($ad) {
    $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save("$rapor\$ad.png"); $bmp.Dispose()
}

$env:KONSER_SETLIST_DATA_DIR = Join-Path $env:TEMP ('cb-' + [guid]::NewGuid().ToString('N'))
$u = Start-Process "$app\CalBakalim.exe" -WorkingDirectory $app -PassThru
$null = $u.Handle
$api = $false
foreach ($i in 1..12) {
    Start-Sleep 5
    $u.Refresh()
    if ($u.HasExited) { throw "Uygulama $($u.ExitCode) koduyla kapandı." }
    try { Invoke-WebRequest 'http://127.0.0.1:5147/oy/' -UseBasicParsing -TimeoutSec 3 | Out-Null; $api = $true } catch { }
    if ($i -in 1, 3, 6, 12) { Goruntu "acilis-$($i * 5)sn"; Write-Host "$($i * 5) sn pencereler:"; [Pencereler]::Listele($u.Id) | Out-Host }
}
if (-not $api) { throw 'Yerel API yanıt vermedi.' }
if (-not $u.MainWindowHandle -or $u.MainWindowHandle -eq [IntPtr]::Zero) { throw 'Uygulama penceresi açılmadı.' }
$u.Kill($true); $u.WaitForExit()
Start-Sleep 2

$k = Start-Process "$app\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -PassThru -Wait
if ($k.ExitCode -ne 0) { throw "Kaldırma $($k.ExitCode) koduyla bitti." }
Start-Sleep 3
if (Test-Path "$app\CalBakalim.exe") { throw 'Kaldırma sonrası uygulama duruyor.' }
Write-Host 'Kurulum, açılış ve kaldırma testi geçti.'
