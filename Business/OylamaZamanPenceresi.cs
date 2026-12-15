using KonserSetlist.Entities;

namespace KonserSetlist.Business;

/// <summary>Applies an optional, half-open UTC voting window to a concert.</summary>
public static class OylamaZamanPenceresi
{
    public static string DurumOzetGetir(Konser konser, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(konser);
        var now = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        if (konser.KonserTarihi.Date < now.ToLocalTime().Date) return "Konser tarihi geçti.";
        if (!konser.OylamaAcikMi) return "Sanatçı oylamayı kapattı.";
        if (konser.OylamaBaslangicUtc is { } start && now < DateTime.SpecifyKind(start, DateTimeKind.Utc))
            return $"Oylama {DateTime.SpecifyKind(start, DateTimeKind.Utc).ToLocalTime():dd.MM.yyyy HH:mm} saatinde açılacak.";
        if (konser.OylamaBitisUtc is { } end && now >= DateTime.SpecifyKind(end, DateTimeKind.Utc))
            return "Planlı oylama süresi sona erdi.";
        if (konser.OylamaBitisUtc is { } closing)
            return $"Oylama açık · {DateTime.SpecifyKind(closing, DateTimeKind.Utc).ToLocalTime():dd.MM.yyyy HH:mm} saatinde kapanacak.";
        return "Oylama açık · elle kapatılacak.";
    }

    public static string? MesajGetir(Konser konser, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(konser);
        if (!konser.OylamaAcikMi)
            return "Bu konser için oylama şu anda kapalı. Sanatçı oylamayı yeniden açtığında tekrar deneyebilirsiniz.";

        var now = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        if (konser.OylamaBaslangicUtc is { } start && now < DateTime.SpecifyKind(start, DateTimeKind.Utc))
            return $"Oylama henüz başlamadı. Başlangıç: {DateTime.SpecifyKind(start, DateTimeKind.Utc).ToLocalTime():dd.MM.yyyy HH:mm}.";
        if (konser.OylamaBitisUtc is { } end && now >= DateTime.SpecifyKind(end, DateTimeKind.Utc))
            return $"Oylama sona erdi. Bitiş: {DateTime.SpecifyKind(end, DateTimeKind.Utc).ToLocalTime():dd.MM.yyyy HH:mm}.";

        return null;
    }
}
