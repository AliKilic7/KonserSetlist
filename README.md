# Konser Setlist Yönetim Sistemi

DevExpress WinForms, EF Core ve SQLite ile hazırlanmış katmanlı OOP dönem projesi. Seyirci bilet seri numarasıyla doğrulanır, repertuvardaki şarkılara tek sefer oy verir. Sanatçı konser limitini yönetir, oy sıralamasını canlı yeniler ve setlist'i PDF/Excel olarak dışa aktarır. Gemini API ile sahne sıralaması ve cover önerileri alınabilir.

## Mimari

```text
UI (DevExpress XtraForm, GridControl)
        ↓
Business (SetlistYoneticisi, GeminiAiServisi)
        ↓
DataAccess (GenericRepository, EF Core DbContext)
        ↓
SQLite
Interfaces ← Entities (OOP, TPH şarkı kalıtımı)
```

Benzer ürünlerden öğrenilen fırsatlar ve canlıya geçişte gereken mimari adımlar için [`PRODUCT_REVIEW.md`](PRODUCT_REVIEW.md) dosyasına bakın.

### Proje klasörleri

- `Interfaces/`: Entity, setlist ve AI servis sözleşmeleri
- `Entities/`: Sanatçı, konser, bilet, oy ve polimorfik şarkılar
- `DataAccess/`: SQLite DbContext, seed data ve generic repository
- `Business/`: Oy sayımına göre dinamik setlist ve Gemini servisi
- `UI/`: DevExpress giriş türü seçimi, ayrı seyirci/sanatçı giriş sayfaları, oylama ve sanatçı paneli

## Hazır sanatçı repertuvarı

Demo kataloğunda Çilekeş, Yüksek Sadakat, maNga, Cin Seddi, Mor ve Ötesi, Model, Son Dört, Pilli Bebek, Cem Köksal ve Sakin için **438 tekrarsız albüm/single şarkısı** bulunur. Albüm ve single sürümlerinde aynı adla geçen parçalar bir kez saklanır. Parça süreleri artık ortak 3:30 demo değeri değildir: süreler kaynağa giden bağlantılarıyla [`DataAccess/SarkiSureleri.json`](DataAccess/SarkiSureleri.json) içinde saklanır. Uygulama açıldığında yeni şarkılara bu süreleri atar ve mevcut katalog şarkılarını da günceller. Farklı kayıt/versiyonların süreleri birkaç saniye değişebilir.

## Setlist sıralama ve sanatçı seçimi

Canlı setlist, seçili konserin oy sayılarına göre sıralanır ve sanatçının belirlediği şarkı limiti uygulanır. Güncel oylar eşitse, aynı sanatçının önceki konserlerinde alınan oylar sıralama için kullanılır. Sanatçı isterse “Sınırdaki eşit oyları dahil et” seçeneğiyle limitteki eşit oylu şarkıların tümünü ekleyebilir; düşük oy almış sonraki şarkılar eklenmez. Aday listesindeki “Adaylara dahil” işareti kaldırılarak şarkılar indirme öncesinde o konserin setlistinden kalıcı olarak elenebilir. PDF ve Excel dışa aktarımları yalnızca limit ve tercihler uygulandıktan sonraki setlisti içerir.

Setlist kesinleştirildikten sonra sanatçı canlı panelde seçili parçayı **Şarkı çalındı** olarak işaretleyebilir veya yanlış işareti geri alabilir. Ekran çalınan parça sayısını ve sıradaki işaretlenmemiş parçayı gösterir. Bu sahne durumu setlist sırasından ve oy kayıtlarından ayrı saklanır; mevcut oy geçmişi değişmez.

## Sanatçı paneli giriş şifreleri

Sanatçı/grup seçip başlangıç şifresini girin. Güvenlik için ilk başarılı girişte yönetim paneli açılmadan önce en az 8 karakterlik kişisel şifre belirlenir; sonrasında panelin üstündeki **Şifremi değiştir** düğmesi kullanılabilir. Şifreler veritabanında PBKDF2 ile tuzlanmış özet olarak tutulur. Art arda beş yanlış giriş hesabı 15 dakika kilitler; kilit sayacı SQLite'ta saklandığından uygulamayı kapatıp açmak kilidi kaldırmaz.

| Sanatçı / grup | Başlangıç şifresi |
|---|---|
| Çilekeş | `Cilekes123` |
| Yüksek Sadakat | `Yuksek123` |
| maNga | `Manga123` |
| Cin Seddi | `CinSeddi123` |
| Mor ve Ötesi | `Mor123` |
| Model | `Model123` |
| Son Dört | `SonDort123` |
| Pilli Bebek | `Pilli123` |
| Cem Köksal | `Cem123` |
| Sakin | `Sakin123` |
Uygulama içinden sonradan oluşturulan yeni grupların başlangıç şifresi `Grup123` olur. Bunlar sunum için belirlenmiş ortak demo şifreleridir; gerçek hesaplarda kullanılmamalıdır.

## Demo konser planı ve biletler

Her sanatçı/grup için yaklaşık bir, üç ve altı ay sonrasındaki Cumartesi günlerine üç demo konseri planlanır; mekanlar İstanbul, Ankara ve İzmir demo etkinlikleri olarak gösterilir. Her demo konserinde 100 aktif deneme bileti bulunur. Seri numaraları `GS<sanatçı>-K<konser>-B<numara>` biçimindedir (ör. `GS001-K00004-B001`). Bu konser kayıtları ve mekanlar uygulama sunumu için hazırlanmış kurgu demo verileridir; gerçek etkinlik duyurusu değildir. Oylanmamış demo konserin tarihi geçerse eski bilet seri numaraları arşivlenir, konser ileri tarihe taşınır ve yeni 100 seri oluşturulur. Oy geçmişi olan konser otomatik yenilenmez; gerçek konser kayıtları seed tarafından değiştirilmez.

Uygulama her açılışta tüm bilet seri numaralarını ve mevcut grup şifrelerini `%LOCALAPPDATA%\KonserSetlist\Biletler-ve-Sifreler.pdf` konumunda üretir; ayrıca etkin çalıştırma klasörüne (ör. `bin/Debug/net10.0-windows` veya `bin/Release/net10.0-windows/publish`) kopyalar. Yeni grup oluşturma, şifre değiştirme ve seyirci oyu kaydında da PDF yenilenir. PDF şifreleri okunabilir biçimde içerdiği için yalnızca demo kullanımına uygundur; gerçek hesaplarla dağıtımda parola içeren PDF özelliği kapatılmalıdır. Tarihi geçen biletler silinmez: seri numarası `ARSIV-...` olarak değiştirilir, önceki numarası geçmiş kaydı olarak saklanır, PDF'de süresi doldu şeklinde gösterilir ve oy vermede kabul edilmez. Şifre doğrulaması hash ile yapılır; PDF için gereken şifre kopyası Windows kullanıcı hesabına bağlı DPAPI ile korunur. Önceki sürümün bilgisayar kapsamındaki kopyaları açılabiliyorsa ilk açılışta kullanıcı hesabı kapsamına taşınır. Veritabanı farklı bir Windows hesabına veya bilgisayara taşınırsa eski DPAPI kopyası açılamayabilir; bu durumda giriş özeti çalışmayı sürdürür, PDF şifresi için sanatçı panelinden şifre değiştirilmelidir.

## Gerçek etkinlikte bilet aktarımı

Sanatçı yönetim panelindeki **Konser planla** sekmesinden yeni etkinlik adı, mekan, tarih ve setlist limitini kaydedebilirsiniz. Yeni konser etkin ve oturum açmış sanatçıya bağlanır; tarih, zorunlu alanlar ve 1–50 şarkı limiti doğrulanır. Oylamaya isteğe bağlı başlangıç ve bitiş zamanı eklenebilir; saatler bilgisayarın yerel saatine göre girilir. İki saat de girilmelidir ve bitiş başlangıçtan sonra olmalıdır. Konser oluşturulduktan sonra **Bilet aktarım kapısı** sekmesinden yetkili sağlayıcı CSV'sini yükleyin. Konser kaydı tek başına bilet üretmez.

Seçili konserin oylama zamanları **Canlı setlist** sekmesinden sonradan da düzenlenebilir veya iki alanı boşaltıp **Saatleri kaydet** ile plan kaldırılabilir. Kaydetmeden önce **Vazgeç** ile mevcut saatlere dönülebilir. Başlangıç anı oy vermeye dahildir; bitiş anında oylama kapanır. Sanatçının **Oylama açık** anahtarı da açık olmalıdır. Eski konserlerde zaman alanları boş olduğundan önceki elle aç/kapat davranışı aynen sürer. Setlist kesinleştirildiğinde oylama ve zaman planı değiştirilemez. Canlı setlist satırında sanatçı oylamanın başlamadığını, açık olduğunu veya sona erdiğini görür.

`GS...` biçimindeki seri numaraları yalnızca demo seed verisidir; gerçek konser bileti değildir. Gerçek etkinlikte uygulama kendi kodunu üretmek yerine bileti yetkili bilet sağlayıcısında doğrulamalıdır.

Önerilen akış:

1. Organizatör, bilet sağlayıcısının etkinlik seri numaralarını yetkili CSV dışa aktarımıyla alır.
2. Sanatçı panelindeki **Bilet aktarım kapısı** sekmesinde doğru konseri seçip **CSV şablonu indir** ile `SeriNo` başlıklı tek sütunlu dosyayı hazırlar. Sağlayıcı dosyasındaki doğrulanmış seri numaralarını bu sütuna ekler.
3. **Bilet CSV dosyası yükle** ile dosyayı seçer. Uygulama en fazla 2 MB ve 10.000 seri numarasına izin verir; aktarılacak toplam sayıyı ve ilk birkaç seri numarasını önizletir, bu aşamada veritabanına yazmaz. Onaydan sonra seri numaraları yeniden doğrulanır. Kısa, tekrarlı, başka konsere kayıtlı, daha önce arşivlenmiş veya dosyada birden çok sütunlu kayıt varsa dosyanın tamamı reddedilir. Başarılı aktarım ve işlem özeti aynı SQLite transaction içinde kaydedilir; bilet PDF'si yenileme başarısı ayrıca bildirilir.
4. Bu içe aktarma, seri numarasının sağlayıcıda gerçekten satılmış/aktif olduğunu doğrulamaz; yalnızca organizatörün sağlayıcıdan aldığı yetkili listeyi yerel konsere bağlar. İptal ve iadeler için sağlayıcı API/webhook erişimi olduğunda canlı senkronizasyon eklenmelidir.
5. Gerçek, çok cihazlı hizmet için yerel SQLite yerine merkezi HTTPS API ve sunucu veritabanı gerekir. Sunucu sağlayıcıyla bileti ve iptal/iade durumunu doğrulamalı; oy kullanımını da atomik biçimde tekilleştirmelidir.

Sağlayıcıdan iptal/iade listesi alındığında sanatçı panelindeki **İptal/iade listesi** düğmesi kullanılabilir. Dosya aynı tek sütunlu `SeriNo` biçimindedir. Önizleme eşleşen, yeni iptal edilecek ve zaten iptal edilmiş biletleri sayar. Onaydan sonra yalnızca seçili konsere ait tüm seri numaraları doğrulanır; dosyada tek bir bilinmeyen veya başka konsere ait seri varsa işlem bütünüyle reddedilir. İptal edilen bilet silinmez, geçersiz işaretlenir ve mevcut oy geçmişi korunur; seri numarası yeniden kullanılamaz. Aynı iptal dosyasını yeniden uygulamak güvenlidir. Bu da sağlayıcıdan gelen imzalı/izinli veri olduğu anlamına gelmez; dosyanın doğruluğu organizatör tarafından teyit edilmelidir.

**Bilet işlem geçmişi** sekmesi seçili konserin son 100 aktarım ve iptal/iade işlemini, yerel tarih/saat ile eşleşen ve yeni işlem gören bilet sayılarıyla gösterir. Her başarılı işlem özeti bilet değişikliğiyle aynı transaction içinde saklanır; yüklenen dosyanın seri numaraları geçmiş tablosuna kopyalanmaz. Bu kayıt yerel uygulama denetim izi sağlar, imzalı sağlayıcı makbuzu veya merkezi sunucu günlüğünün yerini tutmaz.

Projedeki CSV aktarımı sağlayıcı API entegrasyonu değildir. Canlı doğrulama ve iptal/iade takibi için seçilecek sağlayıcının organizatör yetkisi ile API/webhook dokümanları ve kimlik bilgileri gerekir. İçe aktarma, tek dosyada en fazla 10.000 seri numarası işler.

## Regresyon kontrolleri

SQLite üzerinde otomatik kontrolleri çalıştırmak için:

```powershell
dotnet run --project tests/KonserSetlist.RegressionChecks.csproj
```

Kontroller ayrıca UI'nin standart WinForms görsel kontrollerine dönmediğini ve uygulamanın DirectX + WXI temasını başlangıçta etkinleştirdiğini doğrular. Diğer kontroller seed'in 10 grup için konser başına 100 bileti ve tam 438 şarkıyı çoğaltmadan oluşturmasını, sanatçının yalnızca kendi hesabına gelecek tarihli konser planlamasını ve geçersiz konser bilgilerinin reddedilmesini, planlı oylamanın başlangıç dahil/bitiş hariç sınırlarını, pencere dışında biletin tüketilmemesini, sanatçının mevcut konserin saatlerini düzenleyip kaldırmasını ve setlist kesinleşince değişiklik yapamamasını, şema yükseltmesinde mevcut verinin korunmasını, cover sınıflandırmasını, yetkili CSV seri numaralarının seçili konsere aktarılmasını, tekrarlı/hatalı/geçmiş/başka gruba ait bilet aktarımının reddedilmesini ve geniş listelerin güvenli parçalarla işlenmesini, parola hash'ini ve DPAPI kullanıcı kapsamını, tek seferlik oy kullanımını, geçersiz/geçmiş biletleri, boş veya limit üstü seçimleri, setlist oy sıralamasını ve 1–50 limit sınırlarını, başka sanatçı şarkısını, eşzamanlı oy isteklerini ve SQLite kilidinde yeniden deneme mesajını, yinelenen ve sahipsiz oy kısıtlarını, eski veritabanı yükseltmelerini ve sorunlu eski oy satırlarını silmeden durdurmayı, arşivlemede oy geçmişinin korunmasını, oylanmış şarkıların kilitlenmesini, şarkı süresi düzenlemesini, setlist toplam süresinin biçimlendirilmesini, Gemini anahtarının URL dışında kalmasını ve HTTP hata mesajlarını, tüm 438 süre kaydının kaynak bağlantısını denetler.

## Gereksinimler

- Visual Studio 2026 ve .NET 10 Windows Desktop workload (proje .NET 10 hedefler; EF paketleri 10.x)
- DevExpress WinForms 25.2.3 lisansı ve NuGet feed erişimi. DevExpress paketleri için kullanıcıya özel feed kaynağını Visual Studio NuGet ayarlarında tanımlayın.
- Gemini API anahtarı AI özelliklerini kullanmak için isteğe bağlıdır.

## Yerel veritabanı yedeği

Uygulama, mevcut SQLite veritabanını açıp şema güncellemesi veya seed işlemi yapmadan önce tutarlı bir yedek alır. Yedekler `%LOCALAPPDATA%\KonserSetlist` altında `konser-setlist-<tarih>-<benzersiz-kimlik>.db` adıyla saklanır ve son 7 dosyadan eskileri otomatik temizlenir. İlk açılışta veritabanı henüz yoksa yedek alınmaz. SQLite `user_version` alanı şema sürümünü izler; bu sürüm uygulamanın desteklediği değerden ilerideyse dosyanın geri sürüm tarafından değiştirilmemesi için açılış durur. Yedek oluşturma veya bütünlük kontrolü başarısız olursa uygulama veritabanını değiştirmeden açılışı durdurur. Yedekler aynı Windows kullanıcı profilindeki yerel dosyalardır; bilgisayar arızasına karşı ayrıca şifreli, erişimi kısıtlı harici yedekleme yapılmalıdır.

Ana ekranın sağ üstündeki **Veritabanı yedeği** düğmesi, SQLite'ın tutarlı anlık kopyasını seçtiğiniz konuma `.db` dosyası olarak aktarır ve dosyayı `integrity_check` ile doğrular. Aynı ada kaydetmeyi seçerseniz yeni doğrulanmış kopya eski yedeğin yerini alır; uygulamanın açık veritabanı hedef olarak seçilse bile üzerine yazılması reddedilir. Dışa aktarılan dosya bilet seri numaralarını ve sanatçı hesap bilgilerini içerir; yalnızca güvenli konumlarda saklayıp paylaşmayın. DPAPI ile korunan parola kopyaları ilgili Windows hesabına bağlı olduğundan yedeği başka hesaba taşımak aynı parolaların PDF'sini üretmeyebilir.

Test veya taşınabilir kullanım için veri klasörünü `KONSER_SETLIST_DATA_DIR` ortam değişkeniyle değiştirebilirsiniz. Örneğin PowerShell'de yalnız geçerli oturum için: `$env:KONSER_SETLIST_DATA_DIR = "D:\KonserSetlist-Verisi"`. Değişken tanımlı değilse uygulama `%LOCALAPPDATA%\KonserSetlist` konumunu kullanır.

## Çalıştırma

1. `KonserSetlist.csproj` dosyasını Visual Studio ile açın ve NuGet paketlerini geri yükleyin.
2. `appsettings.example.json` dosyasını `appsettings.json` olarak kopyalayın. Anahtar dosyaya konmaz; ortam değişkeni olarak `GEMINI_API_KEY` tanımlayın.
3. Projeyi başlatın. Uygulama `EnsureCreated()` ile `%LOCALAPPDATA%\KonserSetlist\konser-setlist.db` dosyasını oluşturur ve ilk açılışta örnek verileri ekler. Güncel sürümler farklı derleme klasörlerinden açılsa da aynı kullanıcı veritabanını kullanır. Uygulama aynı Windows oturumunda zaten açıksa ikinci açılış mevcut pencereyi öne getirir.

## GitHub deposu

Proje deposu [AliKilic7/KonserSetlist](https://github.com/AliKilic7/KonserSetlist) olarak ayarlanmıştır. `.gitignore`, API ayar dosyasını, SQLite verilerini, derleme/test çıktısını ve şifre/bilet PDF'sini depo dışında tutar. Yükleme öncesi GitHub CLI ile hesabınızda oturum açın; sonra proje klasöründe:

```powershell
git push -u origin main
```

`origin` bağlantısı eksikse bir kez ekleyin:

```powershell
git remote add origin https://github.com/AliKilic7/KonserSetlist.git
```

GitHub deposunu oluştururken README veya `.gitignore` ekletmeyin; bu dosyalar projede zaten bulunuyor.

Windows PowerShell'de anahtarı geçici tanımlama:

```powershell
$env:GEMINI_API_KEY = "anahtarınız"
$env:GEMINI_MODEL = "gemini-3.8-flash" # isteğe bağlı; varsayılan model
dotnet run
```

API anahtarı tanımlı değilse AI düğmeleri kullanıcıya açıklayıcı bilgi döndürür. Gemini anahtarı istek URL'sinde değil `x-goog-api-key` başlığında taşınır. İsteklerde ortak `HttpClient`, 45 saniyelik zaman aşımı ve ayarlanabilir `GEMINI_MODEL` kullanılır (varsayılan `gemini-3.8-flash`). Oy kaydı SQLite transaction içinde yapılır ve bilet aynı transaction'da kullanılmış olarak işaretlenir.

## Şarkı verisi ve ürünleştirme

Süre JSON'undaki her kayıtta katalog kaynağı bağlantısı bulunur. Bu ödev/demo verisi ses kayıtlarını veya sanatçı kullanım haklarını kapsamaz. Ticari yayından önce katalog verisini saklama ve dağıtma koşullarını doğrulayın. MusicBrainz çekirdek verisi CC0'dır; ek alanların lisansı farklı olabilir. Apple Search API'nin kullanım koşulları da arama sonuçlarının sunum biçimini sınırlar. Ürün sürümünde uygun açık lisanslı bir katalog kullanın veya müzik kataloğu sağlayıcısından ticari kullanım izni alın.

## Demo biletleri

| Seri numarası | Konser | Durum |
|---|---|---|
| `CIL-2027-001` | Çilekeş Demo Konseri · 12 Haziran 2027 | Oy kullanılabilir |

Çilekeş etkinliği uygulama denemesi için oluşturulmuş örnek kayıttır; gerçek konser duyurusu değildir.

## Giriş ekranı fotoğrafı

Arka planda kullanılan konser fotoğrafı Efe Yağız Soysal'ın İstanbul'da çektiği [Unsplash fotoğrafıdır](https://unsplash.com/photos/a-large-crowd-of-people-at-a-concert-MjZ4z-rXD-g). Fotoğraf Unsplash Lisansı kapsamında ücretsiz kullanılabilir. Görsel proje içinde `Assets/concert-background.jpg` dosyasında bulunur.

Setlist limiti konser başına varsayılan 15, izin verilen aralık 1–50 şarkıdır. Sanatçı panelinde seçili konserin geçerli toplam bilet, oy kullanmış bilet ve bekleyen bilet sayıları görünür. Setlist her 5 saniyede bir otomatik yenilenir; panel gizliyken, küçültülmüşken, başka sekmedeyken veya limit taslağı açıkken sorgu yapmaz. Yenileme odaklanan şarkı ve kaydırma konumunu mümkün olduğunca korur; arka plan hataları tekrar eden uyarı pencereleri açmaz. Limit “Kaydet” ile uygulanır; “Vazgeç” bekleyen değişikliği geri alır. Bekleyen değişiklik varken konser seçimi veya “Yenile” değişikliği sessizce silmez. Demo konser ve biletler veritabanı ilk oluşturulurken eklenir; sanatçı, katalog, konser ve bilet seed'i uygulama her açıldığında eksik kayıtları tamamlar. Veritabanını sıfırlamak isterseniz `%LOCALAPPDATA%\KonserSetlist\konser-setlist.db` dosyasını silip uygulamayı yeniden başlatın.

Seyirci oylama ekranında seçilen şarkı sayısı konser limitine göre gösterilir. Boş seçimde veya limit aşıldığında “Oyları Gönder” etkinleşmez; sunucu tarafındaki oy servisi de aynı sınırı ayrıca doğrular.

Oylama, repertuvar ve setlist tablolarında şarkı süreleri saniye sayısı yerine dakika:saniye biçiminde (`3:55`) gösterilir.

Sürelerden biri kullanılan canlı/akustik sürüme uymuyorsa sanatçı panelindeki **Repertuvar** sekmesinde şarkıyı seçip **Seçileni düzenle** ile süreyi dakika:saniye biçiminde güncelleyin. Oy almış şarkıların adı ve süresi, kayıtlı oyların neye verildiği değişmesin diye kilitlidir. Demo katalog süreleri açılışta kaynak JSON'dan eşleştirilir; JSON'u düzenlerken sanatçı ve şarkı adını aynen koruyun.
