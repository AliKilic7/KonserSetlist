using Microsoft.EntityFrameworkCore;
using KonserSetlist.Entities;

namespace KonserSetlist.DataAccess;

/// <summary>Creates three future demo concerts for every artist and fills only demo concerts to 100 tickets.</summary>
internal static class KonserBiletSeed
{
    private static readonly DateTime[] DemoTarihleri =
    [
        new(2027, 2, 13),
        new(2027, 5, 15),
        new(2027, 9, 18)
    ];

    private static readonly string[] Mekanlar =
    [
        "İstanbul · Demo Etkinlik",
        "Ankara · Demo Etkinlik",
        "İzmir · Demo Etkinlik"
    ];

    public static void Ekle(KonserDbContext db)
    {
        var artists = db.Sanatcilar.AsNoTracking().OrderBy(x => x.Id).ToList();
        foreach (var artist in artists)
        {
            for (var number = 1; number <= 3; number++)
            {
                var name = $"{artist.Ad} Demo Konseri {number}";
                if (db.Konserler.Any(x => x.SanatciId == artist.Id && x.KonserAdi == name)) continue;

                db.Konserler.Add(new Konser
                {
                    KonserAdi = name,
                    Mekan = Mekanlar[number - 1],
                    KonserTarihi = DemoTarihleri[number - 1],
                    SanatciId = artist.Id
                });
            }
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
            .Select(x => x.SeriNo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var concert in demoConcerts.OrderBy(concert => concert.SanatciId).ThenBy(concert => concert.Id))
        {
            var ticketCount = db.Biletler.Count(x => x.KonserId == concert.Id);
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
}
