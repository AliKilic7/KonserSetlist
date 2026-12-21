# YMH219 Proje Raporu – Çal Bakalım


## Kapak

**FIRAT ÜNİVERSİTESİ**\
Teknoloji Fakültesi\
Yazılım Mühendisliği Bölümü

**YMH219 – NESNE TABANLI PROGRAMLAMA**\
Dersi Proje Uygulaması ve Dokümantasyonu

**Çal Bakalım: Konser Setlisti Oylama ve Sanatçı Paneli**

**Geliştiren:** 250541036 Selahattin Ali KILIÇ

**Proje Yürütücüleri:** Dr. Öğr. Üyesi V. Cem BAYDOĞAN, Arş. Gör. Beyzanur DURMUŞ

ARALIK – 2026

## Önsöz ve Teşekkür

Hayatım boyunca ve bu çalışma süresince desteklerini esirgemeyen ailem ve arkadaşlarıma teşekkürü bir borç bilirim. Bu projeyi gerçekleştirme aşamasında yararlandığım her kaynağı ve kullandığım yapay zeka araçlarını kaynaklar ve sonuç kısımlarında bildirdiğimi taahhüt ederim.

Selahattin Ali KILIÇ

## 1. Giriş

### 1.1. Projenin Tanıtılması

Çal Bakalım, konser seyircisinin konserde hangi şarkıların çalınacağına oyla katıldığı bir Windows masaüstü uygulamasıdır. Seyirci biletindeki seri numarasıyla giriş yapar, grubun repertuvarından şarkı seçer ve her bilet yalnızca bir kez oy kullanabilir. Sanatçı oyları canlı izler, setlist limitini ve oylama saatlerini ayarlar, setlisti kesinleştirir ve konser sırasında çalınan şarkıları işaretler. Admin grup hesaplarını, topluluk videolarını ve veritabanı yedeğini yönetir.

### 1.2. Projenin Amacı

Projenin amacı, ders boyunca öğrenilen nesne tabanlı programlama kavramlarını (sınıf, kapsülleme, kalıtım, çok biçimlilik, arayüz, generic yapılar, istisna yönetimi) veritabanına bağlı, DevExpress arayüzlü ve gerçek bir senaryoya dayanan bir uygulamada bir araya getirmektir. Uygulama ayrıca seyircinin konser deneyimine katılmasını ve sanatçının izleyicinin isteğini sayısal olarak görmesini sağlar.

### 1.3. Projenin Kapsamı

Rapor yalnızca masaüstü uygulamasını kapsar. Uygulama tek bilgisayarda, kurulum gerektirmeyen bir SQLite veritabanıyla çalışır.

- **Seyirci:** bilet doğrulama, şarkı oylaması, setlist limiti kontrolü.
- **Sanatçı paneli:** canlı oy sıralaması, repertuvar (orijinal ve cover şarkı) yönetimi, konser planlama, oylama saatleri, bilet CSV aktarımı ve iptali, setlist kesinleştirme, çalınan şarkı takibi, PDF ve Excel dışa aktarma.
- **Admin paneli:** grup ve admin hesabı yönetimi, grup başvuruları, topluluk videolarının incelenmesi, veritabanı yedeği.
- **Topluluk:** üyelik, konser videolarını izleme, beğenme, yorum ve şikayet.
- **Yapay zeka:** Google Gemini ile setlist sahne sırası, cover ve şarkı önerisi, video ön incelemesi.

### 1.4. Kullanılan Teknolojiler

| Alan | Seçim | Gerekçe |
| --- | --- | --- |
| Geliştirme ortamı | Visual Studio 2026, C#, .NET 10 | Föyde zorunlu |
| Arayüz | Windows Forms + DevExpress WinForms 25.2.3 | Tüm formlar XtraForm; GridControl, TextEdit, LookUpEdit, DateEdit, MemoEdit, XtraTabControl, XtraReport kullanıldı |
| Veritabanı | SQLite | Kurulum gerektirmez, tek dosyadır; demo tek bilgisayarda çalışır |
| Veri erişimi | Entity Framework Core 10 (Code First) | Föyde önerilen ORM; ilişkiler ve benzersiz indeksler Fluent API ile tanımlı |
| Raporlama | DevExpress XtraReport, GridView PDF/Excel dışa aktarma | Bilet ve şifre listesi PDF’i, setlist PDF ve Excel çıktısı |
| Yapay zeka | Google Gemini API (HttpClient ile) | Setlist sahne sırası, cover önerisi, video ön incelemesi, araç kullanan yapay zeka ajanları |
| Yerel yardımcı servis | ASP.NET Core Web API (uygulamayla birlikte aynı bilgisayarda başlar) | Gemini API anahtarını masaüstü formlarından uzak tutar, oy doğrulamayı tek noktadan yapar |
| Sürüm kontrolü | Git, GitHub, GitHub Actions | Her push’ta Windows’ta derleme ve regresyon kontrolleri |

## 2. Proje Planı

### 2.1. Sistemin Kullanıcıları

| Kullanıcı | Nasıl giriş yapar | Yapabildikleri |
| --- | --- | --- |
| Seyirci | Konser seçip bilet seri numarasını girer | Bilet başına bir kez, setlist limitine kadar şarkıya oy verir |
| Sanatçı (grup) | Grup adı ve parola | Repertuvar, konser, oylama saatleri, bilet aktarımı, setlist kesinleştirme, PDF/Excel çıktı, yapay zeka önerileri |
| Admin | E-posta ve parola | Grup ve admin hesapları, grup başvuruları, video incelemesi, veritabanı yedeği |
| Topluluk üyesi | E-posta ve parola (üye olarak) | Videoları izleme, beğenme, yorum, şikayet, grup başvurusu |

### 2.2. GANT İş Akış Diyagramı

GANT diyagramı, GitHub commit geçmişindeki tarihlere göre çıkarılmıştır (Şekil 2.1). Geliştirme 14 Aralık 2026’da depo oluşturulmasıyla başladı; her gün bir modül grubu tamamlandı.

![GANT iş akış diyagramı](gorseller/gantt.png)

*Şekil 2.1. GANT iş akış diyagramı (14–19 Aralık 2026)*

### 2.3. İşlevsel İhtiyaçlar (Olmazsa Olmazlar)

1. Seyirci, seçtiği konser için bilet seri numarasıyla doğrulanmalıdır. Başka konserin, iptal edilmiş veya daha önce oy kullanmış bileti reddedilmelidir.
2. Bir bilet bir konserde yalnızca bir kez oy kullanabilmeli, seçilen şarkı sayısı konserin setlist limitini (1–50) aşmamalıdır.
3. Oylama yalnızca sanatçının açtığı ve belirlediği saat aralığında kabul edilmelidir.
4. Sanatçı repertuvarına orijinal ve cover şarkı ekleyebilmeli, düzenleyebilmeli ve silebilmelidir (CRUD). Oy almış şarkı silinememelidir.
5. Sanatçı konser oluşturabilmeli; konser adı, mekan, tarih, setlist limiti ve oylama saatlerini girebilmelidir.
6. Sanatçı oyları canlı izleyebilmeli, istemediği şarkıyı setlistten çıkarabilmeli ve setlisti kesinleştirebilmelidir. Kesinleşen setlist değiştirilememelidir.
7. Sanatçı bilet seri numaralarını CSV dosyasından aktarabilmeli ve iptal edebilmelidir; her işlem kayıt altına alınmalıdır.
8. Setlist PDF ve Excel olarak dışa aktarılabilmelidir.
9. Admin grup hesabı açabilmeli, başvuruları ve videoları inceleyebilmeli, veritabanı yedeği alabilmelidir.
10. Hatalı girişlerde kullanıcıya anlamlı Türkçe hata mesajı gösterilmelidir.

### 2.4. İşlevsel Olmayan İhtiyaçlar (İlave Özellikler)

- **Güvenlik:** Parolalar PBKDF2-SHA256 (600.000 tur) ile özetlenerek saklanır; eski özetler girişte otomatik yenilenir. Telefonla yerel ağdan oylama varsayılan olarak kapalıdır, yalnızca sanatçı açarsa o oturum için etkinleşir; yerel API yalnızca masaüstü uygulamasının kimliğini doğruladığı isteklere yanıt verir. Beş hatalı girişte hesap 15 dakika kilitlenir. Bilet seri numaraları kriptografik rastgele üreticiyle oluşturulur. API anahtarı ve parola koda veya repoya konmaz.
- **Veri bütünlüğü:** Oy işlemi tek transaction içinde yapılır; (BiletId, SarkiId) benzersiz indeksi aynı oyun iki kez yazılmasını engeller. Oy içeren ilişkilerde silme Restrict olarak ayarlanmıştır.
- **Dayanıklılık:** Yerel API’ye ulaşılamazsa oy doğrulama otomatik olarak yerel veritabanına geçer. SQLite kilit hatasında bilet tüketilmez, kullanıcıya “tekrar deneyin” denir.
- **Kullanılabilirlik:** Açık ve koyu tema, üst gezinme çubuğu (geri, ileri, Videolar, Giriş), farklı pencere boyutlarına uyan yerleşim.
- **Test edilebilirlik:** 120’den fazla otomatik regresyon kontrolü her push’ta GitHub Actions üzerinde Windows’ta çalışır.
- **Yapay zeka önerileri yalnızca tavsiyedir:** Hiçbir öneri sanatçı veya admin onaylamadan veriye yazılmaz.

### 2.5. UML Diyagramları

Diyagramlar kaynak koddaki gerçek sınıf ve tablo adlarıyla PlantUML’de çizilmiştir.

#### 2.5.1. Class (Sınıf) Diyagramı

Kod dört katmana ayrılmıştır: formlar (`UI/`) yalnızca kullanıcıyla konuşur, iş kuralları servislerde (`Business/`), veritabanı işleri bağlam ve depo sınıflarındadır (`DataAccess/`), varlıklar ve sözleşmeler `Entities/` ve `Interfaces/` klasörlerindedir. Şekil 2.2 varlık sınıflarını ve kalıtımı, Şekil 2.3 arayüzleri ve servisleri gösterir.

OOP kavramlarının kodda kullanıldığı yerler:

| Kavram | Nerede | Açıklama |
| --- | --- | --- |
| Sınıf ve nesne | Tüm katmanlar | Her tablo bir varlık sınıfı, her iş kuralı bir servis sınıfıdır |
| Kapsülleme | `Sarki.Ad`, `Sarki.SureSaniye`, `Konser.MaxSetlistSarkiSayisi`, `Bilet.SeriNo`, `Sanatci.SifreHash` | Private alan ve property; geçersiz değer (boş ad, 0 süre, 1–50 dışı limit, 6–40 dışı seri no) setter’da reddedilir. Parola özeti `private set` ile yalnızca `SifreBelirle()` metodundan yazılır |
| Soyut sınıf ve kalıtım | `abstract class Sarki` → `OrijinalSarki`, `CoverSarki` | Ortak alanlar üst sınıfta; iki alt sınıf aynı tabloda (EF Core TPH, `SarkiTipi` ayırıcı sütunu) saklanır |
| Çok biçimlilik | `SahneBilgisiGetir()` (abstract), `SureFormatliGetir()` (virtual) | Her alt sınıf sahne bilgisini kendi biçiminde üretir; liste `Sarki` türünden tutulup her eleman kendi metodunu çağırır |
| Arayüz | `IEntity`, `IGirisKilitliHesap`, `IOyKanali`, `ISetlistOlusturucu`, `IYapayZekaServisi` | Oy ekranı yalnızca `IOyKanali`’nı bilir. `YedekliOyKanali` önce API kanalını dener, ulaşamazsa yerel veritabanı kanalına geçer (strateji deseni) |
| Generic yapı | `YapayZekaAjani<TOneri>`, `HesapGirisKilidi.DogrulaAsync<T>`, `GenericRepository<T> where T : class, IEntity` | Tek ajan döngüsü farklı öneri türleriyle çalışır; giriş kilidi admin ve üye hesaplarında ortak kullanılır |
| Koleksiyonlar | `List<Sarki>`, `Dictionary<int,int>`, `HashSet<int>`, `IReadOnlyCollection<int>` | Setlist sıralama, oy sayımı, çalınan şarkı takibi |
| İstisna yönetimi | Form olayları ve servisler; `BiletDogrulanamadiException`, `OyKanaliErisilemezException` | Servisler anlamlı mesajlı özel istisnalar fırlatır, formlar `try/catch` ile yakalayıp kullanıcıya gösterir |

![Varlık sınıfları](gorseller/class1.png)

*Şekil 2.2. Varlık sınıfları, kalıtım ve kapsülleme*

![Arayüzler ve servisler](gorseller/class2.png)

*Şekil 2.3. Arayüzler, servisler ve katmanlar*

#### 2.5.2. Use-Case (Kullanım Durumu) Diyagramı

Şekil 2.4, dört kullanıcı rolünün ve dış sistem olarak Google Gemini’nin uygulamayla etkileşimini gösterir. Oylama bilet girişini, sanatçı işlemleri sanatçı girişini içerir (include).

![Use-case diyagramı](gorseller/usecase.png)

*Şekil 2.4. Use-case diyagramı*

#### 2.5.3. Activity (Aktivite) Diyagramı

Şekil 2.5 seyirci oylama akışını ve her adımdaki doğrulamayı gösterir: seri numarası biçimi, biletin konsere aitliği, oylama saati ve setlist limiti.

![Activity diyagramı](gorseller/activity.png)

*Şekil 2.5. Seyirci oylama aktivite diyagramı*

#### 2.5.4. Sequence (Sıralı) Diyagramı

Şekil 2.6, oy verirken formlar, oy kanalları, servis ve veritabanı arasındaki mesajları gösterir. API’ye ulaşılamadığında yerel kanala geçiş `alt` bloğuyla belirtilmiştir. Oy, oturumu hangi kanal açtıysa ona gönderilir; gönderim sırasında kanal değişmez.

![Sequence diyagramı](gorseller/sequence2.png)

*Şekil 2.6. Oy verme sıralı diyagramı*

#### 2.5.5. Interaction (Etkileşim Genel Bakış) Diyagramı

Şekil 2.7 bir konserin yaşam döngüsünü etkileşim parçaları (ref) olarak gösterir: planlama, bilet hazırlığı, eşzamanlı oylama ve canlı izleme, yapay zeka önerisi, kesinleştirme ve konser günü.

![Etkileşim genel bakış diyagramı](gorseller/interaction.png)

*Şekil 2.7. Etkileşim genel bakış diyagramı*

## 3. Proje Gerçekleştirilmesi

### 3.1. Modüllerin ve Tüm Formların Tasarımı

Tüm formlar DevExpress `XtraForm` sınıfından türetilmiştir; listeler `GridControl`/`GridView`, giriş alanları `TextEdit`, `LookUpEdit`, `DateEdit`, `MemoEdit`, sekmeler `XtraTabControl` ile yapılmıştır. Sayfalar ortak bir yerleşim sınıfını (`SayfaDuzeni`) ve tema sınıfını (`UiTheme`) kullanır; üst çubukta geri/ileri, logo, Videolar, Giriş düğmeleri ve açık/koyu tema anahtarı bulunur. Ekran görüntüleri örnek verili geçici bir veritabanıyla alınmıştır; gerçek bilet numarası veya parola içermez.

#### Seyirci modülü

**Ana sayfa (`FrmGiris`):** Oylaması açık konserleri ve yaklaşan konser takvimini gösterir. “Biletinle oy ver” ve “Sanatçı girişi” düğmeleri buradadır; üst çubuktaki ay simgesi koyu temaya geçirir.

![Ana sayfa](gorseller/01-ana-sayfa.png)

*Şekil 3.1.1. Ana sayfa (açık tema)*

![Ana sayfa koyu tema](gorseller/koyu-01-ana-sayfa.png)

*Şekil 3.1.2. Ana sayfa (koyu tema)*

**Seyirci girişi (`FrmSeyirciGiris`):** Önce konser listeden seçilir, ardından bilet seri numarası girilir. Bilet doğrulanamazsa nedeni Türkçe mesajla gösterilir.

![Seyirci girişi](gorseller/02-seyirci-giris.png)

*Şekil 3.1.3. Seyirci girişi: konser seçimi*

![Seyirci girişi konser seçili](gorseller/03-seyirci-giris-konser-secili.png)

*Şekil 3.1.4. Seyirci girişi: bilet seri numarası*

**Seyirci oylama (`FrmSeyirciOylama`):** Grubun repertuvarı orijinal/cover bilgisi ve süresiyle listelenir. Seçim sayısı setlist limitini aşarsa uyarı verilir, oy tek seferde gönderilir.

![Seyirci oylama](gorseller/04-seyirci-oylama.png)

*Şekil 3.1.5. Seyirci oylama ekranı*

#### Sanatçı modülü

**Sanatçı girişi (`FrmSanatciGiris`):** Grup adı ve parola ile giriş; ilk girişte parola değiştirme zorunlu tutulabilir.

![Sanatçı girişi](gorseller/05-sanatci-giris.png)

*Şekil 3.1.6. Sanatçı girişi*

**Sanatçı paneli (`FrmSanatciPaneli`), Canlı setlist sekmesi:** Oy kullanan bilet, toplam oy ve setlist doluluk kartları; oy sayısına göre sıralanan setlist grid’i. Şarkı setlistten çıkarılabilir, setlist kesinleştirilebilir, PDF/Excel’e aktarılabilir; “AI ile sırala” ve “Setlist ajanı” düğmeleri öneri üretir. Oylama aç/kapat ve oylama saatleri de buradan yönetilir.

![Sanatçı paneli canlı setlist](gorseller/06-sanatci-paneli.png)

*Şekil 3.1.7. Sanatçı paneli: canlı setlist*

**Repertuvar sekmesi:** Orijinal ve cover şarkı ekleme, düzenleme, silme; yapay zeka ile cover önerisi.

![Repertuvar](gorseller/06-sanatci-paneli-2-repertuvar.png)

*Şekil 3.1.8. Sanatçı paneli: repertuvar*

**Bilet aktarım kapısı sekmesi:** Bilet seri numaralarını CSV’den aktarma ve CSV ile iptal.

![Bilet aktarım kapısı](gorseller/06-sanatci-paneli-3-bilet-aktarim-kapisi.png)

*Şekil 3.1.9. Sanatçı paneli: bilet aktarım kapısı*

**Bilet işlem geçmişi sekmesi:** Her aktarım ve iptalin tarihi ve etkilediği bilet sayısı (seri numaralarının kendisi saklanmaz).

![Bilet işlem geçmişi](gorseller/06-sanatci-paneli-4-bilet-islem-gecmisi.png)

*Şekil 3.1.10. Sanatçı paneli: bilet işlem geçmişi*

**Konser planla sekmesi:** Konser adı, mekan, tarih, setlist limiti ve oylama başlangıç/bitiş saatleri.

![Konser planla](gorseller/06-sanatci-paneli-5-konser-planla.png)

*Şekil 3.1.11. Sanatçı paneli: konser planla*

#### Admin modülü

**Admin girişi (`FrmAdminGiris`):** E-posta ve parola; tekrarlanan hatalı girişte kilit.

![Admin girişi](gorseller/11-admin-giris.png)

*Şekil 3.1.12. Admin girişi*

**Admin paneli (`FrmAdminPaneli`):** Grup hesapları sekmesinde grup ekleme ve parola sıfırlama, “AI ve inceleme” sekmesinde yapay zeka özetleri ve veritabanı yedeği.

![Admin paneli](gorseller/12-admin-paneli.png)

*Şekil 3.1.13. Admin paneli*

**AI ve içerik incelemesi (`FrmAdminAiInceleme`):** Moderasyon ajanı, videolar, video şikayetleri, sanatçı/grup başvuruları ve şüpheli oy örüntüleri sekmeleri. Ajan her kayıt için karar önerir; kararı admin onaylar.

![AI ve içerik incelemesi](gorseller/13-admin-ai-video-inceleme.png)

*Şekil 3.1.14. AI ve içerik incelemesi*

**Admin hesabı yönetimi (`FrmAdminHesapYonetimi`):** “Hesaplar ve başvurular” sayfası; admin hesapları, kayıtlı kullanıcılar (üyelerin sanatçıya atanması) ve sanatçı/grup başvuruları sekmelerinden oluşur.

![Admin hesapları](gorseller/14-admin-hesaplar.png)

*Şekil 3.1.15. Admin hesabı yönetimi*

#### Topluluk modülü

**Üye girişi (`FrmUyeGirisi`) ve üye profili (`FrmUyeProfili`):** Üye olma, giriş, tema tercihi ve grup başvurusu.

![Üye girişi](gorseller/07-uye-girisi.png)

*Şekil 3.1.16. Üye girişi*

![Üye profili](gorseller/08-uye-profili.png)

*Şekil 3.1.17. Üye profili*

**Videolar (`FrmTopluluk`):** Onaylanmış konser videolarını izleme, beğenme, yorum ve şikayet.

![Videolar](gorseller/10-videolar-uye.png)

*Şekil 3.1.18. Topluluk videoları (üye görünümü)*

#### Ortak diyaloglar

**`KonserMesajKutusu` ve `KonserGirdiKutusu`:** Bilgi, onay ve hata mesajları ile kısa metin girişi tek tip temalı pencerelerle gösterilir. Hatalı girdide kullanıcıya ne yapması gerektiği Türkçe söylenir.

![Hata mesajı](gorseller/22-mesaj-hata.png)

*Şekil 3.1.19. Hata mesajı örneği*

![Onay mesajı](gorseller/21-mesaj-onay.png)

*Şekil 3.1.20. Onay mesajı örneği*

**Şarkı önerisi, parola değiştirme ve grup başvurusu diyalogları:** Çok alanlı işlemler için özel `XtraForm` pencereleri.

![Şarkı önerisi](gorseller/24-sarki-onerisi.png)

*Şekil 3.1.21. Şarkı önerisi diyaloğu*

![Parola değiştirme](gorseller/29-sifre-degistir.png)

*Şekil 3.1.22. Parola değiştirme diyaloğu*

![Grup başvurusu](gorseller/27-grup-basvurusu.png)

*Şekil 3.1.23. Grup başvurusu diyaloğu*

### 3.2. Veritabanı Tasarımı (ER Diyagramı)

Veritabanı SQLite’tadır ve 15 tablodan oluşur; merkezde Sanatcilar → Konserler → Biletler → Oylar zinciri bulunur (Şekil 3.1). Tablolar EF Core Code First ile `KonserDbContext` sınıfında tanımlanır; ilişkiler, silme davranışları ve benzersiz indeksler Fluent API ile kurulur.

![ER diyagramı](gorseller/er.png)

*Şekil 3.1. ER diyagramı (15 tablo)*

| Tablo | Ne tutar | Önemli ilişki ve kısıtlar |
| --- | --- | --- |
| Sanatcilar | Grup hesabı, tür, parola özeti | 1-N Konserler, 1-N Sarkilar (cascade) |
| Konserler | Ad, mekan, tarih, setlist limiti (1–50), oylama saatleri | N-1 Sanatcilar |
| Sarkilar | Şarkı adı, süre, tür; orijinal ve cover tek tabloda (TPH) | N-1 Sanatcilar |
| Biletler | Seri no, iptal durumu, oy kullanıldı mı | N-1 Konserler; SeriNo benzersiz |
| Oylar | Hangi bilet hangi konserde hangi şarkıya oy verdi | N-1 Biletler, Konserler, Sarkilar (Restrict); (BiletId, SarkiId) benzersiz |
| KonserSarkiTercihleri | Sanatçının bir şarkıyı setlistten çıkarması | (KonserId, SarkiId) benzersiz |
| KesinlesmisSetlistSarkilari | Kesinleşen sıra, oy sayısı, çalındı bilgisi | (KonserId, Sira) ve (KonserId, SarkiId) benzersiz |
| BiletIslemKayitlari | CSV aktarım ve iptal işlemlerinin kaydı | N-1 Sanatcilar, Konserler |
| AdminHesaplari | Admin girişi ve giriş kilidi | EpostaNorm benzersiz |
| ToplulukHesaplari | Topluluk üyeleri ve rolleri | EpostaNorm benzersiz |
| KullaniciVideolari | Yüklenen videolar, AI risk seviyesi, inceleme durumu | N-1 Biletler, Konserler, ToplulukHesaplari |
| VideoYorumlari | Video yorumları | N-1 ToplulukHesaplari (cascade) |
| VideoBegenileri | Beğeniler | (VideoId, KullaniciId) benzersiz |
| VideoSikayetleri | Şikayetler | (VideoId, KullaniciId) benzersiz |
| GrupBasvurulari | Yeni grup başvuruları | Durum ve tarih indeksi |

Oy geçmişini korumak için oy içeren ilişkilerde silme `Restrict` olarak ayarlanmıştır: oy almış bir şarkı veya bilet silinemez.

### 3.3. Çıktılar ve Raporlar

Uygulama iki PDF çıktısı üretir:

1. **Setlist PDF ve Excel çıktısı:** Sanatçı panelindeki “PDF dışa aktar” ve “Excel dışa aktar” düğmeleri, setlist grid’ini DevExpress `GridView.ExportToPdf` ve `ExportToXlsx` ile dosyaya yazar. Türkçe karakterler korunur.
2. **Bilet ve şifre listesi PDF’i (`BiletSifrePdfRaporu`):** DevExpress `XtraReport` ile sanatçıların, konserlerin ve bilet seri numaralarının listesini üretir. Bu belge yalnızca demo ve yönetim amaçlıdır, kullanıcının yerel uygulama klasörüne kaydedilir ve repoya konmaz.

![Setlist PDF çıktısı](gorseller/pdf-ornek-kirpik.png)

*Şekil 3.3.1. Sanatçı panelinden alınan setlist PDF çıktısı (örnek veri; oylar henüz 0)*

## 4. Projede Öngörülen Eksiklikler

### 4.1. Planlanıp Eksik Kalan Modüller

- **İmzalı kurulum ve güncelleme:** Kurulum sihirbazı hazır ancak dijital olarak imzalı değil; Windows ilk çalıştırmada “bilinmeyen yayımcı” uyarısı gösterebilir. Otomatik güncelleme de yok.
- **Katmanların tam ayrılması:** `GenericRepository<T>` tanımlı olsa da formların bir kısmı (özellikle sanatçı paneli ve giriş ekranları) okuma sorgularını hâlâ doğrudan `KonserDbContext` üzerinden yapıyor. Bu sorguların servis katmanına taşınması planlanmıştı.
- **Birim test çatısı:** Kontroller özel bir konsol çalıştırıcısıyla yazıldı; xUnit veya NUnit gibi standart bir test çatısına geçilmedi.

### 4.2. İçeriği Zenginleştirecek Modüller

- Birden fazla bilgisayarın aynı konsere bağlandığı merkezi sunucu ve canlı güncellenen sanatçı paneli.
- Konser sırasında seyircinin canlı şarkı isteği göndermesi.
- Bilet satış sistemleriyle doğrudan entegrasyon (CSV yerine).

**Ek çalışmalar:** Ders kapsamı dışında, deneme amaçlı üç ek çalışma yürütülmektedir: seyircinin konserde ekrandaki QR kodu okutup telefonundan oy vermesi, uygulamanın tarayıcıda çalışan web sürümü ve macOS sürümü. Bu çalışmalar değerlendirmeye konu olan masaüstü uygulamasının parçası değildir; sunumda kısaca gösterilecektir.

## 5. Proje Teslim

Kaynak kodun tamamı GitHub’dadır: [github.com/AliKilic7/KonserSetlist](https://github.com/AliKilic7/KonserSetlist). Depoda API anahtarı, bağlantı dizesi veya parola yoktur; yerel ayarlar `appsettings.example.json` örneğinden üretilir ve `.gitignore` ile dışarıda tutulur.

### 5.1. Kurulum Dosyası (setup.exe)

Uygulama `CalBakalim-1.0.0-Kurulum.exe` adında Türkçe bir kurulum sihirbazıyla teslim edilir (135 MB). Kurulum dosyası Inno Setup 6 ile `tools/kurulum-olustur.ps1` betiği tarafından üretilir; betik uygulamayı ve yerel API’yi .NET çalışma zamanıyla birlikte yayımlar, gizli bilgi taşıyabilecek dosyaları ayıklar ve sihirbazı derler. Kurulum yönetici izni istemez; hedef bilgisayarda .NET veya Visual Studio kurulu olması gerekmez (Windows 10/11, 64 bit).

### 5.2. Kurulum Adımları

**Adım 1. Kurulum konumu:** `CalBakalim-1.0.0-Kurulum.exe` çift tıklanır. Sihirbaz uygulamayı kullanıcının `AppData\Local\Programs\Cal Bakalim` klasörüne kurmayı önerir; “Göz at” ile değiştirilebilir. “Sonraki” tıklanır.

![Kurulum konumu](gorseller/01-kurulum-klasor-secimi.png)

*Şekil 5.1. Kurulum konumunun seçimi*

**Adım 2. Ek işlemler:** İstenirse masaüstüne kısayol oluşturulur.

![Ek işlemler](gorseller/02-ek-gorevler-masaustu-kisayolu.png)

*Şekil 5.2. Masaüstü kısayolu seçeneği*

**Adım 3. Kuruluma hazır:** Seçimlerin özeti gösterilir, “Kur” tıklanır.

![Kuruluma hazır](gorseller/03-kuruluma-hazir.png)

*Şekil 5.3. Kurulum özeti*

**Adım 4. Kuruluyor:** Dosyalar kopyalanır.

![Kuruluyor](gorseller/04-kuruluyor.png)

*Şekil 5.4. Dosyaların kopyalanması*

**Adım 5. Tamamlandı:** “Çal Bakalım’ı şimdi başlat” işaretliyken “Son” tıklanınca uygulama açılır (Şekil 3.1.1). İlk açılışta veritabanı ve örnek veriler `%LOCALAPPDATA%\KonserSetlist` klasöründe otomatik oluşturulur.

![Kurulum tamamlandı](gorseller/05-kurulum-tamamlandi.png)

*Şekil 5.5. Kurulumun tamamlanması*

**Adım 6. Kısayollar:** Başlat menüsüne uygulama, kurulum notu ve kaldırma kısayolları eklenir.

![Başlat menüsü](gorseller/06-baslat-menusu-kisayollari.png)

*Şekil 5.6. Başlat menüsü kısayolları*

**Adım 7. Yüklü uygulamalar:** Uygulama Windows Ayarlar > Uygulamalar > Yüklü uygulamalar listesinde “Çal Bakalım 1.0.0” olarak görünür.

![Yüklü uygulamalar](gorseller/07-yuklu-uygulamalar.png)

*Şekil 5.7. Windows yüklü uygulamalar listesi*

### 5.3. Kaldırma

Uygulama Ayarlar > Yüklü uygulamalar listesinden veya Başlat menüsündeki “Çal Bakalım’ı kaldır” kısayolundan kaldırılır. Uygulama klasörü ve Windows kaydı silinir; kullanıcının verileri (`%LOCALAPPDATA%\KonserSetlist`) bilerek korunur.

![Kaldırma onayı](gorseller/08-kaldirma-onayi.png)

*Şekil 5.8. Kaldırma onayı*

![Kaldırma tamamlandı](gorseller/09-kaldirma-tamamlandi.png)

*Şekil 5.9. Kaldırmanın tamamlanması*

### 5.4. Diğer Çalıştırma Yolları

- **Zip paketi:** `tools/paketle.ps1` aynı dosyaları kurulum gerektirmeyen bir zip olarak da üretir; zip açılıp `CalBakalim.exe` çalıştırılır.
- **Kaynaktan çalıştırma:** DevExpress lisansı olan bir bilgisayarda depo indirilip `Baslat.cmd` çift tıklanır; betik .NET 10 SDK’yı ve DevExpress lisans anahtarını kontrol eder, uygulamayı derleyip açar.
- **Yapay zeka:** Gemini API anahtarı `GEMINI_API_KEY` ortam değişkenine yazılır. Anahtar yoksa yapay zeka düğmeleri bunu belirten bir mesaj gösterir, diğer özellikler çalışmaya devam eder.

Kurulum dosyası DevExpress kütüphanelerini içerdiği için GitHub’da herkese açık yayımlanmamıştır; ders teslimi için doğrudan teslim edilir.

## 6. Sonuç

### 6.1. Genel Değerlendirme

Çal Bakalım; DevExpress arayüzlü, SQLite veritabanına EF Core ile bağlı, katmanlı ve yapay zeka destekli çalışan bir masaüstü uygulaması olarak tamamlandı. Föydeki asgari kapsamın tamamı (CRUD, birden fazla ilişkili tablo, girdi doğrulama) ve isteğe bağlı maddeler (PDF/Excel dışa aktarma, yapay zeka) karşılandı.

- **Artıları:** Gerçek bir ihtiyaca dayanır; oy güvenliği (tek bilet tek oy, transaction, benzersiz indeks) veritabanı seviyesinde de korunur; yapay zeka önerileri kararı kullanıcıya bırakır; her değişiklik otomatik testlerden geçer.
- **Eksileri:** Tek bilgisayar mimarisi nedeniyle seyirci, sanatçı ve admin aynı makinede çalışır; bazı formlar veritabanına doğrudan sorgu atar; kurulum dosyası imzalı değildir.
- **Tercih edilme sebebi:** Konser setlistlerinin seyirci isteğiyle oluşturulması hem sınıf, kalıtım ve arayüz tasarımına (orijinal/cover şarkı, oy kanalları) hem de ilişkili tablolara doğal olarak uyan, föydeki örnek konuların dışında özgün bir konudur.

### 6.2. Karşılaşılan Zorluklar ve Çözümler

| Zorluk | Çözüm |
| --- | --- |
| Aynı biletle aynı anda iki oy gönderilebilmesi | Oy işlemi tek transaction içinde yapıldı; (BiletId, SarkiId) benzersiz indeksi eklendi |
| SQLite dosya kilidi nedeniyle oy kaydedilememesi | Kilit hatası yakalanıp “tekrar deneyin” mesajı gösteriliyor; bilet tüketilmiyor |
| Tahmin edilebilir bilet seri numaraları | Seri numaraları kriptografik rastgele üreticiyle oluşturuluyor |
| Yapay zeka API anahtarının güvenliği | Anahtar repoya ve formlara konmadı; yalnızca yerel API tarafında ortam değişkeninden okunuyor |
| Parolaların korunması | PBKDF2 ile özetleme; beş hatalı girişte 15 dakika kilit |
| Kesinleşen setlistin sonradan değişmesi | Kesinleşen sıra ayrı tabloya yazılıyor; servisler bu konserde limit, oylama ve repertuvar değişikliğini reddediyor |
| Koyu temada okunmayan renkler ve küçük pencerede taşan düğmeler | Her ekranı örnek veriyle açıp kontrast ve taşma denetimi yapan bir “ekran turu” aracı yazıldı, bulgular düzeltildi |
| Değişikliklerin eski özellikleri bozması | 120’den fazla regresyon kontrolü yazıldı; GitHub Actions her push’ta Windows’ta derleyip çalıştırıyor |

### 6.3. Yapay Zeka Kullanımı

Yapay zeka projede iki ayrı amaçla kullanıldı.

**Uygulamanın özelliği olarak (Google Gemini, HttpClient ile):**

- Sanatçı paneli: kesinleşecek setlist için sahne sırası ve geçiş gerekçesi önerisi. Gelen yanıt doğrulanır; yalnızca setlistteki şarkıların her biri bir kez kabul edilir.
- Setlist ajanı: oyları ve repertuvarı araç çağrılarıyla kendisi okuyup bir setlist taslağı hazırlar; taslak yalnızca gösterilir.
- Cover ve benzer şarkı önerisi.
- Admin için moderasyon ajanı: bekleyen videoları, şikayetleri ve başvuruları okuyup her kayıt için karar önerir. Kararı her zaman admin verir.

**Geliştirme sürecinde kod yardımcısı olarak:** Mimari kararlar (dört katmanlı yapı, varlık sınıfları ve kalıtım, arayüzler, tablolar ve ilişkiler, oy güvenliği kuralları) tarafımdan belirlendi; bu yapının ilk kodu (katmanlar, varlık sınıfları, veritabanı bağlamı, ilk formlar) OpenAI Codex yardımıyla yazıldı. Sonraki geliştirmeler, ekran tasarımı, güvenlik düzeltmeleri, testler ve bu raporun taslak hazırlığı Anthropic Claude ile yapıldı; Claude’un yazdığı commit’ler GitHub geçmişinde “Claude” yazarı veya “Co-Authored-By: Claude” satırıyla işaretlidir. Konu, gereksinimler, ekran ve tasarım tercihleri, kabul ve test kararları tarafımdan belirlendi; yapay zekanın ürettiği kod incelenip uygulamada denenerek projeye alındı.

### 6.4. Projenin Bana Katkısı

Bu projede kodun büyük kısmını yapay zeka araçları yazdı; uygulamanın nasıl kurulacağına ise ben karar verdim. Bugün yazılım geliştirmede kod üretimi giderek yapay zekaya geçiyor, ama neyin nerede duracağını, hangi sınıfın neyi bileceğini ve verinin nasıl korunacağını belirlemek hâlâ geliştiricinin işi. Bu proje bana tam olarak bu mimari kısmı öğretti.

Yapay zekaya doğru iş tarif edebilmek için önce mimariyi kendim çözmem gerekti: formların veritabanına doğrudan değil servisler üzerinden erişmesi, oy kanalının bir arayüz arkasında durması (böylece API ile yerel veritabanı arasında formlara dokunmadan geçilebilmesi), orijinal ve cover şarkıların ortak bir soyut sınıftan türemesi, bir biletin yalnızca bir kez oy kullanabilmesinin hem kodda hem veritabanı indeksinde garanti edilmesi. Üretilen kodu okuyup bu kararlara uyup uymadığını kontrol ettim, uymayan yerleri düzelttirdim ve her değişikliği otomatik testlerle denettim.

Böylece kapsülleme, kalıtım, arayüz ve katmanlı mimarinin derste anlatılan tanımlarını gerçek bir uygulamada neden gerekli olduklarıyla birlikte gördüm. EF Core ile ilişkisel veritabanı tasarımı, DevExpress bileşenleri, Git ve GitHub ile sürüm kontrolü ve yapay zeka API’lerini güvenli biçimde uygulamaya bağlama konularında da deneyim kazandım.

## 7. Kaynaklar

- Proje deposu: [github.com/AliKilic7/KonserSetlist](https://github.com/AliKilic7/KonserSetlist)
- [DevExpress WinForms belgeleri](https://docs.devexpress.com/WindowsForms/7874/winforms-controls)
- [DevExpress ücretsiz deneme sürümü](https://www.devexpress.com/products/try/)
- [Entity Framework Core belgeleri](https://learn.microsoft.com/ef/core)
- [SQLite belgeleri](https://www.sqlite.org/docs.html)
- [Google Gemini API belgeleri](https://ai.google.dev/gemini-api/docs)
- [.NET belgeleri (C#, Windows Forms)](https://learn.microsoft.com/dotnet/)
- [PlantUML (UML ve ER diyagramları)](https://plantuml.com/)
- [GitHub Actions belgeleri](https://docs.github.com/actions)
- Yapay zeka kod yardımcıları: OpenAI Codex, Anthropic Claude
- Nesne Tabanlı Programlama ders notları ve Dönem Projesi Föyü
