<#
.SYNOPSIS
    Çal Bakalım için Windows kurulum dosyasını (setup .exe) üretir.

.DESCRIPTION
    1. tools\paketle.ps1 ile uygulamayı ve yerel API'yi kendi .NET çalışma zamanıyla
       (self-contained, win-x64) publish\CalBakalim-zip klasörüne yayımlar; gizli
       bilgi taşıyabilecek dosyaları ayıklar.
    2. tools\kurulum\CalBakalim.iss betiğini Inno Setup 6 (ISCC.exe) ile derler.
    Çıktı: release\CalBakalim-<sürüm>-Kurulum.exe

    Inno Setup kurulu değilse: winget install --id JRSoftware.InnoSetup -e

.EXAMPLE
    pwsh tools/kurulum-olustur.ps1 -Surum 1.0.0
#>
[CmdletBinding()]
param(
    [string]$Surum = '1.0.0',
    [string]$CiktiKlasoru = 'release',
    # CI: aynı sürümün publish\CalBakalim-zip klasörü az önce paketle.ps1 ile üretildiyse yeniden yayımlama.
    [switch]$YayinHazir
)

$ErrorActionPreference = 'Stop'
if ($Surum -notmatch '^\d+\.\d+\.\d+$') { throw "Sürüm X.Y.Z biçiminde olmalı (ör. 1.0.0): '$Surum'" }

$kok = Split-Path -Parent $PSScriptRoot

$iscc = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 bulunamadı. Kurmak için: winget install --id JRSoftware.InnoSetup -e' }

# Zip yerine yalnız yayımlama klasörü gerekiyor; paketle.ps1 zip'i de üretir, zararı yok.
if (-not $YayinHazir) {
    & (Join-Path $PSScriptRoot 'paketle.ps1') -Surum $Surum -CiktiKlasoru $CiktiKlasoru | Out-Host
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw 'paketle.ps1 başarısız oldu.' }
}
elseif (-not (Test-Path (Join-Path $kok 'publish\CalBakalim-zip\CalBakalim.exe'))) { throw 'publish\CalBakalim-zip hazır değil.' }

$kaynak = Join-Path $kok 'publish\CalBakalim-zip'
$cikti = Join-Path $kok $CiktiKlasoru
$betik = Join-Path $PSScriptRoot 'kurulum\CalBakalim.iss'

Write-Host "==> Kurulum dosyası derleniyor ($iscc)"
& $iscc "/DSurum=$Surum" "/DKaynak=$kaynak" "/DCikti=$cikti" $betik | Out-Host
if ($LASTEXITCODE -ne 0) { throw "ISCC $LASTEXITCODE koduyla çıktı." }

$setup = Join-Path $cikti "CalBakalim-$Surum-Kurulum.exe"
if (-not (Test-Path $setup)) { throw "Beklenen kurulum dosyası oluşmadı: $setup" }
$boyutMb = [math]::Round((Get-Item $setup).Length / 1MB, 1)
# İndiren kişi dosyanın yolda değişmediğini SHA-256 özetiyle doğrulayabilsin (yayın sayfasına da eklenir).
$ozet = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$setup.sha256" -Value "$ozet  $(Split-Path -Leaf $setup)" -Encoding ascii
Write-Host "==> Hazır: $setup ($boyutMb MB)"
Write-Host "==> SHA-256: $ozet"
Write-Output $setup
