using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Creates concerts owned by the signed-in artist.</summary>
public sealed class KonserYonetimServisi(KonserDbContext db)
{
    public async Task<Konser> KonserOlusturAsync(
        int sanatciId,
        string konserAdi,
        string mekan,
        DateTime konserTarihi,
        int maxSetlistSarkiSayisi = 15,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(konserAdi))
            throw new InvalidOperationException("Konser adı boş bırakılamaz.");
        if (string.IsNullOrWhiteSpace(mekan))
            throw new InvalidOperationException("Konser mekanı boş bırakılamaz.");
        if (konserTarihi.Date < DateTime.Today)
            throw new InvalidOperationException("Yeni konser tarihi bugün veya daha ileri bir tarih olmalıdır.");
        if (maxSetlistSarkiSayisi is < 1 or > 50)
            throw new InvalidOperationException("Setlist limiti 1 ile 50 arasında olmalıdır.");

        var artistExists = await db.Sanatcilar.AnyAsync(x => x.Id == sanatciId, cancellationToken);
        if (!artistExists)
            throw new InvalidOperationException("Sanatçı hesabı bulunamadı.");

        var concert = new Konser
        {
            SanatciId = sanatciId,
            KonserAdi = konserAdi.Trim(),
            Mekan = mekan.Trim(),
            KonserTarihi = konserTarihi.Date,
            MaxSetlistSarkiSayisi = maxSetlistSarkiSayisi
        };

        db.Konserler.Add(concert);
        await db.SaveChangesAsync(cancellationToken);
        return concert;
    }
}
