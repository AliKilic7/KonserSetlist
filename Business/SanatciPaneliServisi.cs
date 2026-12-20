using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using KonserSetlist.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Kesinleşmiş setlistteki bir şarkının sahne durumu.</summary>
public sealed record SahneSarkisi(int SarkiId, bool CalindiMi, string Ad);

/// <summary>
/// Sanatçı panelinin veritabanı işlerini yürütür. Panel formu veritabanına doğrudan
/// erişmez; okuma ve kaydetme işlemleri bu servis ve <see cref="IRepository{T}"/> üzerinden yapılır.
/// Her işlem yalnızca oturum açmış sanatçıya ait kayıtlarla çalışır.
/// </summary>
public sealed class SanatciPaneliServisi
{
    private readonly IRepository<Sanatci> _sanatcilar;
    private readonly IRepository<Konser> _konserler;
    private readonly IRepository<Sarki> _sarkilar;
    private readonly IRepository<KonserSetlistSarki> _kesinSetlist;
    private readonly IRepository<BiletIslemKaydi> _biletIslemleri;

    public const int BiletIslemGecmisiSiniri = 100;

    public SanatciPaneliServisi(KonserDbContext db)
        : this(new GenericRepository<Sanatci>(db), new GenericRepository<Konser>(db), new GenericRepository<Sarki>(db),
               new GenericRepository<KonserSetlistSarki>(db), new GenericRepository<BiletIslemKaydi>(db))
    {
    }

    public SanatciPaneliServisi(
        IRepository<Sanatci> sanatcilar,
        IRepository<Konser> konserler,
        IRepository<Sarki> sarkilar,
        IRepository<KonserSetlistSarki> kesinSetlist,
        IRepository<BiletIslemKaydi> biletIslemleri)
    {
        _sanatcilar = sanatcilar;
        _konserler = konserler;
        _sarkilar = sarkilar;
        _kesinSetlist = kesinSetlist;
        _biletIslemleri = biletIslemleri;
    }

    public string? SanatciAdiGetir(int sanatciId) =>
        _sanatcilar.GetAll().AsNoTracking().Where(x => x.Id == sanatciId).Select(x => x.Ad).SingleOrDefault();

    public string SanatciTuruGetir(int sanatciId) =>
        _sanatcilar.GetAll().AsNoTracking().Where(x => x.Id == sanatciId).Select(x => x.Tur).SingleOrDefault()
        ?? throw new InvalidOperationException("Sanatçı hesabı bulunamadı.");

    public List<Konser> KonserleriGetir(int sanatciId) =>
        _konserler.GetAll()
            .Where(k => k.SanatciId == sanatciId)
            .OrderBy(k => k.KonserTarihi)
            .ThenBy(k => k.KonserAdi)
            .ToList();

    /// <summary>Konseri bulur; konser yoksa veya başka sanatçıya aitse null döner.</summary>
    public Konser? KonserBul(int sanatciId, int konserId) =>
        _konserler.GetAll().SingleOrDefault(k => k.Id == konserId && k.SanatciId == sanatciId);

    public Konser KonserGetir(int sanatciId, int konserId) =>
        KonserBul(sanatciId, konserId)
        ?? throw new InvalidOperationException("Seçili konser bulunamadı veya bu sanatçıya ait değil.");

    public async Task<Konser> KonserGetirAsync(int sanatciId, int konserId, CancellationToken cancellationToken = default) =>
        await _konserler.GetAll().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == konserId && x.SanatciId == sanatciId, cancellationToken)
        ?? throw new InvalidOperationException("Seçilen konser bu sanatçıya ait değil veya bulunamadı.");

    public void SetlistLimitiniKaydet(int sanatciId, int konserId, int limit)
    {
        var concert = KonserGetir(sanatciId, konserId);
        concert.MaxSetlistSarkiSayisi = limit;
        _konserler.Update(concert);
    }

    public void EsitOyTercihiniKaydet(int sanatciId, int konserId, bool tamaminiDahilEt)
    {
        var concert = KonserGetir(sanatciId, konserId);
        concert.EsitOylarinTamaminiDahilEt = tamaminiDahilEt;
        _konserler.Update(concert);
    }

    public void OylamaAcikliginiAyarla(int sanatciId, int konserId, bool acik)
    {
        var concert = KonserGetir(sanatciId, konserId);
        if (SetlistKesinlestiMi(konserId))
            throw new InvalidOperationException("Setlist kesinleştirildikten sonra oylama durumu değiştirilemez.");
        concert.OylamaAcikMi = acik;
        _konserler.Update(concert);
    }

    public bool SetlistKesinlestiMi(int konserId) => _kesinSetlist.GetAll().Any(x => x.KonserId == konserId);

    public List<SahneSarkisi> KesinSetlistGetir(int konserId) =>
        _kesinSetlist.GetAll().AsNoTracking()
            .Where(x => x.KonserId == konserId)
            .OrderBy(x => x.Sira)
            .Select(x => new SahneSarkisi(x.SarkiId, x.CalindiMi, x.Sarki!.Ad))
            .ToList();

    public List<Sarki> RepertuvarGetir(int sanatciId) =>
        _sarkilar.GetAll().AsNoTracking().Where(s => s.SanatciId == sanatciId).ToList();

    public Sarki? SarkiBul(int sanatciId, int sarkiId) =>
        _sarkilar.GetAll().AsNoTracking().SingleOrDefault(x => x.Id == sarkiId && x.SanatciId == sanatciId);

    /// <summary>Seçili konserin son bilet aktarım/iptal işlemlerini (en yeni önce) getirir.</summary>
    public List<BiletIslemKaydi> BiletIslemGecmisiGetir(int sanatciId, int konserId) =>
        _biletIslemleri.GetAll().AsNoTracking()
            .Where(record => record.SanatciId == sanatciId && record.KonserId == konserId)
            .OrderByDescending(record => record.IslemTarihiUtc)
            .ThenByDescending(record => record.Id)
            .Take(BiletIslemGecmisiSiniri)
            .ToList();
}
