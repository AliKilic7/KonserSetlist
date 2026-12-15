using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Closes voting and captures one immutable, vote-ranked setlist per concert.</summary>
public sealed class SetlistKesinlestirmeServisi(KonserDbContext db)
{
    public async Task<int> KesinlestirAsync(int sanatciId, int konserId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var concert = await db.Konserler.SingleOrDefaultAsync(
            x => x.Id == konserId && x.SanatciId == sanatciId,
            cancellationToken) ?? throw new InvalidOperationException("Konser bu sanatçıya ait değil veya bulunamadı.");

        if (await db.KesinlesmisSetlistSarkilari.AnyAsync(x => x.KonserId == konserId, cancellationToken))
            throw new InvalidOperationException("Bu konserin setlisti daha önce kesinleştirilmiş.");

        // Lock in the end of voting before reading the ranking. SQLite serializes this
        // write against ticket claims; votes committed earlier are included, later ones fail.
        concert.OylamaAcikMi = false;
        await db.SaveChangesAsync(cancellationToken);

        var songs = new SetlistYoneticisi(db).DinamikSetlistGetir(concert);
        if (songs.Count == 0)
            throw new InvalidOperationException("Kesinleştirmek için en az bir şarkılık setlist oluşmuş olmalı.");

        var voteCounts = await db.Oylar.AsNoTracking()
            .Where(x => x.KonserId == konserId)
            .GroupBy(x => x.SarkiId)
            .Select(group => new { SongId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(x => x.SongId, x => x.Count, cancellationToken);

        db.KesinlesmisSetlistSarkilari.AddRange(songs.Select((song, index) => new KonserSetlistSarki
        {
            KonserId = konserId,
            SarkiId = song.Id,
            Sira = index + 1,
            OySayisi = voteCounts.GetValueOrDefault(song.Id)
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return songs.Count;
    }
}
