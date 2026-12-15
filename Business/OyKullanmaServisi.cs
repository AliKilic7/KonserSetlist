using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Validates and records a ticket's one-time vote atomically.</summary>
public sealed class OyKullanmaServisi(KonserDbContext db)
{
    public async Task OyVerAsync(int biletId, IReadOnlyCollection<int> secilenSarkiIdleri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(secilenSarkiIdleri);
        var songIds = secilenSarkiIdleri.Distinct().ToArray();
        if (songIds.Length == 0)
            throw new InvalidOperationException("Oy vermek için en az bir şarkı seçin.");

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var ticket = await db.Biletler.AsNoTracking().SingleOrDefaultAsync(x => x.Id == biletId, cancellationToken)
                ?? throw new InvalidOperationException("Bilet kaydı bulunamadı.");
            var concert = await db.Konserler.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ticket.KonserId, cancellationToken)
                ?? throw new InvalidOperationException("Biletin konser kaydı bulunamadı.");

            ValidateTicket(ticket, concert);
            OylamaZamanPenceresiniDogrula(concert, DateTime.UtcNow);
            if (DateTime.Today > concert.KonserTarihi.Date)
                throw new InvalidOperationException("Bu konserin tarihi geçti; bilet artık kullanılamaz.");
            if (songIds.Length > concert.MaxSetlistSarkiSayisi)
                throw new InvalidOperationException($"En fazla {concert.MaxSetlistSarkiSayisi} şarkı seçebilirsiniz.");

            var validSongIds = await db.Sarkilar
                .Where(song => songIds.Contains(song.Id) && song.SanatciId == concert.SanatciId)
                .Select(song => song.Id)
                .ToListAsync(cancellationToken);
            if (validSongIds.Count != songIds.Length)
                throw new InvalidOperationException("Seçimde bu konsere ait olmayan veya bulunmayan şarkı var.");

            // This conditional update is the one-time claim. A second request cannot
            // claim the same ticket, even if it read the unused state a moment earlier.
            var claimTimeUtc = DateTime.UtcNow;
            var claimed = await db.Biletler
                .Where(x => x.Id == biletId && !x.OyKullanildiMi && !x.GecersizMi && x.Konser != null && x.Konser.OylamaAcikMi
                    && (x.Konser.OylamaBaslangicUtc == null || x.Konser.OylamaBaslangicUtc <= claimTimeUtc)
                    && (x.Konser.OylamaBitisUtc == null || x.Konser.OylamaBitisUtc > claimTimeUtc))
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.OyKullanildiMi, true), cancellationToken);
            if (claimed != 1)
            {
                var latest = await db.Biletler.AsNoTracking().SingleAsync(x => x.Id == biletId, cancellationToken);
                ValidateTicket(latest, concert);
                OylamaZamanPenceresiniDogrula(await db.Konserler.AsNoTracking().SingleAsync(x => x.Id == latest.KonserId, cancellationToken), DateTime.UtcNow);
                throw new InvalidOperationException("Bu biletle daha önce oy kullanılmış.");
            }

            db.Oylar.AddRange(songIds.Select(songId => new Oy
            {
                BiletId = biletId,
                KonserId = concert.Id,
                SarkiId = songId
            }));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
        {
            var latest = await db.Biletler.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == biletId, cancellationToken);
            if (latest?.OyKullanildiMi == true)
                throw new InvalidOperationException("Bu biletle daha önce oy kullanılmış.", ex);
            if (latest?.GecersizMi == true)
                throw new InvalidOperationException("Bu bilet artık geçerli değil.", ex);
            throw new InvalidOperationException("Veritabanı kısa süreliğine meşgul. Oy kaydedilmedi; biraz bekleyip tekrar deneyin.", ex);
        }
    }

    private static void ValidateTicket(Bilet ticket, Konser concert)
    {
        if (ticket.GecersizMi || DateTime.Today > concert.KonserTarihi.Date)
            throw new InvalidOperationException("Bu konserin tarihi geçti; bilet artık kullanılamaz.");
        if (ticket.OyKullanildiMi)
            throw new InvalidOperationException("Bu biletle daha önce oy kullanılmış.");
    }

    private static void OylamaZamanPenceresiniDogrula(Konser concert, DateTime utcNow)
    {
        var message = OylamaZamanPenceresi.MesajGetir(concert, utcNow);
        if (message is not null) throw new InvalidOperationException(message);
    }
}
