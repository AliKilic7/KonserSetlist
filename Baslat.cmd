@echo off
chcp 65001 >nul
setlocal
title Çal Bakalım - Başlat
cd /d "%~dp0"

rem Bilgisayarında DevExpress lisansı olanlar için: kaynak koddan derleyip uygulamayı açar.
rem DevExpress dosyaları bu depoda yoktur; NuGet'ten iner ve kişinin kendi lisansıyla derlenir.

echo.
echo  Çal Bakalım hazırlanıyor...
echo.

rem 1) .NET 10 SDK var mı?
set "SDK_VAR="
rem .NET 10 ya da daha yeni bir SDK yeterli (SDK 11, net10.0 projesini derleyebilir).
for /f "tokens=1 delims=." %%v in ('dotnet --list-sdks 2^>nul') do if %%v GEQ 10 set "SDK_VAR=1"
if not defined SDK_VAR (
    echo  [!] .NET 10 SDK bulunamadı.
    where winget >nul 2>nul
    if errorlevel 1 goto sdk_elle
    choice /c EH /m "  .NET 10 SDK winget ile kurulsun mu? (E=Evet, H=Hayır)"
    if errorlevel 2 goto sdk_elle
    winget install --id Microsoft.DotNet.SDK.10 -e --accept-package-agreements --accept-source-agreements
    if errorlevel 1 goto sdk_elle
    echo.
    echo  [i] Kurulum bitti. Bu pencereyi kapatıp Baslat.cmd'ye yeniden çift tıklayın.
    pause
    exit /b 0
)

rem 2) DevExpress lisansı var mı? (yoksa uyarır, derlemeye yine de devam eder)
set "LISANS_VAR="
if defined DevExpress_License set "LISANS_VAR=1"
if defined DevExpress_License_Path set "LISANS_VAR=1"
if exist "%APPDATA%\DevExpress\DevExpress_License.txt" set "LISANS_VAR=1"
if not defined LISANS_VAR (
    echo  [!] DevExpress lisans anahtarı bulunamadı.
    echo      DevExpress hesabınızdaki anahtarı %%APPDATA%%\DevExpress\DevExpress_License.txt dosyasına koyun:
    echo      https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key
    echo      Lisans olmadan uygulama deneme uyarısıyla açılabilir.
    echo.
)

rem 3) Derle (ilk seferde paketler indirildiği için birkaç dakika sürebilir)
echo  [1/2] Derleniyor...
dotnet build CalBakalim.csproj -c Release -v q -nologo
if errorlevel 1 (
    echo.
    echo  [X] Derleme başarısız oldu. Yukarıdaki hata mesajlarına bakın.
    echo      İnternet bağlantısını ve DevExpress lisansını kontrol edin.
    pause
    exit /b 1
)

rem 4) Aç
rem CI yalnız derlemeyi dener; pencere açmaz.
if defined CALBAKALIM_SADECE_DERLE exit /b 0
echo  [2/2] Uygulama açılıyor...
start "" "%~dp0bin\Release\net10.0-windows\CalBakalim.exe"
exit /b 0

:sdk_elle
echo.
echo  .NET 10 SDK'yı şu adresten indirip kurun, sonra Baslat.cmd'ye yeniden çift tıklayın:
echo  https://dotnet.microsoft.com/download/dotnet/10.0
start "" "https://dotnet.microsoft.com/download/dotnet/10.0"
pause
exit /b 1
