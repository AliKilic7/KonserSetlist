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
        if (KonserBilgisiHatasi(konserAdi, mekan, konserTarihi, maxSetlistSarkiSayisi, DateTime.Today) is { } hata)
            throw new InvalidOperationException(hata);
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

    public const int EnFazlaAdUzunlugu = 120;
    public const int EnFazlaTurUzunlugu = 80;
    public const int EnFazlaKacYilSonra = 5;

    /// <summary>
    /// Masaüstü ve API'nin yeni konser için ortak kuralları. Geçerliyse null, değilse kullanıcıya gösterilecek mesaj.
    /// </summary>
    public static string? KonserBilgisiHatasi(string? konserAdi, string? mekan, DateTime konserTarihi, int maxSetlistSarkiSayisi, DateTime bugun)
    {
        if (string.IsNullOrWhiteSpace(konserAdi))
            return "Konser adı boş bırakılamaz.";
        if (konserAdi.Trim().Length > EnFazlaAdUzunlugu)
            return $"Konser adı en fazla {EnFazlaAdUzunlugu} karakter olabilir.";
        if (string.IsNullOrWhiteSpace(mekan))
            return "Konser mekanı boş bırakılamaz.";
        if (mekan.Trim().Length > EnFazlaAdUzunlugu)
            return $"Konser mekanı en fazla {EnFazlaAdUzunlugu} karakter olabilir.";
        if (konserTarihi.Date < bugun.Date)
            return "Yeni konser tarihi bugün veya daha ileri bir tarih olmalıdır.";
        if (konserTarihi.Date > bugun.Date.AddYears(EnFazlaKacYilSonra))
            return $"Konser tarihi en fazla {EnFazlaKacYilSonra} yıl sonrası olabilir.";
        if (maxSetlistSarkiSayisi is < 1 or > 50)
            return "Setlist limiti 1 ile 50 arasında olmalıdır.";
        return null;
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
