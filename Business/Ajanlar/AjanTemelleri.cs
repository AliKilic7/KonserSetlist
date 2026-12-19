using System.Text.Json;
using System.Text.Json.Nodes;

namespace KonserSetlist.Business.Ajanlar;

/// <summary>Modelin bir adımda istediği araç çağrısı.</summary>
public sealed record AjanAracCagrisi(string Ad, JsonElement Argumanlar, string? Kimlik = null);

/// <summary>Bir araç çağrısının sonucu; model bir sonraki adımda bunu okur.</summary>
public sealed record AjanAracSonucu(string Ad, object Sonuc, string? Kimlik = null);

/// <summary>Modelin tek adımlık yanıtı: ya araç çağrıları ya son metin ya da hata.</summary>
public sealed record AjanModelYaniti(
    string? SonMetin,
    IReadOnlyList<AjanAracCagrisi> AracCagrilari,
    JsonNode? HamIcerik = null,
    string? Hata = null)
{
    public static AjanModelYaniti HataIle(string mesaj) => new(null, [], null, mesaj);
    public static AjanModelYaniti Metin(string metin) => new(metin, []);
}

/// <summary>Ajan konuşmasındaki tek tur: görev metni, model yanıtı veya araç sonuçları.</summary>
public sealed record AjanTuru(string? KullaniciMetni, AjanModelYaniti? ModelYaniti, IReadOnlyList<AjanAracSonucu>? AracSonuclari)
{
    public static AjanTuru Gorev(string metin) => new(metin, null, null);
    public static AjanTuru Model(AjanModelYaniti yanit) => new(null, yanit, null);
    public static AjanTuru Sonuclar(IReadOnlyList<AjanAracSonucu> sonuclar) => new(null, null, sonuclar);
}

/// <summary>Ajanın kullanabileceği bir araç. Okuma araçları veri döndürür, öneri araçları yalnız öneri kaydeder.</summary>
public interface IAjanAraci
{
    string Ad { get; }
    string Aciklama { get; }
    /// <summary>Gemini functionDeclarations biçiminde JSON şeması (OpenAPI alt kümesi).</summary>
    object ParametreSemasi { get; }
    Task<object> CalistirAsync(JsonElement argumanlar, CancellationToken ct);
}

/// <summary>Araç çağırabilen dil modeli. Gerçek uygulama Gemini'dir; testlerde senaryolu model kullanılır.</summary>
public interface IAjanModeli
{
    Task<AjanModelYaniti> SiradakiAdimAsync(string sistemTalimati, IReadOnlyList<AjanTuru> gecmis, IReadOnlyList<IAjanAraci> araclar, CancellationToken ct);
}

/// <summary>Aracın modele açıklanabilir biçimde reddettiği girdi (ör. var olmayan kimlik).</summary>
public sealed class AjanAracHatasi(string mesaj) : Exception(mesaj);

/// <summary>Temsilci (delegate) ile tanımlanan basit araç.</summary>
public sealed class AjanAraci(string ad, string aciklama, object parametreSemasi, Func<JsonElement, CancellationToken, Task<object>> calistir) : IAjanAraci
{
    public string Ad { get; } = ad;
    public string Aciklama { get; } = aciklama;
    public object ParametreSemasi { get; } = parametreSemasi;
    public Task<object> CalistirAsync(JsonElement argumanlar, CancellationToken ct) => calistir(argumanlar, ct);

    public static object BosSema { get; } = new { type = "object", properties = new { } };
}

public sealed record AjanSonucu<TOneri>(string Rapor, IReadOnlyList<TOneri> Oneriler, IReadOnlyList<string> Adimlar, bool Tamamlandi);

/// <summary>
/// Araç kullanan yapay zeka ajanlarının ortak döngüsü. Model araç çağırır, ajan araçları çalıştırıp sonuçları geri verir;
/// model son raporu yazana veya adım sınırı dolana kadar sürer. Ajanlar kalıcı işlem yapmaz, yalnız öneri biriktirir;
/// öneriyi uygulamak insan kullanıcının (admin / sanatçı) kararıdır.
/// </summary>
public abstract class YapayZekaAjani<TOneri>(IAjanModeli model)
{
    private readonly List<TOneri> _oneriler = [];

    public abstract string Ad { get; }
    protected abstract string SistemTalimati { get; }
    protected abstract IReadOnlyList<IAjanAraci> Araclar { get; }
    protected virtual int MaksimumAdim => 10;
    protected IReadOnlyList<TOneri> Oneriler => _oneriler;

    protected void OneriEkle(TOneri oneri) => _oneriler.Add(oneri);
    protected void OneriyiDegistir(Predicate<TOneri> eslesme, TOneri yeni)
    {
        _oneriler.RemoveAll(eslesme);
        _oneriler.Add(yeni);
    }

    public async Task<AjanSonucu<TOneri>> CalistirAsync(string gorev, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gorev);
        _oneriler.Clear();
        var gecmis = new List<AjanTuru> { AjanTuru.Gorev(gorev) };
        var adimlar = new List<string>();
        var araclar = Araclar;

        for (var adim = 0; adim < MaksimumAdim; adim++)
        {
            ct.ThrowIfCancellationRequested();
            var yanit = await model.SiradakiAdimAsync(SistemTalimati, gecmis, araclar, ct);
            if (yanit.Hata is not null)
                return new AjanSonucu<TOneri>(yanit.Hata, _oneriler.ToList(), adimlar, false);
            if (yanit.AracCagrilari.Count == 0)
                return new AjanSonucu<TOneri>(string.IsNullOrWhiteSpace(yanit.SonMetin) ? "Ajan rapor yazmadı." : yanit.SonMetin.Trim(), _oneriler.ToList(), adimlar, true);

            gecmis.Add(AjanTuru.Model(yanit));
            var sonuclar = new List<AjanAracSonucu>();
            // DbContext iş parçacığı güvenli olmadığı için paralel çağrılar da sırayla çalıştırılır.
            foreach (var cagri in yanit.AracCagrilari)
            {
                var sonuc = await AraciCalistirAsync(araclar, cagri, ct);
                sonuclar.Add(new AjanAracSonucu(cagri.Ad, sonuc.Sonuc, cagri.Kimlik));
                adimlar.Add(sonuc.Ozet);
            }
            gecmis.Add(AjanTuru.Sonuclar(sonuclar));
        }

        return new AjanSonucu<TOneri>(
            "Ajan adım sınırına ulaştı; şu ana kadar toplanan öneriler aşağıda. Tekrar çalıştırabilirsiniz.",
            _oneriler.ToList(), adimlar, false);
    }

    private static async Task<(object Sonuc, string Ozet)> AraciCalistirAsync(IReadOnlyList<IAjanAraci> araclar, AjanAracCagrisi cagri, CancellationToken ct)
    {
        var arac = araclar.FirstOrDefault(x => x.Ad == cagri.Ad);
        if (arac is null)
            return (new { hata = $"Bilinmeyen araç: {cagri.Ad}" }, $"{cagri.Ad} → bilinmeyen araç");
        try
        {
            var sonuc = await arac.CalistirAsync(cagri.Argumanlar, ct);
            return (sonuc, $"{cagri.Ad} → tamam");
        }
        catch (Exception ex) when (ex is AjanAracHatasi or ArgumentException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return (new { hata = ex.Message }, $"{cagri.Ad} → reddedildi: {ex.Message}");
        }
    }
}

/// <summary>Model argümanlarını güvenle okumak için yardımcılar.</summary>
public static class AjanArgumanlari
{
    public static int Tamsayi(JsonElement args, string ad)
    {
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty(ad, out var deger))
        {
            if (deger.ValueKind == JsonValueKind.Number && deger.TryGetInt32(out var sayi)) return sayi;
            if (deger.ValueKind == JsonValueKind.Number && deger.TryGetDouble(out var ondalik) && ondalik == Math.Floor(ondalik) && ondalik is >= int.MinValue and <= int.MaxValue) return (int)ondalik;
            if (deger.ValueKind == JsonValueKind.String && int.TryParse(deger.GetString(), out sayi)) return sayi;
        }
        throw new AjanAracHatasi($"'{ad}' tam sayı olarak verilmeli.");
    }

    public static bool Mantiksal(JsonElement args, string ad)
    {
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty(ad, out var deger))
        {
            if (deger.ValueKind is JsonValueKind.True or JsonValueKind.False) return deger.GetBoolean();
            if (deger.ValueKind == JsonValueKind.String && bool.TryParse(deger.GetString(), out var b)) return b;
        }
        throw new AjanAracHatasi($"'{ad}' true veya false olarak verilmeli.");
    }

    public static string Metin(JsonElement args, string ad, int enFazla, bool zorunlu = true)
    {
        var metin = args.ValueKind == JsonValueKind.Object && args.TryGetProperty(ad, out var deger) && deger.ValueKind == JsonValueKind.String
            ? (deger.GetString() ?? "").Trim()
            : "";
        if (zorunlu && metin.Length == 0) throw new AjanAracHatasi($"'{ad}' boş olamaz.");
        return metin.Length <= enFazla ? metin : metin[..enFazla];
    }
}
