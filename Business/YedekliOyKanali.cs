using KonserSetlist.Interfaces;

namespace KonserSetlist.Business;

/// <summary>
/// Önce birincil kanalı (API) dener; yalnızca kanala hiç ulaşılamazsa bilet doğrulamasını yedek kanalla
/// (yerel SQLite) yapar. Oy, oturumu hangi kanal açtıysa o kanala gönderilir; gönderim sırasında başka
/// kanala geçilmez, böylece aynı bilet iki farklı yoldan iki kez oy kullanamaz.
/// </summary>
public sealed class YedekliOyKanali(IOyKanali birincil, IOyKanali yedek) : IOyKanali
{
    public string KanalAdi => birincil.KanalAdi;

    public async Task<OyOturumu> BiletDogrulaAsync(int konserId, string seriNo, CancellationToken cancellationToken = default)
    {
        try
        {
            return await birincil.BiletDogrulaAsync(konserId, seriNo, cancellationToken);
        }
        catch (OyKanaliErisilemezException)
        {
            var session = await yedek.BiletDogrulaAsync(konserId, seriNo, cancellationToken);
            return session with { YedekKanalKullanildi = true };
        }
    }

    public Task OyGonderAsync(OyOturumu oturum, IReadOnlyCollection<int> sarkiIdleri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oturum);
        if (oturum.KanalAdi == birincil.KanalAdi) return birincil.OyGonderAsync(oturum, sarkiIdleri, cancellationToken);
        if (oturum.KanalAdi == yedek.KanalAdi) return yedek.OyGonderAsync(oturum, sarkiIdleri, cancellationToken);
        throw new InvalidOperationException("Oy oturumu tanınmayan bir kanaldan geldi. Biletini yeniden gir.");
    }
}
