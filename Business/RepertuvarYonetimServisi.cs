using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Protects voting history when artists manage repertoire entries.</summary>
public sealed class RepertuvarYonetimServisi(KonserDbContext db)
{
    public async Task SarkiBilgisiGuncelleAsync(int sanatciId, int sarkiId, string ad, int sureSaniye, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ad))
            throw new InvalidOperationException("Şarkı adı boş bırakılamaz.");
        if (sureSaniye <= 0)
            throw new InvalidOperationException("Şarkı süresi sıfırdan büyük olmalı.");

        var song = await db.Sarkilar.SingleOrDefaultAsync(x => x.Id == sarkiId && x.SanatciId == sanatciId, cancellationToken)
            ?? throw new InvalidOperationException("Şarkı bu sanatçının repertuvarında bulunamadı.");
        if (await db.KesinlesmisSetlistSarkilari.AnyAsync(x => x.SarkiId == sarkiId, cancellationToken))
            throw new InvalidOperationException("Bu şarkı kesinleşmiş bir konser setlistinde yer alıyor. Setlist kaydını korumak için düzenlenemez.");
        if (await db.Oylar.AnyAsync(x => x.SarkiId == sarkiId, cancellationToken))
            throw new InvalidOperationException("Bu şarkıya seyirci oy vermiş. Oy geçmişi değişmesin diye adı ve süresi düzenlenemez.");
        song.Ad = ad.Trim();
        song.SureSaniye = sureSaniye;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SarkiSilAsync(int sanatciId, int sarkiId, CancellationToken cancellationToken = default)
    {
        var song = await db.Sarkilar.SingleOrDefaultAsync(x => x.Id == sarkiId && x.SanatciId == sanatciId, cancellationToken)
            ?? throw new InvalidOperationException("Şarkı bu sanatçının repertuvarında bulunamadı.");
        if (await db.KesinlesmisSetlistSarkilari.AnyAsync(x => x.SarkiId == sarkiId, cancellationToken))
            throw new InvalidOperationException("Bu şarkı kesinleşmiş bir konser setlistinde yer alıyor. Setlist kaydını korumak için silinemez.");
        var hasVotes = await db.Oylar.AnyAsync(x => x.SarkiId == sarkiId, cancellationToken);
        if (hasVotes)
            throw new InvalidOperationException("Bu şarkının seyirci oy geçmişi var. Oy kayıtlarını korumak için şarkı silinemez.");

        db.Sarkilar.Remove(song);
        await db.SaveChangesAsync(cancellationToken);
    }
}
