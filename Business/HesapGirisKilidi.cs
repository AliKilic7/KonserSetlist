using KonserSetlist.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

public enum HesapGirisDurumu { Basarili, HataliSifre, Kilitli }

/// <summary>
/// Account lockout for admin and community sign-in, using the same rule as group sign-in
/// (<see cref="KonserSetlist.Entities.Sanatci.EnFazlaBasarisizGiris"/> wrong passwords lock the
/// account for <see cref="KonserSetlist.Entities.Sanatci.GirisKilitSuresi"/>). Counter updates are
/// single conditional UPDATE statements, so parallel wrong attempts cannot skip the lock.
/// </summary>
public static class HesapGirisKilidi
{
    public static int EnFazlaBasarisizGiris => KonserSetlist.Entities.Sanatci.EnFazlaBasarisizGiris;
    public static TimeSpan GirisKilitSuresi => KonserSetlist.Entities.Sanatci.GirisKilitSuresi;

    public static async Task<HesapGirisDurumu> DogrulaAsync<T>(
        DbSet<T> hesaplar, T hesap, Func<bool> sifreDogruMu, DateTime? utcNow = null, CancellationToken cancellationToken = default)
        where T : class, IGirisKilitliHesap
    {
        ArgumentNullException.ThrowIfNull(hesap);
        var now = utcNow ?? DateTime.UtcNow;
        if (hesap.GirisKilidiBitisUtc is DateTime lockedUntil && lockedUntil > now)
            return HesapGirisDurumu.Kilitli;

        var id = hesap.Id;
        if (!sifreDogruMu())
        {
            var lockUntil = now.Add(GirisKilitSuresi);
            var limit = EnFazlaBasarisizGiris;
            var updated = await hesaplar
                .Where(x => x.Id == id && (x.GirisKilidiBitisUtc == null || x.GirisKilidiBitisUtc <= now))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.BasarisizGirisSayisi, x => x.BasarisizGirisSayisi + 1 >= limit ? 0 : x.BasarisizGirisSayisi + 1)
                    .SetProperty(x => x.GirisKilidiBitisUtc, x => x.BasarisizGirisSayisi + 1 >= limit ? lockUntil : (DateTime?)null),
                    cancellationToken);
            return updated == 0 ? HesapGirisDurumu.Kilitli : HesapGirisDurumu.HataliSifre;
        }

        var reset = await hesaplar
            .Where(x => x.Id == id && (x.GirisKilidiBitisUtc == null || x.GirisKilidiBitisUtc <= now))
            .ExecuteUpdateAsync(update => update
                .SetProperty(x => x.BasarisizGirisSayisi, 0)
                .SetProperty(x => x.GirisKilidiBitisUtc, (DateTime?)null),
                cancellationToken);
        // A parallel wrong attempt may have locked the account between the read and this update.
        return reset == 0 ? HesapGirisDurumu.Kilitli : HesapGirisDurumu.Basarili;
    }
}
