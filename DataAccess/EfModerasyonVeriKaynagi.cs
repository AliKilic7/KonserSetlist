using KonserSetlist.Business.Ajanlar;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.DataAccess;

/// <summary>Moderasyon ajanına veritabanından salt okunur, kişisel veri içermeyen kuyruk özetleri verir.</summary>
public sealed class EfModerasyonVeriKaynagi(KonserDbContext db, int enFazlaKayit = 60) : IModerasyonVeriKaynagi
{
    public async Task<IReadOnlyList<ModerasyonBasvuruOzeti>> BekleyenBasvurularAsync(CancellationToken ct)
    {
        var basvurular = await db.GrupBasvurulari.AsNoTracking()
            .Where(b => b.Durum == "Bekliyor")
            .OrderBy(b => b.OlusturulduUtc).Take(enFazlaKayit)
            .Select(b => new
            {
                b.Id, b.GrupAdi, b.Tur, b.Mesaj, b.OlusturulduUtc,
                AyniAd = db.Sanatcilar.Any(s => s.Ad.ToLower() == b.GrupAdi.ToLower())
            }).ToListAsync(ct);
        return basvurular.Select(b => new ModerasyonBasvuruOzeti(b.Id, b.GrupAdi, b.Tur, b.Mesaj, b.OlusturulduUtc, b.AyniAd)).ToList();
    }
}
