using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace KonserSetlist.Business;

/// <summary>
/// Produces ticket serials that cannot be guessed from another ticket.
/// The readable prefix keeps the group and concert visible on printouts;
/// the random suffix is the part that acts as the audience credential.
/// </summary>
public static partial class BiletSeriUretici
{
    // No 0/O or 1/I so serials can be typed from a printout without confusion.
    private const string Alfabe = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int RastgeleKarakterSayisi = 8;

    /// <summary>Example: GS003-K00012-7KQ4-XM2P (8 random characters, 40 bits).</summary>
    public static string DemoSeriUret(int sanatciId, int konserId)
    {
        var random = RandomNumberGenerator.GetString(Alfabe, RastgeleKarakterSayisi);
        return $"GS{sanatciId:000}-K{konserId:00000}-{random[..4]}-{random[4..]}";
    }

    /// <summary>Detects the serial formats older releases generated sequentially (GS001-K00001-B001, CIL-2027-001).</summary>
    public static bool TahminEdilebilirDemoSeriMi(string? seriNo) =>
        !string.IsNullOrWhiteSpace(seriNo) && EskiSiraliSeri().IsMatch(seriNo.Trim());

    [GeneratedRegex(@"^(GS\d{3}-K\d{5}-B\d{3}|CIL-2027-\d{3})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EskiSiraliSeri();
}
