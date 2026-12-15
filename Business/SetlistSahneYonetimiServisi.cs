using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

public sealed record SetlistSahneDurumu(int CalinanSarkiSayisi, int ToplamSarkiSayisi, string? SiradakiSarkiAdi);

/// <summary>Tracks stage progress without changing the finalized order or vote history.</summary>
public sealed class SetlistSahneYonetimiServisi(KonserDbContext db)
{
    public async Task<SetlistSahneDurumu> CalinmaDurumunuAyarlaAsync(
        int sanatciId,
        int konserId,
        int sarkiId,
        bool calindiMi,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var concertExists = await db.Konserler.AsNoTracking()
            .AnyAsync(concert => concert.Id == konserId && concert.SanatciId == sanatciId, cancellationToken);
        if (!concertExists)
            throw new InvalidOperationException("Konser bu sanatçıya ait değil veya bulunamadı.");

        var setlistSong = await db.KesinlesmisSetlistSarkilari.SingleOrDefaultAsync(
            song => song.KonserId == konserId && song.SarkiId == sarkiId,
            cancellationToken);
        if (setlistSong is null)
            throw new InvalidOperationException("Şarkı, konserin kesinleşmiş setlistinde bulunamadı.");

        setlistSong.CalindiMi = calindiMi;
        await db.SaveChangesAsync(cancellationToken);

        var orderedSongs = await db.KesinlesmisSetlistSarkilari.AsNoTracking()
            .Where(song => song.KonserId == konserId)
            .OrderBy(song => song.Sira)
            .Select(song => new { song.CalindiMi, song.Sarki!.Ad })
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SetlistSahneDurumu(
            orderedSongs.Count(song => song.CalindiMi),
            orderedSongs.Count,
            orderedSongs.FirstOrDefault(song => !song.CalindiMi)?.Ad);
    }
}
