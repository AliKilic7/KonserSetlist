; Çal Bakalım - herkese açık yerde paylaşılabilen küçük kurulum sihirbazı (Inno Setup 6.4+)
;
; İçinde yalnız projenin kaynak kodu vardır; DevExpress DLL'i ya da lisans anahtarı yoktur.
; Uygulama kurulum sırasında kullanıcının bilgisayarında derlenir (kaynaktan-derle.ps1).
; Doğrudan derlemeyin; tools\kucuk-kurulum-olustur.ps1 kaynak zip'ini hazırlayıp bu betiği derler.
; DevExpress DLL'lerini içeren tam kurulum için: CalBakalim.iss (herkese açık yere konmaz).

#ifndef Surum
  #error Surum verilmedi; tools\kucuk-kurulum-olustur.ps1 kullanın.
#endif
#ifndef KaynakZip
  #error KaynakZip verilmedi; tools\kucuk-kurulum-olustur.ps1 kullanın.
#endif
#ifndef Cikti
  #define Cikti "..\..\..\release"
#endif

[Setup]
; Tam kurulumla aynı AppId: biri diğerinin üzerine güncelleme olarak kurulur.
AppId={{6F0B8C52-6A0E-4C5B-9C61-3E7C2B1D4A90}
AppName=Çal Bakalım
AppVersion={#Surum}
AppVerName=Çal Bakalım {#Surum}
AppPublisher=Çal Bakalım
AppPublisherURL=https://github.com/AliKilic7/KonserSetlist
AppSupportURL=https://github.com/AliKilic7/KonserSetlist
VersionInfoVersion={#Surum}
VersionInfoProductName=Çal Bakalım
VersionInfoDescription=Çal Bakalım kurulum sihirbazı
DefaultDirName={localappdata}\Programs\Cal Bakalim
DefaultGroupName=Çal Bakalım
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
LicenseFile=BILGI.txt
OutputDir={#Cikti}
OutputBaseFilename=CalBakalim-Kurulum
SetupIconFile=..\..\..\Assets\brand-emblem.ico
UninstallDisplayIcon={app}\CalBakalim.exe
UninstallDisplayName=Çal Bakalım
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
SetupLogging=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol oluştur"; GroupDescription: "Kısayollar:"

[Files]
Source: "{#KaynakZip}"; DestName: "kaynak.zip"; Flags: dontcopy
Source: "kaynaktan-derle.ps1"; Flags: dontcopy
; PrepareToInstall'da bu bilgisayarda derlenen çıktı.
Source: "{code:DerlemeCiktisi}\*"; DestDir: "{app}"; Flags: external ignoreversion recursesubdirs createallsubdirs
Source: "KURULUM-OKU.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Çal Bakalım"; Filename: "{app}\CalBakalim.exe"; WorkingDir: "{app}"
Name: "{group}\Kurulum notu"; Filename: "{app}\KURULUM-OKU.txt"
Name: "{group}\Çal Bakalım'ı kaldır"; Filename: "{uninstallexe}"
Name: "{userdesktop}\Çal Bakalım"; Filename: "{app}\CalBakalim.exe"; WorkingDir: "{app}"; Tasks: masaustu

[Run]
Filename: "{app}\CalBakalim.exe"; Description: "Çal Bakalım'ı şimdi başlat"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM KonserSetlist.Api.exe /F"; Flags: runhidden; RunOnceId: "ApiyiDurdur"

[Code]
const
  GerekenBayt = 5368709120; { 5 GB: SDK, paketler ve derleme çıktısı }

var
  Ilerleme: TOutputProgressWizardPage;

{ Kısa yol: DevExpress paketlerindeki uzun dosya adları 260 karakter sınırına takılmasın. }
function Calisma: String;
begin
  Result := ExpandConstant('{localappdata}\CBKurulum');
end;

function DerlemeCiktisi(Param: String): String;
begin
  Result := Calisma + '\k\publish\CalBakalim-zip';
end;

procedure InitializeWizard;
begin
  Ilerleme := CreateOutputProgressPage('Uygulama hazırlanıyor',
    'Çal Bakalım bu bilgisayarda derleniyor. Bu işlem birkaç dakika sürebilir.');
end;

procedure CiktiSatiri(const S: String; const Error, FirstLine: Boolean);
begin
  Log(S);
  if S = 'ADIM:1' then begin
    Ilerleme.SetText('Kaynak kod açılıyor...', '');
    Ilerleme.SetProgress(5, 100);
  end else if S = 'ADIM:2' then begin
    Ilerleme.SetText('.NET 10 SDK indiriliyor (Microsoft)...', 'Yalnız kurulum için geçici olarak indirilir.');
    Ilerleme.SetProgress(10, 100);
  end else if S = 'ADIM:3' then begin
    Ilerleme.SetText('DevExpress ve diğer paketler indiriliyor (nuget.org)...', 'En uzun adım budur; internet hızına bağlıdır.');
    Ilerleme.SetProgress(35, 100);
  end else if S = 'ADIM:4' then begin
    Ilerleme.SetText('Uygulama derleniyor...', '');
    Ilerleme.SetProgress(75, 100);
  end else if S = 'ADIM:5' then begin
    Ilerleme.SetText('Dosyalar kopyalanıyor...', '');
    Ilerleme.SetProgress(100, 100);
  end;
end;

function HataMetni(Kod: Integer): String;
begin
  case Kod of
    10: Result := '.NET 10 SDK indirilemedi. İnternet bağlantısını kontrol edip kurulumu yeniden çalıştırın.';
    20: Result := 'DevExpress ya da .NET paketleri nuget.org adresinden indirilemedi. İnternet bağlantısını kontrol edip kurulumu yeniden çalıştırın.';
    31: Result := 'Bu bilgisayardaki DevExpress deneme süresi dolmuş. Uygulamayı derlemek için geçerli bir DevExpress lisans anahtarı gerekiyor.';
  else
    Result := 'Uygulama bu bilgisayarda derlenemedi.';
  end;
  Result := Result + #13#10#13#10 + 'Ayrıntılar: %TEMP%\CalBakalim-kurulum.log';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Bos, Toplam: Int64;
  Kod: Integer;
  Calisti: Boolean;
begin
  Result := '';
  if GetSpaceOnDisk64(ExpandConstant('{localappdata}'), Bos, Toplam) and (Bos < GerekenBayt) then begin
    Result := 'Kurulum sırasında geçici olarak yaklaşık 5 GB boş alan gerekiyor. Yer açıp yeniden deneyin.';
    Exit;
  end;
  DelTree(Calisma, True, True, True);
  if not ForceDirectories(Calisma) then begin
    Result := 'Geçici klasör oluşturulamadı: ' + Calisma;
    Exit;
  end;
  ExtractTemporaryFile('kaynak.zip');
  ExtractTemporaryFile('kaynaktan-derle.ps1');

  Kod := 30;
  Ilerleme.Show;
  try
    try
      Calisti := ExecAndLogOutput(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
        '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\kaynaktan-derle.ps1') +
        '" -KaynakZip "' + ExpandConstant('{tmp}\kaynak.zip') + '" -Calisma "' + Calisma + '" -Surum {#Surum}',
        Calisma, SW_SHOWNORMAL, ewWaitUntilTerminated, Kod, @CiktiSatiri);
    except
      Log(GetExceptionMessage);
      Calisti := False;
    end;
  finally
    Ilerleme.Hide;
  end;
  if not Calisti then
    Result := HataMetni(30)
  else if Kod <> 0 then
    Result := HataMetni(Kod);
end;

procedure DeinitializeSetup;
begin
  if DirExists(Calisma) then
    DelTree(Calisma, True, True, True);
end;
