using Microsoft.EntityFrameworkCore;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using KonserSetlist.Interfaces;

namespace KonserSetlist.Business;

public sealed record SetlistAdayi(Sarki Sarki, int Oy, int GecmisOy, bool Dahil);

public class SetlistYoneticisi(KonserDbContext db) : ISetlistOlusturucu
{
    public List<Sarki> DinamikSetlistGetir(Konser konser)
    {
        var finalizedIds = db.KesinlesmisSetlistSarkilari.AsNoTracking()
            .Where(x => x.KonserId == konser.Id)
            .OrderBy(x => x.Sira)
            .Select(x => x.SarkiId)
            .ToArray();
        if (finalizedIds.Length > 0)
        {
            var songsById = db.Sarkilar.AsNoTracking()
                .Where(x => finalizedIds.Contains(x.Id))
                .ToDictionary(x => x.Id);
            return finalizedIds.Where(songsById.ContainsKey).Select(id => songsById[id]).ToList();
        }

        var candidates = SetlistAdaylariniGetir(konser).Where(x => x.Dahil).ToList();
        var top = candidates.Take(konser.MaxSetlistSarkiSayisi).ToList();
        if (!konser.EsitOylarinTamaminiDahilEt || top.Count == 0) return top.Select(x => x.Sarki).ToList();

        var cutoffVotes = top[^1].Oy;
        // No-vote ties are not allowed to expand a setlist to the whole repertoire.
        if (cutoffVotes <= 0) return top.Select(x => x.Sarki).ToList();
        return candidates
            .TakeWhile(x => x.Oy >= cutoffVotes)
            .Select(x => x.Sarki)
            .ToList();
    }

    public List<SetlistAdayi> SetlistAdaylariniGetir(Konser konser)
    {
        var songs = db.Sarkilar.AsNoTracking()
            .Where(s => s.SanatciId == konser.SanatciId)
            .ToList();
        var songIds = songs.Select(s => s.Id).ToArray();
        var currentVotes = db.Oylar.AsNoTracking()
            .Where(o => o.KonserId == konser.Id && songIds.Contains(o.SarkiId))
            .GroupBy(o => o.SarkiId)
            .ToDictionary(g => g.Key, g => g.Count());

        var previousConcertIds = db.Konserler.AsNoTracking()
            .Where(k => k.SanatciId == konser.SanatciId && k.Id != konser.Id && k.KonserTarihi < konser.KonserTarihi)
            .Select(k => k.Id)
            .ToArray();
        var pastVotes = db.Oylar.AsNoTracking()
            .Where(o => previousConcertIds.Contains(o.KonserId) && songIds.Contains(o.SarkiId))
            .GroupBy(o => o.SarkiId)
            .ToDictionary(g => g.Key, g => g.Count());
        var excludedIds = db.KonserSarkiTercihleri.AsNoTracking()
            .Where(p => p.KonserId == konser.Id && p.SetlisttenCikar)
            .Select(p => p.SarkiId)
            .ToHashSet();

        return songs
            .Select(s => new SetlistAdayi(s, currentVotes.GetValueOrDefault(s.Id), pastVotes.GetValueOrDefault(s.Id), !excludedIds.Contains(s.Id)))
            .OrderByDescending(x => x.Oy)
            .ThenByDescending(x => x.GecmisOy)
            .ThenBy(x => x.Sarki.Ad, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.Sarki.Id)
            .ToList();
    }

    public Dictionary<int, int> OySayilariniGetir(Konser konser) => db.Oylar
        .Where(o => o.KonserId == konser.Id)
        .GroupBy(o => o.SarkiId)
        .ToDictionary(g => g.Key, g => g.Count());

    public void SarkiTercihiniKaydet(int konserId, int sarkiId, bool dahil)
    {
        if (db.KesinlesmisSetlistSarkilari.Any(x => x.KonserId == konserId))
            throw new InvalidOperationException("Setlist kesinleşti. Kesinleşmiş şarkı seçimi değiştirilemez.");
        var preference = db.KonserSarkiTercihleri.SingleOrDefault(x => x.KonserId == konserId && x.SarkiId == sarkiId);
        if (preference is null)
        {
            if (!dahil) db.KonserSarkiTercihleri.Add(new KonserSarkiTercihi { KonserId = konserId, SarkiId = sarkiId, SetlisttenCikar = true });
        }
        else
        {
            preference.SetlisttenCikar = !dahil;
            if (dahil) db.KonserSarkiTercihleri.Remove(preference);
        }
        db.SaveChanges();
    }
}
