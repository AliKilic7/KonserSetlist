using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

public sealed record KonserBiletDurumu(int AktifBiletSayisi, int OyKullananBiletSayisi)
{
    public int BekleyenBiletSayisi => AktifBiletSayisi - OyKullananBiletSayisi;
}

public sealed class KonserBiletDurumuServisi(KonserDbContext db)
{
    public KonserBiletDurumu BuKonserIcinGetir(int konserId)
    {
        var tickets = db.Biletler.AsNoTracking().Where(ticket => ticket.KonserId == konserId && !ticket.GecersizMi);
        var activeCount = tickets.Count();
        var votedCount = tickets.Count(ticket => ticket.OyKullanildiMi);
        return new KonserBiletDurumu(activeCount, votedCount);
    }
}
