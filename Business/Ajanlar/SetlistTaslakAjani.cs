using System.Text.Json;
using KonserSetlist.Entities;

namespace KonserSetlist.Business.Ajanlar;

public sealed record SetlistTaslakSarkisi(int SarkiId, string Ad, string Sure, int Oy, string Neden);
public sealed record SetlistTaslagi(IReadOnlyList<SetlistTaslakSarkisi> Sarkilar, int ToplamSaniye, string ToplamSure, string Ozet);

/// <summary>
/// Setlist taslak ajanı: konser bilgisini, seyirci oylarını ve repertuvarı araçlarla okur, süreyi hesaplar ve
/// sahne sırasıyla bir setlist taslağı önerir. Taslak kurallara uymazsa araç hatayı ajana geri verir, ajan düzeltir.
/// Taslak kaydedilmez; sanatçı uygun görürse kendi seçimleriyle uygular.
/// </summary>
public sealed class SetlistTaslakAjani : YapayZekaAjani<SetlistTaslagi>
{
    private readonly Konser _konser;
    private readonly IReadOnlyList<SetlistAdayi> _adaylar;
    private readonly Dictionary<int, SetlistAdayi> _adayKimlikleri;

    public SetlistTaslakAjani(IAjanModeli model, Konser konser, IReadOnlyList<SetlistAdayi> adaylar) : base(model)
    {
        _konser = konser ?? throw new ArgumentNullException(nameof(konser));
        _adaylar = adaylar ?? throw new ArgumentNullException(nameof(adaylar));
        _adayKimlikleri = adaylar.ToDictionary(x => x.Sarki.Id);
    }

    public override string Ad => "Setlist taslak ajanı";

    protected override string SistemTalimati =>
        "Sen Çal Bakalım uygulamasında bir grubun Türkçe setlist ajanısın. Görevin seyirci oylarına ve repertuvara bakarak " +
        "konser için sahne sırasıyla bir setlist taslağı hazırlamak. Önce konser_bilgisi ve oy_siralamasi araçlarını kullan. " +
        "Seyircinin en çok oy verdiği parçaları öncelikle al; sanatçının setlistten çıkardığı (dahil=false) parçaları asla seçme. " +
        "Konserin şarkı limitini aşma. Oy eşitliğinde geçmiş konser oylarına bak. Düşük oylu bir parçayı yalnız akış için gerçekten gerekliyse ekle ve nedenini yaz. " +
        "sure_hesapla ile toplam süreyi kontrol et. Sonra güçlü bir açılış, enerji geçişleri ve etkili bir kapanış olacak şekilde sırala ve " +
        "setlist_taslagi_oner aracını çağır. Araç hata dönerse düzeltip tekrar çağır. Şarkı uydurma, yalnız araçlardan gelen kimlikleri kullan. " +
        "Son olarak 3-5 maddelik kısa Türkçe rapor yaz: neyi neden seçtin, toplam süre, oylardan saptığın yer varsa nedeni.";

    protected override IReadOnlyList<IAjanAraci> Araclar =>
    [
        new AjanAraci("konser_bilgisi", "Seçili konserin adını, mekanını, tarihini, şarkı limitini ve eşit oy kuralını döndürür.",
            AjanAraci.BosSema, (_, _) => Task.FromResult<object>(new
            {
                ad = _konser.KonserAdi,
                mekan = _konser.Mekan,
                tarih = _konser.KonserTarihi.ToString("yyyy-MM-dd HH:mm"),
                sarkiLimiti = _konser.MaxSetlistSarkiSayisi,
                esitOylarinTamamiDahilMi = _konser.EsitOylarinTamaminiDahilEt,
                repertuvarSarkiSayisi = _adaylar.Count,
                toplamOy = _adaylar.Sum(x => x.Oy)
            })),
        new AjanAraci("oy_siralamasi", "Repertuvardaki tüm şarkıları bu konserin oylarına göre sıralı döndürür: kimlik, ad, tür, kayıt tipi, süre, bu konserdeki oy, geçmiş konser oyu ve sanatçının dahil tercihi.",
            AjanAraci.BosSema, (_, _) => Task.FromResult<object>(_adaylar.Select((x, i) => new
            {
                sira = i + 1,
                id = x.Sarki.Id,
                ad = x.Sarki.Ad,
                tur = x.Sarki.Tur,
                tip = x.Sarki is CoverSarki ? "cover" : "orijinal",
                sure = x.Sarki.SureFormatliGetir(),
                sureSaniye = x.Sarki.SureSaniye,
                oy = x.Oy,
                gecmisOy = x.GecmisOy,
                dahil = x.Dahil
            }).ToList())),
        new AjanAraci("sure_hesapla", "Verilen şarkı kimliklerinin toplam süresini ve konser limitine uyup uymadığını hesaplar.",
            new
            {
                type = "object",
                properties = new { sarki_idleri = new { type = "array", items = new { type = "integer" } } },
                required = new[] { "sarki_idleri" }
            },
            (args, _) => Task.FromResult(SureHesapla(args))),
        new AjanAraci("setlist_taslagi_oner", "Sahne sırasına dizilmiş setlist taslağını sanatçının onayına sunar. Setlisti değiştirmez veya kesinleştirmez.",
            new
            {
                type = "object",
                properties = new
                {
                    sarkilar = new
                    {
                        type = "array",
                        description = "Sahne sırasına göre şarkılar",
                        items = new
                        {
                            type = "object",
                            properties = new { id = new { type = "integer" }, neden = new { type = "string", description = "Bu sıradaki yerinin kısa Türkçe nedeni" } },
                            required = new[] { "id", "neden" }
                        }
                    },
                    ozet = new { type = "string", description = "Taslağın tek cümlelik Türkçe özeti" }
                },
                required = new[] { "sarkilar", "ozet" }
            },
            (args, _) => Task.FromResult(TaslakOner(args)))
    ];

    private object SureHesapla(JsonElement args)
    {
        var idler = IdleriOku(args, "sarki_idleri");
        var bilinmeyen = idler.Where(id => !_adayKimlikleri.ContainsKey(id)).ToList();
        var sarkilar = idler.Where(_adayKimlikleri.ContainsKey).Distinct().Select(id => _adayKimlikleri[id].Sarki).ToList();
        var toplam = SetlistSureHesaplayici.ToplamSaniye(sarkilar);
        return new
        {
            sarkiSayisi = sarkilar.Count,
            toplamSaniye = toplam,
            toplamSure = SetlistSureHesaplayici.Formatla(toplam),
            limitIcindeMi = sarkilar.Count <= _konser.MaxSetlistSarkiSayisi,
            sarkiLimiti = _konser.MaxSetlistSarkiSayisi,
            bilinmeyenKimlikler = bilinmeyen
        };
    }

    private object TaslakOner(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty("sarkilar", out var dizi) || dizi.ValueKind != JsonValueKind.Array)
            throw new AjanAracHatasi("'sarkilar' dizi olarak verilmeli.");
        var secimler = dizi.EnumerateArray().Select(x => (Id: AjanArgumanlari.Tamsayi(x, "id"), Neden: AjanArgumanlari.Metin(x, "neden", 240, zorunlu: false))).ToList();
        if (secimler.Count == 0) throw new AjanAracHatasi("Taslak en az bir şarkı içermeli.");
        if (secimler.Count > _konser.MaxSetlistSarkiSayisi)
            throw new AjanAracHatasi($"Taslak {secimler.Count} şarkı içeriyor; konser limiti {_konser.MaxSetlistSarkiSayisi}.");
        var tekrar = secimler.GroupBy(x => x.Id).FirstOrDefault(g => g.Count() > 1);
        if (tekrar is not null) throw new AjanAracHatasi($"{tekrar.Key} kimlikli şarkı birden fazla kez seçildi.");
        var bilinmeyen = secimler.FirstOrDefault(x => !_adayKimlikleri.ContainsKey(x.Id));
        if (bilinmeyen != default) throw new AjanAracHatasi($"{bilinmeyen.Id} kimlikli şarkı bu grubun repertuvarında yok.");
        var cikarilan = secimler.FirstOrDefault(x => !_adayKimlikleri[x.Id].Dahil);
        if (cikarilan != default) throw new AjanAracHatasi($"'{_adayKimlikleri[cikarilan.Id].Sarki.Ad}' sanatçı tarafından setlistten çıkarılmış; seçilemez.");

        var sarkilar = secimler.Select(x =>
        {
            var aday = _adayKimlikleri[x.Id];
            return new SetlistTaslakSarkisi(aday.Sarki.Id, aday.Sarki.Ad, aday.Sarki.SureFormatliGetir(), aday.Oy, x.Neden);
        }).ToList();
        var toplam = SetlistSureHesaplayici.ToplamSaniye(secimler.Select(x => _adayKimlikleri[x.Id].Sarki));
        OneriyiDegistir(_ => true, new SetlistTaslagi(sarkilar, toplam, SetlistSureHesaplayici.Formatla(toplam), AjanArgumanlari.Metin(args, "ozet", 400, zorunlu: false)));
        return new { kaydedildi = true, sarkiSayisi = sarkilar.Count, toplamSure = SetlistSureHesaplayici.Formatla(toplam), not = "Taslak sanatçının onayına sunuldu; setlist değiştirilmedi." };
    }

    private static List<int> IdleriOku(JsonElement args, string ad)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(ad, out var dizi) || dizi.ValueKind != JsonValueKind.Array)
            throw new AjanAracHatasi($"'{ad}' tam sayı dizisi olarak verilmeli.");
        return dizi.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out var id) ? id
            : throw new AjanAracHatasi($"'{ad}' yalnız tam sayı içermeli.")).ToList();
    }
}
