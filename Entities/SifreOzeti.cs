using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace KonserSetlist.Entities;

/// <summary>
/// Tüm hesaplar (grup, yönetici, topluluk üyesi) için ortak PBKDF2-SHA256 parola özeti.
/// Tur sayısı OWASP'ın PBKDF2-HMAC-SHA256 için önerdiği 600.000'dir. Eski (120.000/180.000 turlu)
/// özetler doğrulanmaya devam eder ve kullanıcı bir sonraki başarılı girişinde yeni tur sayısıyla yeniden özetlenir.
/// </summary>
public static class SifreOzeti
{
    public const int TurSayisi = 600_000;
    private const int EnAzTur = 100_000;
    private const int EnFazlaTur = 2_000_000;

    public static string Uret(string sifre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sifre);
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(sifre), salt, TurSayisi, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256${TurSayisi}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Dogrula(string sifre, string? ozet)
    {
        if (string.IsNullOrWhiteSpace(ozet)) return false;
        try
        {
            var parts = ozet.Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2-sha256") return false;
            var tur = int.Parse(parts[1], CultureInfo.InvariantCulture);
            if (tur is < EnAzTur or > EnFazlaTur) return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(sifre), salt, tur, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
        catch (OverflowException) { return false; }
    }

    /// <summary>Özet güncel tur sayısının altındaysa true döner; başarılı girişten sonra yeniden özetlenmelidir.</summary>
    public static bool YenidenOzetlenmeli(string? ozet)
    {
        if (string.IsNullOrWhiteSpace(ozet)) return false;
        var parts = ozet.Split('$');
        return parts.Length == 4 && parts[0] == "pbkdf2-sha256" &&
               int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var tur) && tur < TurSayisi;
    }
}
