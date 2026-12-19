using System.Security.Cryptography;
using System.Text;

namespace KonserSetlist.Business;

/// <summary>
/// Masaüstü uygulamasının, 5147 portunda kendi başlattığı API ile konuştuğunu kanıtlaması için kullanılır.
/// Masaüstü her açılışta rastgele bir anahtar üretir ve yalnız başlattığı API sürecine ortam değişkeniyle verir.
/// Portu önceden kapan başka bir program bu anahtarı bilmediği için doğru kanıtı üretemez. Anahtar hiçbir
/// yere yazılmaz ve ağ üzerinden gönderilmez; yalnız rastgele meydan okumanın HMAC-SHA256 özeti döner.
/// </summary>
public static class YerelApiKimligi
{
    public const string AnahtarOrtamDegiskeni = "KONSERSETLIST_YEREL_KIMLIK_ANAHTARI";
    public const string EbeveynSurecOrtamDegiskeni = "KONSERSETLIST_EBEVEYN_SUREC";
    public const string KimlikYolu = "/api/yerel/kimlik";

    public static string AnahtarUret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public static string MeydanOkumaUret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string KanitHesapla(string anahtar, string meydanOkuma)
    {
        ArgumentException.ThrowIfNullOrEmpty(anahtar);
        ArgumentException.ThrowIfNullOrEmpty(meydanOkuma);
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(anahtar), Encoding.UTF8.GetBytes(meydanOkuma)));
    }

    public static bool KanitGecerli(string anahtar, string meydanOkuma, string? kanit)
    {
        if (string.IsNullOrEmpty(kanit)) return false;
        var beklenen = Encoding.ASCII.GetBytes(KanitHesapla(anahtar, meydanOkuma));
        var gelen = Encoding.ASCII.GetBytes(kanit.Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(beklenen, gelen);
    }

    /// <summary>Meydan okuma yalnız 16–128 karakterlik onaltılık metin olabilir.</summary>
    public static bool MeydanOkumaGecerli(string? meydanOkuma) =>
        meydanOkuma is { Length: >= 16 and <= 128 } && meydanOkuma.All(Uri.IsHexDigit);
}
