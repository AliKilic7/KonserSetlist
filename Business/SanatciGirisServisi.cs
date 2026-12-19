using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

public sealed record SanatciGirisSonucu(bool Basarili, bool Kilitli, string Mesaj, bool IlkGirisSifreDegisimiZorunlu = false);

public sealed class SanatciGirisServisi(KonserDbContext db)
{
    public async Task<SanatciGirisSonucu> GirisDogrulaAsync(int sanatciId, string sifre, DateTime? utcNow = null)
    {
        var artist = await db.Sanatcilar.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sanatciId);
        if (artist is null)
            return new SanatciGirisSonucu(false, false, "Seçilen sanatçı bulunamadı.");

        var now = utcNow ?? DateTime.UtcNow;
        if (artist.GirisKilidiBitisUtc is DateTime lockedUntil && lockedUntil > now)
            return new SanatciGirisSonucu(false, true, KilitMesaji(lockedUntil - now));

        if (!artist.SifreDogrula(sifre))
        {
            var lockUntil = now.Add(Sanatci.GirisKilitSuresi);
            var updated = await db.Sanatcilar
                .Where(x => x.Id == sanatciId && (x.GirisKilidiBitisUtc == null || x.GirisKilidiBitisUtc <= now))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.BasarisizGirisSayisi, x => x.BasarisizGirisSayisi + 1 >= Sanatci.EnFazlaBasarisizGiris ? 0 : x.BasarisizGirisSayisi + 1)
                    .SetProperty(x => x.GirisKilidiBitisUtc, x => x.BasarisizGirisSayisi + 1 >= Sanatci.EnFazlaBasarisizGiris ? lockUntil : null));
            if (updated == 0)
            {
                var currentLock = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == sanatciId).Select(x => x.GirisKilidiBitisUtc).SingleOrDefaultAsync();
                return currentLock is DateTime currentUntil && currentUntil > now
                    ? new SanatciGirisSonucu(false, true, KilitMesaji(currentUntil - now))
                    : new SanatciGirisSonucu(false, false, "Sanatçı hesabı bulunamadı. Yeniden deneyin.");
            }

            var state = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == sanatciId)
                .Select(x => new { x.BasarisizGirisSayisi, x.GirisKilidiBitisUtc }).SingleAsync();
            if (state.GirisKilidiBitisUtc is DateTime newLock && newLock > now)
                return new SanatciGirisSonucu(false, true, KilitMesaji(newLock - now));
            var attemptsLeft = Sanatci.EnFazlaBasarisizGiris - state.BasarisizGirisSayisi;
            return new SanatciGirisSonucu(false, false, $"Şifre yanlış. {attemptsLeft} deneme hakkınız kaldı.");
        }

        var reset = await db.Sanatcilar
            .Where(x => x.Id == sanatciId && (x.GirisKilidiBitisUtc == null || x.GirisKilidiBitisUtc <= now))
            .ExecuteUpdateAsync(update => update
                .SetProperty(x => x.BasarisizGirisSayisi, 0)
                .SetProperty(x => x.GirisKilidiBitisUtc, (DateTime?)null));
        if (reset == 0)
        {
            var currentLock = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == sanatciId).Select(x => x.GirisKilidiBitisUtc).SingleOrDefaultAsync();
            return currentLock is DateTime currentUntil && currentUntil > now
                ? new SanatciGirisSonucu(false, true, KilitMesaji(currentUntil - now))
                : new SanatciGirisSonucu(false, false, "Sanatçı hesabı bulunamadı. Yeniden deneyin.");
        }
        if (SifreOzeti.YenidenOzetlenmeli(artist.SifreHash))
        {
            // Eski tur sayısıyla saklanan özet, doğru parola elimizdeyken 600.000 tura yükseltilir.
            var yeniOzet = SifreOzeti.Uret(sifre);
            await db.Sanatcilar.Where(x => x.Id == sanatciId && x.SifreHash == artist.SifreHash)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.SifreHash, yeniOzet));
        }
        return new SanatciGirisSonucu(true, false, "", artist.IlkGirisSifreDegisimiZorunlu);
    }

    private static string KilitMesaji(TimeSpan remaining)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
        return $"Çok sayıda hatalı giriş yapıldı. Güvenlik için hesap geçici olarak kilitlendi; yaklaşık {minutes} dakika sonra tekrar deneyin.";
    }
}
