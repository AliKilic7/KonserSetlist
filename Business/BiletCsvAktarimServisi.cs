using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Text;

namespace KonserSetlist.Business;

/// <summary>Imports ticket identifiers supplied by an authorized ticketing provider.</summary>
public sealed class BiletCsvAktarimServisi(KonserDbContext db)
{
    public const int EnFazlaBilet = 10_000;
    public const int EnFazlaCsvBoyutuBayt = 2_000_000;
    public const string CsvSablonu = "SeriNo\r\nORNEK-2027-000001\r\n";

    public async Task<int> CsvdenAktarAsync(
        int sanatciId,
        int konserId,
        string csv,
        CancellationToken cancellationToken = default)
    {
        var normalized = await DogrulaVeHazirlaAsync(sanatciId, konserId, csv, cancellationToken);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            db.Biletler.AddRange(normalized.Select(x => new Bilet { SeriNo = x.Serial, KonserId = konserId }));
            db.BiletIslemKayitlari.Add(new BiletIslemKaydi
            {
                SanatciId = sanatciId,
                KonserId = konserId,
                IslemTuru = BiletIslemTuru.Aktarim,
                EslesenBiletSayisi = normalized.Count,
                DegisenBiletSayisi = normalized.Count,
                IslemTarihiUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return normalized.Count;
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqliteException { SqliteErrorCode: 19 })
        {
            throw new InvalidOperationException("Seri numaralarından biri aktarım sırasında başka bir işlemde kaydedildi. Listeyi yenileyip tekrar deneyin.", ex);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
        {
            throw new InvalidOperationException("Veritabanı başka bir aktarım tarafından kullanılıyor. Birkaç saniye bekleyip tekrar deneyin.", ex);
        }
    }

    public async Task<BiletCsvAktarimOnizlemesi> CsvdenOnizleAsync(
        int sanatciId,
        int konserId,
        string csv,
        CancellationToken cancellationToken = default)
    {
        var normalized = await DogrulaVeHazirlaAsync(sanatciId, konserId, csv, cancellationToken);
        return new BiletCsvAktarimOnizlemesi(normalized.Count, normalized.Take(5).Select(x => x.Serial).ToArray());
    }

    private async Task<List<(int Line, string Serial)>> DogrulaVeHazirlaAsync(
        int sanatciId,
        int konserId,
        string csv,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(csv);
        if (Encoding.UTF8.GetByteCount(csv) > EnFazlaCsvBoyutuBayt)
            throw new InvalidOperationException($"CSV dosyası en fazla {EnFazlaCsvBoyutuBayt / 1_000_000} MB olabilir.");
        var concert = await db.Konserler.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == konserId && x.SanatciId == sanatciId, cancellationToken)
            ?? throw new InvalidOperationException("Seçili konser bu sanatçıya ait değil veya bulunamadı.");
        if (concert.KonserTarihi.Date < DateTime.Today)
            throw new InvalidOperationException("Tarihi geçmiş konsere yeni bilet aktarılamaz.");

        var entries = Parse(csv);
        if (entries.Count == 0) throw new InvalidOperationException("CSV dosyasında aktarılacak seri numarası bulunamadı.");
        if (entries.Count > EnFazlaBilet) throw new InvalidOperationException($"Tek seferde en fazla {EnFazlaBilet:N0} bilet aktarılabilir.");

        var normalized = new List<(int Line, string Serial)>(entries.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        foreach (var entry in entries)
        {
            var serial = entry.Value.Trim().ToUpperInvariant();
            try { _ = new Bilet { SeriNo = serial, KonserId = konserId }; }
            catch (ArgumentException ex) { errors.Add($"Satır {entry.Line}: {ex.Message}"); continue; }
            if (!seen.Add(serial)) errors.Add($"Satır {entry.Line}: '{serial}' dosyada birden fazla geçiyor.");
            normalized.Add((entry.Line, serial));
        }
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Take(20)));

        var existing = new List<(string CurrentSerial, string PreviousSerial, int ConcertId)>();
        foreach (var chunk in normalized.Select(x => x.Serial).Chunk(500))
        {
            var matches = await db.Biletler.AsNoTracking()
                .Where(x => chunk.Contains(x.SeriNo) || chunk.Contains(x.OncekiSeriNo))
                .Select(x => new { x.SeriNo, x.OncekiSeriNo, x.KonserId })
                .ToListAsync(cancellationToken);
            existing.AddRange(matches.Select(x => (x.SeriNo, x.OncekiSeriNo, x.KonserId)));
        }
        if (existing.Count > 0)
        {
            var currentSerials = existing.Select(x => x.CurrentSerial).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var previousSerials = existing.Where(x => !string.IsNullOrWhiteSpace(x.PreviousSerial))
                .Select(x => x.PreviousSerial).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var concertByCurrentSerial = existing.GroupBy(x => x.CurrentSerial, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().ConcertId, StringComparer.OrdinalIgnoreCase);
            var conflicts = normalized.Where(x => currentSerials.Contains(x.Serial) || previousSerials.Contains(x.Serial))
                .Select(x => previousSerials.Contains(x.Serial)
                    ? $"Satır {x.Line}: '{x.Serial}' arşivlenmiş bilet geçmişinde bulunuyor, tekrar kullanılamaz."
                    : concertByCurrentSerial[x.Serial] == konserId
                        ? $"Satır {x.Line}: '{x.Serial}' bu konserde zaten kayıtlı."
                        : $"Satır {x.Line}: '{x.Serial}' başka bir konsere kayıtlı.")
                .Take(20);
            throw new InvalidOperationException(string.Join(Environment.NewLine, conflicts));
        }
        return normalized;
    }

    private static List<(int Line, string Value)> Parse(string csv)
    {
        var entries = new List<(int, string)>();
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

            // One-column CSV: remove a valid pair of quotes, but reject extra columns rather than
            // accidentally importing a different provider field as a ticket identifier.
            if (line.StartsWith('"') && line.EndsWith('"') && line.Length >= 2) line = line[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
            if (line.Contains(',') || line.Contains(';'))
                throw new InvalidOperationException($"Satır {index + 1}: CSV tek sütunlu olmalı; SeriNo sütununu ayrı kaydedin.");
            entries.Add((index + 1, line));
            if (entries.Count > EnFazlaBilet)
                throw new InvalidOperationException($"Tek seferde en fazla {EnFazlaBilet:N0} bilet aktarılabilir.");
        }
        return entries;
    }
}

public sealed record BiletCsvAktarimOnizlemesi(int BiletSayisi, IReadOnlyList<string> OrnekSeriNolari);
