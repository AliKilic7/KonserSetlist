using KonserSetlist.Entities;
namespace KonserSetlist.Interfaces;
public interface IEntity { int Id { get; set; } }
/// <summary>An account whose sign-in is locked for a while after repeated wrong passwords.</summary>
public interface IGirisKilitliHesap : IEntity { int BasarisizGirisSayisi { get; set; } DateTime? GirisKilidiBitisUtc { get; set; } }
public interface ISetlistOlusturucu { List<Sarki> DinamikSetlistGetir(Konser konser); }
public interface IYapayZekaServisi
{
    Task<string> SetlistOptimizeEtAsync(Konser konser, List<Sarki> secilenSarkilar);
    Task<string> CoverOnerisiGetirAsync(Sanatci sanatci);
}
