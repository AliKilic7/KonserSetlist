<#
.SYNOPSIS
    GitHub'da paylaşılabilen küçük kurulum dosyasını (release\CalBakalim-Kurulum.exe) üretir.

.DESCRIPTION
    İşlenmiş (commit) kaynak kodu git archive ile paketler ve Inno Setup 6 ile kurulum dosyasına koyar.
    DevExpress DLL'i ya da lisans anahtarı dosyaya girmez; uygulama kurulan bilgisayarda derlenir.

.EXAMPLE
    pwsh tools/kucuk-kurulum-olustur.ps1 -Surum 1.3.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Surum,
    [string]$CiktiKlasoru = 'release'
)

$ErrorActionPreference = 'Stop'
if ($Surum -notmatch '^\d+\.\d+\.\d+$') { throw "Sürüm X.Y.Z biçiminde olmalı (ör. 1.3.0): '$Surum'" }
$kok = Split-Path -Parent $PSScriptRoot
$cikti = Join-Path $kok $CiktiKlasoru
New-Item -ItemType Directory $cikti -Force | Out-Null

$iscc = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 bulunamadı. Kurmak için: winget install --id JRSoftware.InnoSetup -e' }

$zip = Join-Path $cikti 'kaynak.zip'
git -C $kok archive --format=zip -o $zip HEAD -- . ':(exclude)rapor' ':(exclude)docs' ':(exclude)kurulum' ':(exclude)tests' ':(exclude)tools' ':(exclude).github' ':(exclude).codex'
if ($LASTEXITCODE -ne 0) { throw 'git archive başarısız oldu.' }

# Güvence: herkese açık dosyaya derlenmiş kitaplık, yerel ayar ya da anahtar girmesin.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$arsiv = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $yasak = $arsiv.Entries.FullName | Where-Object { $_ -match '\.(dll|exe|nupkg|db|key|pfx)$|(^|/)appsettings\.json$|DevExpress_License' }
    if ($yasak) { throw "Kaynak pakette olmaması gereken dosya var: $($yasak -join ', ')" }
}
finally { $arsiv.Dispose() }

& $iscc "/DSurum=$Surum" "/DKaynakZip=$zip" "/DCikti=$cikti" (Join-Path $PSScriptRoot 'kurulum\kaynaktan\CalBakalimKaynaktan.iss') | Out-Host
if ($LASTEXITCODE -ne 0) { throw "ISCC $LASTEXITCODE koduyla çıktı." }
Remove-Item $zip -Force

$setup = Join-Path $cikti 'CalBakalim-Kurulum.exe'
$ozet = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content "$setup.sha256" "$ozet  CalBakalim-Kurulum.exe" -Encoding ascii
Write-Host "==> Hazır: $setup ($([math]::Round((Get-Item $setup).Length / 1MB, 1)) MB)"
Write-Host "==> SHA-256: $ozet"
