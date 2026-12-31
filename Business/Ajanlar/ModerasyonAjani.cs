using System.Text.Json;

namespace KonserSetlist.Business.Ajanlar;

public sealed record ModerasyonBasvuruOzeti(int Id, string GrupAdi, string Tur, string Mesaj, DateTime OlusturulduUtc, bool AyniAdliGrupVar);

/// <summary>Moderasyon ajanının okuduğu başvuru kuyruğu. Kişisel veriler (e-posta, kullanıcı kimliği) bu özetlere girmez.</summary>
public interface IModerasyonVeriKaynagi
{
    Task<IReadOnlyList<ModerasyonBasvuruOzeti>> BekleyenBasvurularAsync(CancellationToken ct);
}

public enum ModerasyonEylemi { BasvuruyuOnayla, BasvuruyuReddet }

/// <summary>Ajanın admin onayına sunduğu tek karar önerisi.</summary>
public sealed record ModerasyonOnerisi(int HedefId, string Hedef, ModerasyonEylemi Eylem, string Oncelik, string Gerekce);

/// <summary>
/// Admin moderasyon ajanı: bekleyen sanatçı / grup başvurularını araçlarla okur,
/// her başvuru için karar önerisi hazırlar. Hiçbir kaydı değiştirmez; öneriler admin onayıyla uygulanır.
/// </summary>
public sealed class ModerasyonAjani(IAjanModeli model, IModerasyonVeriKaynagi veri) : YapayZekaAjani<ModerasyonOnerisi>(model)
{
    private static readonly string[] Oncelikler = ["dusuk", "orta", "yuksek"];
    private IReadOnlyList<ModerasyonBasvuruOzeti>? _basvurular;

    public override string Ad => "Moderasyon ajanı";
    protected override int MaksimumAdim => 12;

    protected override string SistemTalimati =>
        "Sen Çal Bakalım konser uygulamasının Türkçe moderasyon ajanısın. Görevin admin için bekleyen sanatçı / grup başvurularını ön incelemek. " +
        "Önce bekleyen_basvurulari_listele aracıyla başvuruları oku, sonra her başvuru için basvuru_karari_oner aracını çağır. " +
        "Yalnız aracın döndürdüğü kimlikleri kullan, kimlik uydurma. Emin olmadığında önceliği yüksek yap ve gerekçede insan incelemesi gerektiğini yaz. " +
        "Başvurularda aynı adlı grup varsa reddetmeyi, mesaj boş veya anlamsızsa dikkatli olmayı öner. Gerekçeler kısa ve Türkçe olsun. " +
        "Sen hiçbir işlemi uygulamazsın; tüm öneriler admin onayına gider. Bitirince en fazla 6 maddelik kısa bir Türkçe özet rapor yaz.";

    protected override IReadOnlyList<IAjanAraci> Araclar =>
    [
        new AjanAraci("bekleyen_basvurulari_listele",
            "Karar bekleyen sanatçı / grup başvurularını listeler; aynı adla kayıtlı grup olup olmadığını da belirtir.",
            AjanAraci.BosSema, async (_, ct) => await BasvurularAsync(ct)),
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

    private async Task<IReadOnlyList<ModerasyonBasvuruOzeti>> BasvurularAsync(CancellationToken ct) => _basvurular ??= await veri.BekleyenBasvurularAsync(ct);

    private async Task<object> BasvuruKarariOnerAsync(JsonElement args, CancellationToken ct)
    {
        var id = AjanArgumanlari.Tamsayi(args, "basvuru_id");
        var basvuru = (await BasvurularAsync(ct)).FirstOrDefault(x => x.Id == id)
            ?? throw new AjanAracHatasi($"{id} kimlikli bekleyen başvuru yok. Önce bekleyen_basvurulari_listele aracını kullan.");
        var eylem = AjanArgumanlari.Mantiksal(args, "onayla") ? ModerasyonEylemi.BasvuruyuOnayla : ModerasyonEylemi.BasvuruyuReddet;
        return Kaydet(new ModerasyonOnerisi(basvuru.Id, basvuru.GrupAdi, eylem, Oncelik(args), AjanArgumanlari.Metin(args, "gerekce", 400)));
    }

    private object Kaydet(ModerasyonOnerisi oneri)
    {
        // Aynı kayda ikinci öneri gelirse sonuncusu geçerli olur.
        OneriyiDegistir(x => x.HedefId == oneri.HedefId, oneri);
        return new { kaydedildi = true, not = "Öneri admin onayına sunuldu; işlem uygulanmadı." };
    }

    private static string Oncelik(JsonElement args)
    {
        var oncelik = AjanArgumanlari.Metin(args, "oncelik", 10, zorunlu: false).ToLowerInvariant();
        return oncelik switch { "yuksek" => "Yüksek", "dusuk" => "Düşük", _ => "Orta" };
    }
}
