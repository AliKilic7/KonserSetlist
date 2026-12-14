using Microsoft.EntityFrameworkCore;
using KonserSetlist.DataAccess; using KonserSetlist.Entities; using KonserSetlist.Interfaces;
namespace KonserSetlist.Business;
public class SetlistYoneticisi(KonserDbContext db) : ISetlistOlusturucu
{
    public List<Sarki> DinamikSetlistGetir(Konser konser)
    {
        var oylar = db.Oylar.Where(o => o.KonserId == konser.Id).GroupBy(o => o.SarkiId).ToDictionary(g => g.Key, g => g.Count());
        return db.Sarkilar.Where(s => s.SanatciId == konser.SanatciId).AsEnumerable().OrderByDescending(s => oylar.GetValueOrDefault(s.Id)).ThenBy(s => s.Ad).Take(konser.MaxSetlistSarkiSayisi).ToList();
    }
    public Dictionary<int,int> OySayilariniGetir(Konser konser) => db.Oylar.Where(o=>o.KonserId==konser.Id).GroupBy(o=>o.SarkiId).ToDictionary(g=>g.Key,g=>g.Count());
}
