using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Creates concerts owned by the signed-in artist.</summary>
public sealed class KonserYonetimServisi(KonserDbContext db)
{
    public async Task OylamaZamanlariniGuncelleAsync(
        int sanatciId,
        int konserId,
        DateTime? oylamaBaslangicUtc,
        DateTime? oylamaBitisUtc,
        CancellationToken cancellationToken = default)
    {
        oylamaBaslangicUtc = UtcOlarakDuzelt(oylamaBaslangicUtc);
        oylamaBitisUtc = UtcOlarakDuzelt(oylamaBitisUtc);
        OylamaZamanlariniDogrula(oylamaBaslangicUtc, oylamaBitisUtc);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var concert = await db.Konserler.SingleOrDefaultAsync(
            x => x.Id == konserId && x.SanatciId == sanatciId, cancellationToken)
            ?? throw new InvalidOperationException("Seçili konser bulunamadı veya bu sanatçıya ait değil.");
        if (await db.KesinlesmisSetlistSarkilari.AnyAsync(x => x.KonserId == konserId, cancellationToken))
            throw new InvalidOperationException("Setlist kesinleştirildikten sonra oylama saatleri değiştirilemez.");

        concert.OylamaBaslangicUtc = oylamaBaslangicUtc;
        concert.OylamaBitisUtc = oylamaBitisUtc;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<Konser> KonserOlusturAsync(
        int sanatciId,
        string konserAdi,
        string mekan,
        DateTime konserTarihi,
        int maxSetlistSarkiSayisi = 15,
        CancellationToken cancellationToken = default,
        DateTime? oylamaBaslangicUtc = null,
        DateTime? oylamaBitisUtc = null)
    {
        if (string.IsNullOrWhiteSpace(konserAdi))
            throw new InvalidOperationException("Konser adı boş bırakılamaz.");
        if (string.IsNullOrWhiteSpace(mekan))
            throw new InvalidOperationException("Konser mekanı boş bırakılamaz.");
        if (konserTarihi.Date < DateTime.Today)
            throw new InvalidOperationException("Yeni konser tarihi bugün veya daha ileri bir tarih olmalıdır.");
        if (maxSetlistSarkiSayisi is < 1 or > 50)
            throw new InvalidOperationException("Setlist limiti 1 ile 50 arasında olmalıdır.");
        oylamaBaslangicUtc = UtcOlarakDuzelt(oylamaBaslangicUtc);
        oylamaBitisUtc = UtcOlarakDuzelt(oylamaBitisUtc);
        OylamaZamanlariniDogrula(oylamaBaslangicUtc, oylamaBitisUtc);

        var artistExists = await db.Sanatcilar.AnyAsync(x => x.Id == sanatciId, cancellationToken);
        if (!artistExists)
            throw new InvalidOperationException("Sanatçı hesabı bulunamadı.");

        var concert = new Konser
        {
            SanatciId = sanatciId,
            KonserAdi = konserAdi.Trim(),
            Mekan = mekan.Trim(),
            KonserTarihi = konserTarihi.Date,
            MaxSetlistSarkiSayisi = maxSetlistSarkiSayisi,
            OylamaBaslangicUtc = oylamaBaslangicUtc,
            OylamaBitisUtc = oylamaBitisUtc
        };

        db.Konserler.Add(concert);
        await db.SaveChangesAsync(cancellationToken);
        return concert;
    }

    private static void OylamaZamanlariniDogrula(DateTime? baslangicUtc, DateTime? bitisUtc)
    {
        if (baslangicUtc.HasValue != bitisUtc.HasValue)
            throw new InvalidOperationException("Planlı oylama için başlangıç ve bitiş saatlerinin ikisini de girin.");
        if (baslangicUtc is { } start && bitisUtc is { } end && end <= start)
            throw new InvalidOperationException("Oylama bitiş saati başlangıç saatinden sonra olmalıdır.");
    }

    private static DateTime? UtcOlarakDuzelt(DateTime? value) => value is not { } date
        ? null
        : date.Kind switch
        {
            DateTimeKind.Utc => date,
            DateTimeKind.Local => date.ToUniversalTime(),
            _ => DateTime.SpecifyKind(date, DateTimeKind.Utc)
        };
}
