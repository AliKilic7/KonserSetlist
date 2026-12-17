<#
.SYNOPSIS
    Çal Bakalım için "indir, aç, çift tıkla" zip paketini üretir.

.DESCRIPTION
    Uygulamayı ve yerel API'yi kendi .NET çalışma zamanıyla (self-contained, win-x64)
    yayımlar, gizli bilgi taşıyabilecek dosyaları ayıklar, kısa bir kurulum notu ekler
    ve release\CalBakalim-<sürüm>-win-x64.zip dosyasını oluşturur. Paketi açan kişinin
    bilgisayarında .NET ya da Visual Studio kurulu olması gerekmez.

    DİKKAT: Paket DevExpress DLL'lerini içerir. DevExpress deneme (trial) lisansı bu
    dosyaların başkalarına dağıtılmasına izin vermez; zip'i yalnız dağıtım hakkı veren
    bir DevExpress lisansıyla derlenmişse paylaşın.

.EXAMPLE
    pwsh tools/paketle.ps1 -Surum 1.2.0
    pwsh tools/paketle.ps1 -Surum 1.2.0 -DumanTesti
#>
[CmdletBinding()]
param(
    [string]$Surum = '0.0.0',
    [string]$CiktiKlasoru = 'release',
    [switch]$DumanTesti
)

$ErrorActionPreference = 'Stop'
if ($Surum -notmatch '^\d+\.\d+\.\d+$') { throw "Sürüm X.Y.Z biçiminde olmalı (ör. 1.4.2): '$Surum'" }

$kok = Split-Path -Parent $PSScriptRoot
Push-Location $kok
try {
    $yayinKlasoru = Join-Path $kok 'publish\CalBakalim-zip'
    if (Test-Path $yayinKlasoru) { Remove-Item $yayinKlasoru -Recurse -Force }

    Write-Host "==> Paketler win-x64 için geri yükleniyor"
    foreach ($proje in 'CalBakalim.csproj', 'Backend\KonserSetlist.Api.csproj') {
        dotnet restore $proje -r win-x64 -p:SelfContained=true
        if ($LASTEXITCODE -ne 0) { throw "$proje geri yüklenemedi." }
    }

    Write-Host "==> Uygulama ve yerel API yayımlanıyor (sürüm $Surum)"
    dotnet publish CalBakalim.csproj --no-restore -p:PublishProfile=CalBakalim-zip-win-x64 -p:Version=$Surum
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish başarısız oldu.' }

    foreach ($gerekli in 'CalBakalim.exe', 'hostfxr.dll', 'Backend\KonserSetlist.Api.exe', 'Backend\hostfxr.dll', 'Backend\wwwroot') {
        if (-not (Test-Path (Join-Path $yayinKlasoru $gerekli))) { throw "Pakette beklenen '$gerekli' bulunamadı." }
    }

    # Geliştiricinin bilgisayarındaki yerel ayar/veri dosyaları pakete asla girmemeli.
    $gizliDesenler = 'appsettings.json', 'appsettings.*.json', '*.db', '*.db-*', '*.db.enc', '*.ksbackup', 'Biletler-ve-Sifreler.pdf', '.env', '*.pfx', '*.key', '*.pdb'
    Get-ChildItem $yayinKlasoru -Recurse -File -Include $gizliDesenler | ForEach-Object {
        Write-Host "    ayıklandı: $($_.FullName.Substring($yayinKlasoru.Length + 1))"
        Remove-Item $_.FullName -Force
    }

    $not = @"
Çal Bakalım $Surum - Kurulum
============================

1. Bu zip dosyasına sağ tıklayıp "Tümünü ayıkla..." deyin ve bir klasöre çıkarın
   (zip'in içinden doğrudan çalıştırmayın).
2. Çıkan CalBakalim klasöründeki CalBakalim.exe dosyasına çift tıklayın.
3. Windows "Bilgisayarınız korundu" uyarısı gösterirse "Ek bilgi" > "Yine de çalıştır" deyin.
   (Uygulama imzalı olmadığı için bu uyarı normaldir.)

Ek bir program (.NET, Visual Studio vb.) kurmanız gerekmez. Windows 10/11, 64 bit gerekir.

İlk açılışta örnek konser, sanatçı ve bilet verileri hazırlanır. Deneme biletleri ve
grup giriş bilgileri şu dosyadadır:
    %LOCALAPPDATA%\KonserSetlist\Biletler-ve-Sifreler.pdf
(Dosya Gezgini adres çubuğuna yazıp Enter'a basabilirsiniz.)

Verileriniz uygulama klasöründe değil %LOCALAPPDATA%\KonserSetlist içinde durur;
yeni sürüme geçerken eski klasörü silip yeni zip'i çıkarmanız yeterlidir.

Telefonla QR oylama için Windows Güvenlik Duvarı izin sorarsa "Özel ağlar" için izin verin.
AI yardımcıları GEMINI_API_KEY ortam değişkeni tanımlıysa çalışır; tanımlı değilse
uygulamanın geri kalanı normal kullanılabilir.
"@
    Set-Content -Path (Join-Path $yayinKlasoru 'KURULUM-OKU.txt') -Value $not -Encoding utf8

    if ($DumanTesti) {
        Write-Host "==> Duman testi: paketli uygulama yalıtılmış veri klasörüyle açılıyor"
        $veri = Join-Path ([IO.Path]::GetTempPath()) ("calbakalim-paket-" + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory $veri | Out-Null
        try {
            $env:KONSER_SETLIST_DATA_DIR = $veri
            $p = Start-Process (Join-Path $yayinKlasoru 'CalBakalim.exe') -ArgumentList '--refresh-ticket-pdf' -PassThru -WindowStyle Hidden
            $null = $p.Handle  # ExitCode okunabilsin diye süreç tutamacını sakla
            if (-not $p.WaitForExit(120000)) { $p.Kill($true); throw 'Paketli uygulama 120 saniyede açılışı bitirmedi.' }
            if ($p.ExitCode -ne 0) { throw "Paketli uygulama $($p.ExitCode) koduyla çıktı." }
            if (-not (Test-Path (Join-Path $veri 'konser-setlist.db'))) { throw 'Paketli uygulama veritabanını oluşturmadı.' }

            Write-Host "==> Duman testi: paketli API (dotnet olmadan) başlatılıyor"
            $api = Start-Process (Join-Path $yayinKlasoru 'Backend\KonserSetlist.Api.exe') -ArgumentList '--urls', 'http://127.0.0.1:5199' `
                -WorkingDirectory (Join-Path $yayinKlasoru 'Backend') -PassThru -WindowStyle Hidden
            try {
                $hazir = $false
                for ($i = 0; $i -lt 60 -and -not $hazir; $i++) {
                    Start-Sleep -Milliseconds 500
                    try { Invoke-WebRequest 'http://127.0.0.1:5199/oy/' -UseBasicParsing -TimeoutSec 2 | Out-Null; $hazir = $true } catch { }
                }
                if (-not $hazir) { throw 'Paketli API 30 saniyede /oy/ sayfasını sunmadı.' }
            }
            finally { if (-not $api.HasExited) { $api.Kill($true) } }
        }
        finally {
            Remove-Item Env:\KONSER_SETLIST_DATA_DIR -ErrorAction SilentlyContinue
            Remove-Item $veri -Recurse -Force -ErrorAction SilentlyContinue
        }
        Write-Host "    duman testi geçti"
    }

    $hedefKlasor = Join-Path $kok $CiktiKlasoru
    New-Item -ItemType Directory $hedefKlasor -Force | Out-Null
    $zip = Join-Path $hedefKlasor "CalBakalim-$Surum-win-x64.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }

    # Zip açıldığında tek bir "CalBakalim" klasörü çıksın.
    $sahne = Join-Path ([IO.Path]::GetTempPath()) ("calbakalim-zip-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $sahne | Out-Null
    try {
        Copy-Item $yayinKlasoru (Join-Path $sahne 'CalBakalim') -Recurse
        Compress-Archive -Path (Join-Path $sahne 'CalBakalim') -DestinationPath $zip -CompressionLevel Optimal
    }
    finally { Remove-Item $sahne -Recurse -Force -ErrorAction SilentlyContinue }

    $boyutMb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
    $ozet = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -Path "$zip.sha256" -Value "$ozet  $(Split-Path -Leaf $zip)" -Encoding ascii
    Write-Host "==> Hazır: $zip ($boyutMb MB)"
    Write-Output $zip
}
finally { Pop-Location }
