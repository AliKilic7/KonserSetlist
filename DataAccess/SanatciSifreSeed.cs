using KonserSetlist.Entities;

namespace KonserSetlist.DataAccess;

internal static class SanatciSifreSeed
{
    private static readonly Dictionary<string, string> VarsayilanSifreler = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Çilekeş"] = "Cilekes123",
        ["Yüksek Sadakat"] = "Yuksek123",
        ["maNga"] = "Manga123",
        ["Cin Seddi"] = "CinSeddi123",
        ["Mor ve Ötesi"] = "Mor123",
        ["Model"] = "Model123",
        ["Son Dört"] = "SonDort123",
        ["Pilli Bebek"] = "Pilli123",
        ["Cem Köksal"] = "Cem123",
        ["Sakin"] = "Sakin123"
    };

    public static void Ekle(KonserDbContext db)
    {
        var changed = false;
        foreach (var artist in db.Sanatcilar.ToList())
        {
            var password = VarsayilanSifreler.TryGetValue(artist.Ad, out var configured) ? configured : "Grup123";
            if (!artist.SifreTanimliMi)
            {
                artist.SifreBelirle(password, ilkGirisSifreDegisimiZorunlu: true);
                changed = true;
            }
            else if (artist.SifreDogrula(password))
            {
                // Only the bundled demo accounts are forced to replace their
                // published defaults. User-created groups also start with
                // "Grup123", but must be able to enter and change it themselves.
                if (VarsayilanSifreler.ContainsKey(artist.Ad) && !artist.IlkGirisSifreDegisimiZorunlu)
                {
                    artist.IlkGirisSifreDegisiminiZorunluYap();
                    changed = true;
                }
                if (string.IsNullOrWhiteSpace(artist.SifreKasa))
                {
                    artist.SifreKasala(password);
                    changed = true;
                }
            }
            else if (string.IsNullOrWhiteSpace(artist.SifreKasa) && artist.SifreDogrula(password))
            {
                artist.SifreKasala(password);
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
}
