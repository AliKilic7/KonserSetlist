using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using KonserSetlist.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Oy akışını doğrudan bu bilgisayardaki SQLite veritabanında yürütür (API kapalıyken yedek kanal).</summary>
public sealed class YerelOyKanali(DbContextOptions<KonserDbContext> options) : IOyKanali
{
    public string KanalAdi => "Yerel veritabanı";

    public async Task<OyOturumu> BiletDogrulaAsync(int konserId, string seriNo, CancellationToken cancellationToken = default)
    {
        var serial = (seriNo ?? "").Trim().ToUpperInvariant();
        if (serial.Length == 0) throw new BiletDogrulanamadiException("Biletindeki seri numarasını gir.");

        await using var db = new KonserDbContext(options);
        var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(serial, cancellationToken);
        if (ticket is null)
            throw new BiletDogrulanamadiException("Bu seri numarasına ait bilet bulunamadı.");
        if (ticket.KonserId != konserId)
            throw new BiletDogrulanamadiException("Bu bilet seçtiğin konsere ait değil. Biletindeki seri numarasını ve konser seçimini kontrol et.");
        var concert = ticket.Konser ?? throw new BiletDogrulanamadiException("Biletin bağlı olduğu konser bulunamadı.");
        if (ticket.GecersizMi && concert.KonserTarihi.Date >= DateTime.Today)
            throw new BiletDogrulanamadiException("Bu seri numarası artık geçerli değil; bilet iptal edilmiş ya da yenilenmiş olabilir. Demo biletleri için güncel bilet PDF'indeki seri numarasını kullan.");
        if (ticket.GecersizMi || concert.KonserTarihi.Date < DateTime.Today)
            throw new BiletDogrulanamadiException("Bu konserin tarihi geçti. Bu bilet seri numarası artık oy vermek için kullanılamaz.");
        if (OylamaZamanPenceresi.MesajGetir(concert, DateTime.UtcNow) is { } votingMessage)
            throw new BiletDogrulanamadiException(votingMessage);
        if (ticket.OyKullanildiMi)
            throw new BiletDogrulanamadiException("Bu biletle daha önce oy kullanılmış.");

        var songs = await db.Sarkilar.AsNoTracking()
            .Where(song => song.SanatciId == concert.SanatciId)
            .ToListAsync(cancellationToken);
        return new OyOturumu(
            KanalAdi,
            ticket.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            serial,
            concert.Id,
            concert.KonserAdi,
            concert.Sanatci?.Ad ?? "",
            concert.Mekan,
            concert.MaxSetlistSarkiSayisi,
            songs.OrderBy(song => song.Ad)
                .Select(song => new OyOturumuSarkisi(song.Id, song.Ad, song.Tur, song.SureSaniye, song is CoverSarki))
                .ToList());
    }

    public async Task OyGonderAsync(OyOturumu oturum, IReadOnlyCollection<int> sarkiIdleri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oturum);
        if (oturum.KanalAdi != KanalAdi || !int.TryParse(oturum.Anahtar, out var ticketId))
            throw new InvalidOperationException("Bu oy oturumu yerel veritabanında açılmadı. Biletini yeniden gir.");
        await using var db = new KonserDbContext(options);
        await new OyKullanmaServisi(db).OyVerAsync(ticketId, sarkiIdleri, cancellationToken);
    }
}
