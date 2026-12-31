# Çal Bakalım

Çal Bakalım, konser seyircisinin biletini doğrulayıp repertuvardan şarkı seçtiği; sanatçının oyları izleyip konser setlistini yönettiği bir .NET masaüstü projesidir. Projede ayrıca topluluk videoları, admin inceleme ekranları ve AI destekli yardımcılar için ASP.NET Core API bulunur.

> **Dağıtım durumu:** Bu sürüm geliştirme ve sunum içindir. Oy, repertuvar ve bazı sanatçı işlemleri hâlâ masaüstü uygulamasındaki SQLite veritabanına bağlıdır. Çok bilgisayarlı canlı hizmete çıkmadan önce tüm veri işlemlerinin merkezi API'ye taşınması ve üretim altyapısının kurulması gerekir. Ayrıntılar için [canlıya geçiş notlarına](PRODUCT_REVIEW.md) ve [API belgelerine](Backend/README.md) bakın.

## Proje raporu

YMH219 Nesne Tabanlı Programlama dönem projesi raporu (kapak, plan, UML ve ER diyagramları, form ekranları, kurulum adımları, sonuç):

- [Rapor (PDF)](rapor/Cal-Bakalim-Donem-Projesi-Raporu.pdf)
- [Rapor (Word)](rapor/Cal-Bakalim-Donem-Projesi-Raporu.docx)
- [Rapor (Markdown, GitHub'da okunur)](rapor/rapor.md)

## Özellikler

- **Seyirci oylaması:** Bilet seri numarası konserle eşleştirilir; bilet başına tek oy kullanımı uygulanır. Konser limiti ve oylama saatleri hem ekranda hem iş kurallarında denetlenir.
- **Telefonla oylama (QR):** Sanatçı panelindeki **Telefonla oylama QR** düğmesi seçili konserin QR kodunu gösterir. Seyirci kodu okutup biletindeki seri numarasını telefonda girer; masaüstü oylaması aynen çalışmaya devam eder.
- **Sanatçı paneli:** Repertuvar ve konser yönetimi, oy sırasına göre setlist, eşit oy tercihi, şarkı eleme, setlist kesinleştirme ve PDF/Excel dışa aktarımı.
- **Bilet aktarımı:** Yetkili bilet sağlayıcısından alınan CSV dosyasını konserle eşleştirme, önizleme, iptal/iade listesi ve işlem geçmişi. CSV aktarımı sağlayıcıda satış veya iptal doğrulaması yapmaz.
- **Admin paneli:** Admin hesabı ve grup oluşturma, admin AI özeti, şifreli veritabanı yedeği, video moderasyonu, video şikayetleri ve grup başvurularında insan kararı.
- **Topluluk:** Üye e-posta/parola hesabı, onaylı konser video akışı, beğeni, yorum, şikayet ve grup başvurusu. Video yüklemek için bilet seri numarası gerekmez.
- **AI yardımcıları:** Setlist sahne sırası, cover ve benzer şarkı önerileri, video başlığı, konser sohbet asistanı ve videolar için yardımcı güvenlik incelemesi. AI önerileri admin veya sanatçı kararının yerini almaz.
- **AI ajanları:** Araç kullanan, çok adımlı iki Gemini ajanı vardır (`Business/Ajanlar`). *Moderasyon ajanı* (Admin → AI ve içerik incelemesi → Moderasyon ajanı) bekleyen videoları, açık şikayetleri ve sanatçı / grup başvurularını kendisi okuyup her kayıt için öncelikli bir karar önerisi hazırlar. *Setlist ajanı* (Sanatçı paneli → Setlist ajanı) konser limitini, oyları, repertuvarı ve süreyi araçlarla okuyup sahne sırasıyla bir setlist taslağı önerir; limit aşımı veya sanatçının çıkardığı şarkı gibi hataları araçtan geri alıp kendisi düzeltir. Ajanlar hiçbir kaydı değiştirmez: öneriler yalnız admin veya sanatçı onaylayınca uygulanır. Ortak döngü `YapayZekaAjani<TOneri>` soyut sınıfındadır; model `IAjanModeli` arayüzüyle soyutlanır (gerçek: `GeminiAjanModeli`, testlerde senaryolu sahte model).
- **Görünüm:** Açık tema ve antrasit yüzey/kırmızı vurgulu koyu tema; tercih yerel Windows kullanıcı profilinde saklanır.

## Teknoloji ve yapı

- .NET 10 Windows Forms ve DevExpress WinForms 25.2.3
- EF Core 10 ve SQLite
- Ayrı ASP.NET Core API projesi
- Gemini API, yalnızca API sunucusunda yapılandırılır
- Katmanlar: `UI/`, `Business/`, `DataAccess/`, `Entities/`, `Interfaces/`, `Core/`, `Backend/`

```text
WinForms UI ── Business ── DataAccess ── SQLite
      │
      └── HTTPS/localhost API ── Backend ── SQLite
                                └── Gemini (sunucu anahtarı)
```

Masaüstü uygulamasının bütün veri işlemleri henüz API yolunu kullanmadığı için bu şema karma bir geliştirme durumunu gösterir; canlı sistemde SQLite dosyasını istemcilere dağıtmayın veya ağ paylaşımına koymayın.

## Gereksinimler

- Windows ve .NET 10 Windows Desktop çalışma zamanı / Visual Studio Windows Forms workload
- DevExpress WinForms 25.2.3 paketlerine erişim sağlayan lisanslı NuGet feed
- AI kullanımı için isteğe bağlı Gemini API anahtarı
- Grup davet e-postası için isteğe bağlı TLS destekli SMTP hizmeti

DevExpress paketleri lisans koşullarına tabidir. Geliştirme veya değerlendirme lisansını ve dağıtım haklarını DevExpress hesabınızdan doğrulayın.

## Yerelde çalıştırma

Masaüstü uygulaması:

```powershell
dotnet restore CalBakalim.csproj
dotnet run --project CalBakalim.csproj
```

Uygulama veritabanını `%LOCALAPPDATA%\KonserSetlist\konser-setlist.db` altında hazırlar. İlk açılışta demo sanatçı, konser, bilet ve repertuvar verileri eklenir. Deneme biletleri ve grup giriş bilgileri uygulamanın yerel olarak ürettiği `%LOCALAPPDATA%\KonserSetlist\Biletler-ve-Sifreler.pdf` dosyasında bulunur. Demo bilet seri numaraları rastgele bir sonek taşır (ör. `GS001-K00001-7KQ4-XM2P`), grup şifreleri de ilk açılışta rastgele üretilir; kaynak kodda şifre veya sabit seri numarası yoktur. Grup ilk girişte şifresini değiştirir. PDF gizli bilgi içerir; repoya eklenmemeli, uygulama klasörüne de kopyalanmaz.

Veri klasörünü yalnız geçerli PowerShell oturumu için değiştirmek isterseniz:

```powershell
$env:KONSER_SETLIST_DATA_DIR = "$env:LOCALAPPDATA\KonserSetlist-Demo"
```

## Kolay kurulum (setup.exe)

[**CalBakalim-Kurulum.exe** dosyasını indirin](https://github.com/AliKilic7/KonserSetlist/raw/main/kurulum/CalBakalim-Kurulum.exe), çift tıklayın ve sihirbazı izleyin. Windows "Bilgisayarınız korundu" derse **Ek bilgi → Yine de çalıştır** deyin (dosya imzalı değildir).

- Windows 10/11 (64 bit), internet bağlantısı (paketler hazır değilse en az 250 MB indirilir) ve kurulum sırasında geçici olarak 5 GB boş alan gerekir. Yönetici izni gerekmez.
- Dosyada DevExpress dosyası yoktur; yalnız kaynak kod vardır. Sihirbaz DevExpress paketlerini nuget.org'dan, gerekiyorsa .NET 10 SDK'yı Microsoft'tan indirir, uygulamayı o bilgisayarda derler ve geçici dosyaları siler.
- DevExpress paketleri [DevExpress'in lisans koşullarına](https://www.devexpress.com/Support/EULAs/) tabidir. Bilgisayarda DevExpress lisans anahtarı varsa derleme onu kullanır; yoksa uygulama açılırken DevExpress deneme penceresi çıkar ve kullanım, pencerede yazan tarihle (yaklaşık bir hafta) sınırlı olur.

Dosyayı `tools/kucuk-kurulum-olustur.ps1` üretir; `kurulum/` klasöründeki kopya 1.2.8 sürümüdür. `main`'e her birleştirmede yeni sürüm GitHub Actions'ta temiz bir Windows'ta kurulup açılarak denenir ve test geçerse [Releases](https://github.com/AliKilic7/KonserSetlist/releases) sayfasına konur.

## DevExpress lisansı olanlar için tek tıkla açma

Bilgisayarında DevExpress lisansı olan biri (ör. ders hocası) depoyu indirip (**Code → Download ZIP** ya da `git clone`) klasördeki `Baslat.cmd` dosyasına çift tıklayabilir. Betik .NET 10 SDK'yı kontrol eder (yoksa winget ile kurmayı önerir), DevExpress lisans anahtarının yerini kontrol eder, uygulamayı derler ve açar. DevExpress paketleri NuGet'ten iner ve kişinin kendi lisansıyla derlenir; depo DevExpress dosyası içermez.

## Tam kurulum dosyası (DevExpress DLL'leri içinde, yalnız elden verilir)

`CalBakalim-<sürüm>-Kurulum.exe` Türkçe bir kurulum sihirbazıdır: yönetici izni istemez, uygulamayı kullanıcının kendi klasörüne (`%LOCALAPPDATA%\Programs\Cal Bakalim`) kurar, Başlat menüsüne ve isteğe bağlı olarak masaüstüne kısayol ekler, Windows "Uygulamalar" listesinden kaldırılabilir. Veriler `%LOCALAPPDATA%\KonserSetlist` içinde kalır, kaldırmada silinmez.

Üretmek için (Windows, .NET 10 SDK ve [Inno Setup 6](https://jrsoftware.org/isinfo.php) gerekir; `winget install --id JRSoftware.InnoSetup -e`):

```powershell
pwsh tools/kurulum-olustur.ps1 -Surum 1.0.0
```

Çıktı `release\CalBakalim-1.0.0-Kurulum.exe` olur. Betik önce `tools/paketle.ps1` ile uygulamayı ve yerel API'yi yayımlar, ardından `tools/kurulum/CalBakalim.iss` betiğini derler. Kurulum dosyası DevExpress DLL'lerini içerdiği için herkese açık bir yere (GitHub Releases vb.) konmaz; DevExpress deneme lisansı bu dosyaların dağıtımına izin vermez.

## Kolay kurulum (zip)

Yazılım bilmeyen kullanıcılar için: [Releases](https://github.com/AliKilic7/KonserSetlist/releases) sayfasından en yeni `CalBakalim-<sürüm>-win-x64.zip` dosyasını indirin, sağ tıklayıp **Tümünü ayıkla** deyin ve çıkan klasördeki `CalBakalim.exe` dosyasına çift tıklayın. Paket .NET çalışma zamanını içinde taşır; Windows 10/11 (64 bit) dışında hiçbir kurulum gerekmez. Zip içindeki `KURULUM-OKU.txt` ilk açılış ve deneme biletleri hakkında kısa bilgi verir.

Zip'i elle üretmek için proje kökünde:

```powershell
pwsh tools/paketle.ps1 -Surum 1.0.0 -DumanTesti
```

Çıktı `release\CalBakalim-1.0.0-win-x64.zip` olur. Betik yerel `appsettings*.json`, veritabanı, yedek ve bilet/şifre PDF'si gibi dosyaları pakete almaz; `-DumanTesti` paketli uygulamayı ve yerel API'yi geçici bir veri klasörüyle açıp dener.

**Otomatik sürüm ve paket:** [`.github/workflows/paket.yml`](.github/workflows/paket.yml) `main`'e her birleştirmede zip'i yeniden üretir ve sürümü artırır:

| Artış | Ne zaman |
| --- | --- |
| major (`2.0.0`) | PR'da `major` etiketi ya da commit'te `BREAKING CHANGE` |
| minor (`1.3.0`) | PR'da `minor` etiketi, `feat:` ile başlayan commit ya da yeni bir `UI/Frm*.cs` ekranı |
| patch (`1.2.4`) | Diğer tüm düzeltme ve küçük değişiklikler |

Actions sekmesinden "Zip paketi" iş akışı elle de çalıştırılıp artış türü seçilebilir. Paket DevExpress DLL'lerini içerdiği için yayımlama yalnız `DEVEXPRESS_LICENSE_KEY` secret'ı tanımlı ve `ZIP_YAYINLA` depo değişkeni `true` olduğunda yapılır; DevExpress deneme lisansı bu dosyaların dağıtımına izin vermez. Koşullar sağlanmadığında paket yine derlenip denenir ama yayımlanmaz.

## Windows uygulamasını paketleme ve açma

Windows dağıtım klasörünü üretmek için proje kökünde:

```powershell
dotnet publish CalBakalim.csproj -p:PublishProfile=CalBakalim-win-x64
```

`publish\CalBakalim` klasörünü bir bütün olarak saklayın ve içindeki `CalBakalim.exe` dosyasına çift tıklayın. Paket DevExpress bağımlılıklarını içerir; Windows'ta .NET 10 Desktop Runtime gerekir. Bilet ve şifre PDF'si uygulama klasörüne değil, `%LOCALAPPDATA%\KonserSetlist` içine yazılır; böylece klasör paylaşıldığında şifreler sızmaz. Gerçek veritabanı ise uyumluluk için `%LOCALAPPDATA%\KonserSetlist` içinde kalır; uygulama yeni sürüme ait desteklenen şema güncellemelerini açılışta, önceden yedek alarak uygular.

## Telefonla QR oylaması (yerel ağ)

Masaüstü uygulaması yerel API'yi her açılışta yalnız bu bilgisayara (`127.0.0.1:5147`) açar. Sanatçı panelinde **Telefonla oylama** seçildiğinde uyarı gösterilir; sanatçı onaylarsa bilgisayarın yerel ağ adresinde, yalnız o oturum için ayrı bir seyirci sunucusu (`5148` portu) açılır ve uygulama kapanınca kapanır. `KONSERSETLIST_SEYIRCI_AGI=0` bu seçeneği tamamen kapatır. Bilgisayar dışından gelen isteklere yalnız `/oy/` sayfası, `POST /api/tickets/validate` ve `POST /api/votes` açıktır; admin, sanatçı, topluluk ve video uçları yalnız bu bilgisayardan kullanılabilir. QR kodu sadece `http://<bilgisayarın-yerel-IP'si>:5148/oy/?konser=<id>` adresini taşır; bilet seri numarası veya oy yetkisi içermez. Oy kuralları (tek kullanımlık 10 dakikalık belirteç, konser limiti, oylama saatleri, bilet başına tek oy) masaüstüyle aynı iş katmanından geçer.

Sunum/demo kontrol listesi:

1. Bilgisayarı ve telefonu aynı ağa bağlayın. Okul/kampüs Wi-Fi'leri cihazların birbirini görmesini çoğu zaman engeller; en güvenlisi telefonun hotspot'unu açıp bilgisayarı ona bağlamaktır.
2. Uygulamayı açın. Sanatçı panelinde konseri seçin, **Oylama açık** işaretli olsun ve **Telefonla oylama QR**'a basın.
3. Çıkan uyarıyı okuyup **Evet** deyin (yalnız güvendiğiniz ağda). Windows Güvenlik Duvarı izin sorarsa yalnız **Özel ağlar**'a izin verin. Pencerede "Sunucu hazır" yazmalıdır. Uygulama kapanınca oy sayfası da kapanır; sonraki açılışta yeniden onay istenir.
4. Telefon kamerasıyla QR'ı okutun, bilet seri numarasını girin, şarkıları seçip oy verin. Sanatçı paneli birkaç saniye içinde yeni oyları gösterir.

Ağ çalışmazsa masaüstündeki **Biletinle oy ver** akışı aynen kullanılabilir. Telefonla oylama seçeneğini tamamen kapatmak için uygulamayı `KONSERSETLIST_SEYIRCI_AGI=0` ortam değişkeniyle başlatın. QR'da başka bir adres (ör. HTTPS'li sunucu) gösterilecekse `KONSERSETLIST_PUBLIC_VOTE_URL` ayarlanabilir.

## Web sürümü (tarayıcıdan kullanım)

Masaüstü uygulamasına ek olarak aynı API, tarayıcıda çalışan bir web sürümü de sunar. API çalışırken `http://127.0.0.1:5147/` adresini açmanız yeterli; kurulum gerekmez, telefonda da çalışır (alt menülü mobil görünüm, açık/koyu tema).

- **Konserler:** yaklaşan konserler, geri sayım rozetleri ve bilet seri numarasıyla oy verme (`/oy/` sayfası).
- **Topluluk:** onaylı konser videolarını izleme, beğenme, yorum ve bildirim; üyelik, video yükleme, AI başlık önerisi, AI asistan ve sanatçı başvurusu.
- **Sanatçı paneli:** e-postayla giriş, ilk girişte şifre değişimi, konser özetleri, canlı oy sıralaması (masaüstüyle aynı eşitlik bozma ve setlist kuralları) ve AI sahne sırası / cover önerileri.
- **Admin paneli:** özet sayıları, grup ve konser oluşturma, video onayı, kullanıcı bildirimleri, sanatçı başvuruları, kullanıcı → sanatçı ataması, admin hesapları ve AI incelemeleri.
- **Masaüstü uygulamasını indir:** web sayfasından Windows sürümünün indirme sayfasına gidilir.
- **Her cihaza uyumlu:** iPhone, Android telefon, iPad / tablet ve bilgisayarda (320 px'ten 1920 px'e, dikey ve yatay) yatay kaydırma olmadan çalışır. Telefonda alt menü, kaydırılabilir sekmeler ve kart görünümüne dönen tablolar kullanılır; çentik ve alt çubuk boşlukları korunur.
- **Tüm tarayıcılar:** Chrome / Edge / Opera (Chromium), Firefox ve Safari (WebKit) motorlarında aynı akışlar denendi; üst çubukta ve ana ekran simgesinde masaüstü uygulamasının logosu kullanılır, simgeler her sistemde aynı görünen SVG'lerdir.
- **Ana ekrana ekle:** iPhone'da Safari → Paylaş → "Ana Ekrana Ekle", Android'de Chrome → ⋮ → "Ana ekrana ekle" / "Uygulamayı yükle" ile Çal Bakalım simgesiyle tam ekran açılır (`app/manifest.webmanifest`).

Setlist kesinleştirme, PDF / Excel dışa aktarma, repertuvar düzenleme ve bilet üretimi şimdilik yalnız masaüstü uygulamasındadır. Web ve masaüstü aynı API ve veritabanını kullandığı için aynı bilgisayarda aynı verileri görür. Web sayfaları satır içi betik/stil kullanmaz ve katı CSP ile sunulur; oturum belirteçleri yalnız ilgili tarayıcı sekmesinde tutulur, bilet seri numaraları saklanmaz. Yerel ağ seyirci modunda (`KONSERSETLIST_SEYIRCI_AGI=1`) dışarıdan yalnız `/oy/` sayfası açılır; web sürümünü internete açmak için HTTPS, reverse proxy ve aşağıdaki "Güvenlik ve canlıya geçiş" adımları gerekir.

## API'yi çalıştırma

API'yi ayrı PowerShell penceresinde başlatın. Üretim parolalarını ve anahtarları komut geçmişine yazmayın; geliştirme ortamında kullanıcı/geliştirici gizli değişkenleri kullanın.

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:KONSERSETLIST_ADMIN_EMAIL = "admin@example.test"
$env:KONSERSETLIST_ADMIN_PASSWORD = "yerel-gelistirme-icin-uzun-bir-parola"
$env:KONSERSETLIST_DATA_DIRECTORY = "$env:LOCALAPPDATA\KonserSetlist"
dotnet run --project Backend/KonserSetlist.Api.csproj --urls http://127.0.0.1:5147
```

Masaüstü API adresi varsayılan olarak localhost'tur. Uzak sunucu adreslerinde istemci HTTPS'yi zorunlu tutar:

```powershell
$env:KONSERSETLIST_API_BASE_URL = "https://api.ornekalanadi.com/"
```

### Sunucu ortam değişkenleri

| Değişken | Kullanım |
|---|---|
| `KONSERSETLIST_ADMIN_EMAIL` | İlk admin hesabı |
| `KONSERSETLIST_ADMIN_PASSWORD` | İlk admin parolası; üretimde en az 16 karakter |
| `KONSERSETLIST_DATA_DIRECTORY` | API SQLite ve yedek dizini |
| `KONSERSETLIST_VIDEO_DIRECTORY` | Video dosyaları için özel depolama dizini |
| `KONSERSETLIST_TRUSTED_PROXIES` | Forwarded IP başlıklarına güvenilecek proxy IP'leri |
| `GEMINI_API_KEY` | Gemini anahtarı; sadece API sunucusunda |
| `GEMINI_MODEL` | İsteğe bağlı model adı |
| `KONSERSETLIST_SMTP_HOST` / `KONSERSETLIST_SMTP_PORT` | SMTP sunucusu ve portu; varsayılan port 587 |
| `KONSERSETLIST_SMTP_FROM` | Gönderen e-posta adresi |
| `KONSERSETLIST_SMTP_USER` / `KONSERSETLIST_SMTP_PASSWORD` | SMTP kimlik bilgileri; yalnız sunucu ortamında |

SMTP yapılandırılırsa adminin oluşturduğu gruba ilk giriş daveti gönderilir. E-posta gönderimi ayarlı değilse veya başarısız olursa geçici parola yalnızca oturum açmış admin yanıtında bir kez gösterilir; ilk girişte değiştirilmesi zorunludur. Hiçbir gerçek anahtar/parolayı `appsettings.json`, kaynak kod veya GitHub'a eklemeyin. Değişken adlarının örneği [appsettings.example.json](appsettings.example.json) dosyasındadır.

## Veritabanı ve yedekler

Masaüstü uygulaması açılışta desteklenen şema güncellemelerini yapar ve değişiklik öncesi otomatik, şifreli yedek alır. Admin panelinden taşınabilir AES-GCM şifreli yedek dışa aktarılabilir; kurtarma parolası yedek dosyasından ayrı saklanmalıdır. Yerel otomatik yedek anahtarı Windows DPAPI ile kullanıcı profiline bağlıdır. Veritabanını veya yedek anahtarını silmek, taşımak ya da değiştirmek gerçek veriyi erişilemez kılabilir.

Şema güncellemeleri mevcut veriyi korumayı hedefler. Bilinmeyen daha yeni şema sürümünde uygulama açılışı durdurur. Gerçek veritabanını taşımadan/yükseltmeden önce doğrulanmış yedek alın.

## Kontroller

```powershell
dotnet build CalBakalim.csproj --no-restore
dotnet build Backend/KonserSetlist.Api.csproj --no-restore
dotnet run --project tests/KonserSetlist.RegressionChecks.csproj
```

Kontroller oy tekilliği, bilet ve konser uygunluğu, setlist sınırları ve eşitlik sırası, şema yükseltmeleri, CSV aktarımı, yedekleme, UI kuralları ve API güvenlik sınırlarının bir bölümünü kapsar.

### Sürekli entegrasyon (GitHub Actions)

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) her `main` gönderiminde ve her pull request'te `windows-latest` üzerinde masaüstü uygulamasını ve API'yi derler, ardından regresyon kontrollerini çalıştırır. Kontrollerden biri başarısız olursa iş kırmızıya döner.

DevExpress 25.x paketleri nuget.org'dan indirildiği için özel NuGet feed anahtarı gerekmez. Derleme yalnızca DevExpress lisans anahtarını ister:

1. DevExpress hesabınızdaki **.NET License Key** değerini kopyalayın (NuGet feed URL'si değil).
2. GitHub'da **Settings → Secrets and variables → Actions → New repository secret** ile `DEVEXPRESS_LICENSE_KEY` adlı bir secret ekleyin ve anahtarı değer olarak yapıştırın.

İş akışı bu secret'ı `DevExpress_License` ortam değişkenine aktarır. Secret eklenmezse derleme DevExpress lisans uyarılarıyla yine çalışır ancak lisanssız (deneme) çıktısı üretir. Anahtarı depoya, iş akışı dosyasına veya loglara yazmayın.

## Güvenlik ve canlıya geçiş

- API giriş ve uç nokta bazlı hız sınırlaması, istek boyutu sınırları ve kısa ömürlü bearer oturumları uygular. Bilet doğrulaması oy için tek kullanımlık, kısa süreli belirteç üretir.
- Video ve grup başvurularında AI değerlendirmesi yardımcı sinyaldir; insan admin kararı gerekir.
- Uygulama katmanı hız sınırı, büyük ölçekli DDoS trafiğini sunucuya ulaşmadan durdurmaz. İnternete açarken TLS, doğru trusted proxy ayarı ve sağlayıcı seviyesinde WAF/DDoS koruması gerekir.
- Admin/artist/member oturumları ve oy doğrulama belirteçleri şu an süreç belleğindedir. Çoklu sunucu dağıtımından önce paylaşımlı oturum deposu gerekir.
- WinForms oy, repertuvar ve bazı sanatçı yönetim işlemleri yerel SQLite'ı kullanmaya devam ediyor. Çok kullanıcılı ürün öncesinde veri sahipliğini API'ye taşıyın; ticket provider doğrulaması, yedekleme/geri yükleme, loglama, retention ve gizlilik politikalarını ayrıca doğrulayın.
- CSV, organizatörün sağlayıcıdan aldığı veriyi içe aktarır; sağlayıcıda gerçek satış, kimlik veya iptal durumunu doğrulamaz.

## Lisans ve içerik

Demo katalog ses kayıtlarını, albüm kapaklarını veya ticari kullanım hakkını içermez. Ticari dağıtımdan önce katalog kaynaklarının lisanslarını ve DevExpress dağıtım lisansını doğrulayın. Görsel lisans bilgisi ve kaynak için [konser arka planı notlarına](PRODUCT_REVIEW.md) bakın.

## GitHub

Depo: [AliKilic7/KonserSetlist](https://github.com/AliKilic7/KonserSetlist). `.gitignore`; SQLite verilerini, gerçek `appsettings.json` dosyalarını, derleme çıktısını, yerel gizli ayarları ve bilet/şifre PDF'sini depodan çıkarır.
