using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Protects voting history when artists manage repertoire entries.</summary>
public sealed class RepertuvarYonetimServisi(KonserDbContext db)
{
    /// <summary>
    /// Repertuvara yeni şarkı ekler. Orijinal sanatçı verilirse kayıt <see cref="CoverSarki"/>,
    /// verilmezse <see cref="OrijinalSarki"/> olarak oluşturulur (kalıtım + çok biçimlilik).
    /// </summary>
    public Sarki SarkiEkle(int sanatciId, string ad, int sureSaniye, string? orijinalSanatci = null, string? duzenlemeNotu = null)
    {
        if (string.IsNullOrWhiteSpace(ad))
            throw new InvalidOperationException("Şarkı adı boş bırakılamaz.");
        if (sureSaniye <= 0)
            throw new InvalidOperationException("Şarkı süresi sıfırdan büyük olmalı.");
        var tur = new SanatciPaneliServisi(db).SanatciTuruGetir(sanatciId);

        Sarki song;
        if (orijinalSanatci is not null || duzenlemeNotu is not null)
        {
            if (string.IsNullOrWhiteSpace(orijinalSanatci) || string.IsNullOrWhiteSpace(duzenlemeNotu))
                throw new InvalidOperationException("Cover sanatçısı ve düzenleme notu zorunludur.");
            song = new CoverSarki { OrijinalSanatci = orijinalSanatci.Trim(), DuzenlemeNotu = duzenlemeNotu.Trim() };
        }
        else
        {
            song = new OrijinalSarki();
        }

        song.Ad = ad;
        song.Tur = tur;
        song.SanatciId = sanatciId;
        song.SureSaniye = sureSaniye;
        new GenericRepository<Sarki>(db).Add(song);
        return song;
    }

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
