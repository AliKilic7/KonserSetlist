<#
.SYNOPSIS
    Küçük kurulum dosyasının (CalBakalim-Kurulum.exe) kullanıcının bilgisayarında çalıştırdığı derleme adımı.

.DESCRIPTION
    Kurulum dosyasında DevExpress dosyası yoktur. Bu betik kurulum dosyasından çıkan kaynak kodu
    o bilgisayarda derler: DevExpress ve .NET paketleri nuget.org'dan, gerekiyorsa .NET 10 SDK
    Microsoft'tan iner. Her şey geçici çalışma klasöründe kalır; kurulum bitince silinir.

    DevExpress lisans anahtarı varsa DevExpress'in kendi derleme araçları onu standart yerinden okur.
    Betik anahtarı okumaz, kopyalamaz ve deneme sınırlarına dokunmaz.

    İlerleme "ADIM:n" satırlarıyla sihirbaza bildirilir (CalBakalimKaynaktan.iss).
    Çıkış kodları: 0 tamam, 10 SDK alınamadı, 20 paketler alınamadı, 30 derlenemedi, 31 DevExpress deneme süresi dolmuş.
#>
param(
    [Parameter(Mandatory)][string]$KaynakZip,
    [Parameter(Mandatory)][string]$Calisma,
    [Parameter(Mandatory)][string]$Surum
)

# Kurulum PowerShell 7 penceresinden başlatılırsa onun modül yolu miras kalır ve bu 5.1 oturumunda
# Get-AuthenticodeSignature yüklenemez; Windows PowerShell'in kendi modüllerini kullan.
if ($env:windir) { $env:PSModulePath = "$env:windir\System32\WindowsPowerShell\v1.0\Modules" }

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$nuget = 'https://api.nuget.org/v3/index.json'
$gunluk = New-Object System.Collections.Generic.List[string]

function Calistir([string[]]$Parametreler) {
    & $script:dotnet @Parametreler | ForEach-Object { $gunluk.Add([string]$_); Write-Output $_ }
}

try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_CLI_UI_LANGUAGE = 'en'
    # Arka planda kalan derleme süreçleri geçici klasörü kilitlemesin.
    $env:MSBUILDDISABLENODEREUSE = '1'
    $env:UseSharedCompilation = 'false'
    $env:NUGET_PACKAGES = Join-Path $Calisma 'p'
    # Paketler bilgisayarda zaten varsa (DevExpress ile geliştirme yapılıyorsa) yeniden indirilmez; o klasör yalnız okunur.
    $hazir = Join-Path $env:USERPROFILE '.nuget\packages'
    if (Test-Path $hazir) { $env:NUGET_FALLBACK_PACKAGES = $hazir }

    Write-Output 'ADIM:1'
    $kaynak = Join-Path $Calisma 'k'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($KaynakZip, $kaynak)

    # Kararlı .NET 10 (ya da daha yeni) SDK varsa o kullanılır; yoksa bilgisayara bir şey kurmadan geçici kopya indirilir.
    $script:dotnet = $null
    $kurulu = Get-Command dotnet.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($kurulu -and -not $env:CALBAKALIM_GECICI_SDK) {
        $uygun = & $kurulu.Source --list-sdks | Where-Object { $_ -match '^(\d+)\.\d+\.\d+ ' -and [int]$Matches[1] -ge 10 }
        if ($uygun) { $script:dotnet = $kurulu.Source }
    }
    if (-not $script:dotnet) {
        Write-Output 'ADIM:2'
        try {
            $sdk = Join-Path $Calisma 's'
            $betik = Join-Path $Calisma 'dotnet-install.ps1'
            Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile $betik -UseBasicParsing
            $imza = Get-AuthenticodeSignature $betik
            if ($imza.Status -ne 'Valid' -or $imza.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
                throw "dotnet-install.ps1 imzası doğrulanamadı ($($imza.Status))."
            }
            & $betik -Channel 10.0 -Architecture x64 -InstallDir $sdk -NoPath
            $script:dotnet = Join-Path $sdk 'dotnet.exe'
            if (-not (Test-Path $script:dotnet)) { throw '.NET SDK indirilemedi.' }
            $env:DOTNET_ROOT = $sdk
            $env:DOTNET_MULTILEVEL_LOOKUP = '0'
        }
        catch { Write-Output "HATA: $_"; $gunluk.Add([string]$_); exit 10 }
    }
    $gunluk.Add("dotnet: $script:dotnet")

    Set-Location $kaynak
    Write-Output 'ADIM:3'
    foreach ($proje in 'CalBakalim.csproj', 'Backend\KonserSetlist.Api.csproj') {
        # Yalnız nuget.org: bilgisayardaki eski ya da erişilemeyen özel paket kaynakları kurulumu bozmasın.
        Calistir @('restore', $proje, '-r', 'win-x64', '-p:SelfContained=true', '--source', $nuget)
        if ($LASTEXITCODE -ne 0) { exit 20 }
    }

    Write-Output 'ADIM:4'
    Calistir @('publish', 'CalBakalim.csproj', '--no-restore', '-p:PublishProfile=CalBakalim-zip-win-x64', "-p:Version=$Surum")
    if ($LASTEXITCODE -ne 0) {
        if (($gunluk -join "`n") -match 'DX1004') { exit 31 }
        exit 30
    }

    $cikti = Join-Path $kaynak 'publish\CalBakalim-zip'
    foreach ($gerekli in 'CalBakalim.exe', 'hostfxr.dll', 'Backend\KonserSetlist.Api.exe', 'Backend\hostfxr.dll', 'Backend\wwwroot') {
        if (-not (Test-Path (Join-Path $cikti $gerekli))) { Write-Output "HATA: '$gerekli' oluşmadı."; exit 30 }
    }
    Write-Output 'ADIM:5'
    exit 0
}
catch {
    Write-Output "HATA: $_"
    $gunluk.Add([string]$_)
    exit 30
}
finally {
    $gunluk | Set-Content (Join-Path ([IO.Path]::GetTempPath()) 'CalBakalim-kurulum.log') -Encoding utf8
}
