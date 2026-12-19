using KonserSetlist.Business.Ajanlar;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.DataAccess;

/// <summary>Moderasyon ajanına veritabanından salt okunur, kişisel veri içermeyen kuyruk özetleri verir.</summary>
public sealed class EfModerasyonVeriKaynagi(KonserDbContext db, int enFazlaKayit = 60) : IModerasyonVeriKaynagi
{
    public async Task<IReadOnlyList<ModerasyonVideoOzeti>> BekleyenVideolarAsync(CancellationToken ct)
    {
        var videolar = await db.KullaniciVideolari.AsNoTracking()
            .Where(v => v.IncelemeDurumu == VideoIncelemeDurumu.Bekliyor)
            .OrderBy(v => v.YuklenmeUtc).Take(enFazlaKayit)
            .Select(v => new
            {
                v.Id, v.Baslik, v.AiRiskSeviyesi, v.AiGerekce, v.YuklenmeUtc,
                Konser = db.Konserler.Where(k => k.Id == v.KonserId).Select(k => k.KonserAdi).FirstOrDefault(),
                Sanatci = db.Konserler.Where(k => k.Id == v.KonserId).Select(k => k.Sanatci!.Ad).FirstOrDefault(),
                Sikayet = db.VideoSikayetleri.Count(s => s.VideoId == v.Id && !s.IncelendiMi)
            }).ToListAsync(ct);
        return videolar.Select(v => new ModerasyonVideoOzeti(v.Id, v.Baslik, v.Konser ?? "Belirtilmedi", v.Sanatci ?? "Belirtilmedi",
            v.AiRiskSeviyesi.ToString(), v.AiGerekce, v.YuklenmeUtc, v.Sikayet)).ToList();
    }

    public async Task<IReadOnlyList<ModerasyonSikayetOzeti>> AcikSikayetlerAsync(CancellationToken ct)
    {
        var sikayetler = await db.VideoSikayetleri.AsNoTracking()
            .Where(s => !s.IncelendiMi)
            .OrderBy(s => s.OlusturulduUtc).Take(enFazlaKayit)
            .Select(s => new
            {
                s.Id, s.VideoId, s.Neden, s.OlusturulduUtc,
                Baslik = db.KullaniciVideolari.Where(v => v.Id == s.VideoId).Select(v => v.Baslik).FirstOrDefault(),
                Durum = db.KullaniciVideolari.Where(v => v.Id == s.VideoId).Select(v => (VideoIncelemeDurumu?)v.IncelemeDurumu).FirstOrDefault()
            }).ToListAsync(ct);
        return sikayetler.Select(s => new ModerasyonSikayetOzeti(s.Id, s.VideoId, s.Baslik ?? "Silinmiş video",
            s.Durum?.ToString() ?? "Bulunamadı", s.Neden, s.OlusturulduUtc)).ToList();
    }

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
