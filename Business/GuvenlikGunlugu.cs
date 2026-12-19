using System.IO;
using System.Globalization;
using System.Text.Json;

namespace KonserSetlist.Business;

/// <summary>Güvenlik günlüğüne yazılan tek bir olay. Parola, belirteç, bilet seri numarası veya anahtar taşımaz.</summary>
public sealed record GuvenlikOlayi(DateTime ZamanUtc, string Olay, string? Hesap, string? Adres, string? Yol);

/// <summary>Son 24 saatin özeti; yönetici paneli bunu açılışta uyarı olarak gösterir.</summary>
public sealed record GuvenlikOzeti(int BasarisizGiris, int KilitliHesapDenemesi, int YetkisizErisim, int HizSiniri, IReadOnlyList<GuvenlikOlayi> SonOlaylar)
{
    public bool UyariGerekli => BasarisizGiris >= 5 || KilitliHesapDenemesi > 0 || YetkisizErisim >= 10 || HizSiniri > 0;
}

/// <summary>
/// Başarısız ve başarılı girişleri, kilitli hesap denemelerini, yetkisiz erişimleri ve hız sınırı aşımlarını
/// veri klasöründeki logs\guvenlik-YYYYMMDD.log dosyalarına satır satır JSON olarak yazar. E-posta adresleri
/// maskelenir; 30 günden eski dosyalar silinir. Günlük yazılamazsa uygulama çalışmaya devam eder.
/// </summary>
public sealed class GuvenlikGunlugu
{
    public const string BasarisizGiris = "giris-basarisiz";
    public const string BasariliGiris = "giris-basarili";
    public const string KilitliHesap = "hesap-kilitli";
    public const string YetkisizErisim = "yetkisiz-erisim";
    public const string HizSiniri = "hiz-siniri";
    public const string BiletDogrulamaBasarisiz = "bilet-dogrulama-basarisiz";
    public const int SaklanacakGun = 30;

    private readonly string _klasor;
    private readonly Func<DateTime> _simdi;
    private readonly object _kilit = new();
    private DateOnly? _sonTemizlik;

    public GuvenlikGunlugu(string veriKlasoru, Func<DateTime>? simdiUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(veriKlasoru);
        _klasor = Path.Combine(veriKlasoru, "logs");
        _simdi = simdiUtc ?? (() => DateTime.UtcNow);
    }

    public string Klasor => _klasor;

    public void Yaz(string olay, string? hesap = null, string? adres = null, string? yol = null)
    {
        var kayit = new GuvenlikOlayi(_simdi(), olay, HesabiMaskele(hesap), Kisalt(adres, 64), Kisalt(yol, 128));
        try
        {
            lock (_kilit)
            {
                Directory.CreateDirectory(_klasor);
                File.AppendAllText(DosyaYolu(DateOnly.FromDateTime(kayit.ZamanUtc)), JsonSerializer.Serialize(kayit) + Environment.NewLine);
                EskileriTemizle(DateOnly.FromDateTime(kayit.ZamanUtc));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning($"Güvenlik günlüğü yazılamadı: {ex.Message}");
        }
    }

    public GuvenlikOzeti Ozet(TimeSpan sure, int sonOlaySayisi = 20)
    {
        var baslangic = _simdi() - sure;
        var olaylar = new List<GuvenlikOlayi>();
        lock (_kilit)
        {
            for (var gun = DateOnly.FromDateTime(baslangic); gun <= DateOnly.FromDateTime(_simdi()); gun = gun.AddDays(1))
            {
                var yol = DosyaYolu(gun);
                if (!File.Exists(yol)) continue;
                foreach (var satir in File.ReadLines(yol))
                {
                    try
                    {
                        if (JsonSerializer.Deserialize<GuvenlikOlayi>(satir) is { } olay && olay.ZamanUtc >= baslangic) olaylar.Add(olay);
                    }
                    catch (JsonException) { }
                }
            }
        }
        return new GuvenlikOzeti(
            olaylar.Count(x => x.Olay == BasarisizGiris),
            olaylar.Count(x => x.Olay == KilitliHesap),
            olaylar.Count(x => x.Olay is YetkisizErisim or BiletDogrulamaBasarisiz),
            olaylar.Count(x => x.Olay == HizSiniri),
            olaylar.Where(x => x.Olay != BasariliGiris).OrderByDescending(x => x.ZamanUtc).Take(sonOlaySayisi).ToList());
    }

    /// <summary>
    /// "admin:ornek@alan.com" → "admin:o***@alan.com". Ön ek (admin/uye/sanatci) korunur; kullanıcının yazdığı
    /// değer hiçbir zaman tam yazılmaz (yanlışlıkla e-posta kutusuna parola yazılmış olabilir).
    /// "sanatci#12" gibi uygulamanın ürettiği sayısal kimlikler olduğu gibi kalır.
    /// </summary>
    public static string? HesabiMaskele(string? hesap)
    {
        if (string.IsNullOrWhiteSpace(hesap)) return null;
        var deger = Kisalt(hesap.Trim(), 200)!;
        var hash = deger.IndexOf('#');
        if (hash > 0 && deger[(hash + 1)..].All(char.IsAsciiDigit) && deger[..hash].All(char.IsAsciiLetterLower))
            return deger;
        var onEk = string.Empty;
        var iki = deger.IndexOf(':');
        if (iki > 0 && deger[..iki].All(char.IsAsciiLetterLower))
        {
            onEk = deger[..(iki + 1)];
            deger = deger[(iki + 1)..].Trim();
        }
        if (deger.Length == 0) return onEk + "(boş)";
        var at = deger.LastIndexOf('@');
        return at > 0
            ? onEk + deger[0] + "***" + Kisalt(deger[at..], 80)
            : onEk + deger[0] + "***";
    }

    private string DosyaYolu(DateOnly gun) =>
        Path.Combine(_klasor, $"guvenlik-{gun.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");

    private void EskileriTemizle(DateOnly bugun)
    {
        if (_sonTemizlik == bugun) return;
        _sonTemizlik = bugun;
        var sinir = bugun.AddDays(-SaklanacakGun);
        foreach (var dosya in Directory.EnumerateFiles(_klasor, "guvenlik-*.log"))
        {
            var ad = Path.GetFileNameWithoutExtension(dosya)["guvenlik-".Length..];
            if (DateOnly.TryParseExact(ad, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun) && gun < sinir)
            {
                try { File.Delete(dosya); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static string? Kisalt(string? deger, int uzunluk)
    {
        if (deger is null) return null;
        var temiz = new string(deger.Where(c => !char.IsControl(c)).ToArray());
        return temiz.Length <= uzunluk ? temiz : temiz[..uzunluk];
    }
}
