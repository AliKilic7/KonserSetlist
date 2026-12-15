# Konser Setlist: ürün karşılaştırması ve fırsatlar

**İnceleme tarihi:** 15 Aralık 2026  
**Kapsam:** Ürünlerin herkese açık resmî sayfalarında anlatılan özellikler. Bu, tüm rakipleri kapsayan pazar araştırması değildir; özelliklerin her plan/ülkede bulunması ayrıca doğrulanmalıdır.

## Kısa sonuç

Konser Setlist'in ayırt edici noktası, konser başına yüklenen bilet seri numaralarıyla oy hakkını doğrulaması ve sanatçıya oy limitini, eşitlik kuralını ve şarkı elemesini yönetme imkânı vermesidir. İncelenen ürünler içinde benzer canlı seyirci oylaması Stage Friend'de de var. Orada seyirciler konser bağlantısını telefonda açıp uygulama veya hesap oluşturmadan oy verebiliyor; sanatçı oylama listesini belirleyebiliyor, şarkı isteğini açabiliyor ve çalınmış şarkının oylarını sıfırlayabiliyor ([Stage Friend: seyirci oylaması](https://stagefriend.app/guide/audience/audience-voting)).

En büyük ürün açığı ekran tasarımı değil, **seyircinin kendi telefonundan web üzerinden katılamaması**. Mevcut WinForms istemcisi ve yerel SQLite veritabanı tek bilgisayardaki demo/işletim için uygundur. Bir salondaki telefonlardan eş zamanlı oy toplamak, dışarıdan erişilen merkezî API, merkezi veritabanı ve gerçek bilet sağlayıcısında doğrulama gerektirir. Bu, yerel uygulamaya yalnızca bir QR kod ekleyerek güvenli biçimde tamamlanamaz.

## Özellik karşılaştırması

| Ürün | Resmî sayfada öne çıkan kullanım | Konser Setlist ile fark |
|---|---|---|
| [Stage Friend](https://stagefriend.app/guide/audience/audience-voting) | Seyirci telefon tarayıcısından bağlantıyla oy verir; hesap/uygulama gerekmez. Sanatçı oylama şarkılarını belirleyebilir, isteğe bağlı şarkı isteği alabilir, canlı oy sırasını görebilir ve çalınan şarkının oylarını sıfırlayabilir. | Bizim uygulamada bilet seri numarasıyla hak kontrolü ve tek biletle oy kilidi var; herkese açık mobil oylama bağlantısı, istek moderasyonu ve performans sırasında oy turu sıfırlama yok. |
| [Stage Friend ürün sayfası](https://stagefriend.app/index.html) | Aynı setlisti grup üyeleriyle eşitleme, sahne görünümü, herkese açık konser sayfası, mobil/web/masaüstü kullanım ve seyirci istatistikleri sunuyor. | Bizim ürün tek Windows masaüstü uygulaması; eş zamanlı grup ekranı ve seyirciye açık konser sayfası yok. Bilet/oy tekilleştirmesi ise bizim mevcut modelimizin güçlü tarafı. |
| [STH](https://sthapp.com/welcome) | Takvim ve prova planı; süre, tempo, söz ve nota içeren repertuvar; tablo dosyasından katalog içe aktarma; sürükle-bırak setlist; ekip rolleri, görev listeleri ve istek analitiği. | Bizde konser ve şarkı süresi, CSV bilet kapısı, AI sıralaması ve setlist çıktısı var; BPM/sahne notları, ekip üyeliği/izinleri ve etkinlik görev listesi yok. |
| [Setlist Helper](https://www.setlisthelper.com/Help) | Telefon/tablet/web desteği; şarkı ve söz yönetimi, etiketleme, setlist düzenleme/paylaşma, prova araçları ve yedekleme/eşitleme. | Bizde seyirci oyu ve bilet işlemi konser akışına bağlı; müzisyenlere yönelik söz/akor kitabı, pedal ve çok cihaz eşitlemesi yok. |
| [setlist.fm](https://www.setlist.fm/about) | Hayranların konserlerde gerçekten çalınan şarkı listelerini ekleyip düzenlediği ortak bir arşiv. Yeni/eksik setlist eklemek için hesap gerekiyor. | Bizim ürün konser başlamadan önce biletli seyirciden oy topluyor ve sanatçının o konser için karar vermesine yardım ediyor; gerçekleşmiş konser arşivi/topluluk katkısı yok. |

## Eklenmeye değer fırsatlar

### 1. Mobil seyirci katılımı — ürünün canlıya çıkış ön koşulu

Sanatçı panelindeki konser için QR/link üret; seyirci telefon tarayıcısından etkinliğe girsin. Bilet sağlayıcısı veya organizatör API'si seri numarasını ve etkinliğe giriş/iptal durumunu merkezî API'de doğrulasın. Oy hakkını sunucu tarafında tek işlemle tüket; QR adresinin kendisi bilet veya oy yetkisi olmasın.

**Teknik sonuç:** Bu özellik yerel SQLite/WinForms sınırında tamamlanamaz. Önce merkezi HTTPS API, sunucu veritabanı, kimlik/rol modeli, rate limiting, loglama ve sağlayıcı doğrulama sözleşmesi gerekir. Bu sınırlar kurulmadan QR'ı sadece mevcut masaüstü penceresine bağlamak sahte bir canlı kullanım deneyimi yaratır.

### 2. Moderasyonlu şarkı isteği

Seyirciler yalnızca katalogda olmayan bir parça isteği gönderebilsin; istek sanatçı onaylamadan oylamaya katılmasın. Aynı isteği birleştir, gerekirse sanatçı uygun repertuvara eklesin. Böylece serbest metin spam'i veya konser için uygun olmayan parçalar otomatik setlist adayı olmaz. Bu akış da mobil/API katmanından sonra gelmeli.

### 3. Sahne kullanım modu ve oy turu

Konser sırasında büyük, uzaktan okunabilir “şimdi çalınan / sıradaki” görünümü; “çalındı” eylemiyle parçayı işaretleme; sanatçı ayarı açıksa o parçanın mevcut tur oylarını sıfırlama. Eski oyları geçmiş olarak saklayıp yeni turu ayrı saymak gerekir; mevcut oyları silerek sıfırlama yapılmamalı.

### 4. Grup/ekip çalışma alanı

Şarkı başına tempo (BPM), ton, sahne notu ve hazırlık durumu; konser başına ses kontrolü/ekipman kontrol listesi; grup üyesi için görüntüleyici/düzenleyici rolleri. Bu, masaüstü setlist yönetimini sahneye daha kullanışlı kılar ama mobil eşitlemeden bağımsız olarak sonraki aşamadır.

## Önerilen sıra

1. **Önce canlı ürün mimarisi:** API ve merkezî veri deposu için karar; bilet sağlayıcısı/organizatör doğrulamasının yetkileri ve erişim yöntemi.
2. **Ardından mobil web seyirci akışı:** QR ile konseri bulma, bilet doğrulama, tekil oy ve seyirciye kalan oy hakkı/başarı bildirimi.
3. **Sanatçı canlı paneli:** anlık oylar, aday eleme, setlist kesinleştirme, çalındı işareti ve oy turu geçmişi.
4. **İstek ve ekip özellikleri:** moderasyonlu parça talebi, ekip izinleri ve sahne notları.

## Marka ve karşılaştırma notu

Bu inceleme ürün özelliklerini kendi sözcükleriyle özetler; başka ürünlerin ekran görüntülerini, logolarını, metinlerini veya marka görünümünü kopyalamaz. Ürün karşılaştırması yayımlanacaksa her iddia kaynağa bağlanmalı, inceleme tarihi belirtilmeli ve plan/ülkeye göre değişebilecek özellikler yeniden kontrol edilmelidir.
