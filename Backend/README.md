# Çal Bakalım API (ilk aşama)

Bu proje .NET 10 ASP.NET Core API uçlarını içerir. Varsayılan SQLite dosyası API sunucusuna aittir; SQLite dosyasını ağ paylaşımına koymayın veya internete açmayın.

## Yerel başlatma

PowerShell'de API kök proje klasöründe:

```powershell
$env:KONSERSETLIST_ADMIN_EMAIL = "admin@example.com"
$env:KONSERSETLIST_ADMIN_PASSWORD = "en-az-16-karakterlik-gizli-parola"
$env:KONSERSETLIST_DATA_DIRECTORY = "$env:LOCALAPPDATA\KonserSetlist-Api"
$env:KONSERSETLIST_TRUSTED_PROXIES = "127.0.0.1"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Backend/KonserSetlist.Api.csproj --urls http://127.0.0.1:5147
```

`KONSERSETLIST_ADMIN_EMAIL` ve `KONSERSETLIST_ADMIN_PASSWORD` ilk admin hesabını oluşturur; üretimde parola en az 16 karakter olmalıdır. Dev ortamında e-posta ayarı yoksa `admin@local` kullanılır. Sonradan giriş yapan adminler, paneldeki **Admin ekle** düğmesiyle ek admin hesapları açabilir; parolalar PBKDF2 ile hashlenir. `GEMINI_API_KEY` AI özellikleri için yalnız API sunucusunun ortamına tanımlanır; masaüstü uygulamasında API anahtarı bulunmaz. WinForms admin ekranı `KONSERSETLIST_API_BASE_URL` adresine bağlanır; ayar yoksa `http://127.0.0.1:5147/` kullanır, uzak adreslerde HTTPS zorunludur. API varsayılan olarak `%LOCALAPPDATA%\KonserSetlist` kullanır; böylece aynı bilgisayardaki WinForms admin paneli demo verisini yönetebilir. Gerçek çevrimiçi kurulumda API sunucusu veritabanının tek sahibi olmalı, istemci bilgisayarlara SQLite kopyası verilmemeli; kalan WinForms data access işlemleri de API'ye taşınmalıdır.

### Seyirci oy ekranı

Masaüstündeki seyirci oy ekranı bileti `POST /api/tickets/validate` (seri numarası + seçili `concertId`) ile doğrular ve oyu bu çağrının verdiği 10 dakikalık tek kullanımlık `voteToken` ile `POST /api/votes` ucuna gönderir. Ekran bu işleri `IOyKanali` arayüzü üzerinden yapar: `ApiOyKanali` API'yi, `YerelOyKanali` aynı bilgisayardaki SQLite veritabanını kullanır. `YedekliOyKanali` önce API'yi dener; API'ye hiç ulaşılamazsa (sunucu kapalı, zaman aşımı) seyirciye haber verip yerel veritabanıyla devam eder. API bileti reddederse yerel veritabanına geçilmez. Oy gönderimi sırasında kanal değiştirilmez.

### SMTP grup davetleri

Grup hesabı açılırken API sunucusu geçici ilk giriş parolasını SMTP ile göndermeyi dener. SMTP ayarları sunucunun ortam değişkenlerinde tutulur: `KONSERSETLIST_SMTP_HOST`, `KONSERSETLIST_SMTP_PORT` (varsayılan 587), `KONSERSETLIST_SMTP_FROM`, `KONSERSETLIST_SMTP_USER` ve `KONSERSETLIST_SMTP_PASSWORD`. TLS zorunludur. Gönderim ayarlı değilse veya başarısız olursa parola yalnızca oturum açmış adminin oluşturma yanıtında bir kez görünür; ilk girişte değiştirilmesi gerekir. SMTP parolalarını kaynak koda veya repoya eklemeyin.

## Uçlar

- `GET /health`
- `POST /api/admin/login`
- `GET /api/admin/dashboard`, `GET /api/admin/groups`
- `POST /api/admin/groups`, `POST /api/admin/concerts`
- `POST /api/admin/ai/summary`
- `POST /api/admin/ai/chat`
- `GET /api/admin/admins`, `POST /api/admin/admins`
- `GET /api/admin/community/members`, `PUT /api/admin/community/members/{id}/artist`
- `POST /api/admin/ai/vote-review`
- `GET /api/admin/videos/pending`, `GET /api/admin/videos/{id}/content`, `POST /api/admin/videos/{id}/decision`
- `GET /api/artists`, `POST /api/artists/login`
- `POST /api/artists/login-by-email`
- `GET /api/artist/me`, `POST /api/artist/password`, `GET /api/artist/dashboard`, `POST /api/artist/ai/setlist-order`, `POST /api/artist/ai/cover-suggestions`
- `POST /api/tickets/validate` (isteğe bağlı `concertId`: QR'daki konserle eşleşmeyen bilet reddedilir), `POST /api/votes`
- `GET /`: web sürümü (`wwwroot/index.html`, `wwwroot/app`). Ana sayfa, topluluk, sanatçı ve admin panellerini mevcut uçlarla sunar; satır içi betik/stil kullanmaz.
- `GET /api/community/concerts`: herkese açık konser listesi (mekan, setlist limiti ve oylamanın açık olup olmadığı dahil).
- `GET /api/artist/concerts/{id}/ranking`: oturumdaki sanatçının konseri için canlı oy sıralaması (salt okunur; masaüstündeki `SetlistYoneticisi` kurallarıyla).
- `GET /oy/?konser={id}`: telefon tarayıcısı için seyirci oylama sayfası (`wwwroot/oy`). Satır içi betik/stil kullanmaz, katı CSP ile sunulur ve seri numarasını tarayıcıda saklamaz.
- `POST /api/tickets/ai/video-titles`, `POST /api/tickets/ai/song-suggestions`, `POST /api/tickets/videos`
- `POST /api/members/register`, `POST /api/members/login`, `POST /api/members/logout`
- `GET /api/community/videos`, `GET /api/community/videos/{id}/content`, `POST /api/community/videos`
- `POST` / `DELETE /api/community/videos/{id}/like`, `GET` / `POST /api/community/videos/{id}/comments`, `POST /api/community/videos/{id}/reports`
- `POST /api/group-requests`, `POST /api/community/ai/video-titles`, `POST /api/community/ai/chat`
- Admin: `GET /api/admin/reports`, `GET /api/admin/group-requests`, `POST /api/admin/reports/{id}/decision`, `POST /api/admin/group-requests/{id}/decision`

Admin, üye ve grup girişlerinde art arda 5 hatalı parola hesabı 15 dakika kilitler; kilitli ve yanlış parola yanıtları aynıdır, kayıtlı olmayan e-postalarda da aynı maliyette parola kontrolü yapılır. Devre dışı bırakılan üyenin oturumu bir sonraki istekte düşer. Admin ve sanatçı uçları 30 dakikalık bearer oturumu gerektirir. Oturumlar `POST /api/admin/logout` ve `POST /api/artist/logout` ile iptal edilebilir. Admin geçici grup parolasını yalnız oluşturma yanıtında görür; sanatçı ilk girişte parolasını değiştirmeden diğer panel uçlarını kullanamaz. Bilet doğrulama, 10 dakika geçerli rastgele bir oy belirteci üretir; `/api/votes` seri numarası yerine bu belirteci alır ve ilk denemede tüketir. Oy yazımı mevcut transaction, bilet kilidi ve konser/şarkı kontrollerini kullanır. Oy belirteçleri API belleğinde saklanır; API yeniden başlatılırsa seyirci bileti yeniden doğrular. Masaüstü oy ekranı bu API uçlarını henüz kullanmıyor ve yerel SQLite ile çalışıyor; internete açılmadan önce kalan veri erişimleri sunucuya taşınmalıdır.

### Yerel ağ seyirci modu

`KONSERSETLIST_SEYIRCI_AGI=1` ile başlatılan API (masaüstü uygulaması, sanatçı telefonla oylamayı onayladığında ikinci bir API sürecini bilgisayarın yerel ağ adresinde `5148` portunda böyle başlatır; ana API her zaman yalnız `127.0.0.1:5147` dinler) loopback dışından gelen istekleri süzer: yalnız `/oy/` sayfası, `/health`, `POST /api/tickets/validate` ve `POST /api/votes` yanıt verir; diğer tüm uçlar 404 döner. Bu mod yerel ağda sunum/etkinlik içindir; internete açık kurulumda HTTPS, reverse proxy ve yukarıdaki koruma sınırları yine gerekir.

Kullanıcı yönetiminde adminler kayıtlı topluluk e-posta adreslerini görebilir. Bir kullanıcı mevcut sanatçı hesabına yalnızca e-posta adresleri eşleşiyorsa atanabilir; bu işlem sanatçı paneli parolasını kullanıcının mevcut parolasıyla eşitler. Sanatçı / grup başvurusu onayı ayrı bir sanatçı kaydı oluşturup başvuran topluluk hesabını bu kayda bağlar.

## AI önerileri ve moderasyon

Seyirci, seçtiği şarkılara göre repertuvardan benzer şarkı ve konser videosu için başlık önerisi isteyebilir. Topluluk videosu MP4/MOV/WebM biçiminde en fazla 40 MiB olabilir; ticket-free üye yüklemelerinde AI güvenlik ön incelemesi için ayrıca açık onay istenir. Dosyalar `KONSERSETLIST_VIDEO_DIRECTORY` (varsayılan: veri klasöründeki `videos`) altında rastgele adla tutulur. AI önerileri ve risk değerlendirmesi sunucu tarafında çalışır; Gemini anahtarı istemciye verilmez. Servis yanıt vermezse video yayımlanmaz ve adminin insan inceleme kuyruğunda bekler.

AI risk değerlendirmesi yalnız yardımcı işarettir. Video otomatik yayımlanmaz/reddedilmez. Admin videoyu açıp gerekirse not ekleyerek açıkça onaylar veya reddeder. Oy örüntüsü özeti anonimleştirilmiş konser toplamlarını kullanır; oy/bilet verisini değiştirmez ve nihai karar adminindir. Üretimde kullanıcıya video içeriğinin harici AI sağlayıcısına gönderildiği ve sunucuda saklandığı açıkça bildirilmeli, saklama/silme süresi ile görünürlük politikası belirlenmelidir.

## Koruma sınırları

API gövde boyutunu 2 MB ile sınırlar, bağlantı zaman aşımlarını kısaltır ve IP başına genel, giriş, bilet ve AI hız limitleri uygular. `KONSERSETLIST_TRUSTED_PROXIES`, forwarded IP/protokol başlıklarını kabul edilecek proxy IP'leriyle sınırlar; reverse proxy arkasında doğru istemci adresini görmek için dağıtımda bunu ayarlayın. Bu uygulama katmanı korumalarıdır; bant genişliği doluluğu veya büyük ölçekli DDoS trafiğini sunucuya gelmeden durdurmaz. İnternete açmadan önce TLS sonlandırma, güvenilen proxy yapılandırması ve sağlayıcı seviyesinde DDoS/WAF (ör. Cloudflare veya barındırma sağlayıcısının eşdeğeri) gerekir.

WinForms uygulamasının oy ve sanatçı verilerinin büyük bölümü hâlâ yerel SQLite kullanır; admin hesapları, admin AI incelemeleri ve seyirci AI/video akışları API'ye gider. API projesi şu anda `net10.0-windows` hedefli, çünkü paylaşılan domain kodunda Windows DPAPI parola uyumluluğu bulunuyor. Bu API'yi üretime açmadan önce oy ve sanatçı verilerini de API üzerinden taşıyın, domain katmanını Windows bağımlılığından ayırın ve veri aktarımını doğrulayın. Dağıtım hedefi ve ağ altyapısı belirlenmeden gerçek edge DDoS ayarı yapılamaz.

## Güvenlik günlüğü

API; başarılı/başarısız girişleri, kilitli hesaba giriş denemelerini, yönetici/sanatçı uçlarına yetkisiz erişimi, hatalı bilet denemelerini ve hız sınırı aşımlarını veri klasöründeki `logs\guvenlik-YYYYMMDD.log` dosyalarına satır satır JSON olarak yazar. E-posta adresleri maskelenir (`admin:o***@alan.com`); parola, belirteç, bilet seri numarası ve anahtar yazılmaz. 30 günden eski dosyalar silinir. `GET /api/admin/security-summary` son 24 saatin özetini verir; masaüstü yönetici paneli şüpheli hareket varsa açılışta uyarı gösterir.
