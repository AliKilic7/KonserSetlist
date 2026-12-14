using KonserSetlist.Entities;
namespace KonserSetlist.Interfaces;
public interface IEntity { int Id { get; set; } }
public interface ISetlistOlusturucu { List<Sarki> DinamikSetlistGetir(Konser konser); }
public interface IYapayZekaServisi
{
    Task<string> SetlistOptimizeEtAsync(Konser konser, List<Sarki> secilenSarkilar);
    Task<string> CoverOnerisiGetirAsync(Sanatci sanatci);
}
