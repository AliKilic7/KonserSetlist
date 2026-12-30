using System.Globalization;
using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>
/// Grup adlarını büyük/küçük harf farkına bakmadan karşılaştırır. SQLite'ın lower() işlevi yalnız İngilizce
/// harfleri çevirdiği için "Çilekeş" gibi adlar veritabanında değil burada karşılaştırılır.
/// </summary>
public static class GrupAdiKarsilastirici
{
    private static readonly CompareInfo Turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    public static bool AyniMi(string? birinci, string? ikinci)
    {
        var a = birinci?.Trim() ?? "";
        var b = ikinci?.Trim() ?? "";
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || Turkce.Compare(a, b, CompareOptions.IgnoreCase) == 0;
    }

    public static async Task<bool> KayitliMiAsync(KonserDbContext db, string ad, CancellationToken cancellationToken = default) =>
        (await db.Sanatcilar.AsNoTracking().Select(x => x.Ad).ToListAsync(cancellationToken)).Any(x => AyniMi(x, ad));
}
