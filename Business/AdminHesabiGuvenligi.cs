using System.Security.Cryptography;
using System.Text;

namespace KonserSetlist.Business;

public static class AdminHesabiGuvenligi
{
    private const int Iterations = 180_000;

    public static string EpostayiNormallestir(string email) => email.Trim().ToUpperInvariant();

    public static string SifreHashle(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    // Hash of a random value nobody knows; only used to spend the same time as a real check.
    private static readonly Lazy<string> SahteHash = new(() => SifreHashle(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))));

    /// <summary>Runs a full PBKDF2 check that always fails, for sign-in attempts on unknown accounts.</summary>
    public static void SahteDogrulamaYap(string? password) => _ = SifreyiDogrula(password ?? "", SahteHash.Value);

    public static bool SifreyiDogrula(string password, string storedHash)
    {
        try
        {
            var parts = storedHash.Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2-sha256") return false;
            var iterations = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            if (iterations is < 100_000 or > 2_000_000) return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
        catch (OverflowException) { return false; }
    }
}
