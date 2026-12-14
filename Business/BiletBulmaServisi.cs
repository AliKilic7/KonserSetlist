using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Business;

/// <summary>Finds a current ticket first and uses retired serials only for expiry feedback.</summary>
public sealed class BiletBulmaServisi(KonserDbContext db)
{
    public async Task<Bilet?> SeriNoIleGetirAsync(string seriNo, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(seriNo)) return null;
        var normalized = seriNo.Trim().ToUpperInvariant();
        var active = await db.Biletler
            .Include(x => x.Konser!)
            .ThenInclude(x => x.Sanatci)
            .FirstOrDefaultAsync(x => x.SeriNo == normalized, cancellationToken);
        if (active is not null) return active;

        return await db.Biletler
            .Include(x => x.Konser!)
            .ThenInclude(x => x.Sanatci)
            .Where(x => x.OncekiSeriNo == normalized)
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
