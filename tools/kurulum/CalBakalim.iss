; Çal Bakalım - Windows kurulum sihirbazı (Inno Setup 6)
;
; Doğrudan derlemeyin; tools\kurulum-olustur.ps1 önce uygulamayı ve yerel API'yi
; publish\CalBakalim-zip klasörüne yayımlar, sonra bu betiği sürüm numarasıyla derler:
;   ISCC.exe /DSurum=1.0.0 /DKaynak=<publish klasörü> /DCikti=<release klasörü> CalBakalim.iss
;
; Kurulum yönetici izni istemez: uygulama kullanıcının kendi klasörüne
; (%LOCALAPPDATA%\Programs\Cal Bakalim) kurulur. Veriler (veritabanı, yedekler,
; bilet PDF'i) %LOCALAPPDATA%\KonserSetlist içinde kalır ve kaldırmada silinmez.
;
; DİKKAT: Kurulum dosyası DevExpress DLL'lerini içerir. DevExpress deneme (trial)
; lisansı bu dosyaların dağıtılmasına izin vermez; setup'ı herkese açık bir yere koymayın.

#ifndef Surum
  #define Surum "0.0.0"
#endif
#ifndef Kaynak
  #define Kaynak "..\..\publish\CalBakalim-zip"
#endif
#ifndef Cikti
  #define Cikti "..\..\release"
#endif

[Setup]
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
OutputDir={#Cikti}
OutputBaseFilename=CalBakalim-{#Surum}-Kurulum
SetupIconFile=..\..\Assets\brand-emblem.ico
UninstallDisplayIcon={app}\CalBakalim.exe
UninstallDisplayName=Çal Bakalım
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol oluştur"; GroupDescription: "Kısayollar:"

[Files]
Source: "{#Kaynak}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Çal Bakalım"; Filename: "{app}\CalBakalim.exe"; WorkingDir: "{app}"
Name: "{group}\Kurulum notu"; Filename: "{app}\KURULUM-OKU.txt"
Name: "{group}\Çal Bakalım'ı kaldır"; Filename: "{uninstallexe}"
Name: "{userdesktop}\Çal Bakalım"; Filename: "{app}\CalBakalim.exe"; WorkingDir: "{app}"; Tasks: masaustu

[Run]
Filename: "{app}\CalBakalim.exe"; Description: "Çal Bakalım'ı şimdi başlat"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM KonserSetlist.Api.exe /F"; Flags: runhidden; RunOnceId: "ApiyiDurdur"
