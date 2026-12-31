using KonserSetlist.DataAccess;
using KonserSetlist.UI;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.EkranTuru;

/// <summary>Sample members and group requests created through the real local API.</summary>
internal sealed class SampleData
{
    public int ConcertId { get; private init; }
    public int TicketId { get; private init; }
    public string TicketSerial { get; private init; } = "";
    public int ArtistId { get; private init; }
    public MemberSession Member { get; private set; } = null!;
    public AdminOturumu? Admin { get; private set; }
    public IReadOnlyList<SongSuggestionItem> Suggestions { get; private init; } = [];
    public IReadOnlyDictionary<int, string> SongNames { get; private init; } = new Dictionary<int, string>();

    // Örnek e-postalar yalnızca example.com alan adını kullanır; gerçek kişiye ait değildir.
    private static readonly string[] MemberEmails = ["deniz.ornek@example.com", "ece.ornek@example.com", "mert.ornek@example.com"];
    public static SampleData Create(DbContextOptions<KonserDbContext> options, string adminEmail, string adminPassword, Action<string> log)
    {
        using var db = new KonserDbContext(options);
        var ticket = db.Biletler.AsNoTracking().Include(item => item.Konser)
            .Where(item => !item.GecersizMi && !item.OyKullanildiMi && item.Konser != null && item.Konser.KonserTarihi >= DateTime.Today)
            .OrderBy(item => item.Konser!.KonserTarihi).ThenBy(item => item.Id)
            .First();
        var concert = ticket.Konser!;
        var songs = db.Sarkilar.AsNoTracking().Where(song => song.SanatciId == concert.SanatciId).OrderBy(song => song.Id).Take(6).ToList();
        var data = new SampleData
        {
            ConcertId = concert.Id,
            TicketId = ticket.Id,
            TicketSerial = ticket.SeriNo,
            ArtistId = concert.SanatciId,
            Suggestions = songs.Take(3).Select((song, index) => new SongSuggestionItem(song.Id,
                index switch
                {
                    0 => "Seçtiğin şarkılarla aynı albümden, seyircinin en çok eşlik ettiği parça.",
                    1 => "Tempoyu yükseltir; setlistin ortasında iyi bir geçiş olur.",
                    _ => "Akustik bir kapanış için uygun.",
                })).ToList(),
            SongNames = songs.ToDictionary(song => song.Id, song => song.Ad),
        };
        log($"Örnek konser: {concert.KonserAdi}, bilet kimliği {ticket.Id}");

        try { data.FillCommunity(adminEmail, adminPassword, log); }
        catch (Exception ex) { log($"Üye örnek verisi eksik kaldı: {ex.Message}"); }
        return data;
    }

    private void FillCommunity(string adminEmail, string adminPassword, Action<string> log)
    {
        // Sample passwords are random per run and never written anywhere.
        var members = MemberEmails.Select(email => Run(CommunityApiClient.RegisterAsync(email, "Ornek-" + Guid.NewGuid().ToString("N")[..12]))).ToList();
        Member = members[0];
        log($"{members.Count} örnek üye kaydedildi.");

        try
        {
            Admin = Run(BackendApiClient.YoneticiGirisiAsync(adminEmail, adminPassword));
        }
        catch (Exception ex) { log($"Yönetici örnek işlemleri yapılamadı: {ex.Message}"); }

        Run(CommunityApiClient.GroupRequestAsync(members[1], "Ornek Akustik", "Indie Folk", "Küçük salon konserleri için katılmak istiyoruz."));
        log("Örnek grup başvurusu oluşturuldu.");
    }

    private static T Run<T>(Task<T> task) => task.GetAwaiter().GetResult();
    private static void Run(Task task) => task.GetAwaiter().GetResult();
}
