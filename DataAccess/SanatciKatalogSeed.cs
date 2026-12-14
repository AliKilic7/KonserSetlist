using Microsoft.EntityFrameworkCore;
using KonserSetlist.Entities;
using System.Reflection;
using System.Text.Json;

namespace KonserSetlist.DataAccess;

/// <summary>
/// Seed data for the demo repertoire. Duplicate album/single releases are stored once.
/// Verified durations are embedded with their source links and also update existing
/// seeded rows when the application starts.
/// </summary>
internal static class SanatciKatalogSeed
{
    private sealed record Album(string Ad, int Yil, string Sarkilar);
    private sealed record SanatciKatalog(string Ad, string Tur, Album[] Albumler);
    private sealed record SarkiSureKaydi(string artist, string title, int duration, string source);

    private static readonly Lazy<IReadOnlyDictionary<(string Artist, string Title), SarkiSureKaydi>> Sureler = new(YukleSureler);

    private static IReadOnlyDictionary<(string Artist, string Title), SarkiSureKaydi> YukleSureler()
    {
        const string resourceName = "KonserSetlist.DataAccess.SarkiSureleri.json";
        using var stream = typeof(SanatciKatalogSeed).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Şarkı süreleri veri kaynağı bulunamadı: {resourceName}");
        var records = JsonSerializer.Deserialize<List<SarkiSureKaydi>>(stream)
            ?? throw new InvalidOperationException("Şarkı süreleri veri kaynağı okunamadı.");
        return records.ToDictionary(x => (x.artist, x.title));
    }

    private static int SureBul(string artist, string title) =>
        Sureler.Value.TryGetValue((artist, title), out var record)
            ? record.duration
            : throw new InvalidOperationException($"'{artist} - {title}' için doğrulanmış süre kaydı bulunamadı.");

    private static readonly SanatciKatalog[] Kataloglar =
    [
        new("Çilekeş", "Alternatif Rock",
        [
            new("Y.O.K.", 2005, "Kendimden Geriye|Y.O.K.|Çilekeş|Gözaltı|Kürar|Yetmiyor|Körpe|Sorma|Siyah|Yeniden|Kendimden Geriye II"),
            new("Katil Dans", 2008, "Akrep|Diril|Katil Dans|Her Deniz|Kulağakaçan|Hit Dalaşı|Sinir|Bir Ses Yap|Pervazda Tatil"),
            new("Histeri Çalışmaları", 2010, "Tanı|Takla|Hezarfen|Havale|Kafakafesi|Kara Mizah|Röntgen|Askı|Sine|Taç|Neva|Sır")
        ]),
        new("Yüksek Sadakat", "Rock",
        [
            new("Yüksek Sadakat", 2005, "İhtimaller Denizi|Pervane|Kafile|Döneceksin Diye Söz Ver|Denizaltı|Belki Üstümüzden Bir Kuş Geçer|Aklımın İplerini Saldım|Hüzün|Yine De...|İkame"),
            new("Katil & Maktül", 2008, "Aşk Durdukça|Ben Seni Arayamam|Hiçbir Şey Yerini Tutamaz|Haydi Gel İçelim|Babamın Evinde|Savaşçının Yolu|Kara Göründü|Yavaş|Katil & Maktül|İçimde Yağmur"),
            new("Renk Körü", 2011, "Onlar Bizi Dinlerler|Küçük Kral|Sana Aşık Yalnız Ben|Günaydın|Sen Kanma Yarınlara|Son Veda|En Büyük Aşk|Parti Çocuğu|Aşk Herkese Lazım|Otel|Renk Körü"),
            new("IV", 2014, "Tünel|Fener|Aşk Toprağı|Ucuz Roman|Bir|Seninle (Kırmızı)|Beni Bırakma|Sanki|Sonunda|Yürüyorum|Seninle (Mavi)"),
            new("Rengarenk", 2021, "Öksüz Yel (Kırmızı Versiyon)|Rengarenk|Sarışın, Beyaz ve İnce|Beklediğim Ne Varsa Sensin|Terk Ediyor Sesin Beni|Roman|Belki Üstümüzden Bir Kuş Geçer (15. Yıl Versiyon)|Öksüz Yel (Mavi Versiyon)"),
            new("Single", 2011, "Live It Up|Yunus|Yeniköy|Öksüz Yel|Aşk Gelince")
        ]),
        new("maNga", "Alternatif Rock / Nu Metal",
        [
            new("maNga", 2004, "Açılış|Kandırma Kendini|Raptiye Rap Rap|Kapkaç|Bitti Rüya|Bir Kadın Çizeceksin|Kal Yanımda|Yalan|İz Bırakanlar Unutulmaz|Libido|Sakın Bana Söyleme|Dursun Zaman|Mangara|İtildik|Yalan II|Kapanış|Kal Yanımda II"),
            new("Şehr-i Hüzün", 2009, "Gün Doğumu|Beni Benimle Bırak|Dünyanın Sonuna Doğmuşum|Cevapsız Sorular|Evdeki Ses|Her Aşk Ölümü Tadacak|Şehr-i Hüzün|Hayat Bu İşte|Üryan Geldim|Tek Yön Seçtiğin Tüm Yollar|Gecenin Ritmi|Hepsi Bir Nefes|Sessizlik Sona Erdi|Kaçamak Faslı|Alışırım Gözlerimi Kapamaya|Gün Batımı"),
            new("Işıkları Söndürseler Bile", 2014, "Dem|Fazla Aşkı Olan Var mı?|Parti|Hint Kumaşı|Bize Müsaade Ettim|Bir Varmış Bir Yokmuş|Işıkları Söndürseler Bile|En Güzel Şarkım|Gözünü Aç Çocuk|Romantik Şizofren|Eriyorum Nihayete|Yaranmaz Aşık"),
            new("Antroposen 001", 2021, "Holosen|Habil ve Kâbil|Şimdi Göğe Dolduk|Batan Dünyanın Malları|El Aman|Alacaklı Topraklar|Einfach|Mavi Nokta"),
            new("Antroposen 002", 2023, "Antroposen|Mezarlar Yükseldi|Ben|İlk Adım|6000 Years Ago|Fezaya Doğru"),
            new("Single ve EP", 2010, "Fly to Stay Alive|We Could Be the Same|Yine Yeni Yeniden (Yeniden Sev)|Kendi Yolundan Şaşma|Süper Güçlerimiz Var|Zor|Olimpiyat Ateşi|Kırıla Kırıla|Uzun İnce Bir Yoldayım|Kime Anlatsam|Bergüzarım|1000 Parça|Yad Eller|Gel (Bu Son El)")
        ]),
        new("Cin Seddi", "Alternatif Metal",
        [
            new("Her Şeye Evet Diyemem", 2009, "Süslü|Tarihin En Büyük Yalanı|Adım Ne?|Öğret Bana|Hazır mısın?|Kumdan Kaleler|Hayat ve Aşk|Kaç Para?|Gün Doğana Dek|Bu Rüya|Benim Ruhum Cam Bir Ev|Her Şeye Evet Diyemem"),
            new("Single", 2026, "Üfle de Geçsin")
        ]),
        new("Mor ve Ötesi", "Alternatif Rock",
        [
            new("Şehir", 1996, "Sabahın Köründe|Yalnız Şarkı|Uyku|Şehir|Sessizlik|The Faithful Lover|Rüya|Reality|Past|İthaf"),
            new("Bırak Zaman Aksın", 1999, "Son Giden|Şarkıcı Çocuk|Özgürlük|Mucize|Pis|Yeşillik|23|TV'deki Kız|Boşver|Bırakmazlar Yakamı|Çelişki|Beyaz|Ne|Balıklar|Jam"),
            new("Gül Kendine", 2001, "Daha Mutlu Olamam|Doğru Yanlış|Gül Kendine|Hayat|Hep Aynı|Eksik|Orda Durma|Gece|Bazen|Canlı Yayın|Bir / İyi"),
            new("Dünya Yalan Söylüyor", 2004, "Yardım Et|Cambaz|Bir Derdim Var|Re|Sevda Çiçeği|Serseri|Aşk İçinde|Az Çok|Son Deneme|Uyan"),
            new("Büyük Düşler", 2006, "Parti|Kördüğüm|Ayıp Olmaz mı?|Şirket|Küçük Sevgilim|Durma Öyle|Kış Geliyor|Darbe|Saklama|Sonu Belli|Çocuklar ve Hayvanlar|Büyük Düşler"),
            new("Başıbozuk", 2008, "Deli|İddia|Sonbahar"),
            new("Masumiyetin Ziyan Olmaz", 2010, "Korkma|Meksika|Sor|Yorma Kendini|Festus|Araf|Camgezer|Nakba|Kara Kutu|2012|Bisiklet"),
            new("Güneşi Beklerken", 2012, "Güneşi Beklerken|Eski Şarkısı|Oyunbozan|Sana Değmez|Son Sabah|Yağmur, Teşekkürler|Bahar|Gel Söndür Beni|Tamiri Mümkün Kalbinin|Boş Bir Dünya|Mermiler|Denize Doğru"),
            new("Sirenler", 2022, "Adamın Dibi|Dünyaya Bedel|Linç|Canavar|Forsa|Hazinende|Kaptan|Ağrılar|Tünel|İstiklal|Park"),
            new("Single", 2003, "Yaz Yaz Yaz|Güneye Giderken|Savaşa Hiç Gerek Yok|Loveliest Mistake|Dependence Day|Sev Beni|Sultan-ı Yegâh")
        ]),
        new("Model", "Alternatif Rock",
        [
            new("Perili Sirk", 2009, "Açılış|Ego Dağları|Olmaz|Bu Matem Dolu Cennet|Bak Bir Varmış Bir Yokmuş|Ellerinde Ellerim"),
            new("Diğer Masallar", 2011, "Buzdan Şato|Şey... Belki|Değmesin Ellerimiz|Sana Ne|Pembe Mezarlık|Bir Melek Vardı|Benim Tatlı Kanserim|Karadul|Çürüsün Gelinliğim|Makyaj|Yalnızlık Senfonisi|Değmesin Ellerimiz Akustik"),
            new("Levlâ'nın Hikâyesi", 2013, "Ağlamam Zaman Aldı (İnkar)|Bize Susmak Yakışır (Öfke)|Antidepresan Gülümsemesi (Pazarlık)|Levlâ Vazgeçti (Depresyon)|Sen Ona Âşıksın (Kabullenme)|Müzik Kutusu|Kehanet|Ninni|Kuğunun Ağıtı|Sarı Kurdeleler"),
            new("Single", 2012, "Dağılmak İstiyorum|Böyle Akşamlar|Ölürüm Daha İyi")
        ]),
        new("Son Dört", "Alternatif Rock",
        [
            new("Yol Yorgunu", 2012, "Yol Yorgunu|Aşk Değil|Sen Sev|Hoşça Kal|Belki|Yapamam|Yok|Engel|Bu Hikâye Bitti"),
            new("Single", 2023, "Yine Gel (Akustik)|Cevap|Veda|Yol|Boyun Eğme")
        ]),
        new("Pilli Bebek", "Alternatif Rock",
        [
            new("Uyandırmadan", 2000, "Açılsın Gözlerin|Hilal'in Şarkısı|Malabadi Köprüsü|Berrak|Kara Diller|Yoluna Baş Koy|Kedi|Siyah Beyaz|Sakarya|Fotoğraf"),
            new("Olsun", 2007, "Anlıyorum|Bak|Eylül Akşamı|Uzun Geceler|Olan Biten|Rahat|Olsun|Halvet|Gündüz Yüzlü Kız|Beyhude"),
            new("Tuhaf Temaslar · Behzat Ç. Dizi ve Film Müzikleri", 2012, "Delilik|Kırmızı|Sayende|Kızım|Eylül Akşamı|Berrak|Sabbah|Nefes|Uzun Geceler|Haram Geceler|Olsun|Efe|Rahat Versiyon|Ellanie|Kabus|Ankara Günleri|Ben Kolsuz|Kale"),
            new("Single", 2013, "Özgürlük"),
            new("Single", 2016, "Bu Biçim|Çoğu Zaman|Bu Sen Misin|Kızıl Gerdan|Mavi Sahne"),
            new("Kuduz Düğünü", 2024, "Eski Dost|Ballad|Derin Aksiyon|Budur|Ercüment Ev Parti|Günler Geceler|Bar|Kurtuluş Parkı|Kılıç-Kurşun-Petrol|Günaydın Aymadı|İnce İnce|Ofis Halleri|Taksi Takip Sistemi|Hicaz Kubbe|Topuk|Kristal Patlama|Yalan Koridoru|Kaldırımdan Yansıyan Yeşil Işık|T43|Erguvan Şenliği"),
            new("Ankara Yanıyor Behzat Ç. Film Müzikleri", 2024, "Zehirli Tüf Tüf|70'ler Tadında|Şüpheli Parti|Hareket|Hazırlık ve Direniş|Anlaşma|Büyükler Restleşiyor|Yazılı Duvarlar|Koridor|Tüplü ve Öfkeli|Kafe Eylül Akşamı|Gayri Meşru Limanı|Şiirler ve Duvarlar|Mağosa'ya Doğru|Kumarhane|Dürüst ve Korkusuz|Rus ve Ceza|Geçmişe Kesilen Ceza|Ankara Yanıyor")
        ]),
        new("Cem Köksal", "Neoklasik Metal / Rock",
        [
            new("...Just Set Me Free!!", 2005, "Set Me Free!!|Blood on Blood (Intro)|Blood on Blood|Winding Road|Ruthless|Dreams|Men Made of Iron!|Earthquake, Part I|Earthquake, Part II|For Amadeus|Violin Concerto No I in Db-Minor|Life|Kalbim Bomboş"),
            new("Siyah Beyaz Masallar", 2007, "Uyanış|Ev|Dışarıda|Oyun|Haset|Masal|Tutku|Kaçış|Veda|Valse a Rosenthal"),
            new("Vigilante / Episode One", 2011, "Awakened One|Don Quixote|Stalkers in the Night|Aşkına Elveda|Var Olmazsan")
        ]),
        new("Sakin", "Alternatif Rock",
        [
            new("Hayat", 2008, "Kor Bir Ay|İkarus Başarsa|Laleler Beyaz|Bir Ses|Edepsiz Komedya|Bu Defa|Denek Hayatım|Yağmur Güncesi|Kırmızı Oda|Dönsün|Sentetik Sezar")
        ])
    ];

    public static void Ekle(KonserDbContext db)
    {
        foreach (var katalog in Kataloglar)
        {
            var sanatci = db.Sanatcilar.SingleOrDefault(x => x.Ad == katalog.Ad);
            if (sanatci is null)
            {
                sanatci = new Sanatci { Ad = katalog.Ad, Tur = katalog.Tur, Biyografi = "Demo repertuvar kataloğu." };
                db.Sanatcilar.Add(sanatci);
                db.SaveChanges();
            }

            var mevcutSarkilar = db.Sarkilar
                .Where(x => x.SanatciId == sanatci.Id)
                .ToDictionary(x => x.Ad, StringComparer.OrdinalIgnoreCase);

            foreach (var album in katalog.Albumler)
            foreach (var baslik in album.Sarkilar.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var sure = SureBul(katalog.Ad, baslik);
                if (mevcutSarkilar.TryGetValue(baslik, out var mevcut))
                {
                    if (mevcut.SureSaniye != sure) mevcut.SureSaniye = sure;
                    continue;
                }

                Sarki sarki = CoverBilgisi.TryGetValue((katalog.Ad, baslik), out var cover)
                    ? new CoverSarki
                    {
                        Ad = baslik, SureSaniye = sure, Tur = sanatci.Tur, SanatciId = sanatci.Id,
                        OrijinalSanatci = cover, DuzenlemeNotu = "Yayımlanmış cover kaydı"
                    }
                    : new OrijinalSarki
                    {
                        Ad = baslik, SureSaniye = sure, Tur = sanatci.Tur, SanatciId = sanatci.Id,
                        AlbumAdi = album.Ad, CikisYili = album.Yil
                    };
                db.Sarkilar.Add(sarki);
                mevcutSarkilar.Add(baslik, sarki);
            }

            db.SaveChanges();
        }
    }

    private static readonly Dictionary<(string Sanatci, string Sarki), string> CoverBilgisi = new()
    {
        [("Pilli Bebek", "Malabadi Köprüsü")] = "Selçuk Alagöz",
        [("Model", "Bak Bir Varmış Bir Yokmuş")] = "Andre Tabet / Fecri Ebcioğlu",
        [("Mor ve Ötesi", "Yaz Yaz Yaz")] = "Ajda Pekkan",
        [("Yüksek Sadakat", "Yeniköy")] = "Feridun Düzağaç",
        [("Cem Köksal", "Valse a Rosenthal")] = "Geisela Reinhardt"
    };
}
