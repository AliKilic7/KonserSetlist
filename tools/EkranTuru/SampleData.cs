using KonserSetlist.DataAccess;
using KonserSetlist.UI;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.EkranTuru;

/// <summary>Sample members, videos, comments, reports and group requests created through the real local API.</summary>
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
    public string CommentVideoTitle { get; private set; } = "Örnek video";
    public IReadOnlyList<CommunityComment> Comments { get; private set; } = [];

    // Örnek e-postalar yalnızca example.com alan adını kullanır; gerçek kişiye ait değildir.
    private static readonly string[] MemberEmails = ["deniz.ornek@example.com", "ece.ornek@example.com", "mert.ornek@example.com"];
    private static readonly string[] VideoTitles =
    [
        "Kendimden Geriye · ön sıradan",
        "Y.O.K. bis performansı",
        "Konser girişi ve ışık şovu",
        "Açılış şarkısında bütün salonun birlikte söylediği o unutulmaz an",
        "Seyirci koro anı",
    ];

    public static SampleData Create(DbContextOptions<KonserDbContext> options, string dataDirectory, string adminEmail, string adminPassword, Action<string> log)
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

        try { data.FillCommunity(dataDirectory, adminEmail, adminPassword, log); }
        catch (Exception ex) { log($"Topluluk örnek verisi eksik kaldı: {ex.Message}"); }
        return data;
    }

    private void FillCommunity(string dataDirectory, string adminEmail, string adminPassword, Action<string> log)
    {
        // Sample passwords are random per run and never written anywhere.
        var members = MemberEmails.Select(email => Run(CommunityApiClient.RegisterAsync(email, "Ornek-" + Guid.NewGuid().ToString("N")[..12]))).ToList();
        Member = members[0];
        log($"{members.Count} örnek üye kaydedildi.");

        var concerts = Run(CommunityApiClient.ConcertsAsync());
        var videoDirectory = Path.Combine(dataDirectory, "ornek-videolar");
        Directory.CreateDirectory(videoDirectory);
        var uploaded = new List<CommunityUploadResult>();
        for (var index = 0; index < VideoTitles.Length; index++)
        {
            var path = Path.Combine(videoDirectory, $"ornek-video-{index + 1}.mp4");
            File.WriteAllBytes(path, MinimalMp4());
            var uploader = members[index % members.Count];
            uploaded.Add(Run(CommunityApiClient.UploadVideoAsync(uploader, VideoTitles[index], concerts.Count == 0 || index == 3 ? null : concerts[index % concerts.Count].Id, path, aiConsent: false)));
        }
        log($"{uploaded.Count} örnek video yüklendi.");

        try
        {
            Admin = Run(BackendApiClient.YoneticiGirisiAsync(adminEmail, adminPassword));
            // Leave the last video pending so the admin review screen has work in it.
            foreach (var video in uploaded.Take(uploaded.Count - 1))
                Run(BackendApiClient.VideoKarariVerAsync(Admin, video.Id, "Onaylandi", "Örnek veri: onaylandı."));
        }
        catch (Exception ex) { log($"Yönetici örnek işlemleri yapılamadı: {ex.Message}"); }

        var publicVideos = Run(CommunityApiClient.VideosAsync(Member));
        if (publicVideos.Count > 0)
        {
            var first = publicVideos[0];
            CommentVideoTitle = first.Title;
            Run(CommunityApiClient.YorumEkleAsync(members[1], first, "Ön sıradan harika bir açı, ses de çok net!"));
            Run(CommunityApiClient.YorumEkleAsync(members[2], first, "Bu şarkıyı setlistte görmek için oy vermiştim, iyi ki çalındı."));
            Run(CommunityApiClient.YorumEkleAsync(members[0], first, "Teşekkürler! Bir sonraki konserde daha uzun kayıt alacağım."));
            Comments = Run(CommunityApiClient.YorumlariGetirAsync(first, Member));
            foreach (var member in members) Run(CommunityApiClient.VideoBeğenAsync(member, first));
            if (publicVideos.Count > 1)
                Run(CommunityApiClient.SikayetEtAsync(members[2], publicVideos[1], "Video başka bir konsere ait olabilir."));
        }
        Run(CommunityApiClient.GroupRequestAsync(members[1], "Ornek Akustik", "Indie Folk", "Küçük salon konserleri için katılmak istiyoruz."));
        log("Örnek yorum, beğeni, şikayet ve grup başvurusu oluşturuldu.");
    }

    private static T Run<T>(Task<T> task) => task.GetAwaiter().GetResult();
    private static void Run(Task task) => task.GetAwaiter().GetResult();

    /// <summary>A tiny ISO-BMFF header: enough for the API's signature check, not a playable clip.</summary>
    private static byte[] MinimalMp4()
    {
        var bytes = new byte[2048];
        byte[] header = [0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'i', (byte)'s', (byte)'o', (byte)'m', 0, 0, 2, 0,
            (byte)'i', (byte)'s', (byte)'o', (byte)'m', (byte)'m', (byte)'p', (byte)'4', (byte)'1'];
        header.CopyTo(bytes, 0);
        return bytes;
    }
}
