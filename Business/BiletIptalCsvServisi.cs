using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace KonserSetlist.Business;

/// <summary>Applies a provider's cancelled/refunded ticket list without deleting ticket or vote history.</summary>
public sealed class BiletIptalCsvServisi(KonserDbContext db)
{
    private const int EnFazlaBilet = 10_000;
    private const int EnFazlaCsvBoyutuBayt = 2_000_000;

    public async Task<BiletIptalOnizleme> CsvdenOnizleAsync(
        int sanatciId, int konserId, string csv, CancellationToken cancellationToken = default)
    {
        var tickets = await BulAsync(sanatciId, konserId, csv, cancellationToken);
        return new BiletIptalOnizleme(
            tickets.Count,
            tickets.Count(ticket => ticket.GecersizMi),
            tickets.Count(ticket => !ticket.GecersizMi),
            tickets.Where(ticket => !ticket.GecersizMi).Take(5).Select(ticket => ticket.SeriNo).ToArray());
    }

    public async Task<BiletIptalSonucu> CsvdenUygulaAsync(
        int sanatciId, int konserId, string csv, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var tickets = await BulAsync(sanatciId, konserId, csv, cancellationToken);
        var toInvalidate = tickets.Where(ticket => !ticket.GecersizMi).ToList();
        foreach (var ticket in toInvalidate) ticket.GecersizMi = true;
        db.BiletIslemKayitlari.Add(new Entities.BiletIslemKaydi
        {
            SanatciId = sanatciId,
            KonserId = konserId,
            IslemTuru = Entities.BiletIslemTuru.Iptal,
            EslesenBiletSayisi = tickets.Count,
            DegisenBiletSayisi = toInvalidate.Count,
            IslemTarihiUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BiletIptalSonucu(toInvalidate.Count, tickets.Count - toInvalidate.Count);
    }

    private async Task<List<Entities.Bilet>> BulAsync(
        int sanatciId, int konserId, string csv, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(csv);
        if (Encoding.UTF8.GetByteCount(csv) > EnFazlaCsvBoyutuBayt)
            throw new InvalidOperationException("CSV dosyası en fazla 2 MB olabilir.");

        var ownsConcert = await db.Konserler.AsNoTracking()
            .AnyAsync(x => x.Id == konserId && x.SanatciId == sanatciId, cancellationToken);
        if (!ownsConcert) throw new InvalidOperationException("Seçili konser bu sanatçıya ait değil veya bulunamadı.");

        var serials = Parse(csv);
        if (serials.Count == 0) throw new InvalidOperationException("CSV dosyasında iptal edilecek seri numarası bulunamadı.");
        if (serials.Count > EnFazlaBilet) throw new InvalidOperationException($"Tek seferde en fazla {EnFazlaBilet:N0} bilet işlenebilir.");
        if (serials.Any(serial => serial.Length < 6 || serial.Length > 40))
            throw new InvalidOperationException("Seri numaraları 6–40 karakter arasında olmalıdır.");

        var tickets = new List<Entities.Bilet>();
        foreach (var chunk in serials.Chunk(500))
        {
            tickets.AddRange(await db.Biletler
                .Where(ticket => ticket.KonserId == konserId && chunk.Contains(ticket.SeriNo))
                .ToListAsync(cancellationToken));
        }

        var foundSerials = tickets.Select(ticket => ticket.SeriNo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = serials.Where(serial => !foundSerials.Contains(serial)).Take(10).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException(
                "İptal listesi seçili konsere ait olmayan veya bulunmayan seri numaraları içeriyor: " + string.Join(", ", missing));
        return tickets;
    }

    private static List<string> Parse(string csv)
    {
        var serials = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = csv.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var firstContentLine = true;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0) continue;
            if (firstContentLine && line.Trim('"').Trim().Equals("SeriNo", StringComparison.OrdinalIgnoreCase))
            {
                firstContentLine = false;
                continue;
            }
            firstContentLine = false;
            if (line.StartsWith('"') && line.EndsWith('"') && line.Length >= 2)
                line = line[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
            if (line.Contains(',') || line.Contains(';'))
                throw new InvalidOperationException($"Satır {index + 1}: CSV tek sütunlu olmalı; SeriNo sütununu ayrı kaydedin.");

            var serial = line.Trim().ToUpperInvariant();
            if (serial.Length < 6 || serial.Length > 40)
                throw new InvalidOperationException($"Satır {index + 1}: Seri numarası 6–40 karakter arasında olmalıdır.");
            if (!seen.Add(serial))
                throw new InvalidOperationException($"Satır {index + 1}: '{serial}' dosyada birden fazla geçiyor.");
            serials.Add(serial);
            if (serials.Count > EnFazlaBilet)
                throw new InvalidOperationException($"Tek seferde en fazla {EnFazlaBilet:N0} bilet işlenebilir.");
        }
        return serials;
    }
}

public sealed record BiletIptalOnizleme(
    int EslesenBiletSayisi, int ZatenGecersizBiletSayisi, int YeniIptalEdilecekBiletSayisi,
    IReadOnlyList<string> OrnekSeriNolari);

public sealed record BiletIptalSonucu(int IptalEdilenBiletSayisi, int ZatenGecersizBiletSayisi);
