using System.Text.Json;

namespace KonserSetlist.Business.Ajanlar;

public sealed record ModerasyonVideoOzeti(int Id, string Baslik, string Konser, string Sanatci, string AiRisk, string AiGerekce, DateTime YuklenmeUtc, int AcikSikayetSayisi);
public sealed record ModerasyonSikayetOzeti(int Id, int VideoId, string VideoBasligi, string VideoDurumu, string Neden, DateTime OlusturulduUtc);
public sealed record ModerasyonBasvuruOzeti(int Id, string GrupAdi, string Tur, string Mesaj, DateTime OlusturulduUtc, bool AyniAdliGrupVar);

/// <summary>Moderasyon ajanının okuduğu kuyruklar. Kişisel veriler (e-posta, kullanıcı kimliği) bu özetlere girmez.</summary>
public interface IModerasyonVeriKaynagi
{
    Task<IReadOnlyList<ModerasyonVideoOzeti>> BekleyenVideolarAsync(CancellationToken ct);
    Task<IReadOnlyList<ModerasyonSikayetOzeti>> AcikSikayetlerAsync(CancellationToken ct);
    Task<IReadOnlyList<ModerasyonBasvuruOzeti>> BekleyenBasvurularAsync(CancellationToken ct);
}

public enum ModerasyonEylemi { VideoyuOnayla, VideoyuReddet, SikayetiKapat, SikayetIleVideoyuKaldir, BasvuruyuOnayla, BasvuruyuReddet }
public enum ModerasyonKuyrugu { Video, Sikayet, Basvuru }

/// <summary>Ajanın admin onayına sunduğu tek karar önerisi.</summary>
public sealed record ModerasyonOnerisi(ModerasyonKuyrugu Kuyruk, int HedefId, string Hedef, ModerasyonEylemi Eylem, string Oncelik, string Gerekce);

/// <summary>
/// Admin moderasyon ajanı: bekleyen videoları, açık şikayetleri ve sanatçı / grup başvurularını araçlarla okur,
/// her kayıt için karar önerisi hazırlar. Hiçbir kaydı değiştirmez; öneriler admin onayıyla uygulanır.
/// </summary>
public sealed class ModerasyonAjani(IAjanModeli model, IModerasyonVeriKaynagi veri) : YapayZekaAjani<ModerasyonOnerisi>(model)
{
    private static readonly string[] Oncelikler = ["dusuk", "orta", "yuksek"];
    private IReadOnlyList<ModerasyonVideoOzeti>? _videolar;
    private IReadOnlyList<ModerasyonSikayetOzeti>? _sikayetler;
    private IReadOnlyList<ModerasyonBasvuruOzeti>? _basvurular;

    public override string Ad => "Moderasyon ajanı";
    protected override int MaksimumAdim => 12;

    protected override string SistemTalimati =>
        "Sen Çal Bakalım konser topluluğunun Türkçe moderasyon ajanısın. Görevin admin için bekleyen işleri ön incelemek. " +
        "Önce araçlarla bekleyen videoları, açık şikayetleri ve sanatçı / grup başvurularını oku. Sonra her kayıt için uygun " +
        "öneri aracını çağır: video_karari_oner, sikayet_karari_oner, basvuru_karari_oner. Yalnız araçların döndürdüğü kimlikleri kullan, " +
        "kimlik uydurma. AI ön incelemesi yüksek riskli, açık şikayeti olan veya konserle ilgisiz görünen videolarda reddetmeyi; düşük riskli, " +
        "şikayetsiz ve konserle ilgili videolarda onaylamayı öner. Emin olmadığında önceliği yüksek yap ve gerekçede insan incelemesi gerektiğini yaz. " +
        "Başvurularda aynı adlı grup varsa reddetmeyi, mesaj boş veya anlamsızsa dikkatli olmayı öner. Gerekçeler kısa ve Türkçe olsun. " +
        "Sen hiçbir işlemi uygulamazsın; tüm öneriler admin onayına gider. Bitirince en fazla 6 maddelik kısa bir Türkçe özet rapor yaz.";

    protected override IReadOnlyList<IAjanAraci> Araclar =>
    [
        new AjanAraci("bekleyen_videolari_listele",
            "Admin incelemesi bekleyen topluluk videolarını AI risk seviyesi, AI gerekçesi ve açık şikayet sayısıyla listeler.",
            AjanAraci.BosSema, async (_, ct) => await VideolarAsync(ct)),
        new AjanAraci("acik_sikayetleri_listele",
            "Henüz incelenmemiş video şikayetlerini (şikayet kimliği, video kimliği, neden) listeler. Şikayet edenin kimliği verilmez.",
            AjanAraci.BosSema, async (_, ct) => await SikayetlerAsync(ct)),
        new AjanAraci("bekleyen_basvurulari_listele",
            "Karar bekleyen sanatçı / grup başvurularını listeler; aynı adla kayıtlı grup olup olmadığını da belirtir.",
            AjanAraci.BosSema, async (_, ct) => await BasvurularAsync(ct)),
        new AjanAraci("video_karari_oner",
            "Bekleyen bir video için admin onayına sunulacak karar önerisi kaydeder. Videoyu değiştirmez.",
            new
            {
                type = "object",
                properties = new
                {
                    video_id = new { type = "integer", description = "bekleyen_videolari_listele çıktısındaki video kimliği" },
                    karar = new { type = "string", @enum = new[] { "onayla", "reddet" } },
                    oncelik = new { type = "string", @enum = Oncelikler, description = "Adminin bu kaydı ne kadar acil incelemesi gerektiği" },
                    gerekce = new { type = "string", description = "Türkçe kısa gerekçe" }
                },
                required = new[] { "video_id", "karar", "oncelik", "gerekce" }
            },
            async (args, ct) => await VideoKarariOnerAsync(args, ct)),
        new AjanAraci("sikayet_karari_oner",
            "Açık bir şikayet için öneri kaydeder: videoyu kaldırmak veya şikayeti incelendi olarak kapatmak. Kaydı değiştirmez.",
            new
            {
                type = "object",
                properties = new
                {
                    sikayet_id = new { type = "integer" },
                    videoyu_kaldir = new { type = "boolean" },
                    oncelik = new { type = "string", @enum = Oncelikler },
                    gerekce = new { type = "string" }
                },
                required = new[] { "sikayet_id", "videoyu_kaldir", "oncelik", "gerekce" }
            },
            async (args, ct) => await SikayetKarariOnerAsync(args, ct)),
        new AjanAraci("basvuru_karari_oner",
            "Bekleyen bir sanatçı / grup başvurusu için onay veya ret önerisi kaydeder. Başvuruyu değiştirmez.",
            new
            {
                type = "object",
                properties = new
                {
                    basvuru_id = new { type = "integer" },
                    onayla = new { type = "boolean" },
                    oncelik = new { type = "string", @enum = Oncelikler },
                    gerekce = new { type = "string" }
                },
                required = new[] { "basvuru_id", "onayla", "oncelik", "gerekce" }
            },
            async (args, ct) => await BasvuruKarariOnerAsync(args, ct))
    ];

    private async Task<IReadOnlyList<ModerasyonVideoOzeti>> VideolarAsync(CancellationToken ct) => _videolar ??= await veri.BekleyenVideolarAsync(ct);
    private async Task<IReadOnlyList<ModerasyonSikayetOzeti>> SikayetlerAsync(CancellationToken ct) => _sikayetler ??= await veri.AcikSikayetlerAsync(ct);
    private async Task<IReadOnlyList<ModerasyonBasvuruOzeti>> BasvurularAsync(CancellationToken ct) => _basvurular ??= await veri.BekleyenBasvurularAsync(ct);

    private async Task<object> VideoKarariOnerAsync(JsonElement args, CancellationToken ct)
    {
        var id = AjanArgumanlari.Tamsayi(args, "video_id");
        var video = (await VideolarAsync(ct)).FirstOrDefault(x => x.Id == id)
            ?? throw new AjanAracHatasi($"{id} kimlikli bekleyen video yok. Önce bekleyen_videolari_listele aracını kullan.");
        var karar = AjanArgumanlari.Metin(args, "karar", 20).ToLowerInvariant();
        var eylem = karar switch
        {
            "onayla" => ModerasyonEylemi.VideoyuOnayla,
            "reddet" => ModerasyonEylemi.VideoyuReddet,
            _ => throw new AjanAracHatasi("karar 'onayla' veya 'reddet' olmalı.")
        };
        return Kaydet(new ModerasyonOnerisi(ModerasyonKuyrugu.Video, video.Id, video.Baslik, eylem, Oncelik(args), AjanArgumanlari.Metin(args, "gerekce", 400)));
    }

    private async Task<object> SikayetKarariOnerAsync(JsonElement args, CancellationToken ct)
    {
        var id = AjanArgumanlari.Tamsayi(args, "sikayet_id");
        var sikayet = (await SikayetlerAsync(ct)).FirstOrDefault(x => x.Id == id)
            ?? throw new AjanAracHatasi($"{id} kimlikli açık şikayet yok. Önce acik_sikayetleri_listele aracını kullan.");
        var eylem = AjanArgumanlari.Mantiksal(args, "videoyu_kaldir") ? ModerasyonEylemi.SikayetIleVideoyuKaldir : ModerasyonEylemi.SikayetiKapat;
        return Kaydet(new ModerasyonOnerisi(ModerasyonKuyrugu.Sikayet, sikayet.Id, $"{sikayet.VideoBasligi} (video #{sikayet.VideoId})", eylem, Oncelik(args), AjanArgumanlari.Metin(args, "gerekce", 400)));
    }

    private async Task<object> BasvuruKarariOnerAsync(JsonElement args, CancellationToken ct)
    {
        var id = AjanArgumanlari.Tamsayi(args, "basvuru_id");
        var basvuru = (await BasvurularAsync(ct)).FirstOrDefault(x => x.Id == id)
            ?? throw new AjanAracHatasi($"{id} kimlikli bekleyen başvuru yok. Önce bekleyen_basvurulari_listele aracını kullan.");
        var eylem = AjanArgumanlari.Mantiksal(args, "onayla") ? ModerasyonEylemi.BasvuruyuOnayla : ModerasyonEylemi.BasvuruyuReddet;
        return Kaydet(new ModerasyonOnerisi(ModerasyonKuyrugu.Basvuru, basvuru.Id, basvuru.GrupAdi, eylem, Oncelik(args), AjanArgumanlari.Metin(args, "gerekce", 400)));
    }

    private object Kaydet(ModerasyonOnerisi oneri)
    {
        // Aynı kayda ikinci öneri gelirse sonuncusu geçerli olur.
        OneriyiDegistir(x => x.Kuyruk == oneri.Kuyruk && x.HedefId == oneri.HedefId, oneri);
        return new { kaydedildi = true, not = "Öneri admin onayına sunuldu; işlem uygulanmadı." };
    }

    private static string Oncelik(JsonElement args)
    {
        var oncelik = AjanArgumanlari.Metin(args, "oncelik", 10, zorunlu: false).ToLowerInvariant();
        return oncelik switch { "yuksek" => "Yüksek", "dusuk" => "Düşük", _ => "Orta" };
    }
}
