@setlocal & set "BASLAT_YOL=%~f0" & powershell -NoProfile -ExecutionPolicy Bypass -Command "$s=[IO.File]::ReadAllText($env:BASLAT_YOL,[Text.Encoding]::UTF8); iex $s.Substring($s.IndexOf('#'+'#BETIK#'+'#'))" && exit /b 0 || exit /b 1
##BETIK##
# Çal Bakalım başlatıcı. cmd yalnızca yukarıdaki ilk satırı okur ve bu dosyanın geri kalanını
# PowerShell ile çalıştırır. Bu bilerek böyle: GitHub'dan tek başına indirilen kopya LF satır
# sonlu gelir ve cmd böyle bir dosyanın sonraki satırlarını, etiketlerini ve UTF-8 harflerini bozuk okur.
# Bilgisayarında DevExpress lisansı olanlar için: kaynak koddan derleyip uygulamayı açar.
# DevExpress dosyaları bu depoda yoktur; NuGet'ten iner ve kişinin kendi lisansıyla derlenir.
# Baslat.cmd tek başına indirildiyse kaynak kodu GitHub'dan %LOCALAPPDATA%\CalBakalim\kaynak klasörüne indirir.

$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'
try { $Host.UI.RawUI.WindowTitle = 'Çal Bakalım - Başlat' } catch { }
$sadeceDerle = [bool]$env:CALBAKALIM_SADECE_DERLE

function Bekle {
    if (-not $sadeceDerle) { Write-Host ''; Read-Host '  Kapatmak için Enter tuşuna basın' | Out-Null }
}
function Hata([string]$mesaj) {
    Write-Host ''
    Write-Host "  [X] $mesaj" -ForegroundColor Red
    Bekle
    exit 1
}
function SdkVarMi {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { return $false }
    foreach ($satir in (& dotnet --list-sdks 2>$null)) {
        if ("$satir" -match '^(\d+)\.' -and [int]$Matches[1] -ge 10) { return $true }
    }
    return $false
}
function Indir([string]$adres, [string]$hedef, [long]$tahmin) {
    # Invoke-WebRequest indirirken ekranda hiçbir şey göstermiyor; bu yüzden dolan bir çubuk çiziyoruz.
    # GitHub arşivin toplam boyutunu bildirmediği için çubuk $tahmin'e (son indirmenin boyutu) göre dolar;
    # indirme bitmeden %99'u geçmez, bitince %100 olur. İnen bayt sayısını döndürür.
    # Bağlantı 30 saniye boyunca hiç veri getirmezse hata verir; çağıran taraf eski kopyayla devam eder.
    $istek = [Net.HttpWebRequest]::Create($adres)
    $istek.Timeout = 30000
    $istek.ReadWriteTimeout = 30000
    $istek.UserAgent = 'CalBakalim-Baslat'
    $yanit = $istek.GetResponse()
    try {
        $toplam = if ($yanit.ContentLength -gt 0) { $yanit.ContentLength } else { $tahmin }
        $giris = $yanit.GetResponseStream()
        $cikis = [IO.File]::Create($hedef)
        try {
            $tampon = New-Object byte[] 65536
            $inen = 0L
            $saat = [Diagnostics.Stopwatch]::StartNew()
            $sonYazim = -1000
            $genislik = 30
            $yaz = {
                param([bool]$bitti)
                $yuzde = if ($bitti) { 100 } else { [Math]::Min(99, [int](100 * $inen / $toplam)) }
                $dolu = [int]($genislik * $yuzde / 100)
                $satir = "  {0}{1} %{2,-3}  {3:N1} MB  {4} sn" -f ([string][char]0x2588 * $dolu), ([string][char]0x2591 * ($genislik - $dolu)), $yuzde, ($inen / 1MB), [int]$saat.Elapsed.TotalSeconds
                [Console]::Write("`r" + $satir.PadRight(70))
            }
            while (($okunan = $giris.Read($tampon, 0, $tampon.Length)) -gt 0) {
                $cikis.Write($tampon, 0, $okunan)
                $inen += $okunan
                if ($saat.ElapsedMilliseconds - $sonYazim -ge 200) { & $yaz $false; $sonYazim = $saat.ElapsedMilliseconds }
            }
            & $yaz $true
            [Console]::WriteLine()
            return $inen
        } finally {
            $cikis.Dispose()
            $giris.Dispose()
        }
    } finally {
        $yanit.Close()
    }
}
function YolYenile {
    $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
}

Write-Host ''
Write-Host '  Çal Bakalım hazırlanıyor...'
Write-Host ''

# 1) Kaynak kod: Baslat.cmd depo klasöründeyse orayı kullan, tek başına indirildiyse GitHub'dan indir.
$betikKlasoru = Split-Path -Parent $env:BASLAT_YOL
if (Test-Path -LiteralPath (Join-Path $betikKlasoru 'CalBakalim.csproj')) {
    $kaynak = $betikKlasoru
} else {
    $kok = Join-Path $env:LOCALAPPDATA 'CalBakalim'
    $kaynak = Join-Path $kok 'kaynak'
    if (Get-Process -Name CalBakalim -ErrorAction SilentlyContinue) {
        Write-Host '  [i] Çal Bakalım zaten açık.'
        exit 0
    }
    Write-Host '  [i] Uygulamanın güncel kaynak kodu GitHub''dan indiriliyor...'
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        New-Item -ItemType Directory -Force -Path $kok | Out-Null
        $zip = Join-Path $kok 'kaynak.zip'
        $acilan = Join-Path $kok 'kaynak-yeni'
        $boyutDosyasi = Join-Path $kok 'son-indirme-boyutu.txt'
        $tahmin = 6MB
        try { $kayitli = [long](Get-Content -LiteralPath $boyutDosyasi -ErrorAction Stop | Select-Object -First 1); if ($kayitli -gt 0) { $tahmin = $kayitli } } catch { }
        $inen = Indir 'https://github.com/AliKilic7/KonserSetlist/archive/refs/heads/main.zip' $zip $tahmin
        Set-Content -LiteralPath $boyutDosyasi -Value $inen -ErrorAction SilentlyContinue
        Write-Host '  [i] Dosyalar açılıyor...'
        if (Test-Path -LiteralPath $acilan) { Remove-Item -LiteralPath $acilan -Recurse -Force -ErrorAction Stop }
        Expand-Archive -LiteralPath $zip -DestinationPath $acilan -Force -ErrorAction Stop
        $ic = Get-ChildItem -LiteralPath $acilan -Directory | Select-Object -First 1
        if (-not $ic -or -not (Test-Path -LiteralPath (Join-Path $ic.FullName 'CalBakalim.csproj'))) { throw 'İndirilen arşivde CalBakalim.csproj yok.' }
        New-Item -ItemType Directory -Force -Path $kaynak | Out-Null
        # Önceki derleme çıktıları (bin/obj) kalır ki sonraki açılışlar hızlı olsun; kaynak dosyalar tamamen yenilenir.
        Get-ChildItem -LiteralPath $kaynak -Force | Where-Object { $_.Name -notin 'bin', 'obj' } | Remove-Item -Recurse -Force -ErrorAction Stop
        Get-ChildItem -LiteralPath $ic.FullName -Force | Move-Item -Destination $kaynak -Force -ErrorAction Stop
        Remove-Item -LiteralPath $acilan, $zip -Recurse -Force -ErrorAction SilentlyContinue
    } catch {
        [Console]::WriteLine()
        if (-not (Test-Path -LiteralPath (Join-Path $kaynak 'CalBakalim.csproj'))) {
            Hata "Kaynak kod indirilemedi ($($_.Exception.Message)). İnternet bağlantısını kontrol edip Baslat.cmd'yi yeniden açın."
        }
        Write-Host '  [!] Güncel kod indirilemedi; daha önce indirilen kopya kullanılıyor.' -ForegroundColor Yellow
    }
}

# 2) .NET SDK (10 veya üstü) var mı? Yoksa kendiliğinden kur.
if (-not (SdkVarMi)) {
    Write-Host '  [i] .NET 10 SDK bulunamadı, kuruluyor (birkaç dakika sürebilir)...'
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        & winget install --id Microsoft.DotNet.SDK.10 -e --silent --accept-package-agreements --accept-source-agreements
        YolYenile
    }
    if (-not (SdkVarMi)) {
        try {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            $kurulum = Join-Path $env:TEMP 'dotnet-install.ps1'
            Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $kurulum -UseBasicParsing -ErrorAction Stop
            $hedef = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
            & powershell -NoProfile -ExecutionPolicy Bypass -File $kurulum -Channel 10.0 -InstallDir $hedef
            $env:DOTNET_ROOT = $hedef
            $env:Path = "$hedef;$env:Path"
        } catch { }
    }
    if (-not (SdkVarMi)) {
        Start-Process 'https://dotnet.microsoft.com/download/dotnet/10.0'
        Hata '.NET 10 SDK kurulamadı. Açılan sayfadan kurup Baslat.cmd''yi yeniden açın.'
    }
}

# 3) DevExpress lisansı var mı? (yoksa uyarır, derlemeye yine de devam eder)
$lisansVar = $env:DevExpress_License -or $env:DevExpress_License_Path -or (Test-Path -LiteralPath (Join-Path $env:APPDATA 'DevExpress\DevExpress_License.txt'))
if (-not $lisansVar) {
    Write-Host '  [!] DevExpress lisans anahtarı bulunamadı.' -ForegroundColor Yellow
    Write-Host '      DevExpress hesabınızdaki anahtarı %APPDATA%\DevExpress\DevExpress_License.txt dosyasına koyun:'
    Write-Host '      https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key'
    Write-Host '      Lisans olmadan uygulama deneme uyarısıyla açılabilir.'
    Write-Host ''
}

# 4) Derle (ilk seferde paketler indirildiği için birkaç dakika sürebilir)
Write-Host '  [1/2] Derleniyor (ilk seferde birkaç dakika sürebilir)...'
# Masaüstü projesi derleme sonunda yerel API'yi (Backend) de derler ama onun paketlerini geri yüklemez;
# yeni indirilmiş bir kopyada bu adım olmadan derleme NETSDK1004 ile düşer.
$api = Join-Path $kaynak 'Backend\KonserSetlist.Api.csproj'
if (Test-Path -LiteralPath $api) {
    & dotnet restore $api -v q -nologo
    if ($LASTEXITCODE -ne 0) { Hata 'Yerel API paketleri indirilemedi. İnternet bağlantısını kontrol edin.' }
}
& dotnet build (Join-Path $kaynak 'CalBakalim.csproj') -c Release -v q -nologo
if ($LASTEXITCODE -ne 0) {
    Hata 'Derleme başarısız oldu. Yukarıdaki hata mesajlarına bakın; internet bağlantısını ve DevExpress lisansını kontrol edin.'
}

# 5) Aç (CI yalnız derlemeyi dener; pencere açmaz)
if ($sadeceDerle) { exit 0 }
$exe = Join-Path $kaynak 'bin\Release\net10.0-windows\CalBakalim.exe'
if (-not (Test-Path -LiteralPath $exe)) { Hata "Derlenen uygulama bulunamadı: $exe" }
Write-Host '  [2/2] Uygulama açılıyor...'
Start-Process -FilePath $exe -WorkingDirectory $kaynak
exit 0
