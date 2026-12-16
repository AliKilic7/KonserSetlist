using System.Security.Cryptography;
using System.Text.RegularExpressions;
using KonserSetlist.Entities;

namespace KonserSetlist.DataAccess;

/// <summary>
/// Gives every seeded group a random first-login password. No password is stored in the
/// repository: the only readable copy is the DPAPI-protected one shown in the local
/// ticket/password PDF under %LOCALAPPDATA%\KonserSetlist.
/// </summary>
internal static partial class SanatciSifreSeed
{
    private const string Alfabe = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";

    public static void Ekle(KonserDbContext db)
    {
        var changed = false;
        foreach (var artist in db.Sanatcilar.ToList())
        {
            if (!artist.SifreTanimliMi)
            {
                artist.SifreBelirle(SifreUret(), ilkGirisSifreDegisimiZorunlu: true);
                changed = true;
            }
            else if (EskiDemoSifresiMi(artist))
            {
                // Older releases published fixed demo passwords in the source code. The group
                // never replaced it (first-login change still pending), so whoever logged in
                // first could have chosen the password. Replace it with a random one.
                artist.SifreBelirle(SifreUret(), ilkGirisSifreDegisimiZorunlu: true);
                changed = true;
            }
            else if (!string.IsNullOrWhiteSpace(artist.SifreKasa) &&
                     !WindowsSifreKoruma.KullaniciKapsamindaMi(artist.SifreKasa))
            {
                // Previous releases protected the PDF password copy for the whole
                // computer. Rewrap it for the current Windows account when possible.
                var previousPassword = artist.SifreyiCoz();
                if (!string.IsNullOrEmpty(previousPassword))
                {
                    artist.SifreKasala(previousPassword);
                    changed = true;
                }
            }
        }
        if (changed) db.SaveChanges();
    }

    internal static string SifreUret()
    {
        var random = RandomNumberGenerator.GetString(Alfabe, 12);
        return $"Cb-{random[..4]}-{random[4..8]}-{random[8..]}";
    }

    internal static bool UretilmisSifreMi(string? sifre) => sifre is not null && UretilmisSifre().IsMatch(sifre);

    /// <summary>
    /// A seeded (not user-created) group whose first-login change is still pending and whose
    /// password is not one this class generated still uses a password from an older release.
    /// Groups created by an admin (YeniGrupMu) keep their emailed temporary password.
    /// </summary>
    private static bool EskiDemoSifresiMi(Sanatci artist) =>
        !artist.YeniGrupMu && artist.IlkGirisSifreDegisimiZorunlu && !UretilmisSifreMi(artist.SifreyiCoz());

    [GeneratedRegex("^Cb-[A-HJ-NP-Za-km-np-z2-9]{4}-[A-HJ-NP-Za-km-np-z2-9]{4}-[A-HJ-NP-Za-km-np-z2-9]{4}$", RegexOptions.CultureInvariant)]
    private static partial Regex UretilmisSifre();
}
