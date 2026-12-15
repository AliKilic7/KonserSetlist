using Microsoft.EntityFrameworkCore;
using KonserSetlist.Entities;

namespace KonserSetlist.DataAccess;

/// <summary>Creates three future demo concerts for every artist and fills only demo concerts to 100 tickets.</summary>
internal static class KonserBiletSeed
{
    private static readonly string[] Mekanlar =
    [
        "İstanbul · Demo Etkinlik",
        "Ankara · Demo Etkinlik",
        "İzmir · Demo Etkinlik"
    ];

    public static void Ekle(KonserDbContext db)
    {
        var artists = db.Sanatcilar.AsNoTracking().OrderBy(x => x.Id).ToList();
        var demoDates = DemoTarihleriGetir();
        foreach (var artist in artists)
        {
            for (var number = 1; number <= 3; number++)
            {
                var name = $"{artist.Ad} Demo Konseri {number}";
                var concert = db.Konserler.SingleOrDefault(x => x.SanatciId == artist.Id && x.KonserAdi == name);
                if (concert is not null)
                {
                    var hasVoteHistory = db.Oylar.Any(vote => vote.KonserId == concert.Id) ||
                                         db.KesinlesmisSetlistSarkilari.Any(song => song.KonserId == concert.Id) ||
                                         db.Biletler.Any(ticket => ticket.KonserId == concert.Id && ticket.OyKullanildiMi);
                    if (concert.KonserTarihi.Date < DateTime.Today && !hasVoteHistory)
                    {
                        KonserDbContext.GecmisKonserBiletleriniSifirla(db, concert.Id);
                        concert.KonserTarihi = demoDates[number - 1];
                    }
                    continue;
                }

                db.Konserler.Add(new Konser
                {
                    KonserAdi = name,
                    Mekan = Mekanlar[number - 1],
                    KonserTarihi = demoDates[number - 1],
                    SanatciId = artist.Id
                });
            }
            db.SaveChanges();
        }

        var legacyCilekesConcert = db.Konserler.SingleOrDefault(concert => concert.KonserAdi == "Çilekeş Demo Konseri");
        if (legacyCilekesConcert is not null && legacyCilekesConcert.KonserTarihi.Date < DateTime.Today &&
            !db.Oylar.Any(vote => vote.KonserId == legacyCilekesConcert.Id) &&
            !db.KesinlesmisSetlistSarkilari.Any(song => song.KonserId == legacyCilekesConcert.Id) &&
            !db.Biletler.Any(ticket => ticket.KonserId == legacyCilekesConcert.Id && ticket.OyKullanildiMi))
        {
            KonserDbContext.GecmisKonserBiletleriniSifirla(db, legacyCilekesConcert.Id);
            legacyCilekesConcert.KonserTarihi = demoDates[0];
            db.SaveChanges();
        }

        var artistNames = artists.ToDictionary(artist => artist.Id, artist => artist.Ad);
        var demoConcerts = db.Konserler.AsNoTracking()
            .Select(concert => new { concert.Id, concert.SanatciId, concert.KonserAdi })
            .AsEnumerable()
            .Where(concert => artistNames.TryGetValue(concert.SanatciId, out var artistName) &&
                (Enumerable.Range(1, 3).Any(number => concert.KonserAdi == $"{artistName} Demo Konseri {number}") ||
                 artistName == "Çilekeş" && concert.KonserAdi == "Çilekeş Demo Konseri"))
            .Select(concert => new { concert.Id, concert.SanatciId })
            .ToList();

        var usedSerialNumbers = db.Biletler.AsNoTracking()
            .Select(ticket => new { ticket.SeriNo, ticket.OncekiSeriNo })
            .ToList()
            .SelectMany(ticket => new[] { ticket.SeriNo, ticket.OncekiSeriNo })
            .Where(serial => !string.IsNullOrWhiteSpace(serial))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var concert in demoConcerts.OrderBy(concert => concert.SanatciId).ThenBy(concert => concert.Id))
        {
            var ticketCount = db.Biletler.Count(x => x.KonserId == concert.Id && !x.GecersizMi);
            while (ticketCount < 100)
            {
                var number = ticketCount + 1;
                var serial = $"GS{concert.SanatciId:000}-K{concert.Id:00000}-B{number:000}";
                while (!usedSerialNumbers.Add(serial))
                {
                    number++;
                    serial = $"GS{concert.SanatciId:000}-K{concert.Id:00000}-B{number:000}";
                }
                db.Biletler.Add(new Bilet { SeriNo = serial, KonserId = concert.Id });
                ticketCount++;
            }
            db.SaveChanges();
        }
    }

    private static DateTime[] DemoTarihleriGetir() => [
        SonrakiCumartesi(DateTime.Today.AddDays(30)),
        SonrakiCumartesi(DateTime.Today.AddDays(90)),
        SonrakiCumartesi(DateTime.Today.AddDays(180))
    ];

    private static DateTime SonrakiCumartesi(DateTime date)
    {
        var daysUntilSaturday = ((int)DayOfWeek.Saturday - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(daysUntilSaturday);
    }
}
