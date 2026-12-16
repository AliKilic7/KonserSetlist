using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

public sealed record SanatciSifreDegisimSonucu(bool Basarili, string Mesaj);

public sealed class SanatciSifreDegistirmeServisi(KonserDbContext db)
{
    public async Task<SanatciSifreDegisimSonucu> SifreDegistirAsync(
        int sanatciId,
        string eskiSifre,
        string yeniSifre,
        string tekrarSifre,
        CancellationToken cancellationToken = default,
        bool kurtarilabilirKopyaSakla = true)
    {
        var artist = await db.Sanatcilar.SingleOrDefaultAsync(x => x.Id == sanatciId, cancellationToken);
        if (artist is null) return new(false, "Sanatçı hesabı bulunamadı.");
        if (!artist.SifreDogrula(eskiSifre)) return new(false, "Başlangıç veya mevcut şifre doğru değil.");
        if (string.IsNullOrWhiteSpace(yeniSifre) || yeniSifre.Length < 8)
            return new(false, "Yeni şifre en az 8 karakter olmalı.");
        if (yeniSifre == eskiSifre) return new(false, "Yeni şifre mevcut şifreden farklı olmalı.");
        if (yeniSifre != tekrarSifre) return new(false, "Yeni şifre ve tekrarı eşleşmiyor.");

        artist.SifreBelirle(yeniSifre, kurtarilabilirKopyaSakla: kurtarilabilirKopyaSakla);
        await db.SaveChangesAsync(cancellationToken);
        return new(true, "Şifre değiştirildi.");
    }
}
