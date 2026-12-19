using System.Security.Cryptography;
using KonserSetlist.Entities;

namespace KonserSetlist.Business;

public static class AdminHesabiGuvenligi
{
    public static string EpostayiNormallestir(string email) => email.Trim().ToUpperInvariant();

    public static string SifreHashle(string password) => SifreOzeti.Uret(password);

    /// <summary>Eski tur sayısıyla saklanan özet, başarılı girişten sonra güncellenmeli mi?</summary>
    public static bool YenidenOzetlenmeli(string storedHash) => SifreOzeti.YenidenOzetlenmeli(storedHash);

    // Hash of a random value nobody knows; only used to spend the same time as a real check.
    private static readonly Lazy<string> SahteHash = new(() => SifreHashle(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))));

    /// <summary>Runs a full PBKDF2 check that always fails, for sign-in attempts on unknown accounts.</summary>
    public static void SahteDogrulamaYap(string? password) => _ = SifreyiDogrula(password ?? "", SahteHash.Value);

    public static bool SifreyiDogrula(string password, string storedHash) => SifreOzeti.Dogrula(password, storedHash);
}
