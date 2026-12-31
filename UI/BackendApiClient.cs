using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Http;
using System.IO;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

internal static class BackendApiClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(4) };
    // Oy akışında API kapalıysa seyirciyi uzun süre bekletmeden yerel veritabanına geçmek için kısa zaman aşımı.
    private static readonly HttpClient VoteHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// Seyirci oy ekranı için kanal: önce backend API'si, API'ye ulaşılamazsa bu bilgisayardaki SQLite.
    /// API adresi yanlış yapılandırılmışsa doğrudan yerel kanal kullanılır.
    /// </summary>
    public static IOyKanali SeyirciOyKanaliOlustur(DbContextOptions<KonserDbContext> options)
    {
        var local = new YerelOyKanali(options);
        try
        {
            return new YedekliOyKanali(new ApiOyKanali(VoteHttp, BaseUrl()), local);
        }
        catch (InvalidOperationException)
        {
            return local;
        }
    }

    public static async Task<ArtistApiSession> ArtistEmailLoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        using var response = await Http.PostAsJsonAsync(new Uri(BaseUrl(), "api/artists/login-by-email"), new { email, password }, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("Şifre yanlış. Grup başvuruyla açıldıysa başvuruyu yapan üyeliğin şifresini yaz. Art arda 5 hatalı denemeden sonra hesap 15 dakika kilitlenir.");
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new UnauthorizedAccessException("Kısa sürede çok fazla giriş denendi. Bir dakika bekleyip yeniden dene.");
        await EnsureSuccess(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<ArtistLoginResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Backend sanatçı oturum yanıtı vermedi.");
        return new ArtistApiSession(payload.AccessToken, DateTime.UtcNow.AddSeconds(payload.ExpiresInSeconds), payload.ArtistId, payload.ArtistName, payload.MustChangePassword);
    }

    public static async Task ArtistPasswordChangeAsync(ArtistApiSession session, string currentPassword, string newPassword, string confirmPassword, CancellationToken cancellationToken = default)
    {
        using var request = ArtistAuthenticated(HttpMethod.Post, "api/artist/password", session);
        request.Content = JsonContent.Create(new { currentPassword, newPassword, confirmPassword });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
    }

    public static async Task<string> ArtistSetlistAdviceAsync(ArtistApiSession session, int concertId, IReadOnlyList<int> songIds, CancellationToken cancellationToken = default)
    {
        using var request = ArtistAuthenticated(HttpMethod.Post, "api/artist/ai/setlist-order", session);
        request.Content = JsonContent.Create(new { concertId, selectedSongIds = songIds });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<ArtistSetlistAdviceResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("AI setlist yanıtı alınamadı.");
        return result.Advice;
    }

    /// <summary>Setlist taslak ajanını çalıştırır. Taslak yalnız öneridir; setlist değiştirilmez.</summary>
    public static async Task<SetlistAjaniYaniti> ArtistSetlistAgentAsync(ArtistApiSession session, int concertId, CancellationToken cancellationToken = default)
    {
        using var request = ArtistAuthenticated(HttpMethod.Post, "api/artist/ai/setlist-agent", session);
        request.Content = JsonContent.Create(new { concertId });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<SetlistAjaniYaniti>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Setlist ajanı yanıt vermedi.");
    }

    public static async Task<string> ArtistCoverSuggestionsAsync(ArtistApiSession session, CancellationToken cancellationToken = default)
    {
        using var request = ArtistAuthenticated(HttpMethod.Post, "api/artist/ai/cover-suggestions", session);
        request.Content = JsonContent.Create(new { });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<ArtistCoverSuggestionsResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("AI cover yanıtı alınamadı.");
        return result.Suggestions;
    }

    public static async Task<IReadOnlyList<string>> VideoBaslikOnerileriAsync(string serial, string description, CancellationToken cancellationToken = default)
    {
        using var response = await Http.PostAsJsonAsync(new Uri(BaseUrl(), "api/tickets/ai/video-titles"), new { serial, description }, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<TitleSuggestionsResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("AI başlık önerisi yanıtı alınamadı.");
        return payload.Suggestions.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => System.Text.RegularExpressions.Regex.Replace(line, @"^\s*(?:\d+[.)-]?|[-•])\s*", "").Trim())
            .Where(line => line.Length > 0)
            .Take(3)
            .ToArray();
    }

    public static async Task<IReadOnlyList<SongSuggestionItem>> SarkiOnerileriAsync(string serial, IReadOnlyList<int> selectedSongIds, CancellationToken cancellationToken = default)
    {
        using var response = await Http.PostAsJsonAsync(new Uri(BaseUrl(), "api/tickets/ai/song-suggestions"), new { serial, selectedSongIds }, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<SongSuggestionsResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("AI şarkı önerisi yanıtı alınamadı.");
        return payload.Suggestions;
    }

    public static async Task<string> VideoYukleAsync(string serial, string title, string filePath, bool aiConsent, CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(serial), "serial");
        content.Add(new StringContent(title), "title");
        content.Add(new StringContent(aiConsent.ToString()), "aiConsent");
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var fileContent = new StreamContent(stream);
        content.Add(fileContent, "file", Path.GetFileName(filePath));
        using var response = await Http.PostAsync(new Uri(BaseUrl(), "api/tickets/videos"), content, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<VideoUploadResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Video yükleme yanıtı alınamadı.");
        return $"AI ön inceleme: {payload.AiRisk}. {payload.AiReason}\nSon karar admin incelemesinden sonra verilir.";
    }

    public static async Task<AdminOturumu> YoneticiGirisiAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var response = await Http.PostAsJsonAsync(new Uri(BaseUrl(), "api/admin/login"), new { email, password }, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("Admin e-posta adresi veya parolası doğrulanamadı. Art arda 5 hatalı denemeden sonra hesap 15 dakika kilitlenir.");
        await EnsureSuccess(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Backend boş oturum yanıtı verdi.");
        return new AdminOturumu(payload.AccessToken, DateTime.UtcNow.AddSeconds(payload.ExpiresInSeconds), payload.AdminId, payload.Email);
    }

    public static async Task<AdminHesabiYanit> AdminHesabiOlusturAsync(AdminOturumu session, string email, string password, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, "api/admin/admins", session);
        request.Content = JsonContent.Create(new { email, password });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<AdminHesabiYanit>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Backend yeni admin yanıtı vermedi.");
    }

    public static async Task<AdminOyRiskYanit> OyRiskAnaliziAlAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, "api/admin/ai/vote-review", session);
        request.Content = JsonContent.Create(new { });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<AdminOyRiskYanit>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("AI oy inceleme yanıtı alınamadı.");
    }

    public static async Task<IReadOnlyList<VideoIncelemeSatiri>> BekleyenVideolariGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/videos/pending", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<VideoIncelemeSatiri>>(cancellationToken: cancellationToken) ?? [];
    }

    public static async Task<IReadOnlyList<VideoSikayetSatiri>> BekleyenSikayetleriGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/community/reports", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<VideoSikayetSatiri>>(cancellationToken: cancellationToken) ?? [];
    }

    public static async Task SikayetKarariVerAsync(AdminOturumu session, int reportId, bool removeVideo, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, $"api/admin/community/reports/{reportId}/decision", session);
        request.Content = JsonContent.Create(new { removeVideo });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
    }

    public static async Task<IReadOnlyList<AdminHesabiSatiri>> AdminlariGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/admins", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<AdminHesabiSatiri>>(cancellationToken: cancellationToken) ?? [];
    }

    public static async Task<GuvenlikOzeti> GuvenlikOzetiGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/security-summary", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<GuvenlikOzeti>(cancellationToken: cancellationToken)
            ?? new GuvenlikOzeti(0, 0, 0, 0, []);
    }

    public static async Task<IReadOnlyList<ToplulukUyesiSatiri>> ToplulukUyeleriniGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/community/members", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<ToplulukUyesiSatiri>>(cancellationToken: cancellationToken) ?? [];
    }

    public static async Task ToplulukUyesiniSanatciyaAtaAsync(AdminOturumu session, int uyeId, int sanatciId, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Put, $"api/admin/community/members/{uyeId}/artist", session);
        request.Content = JsonContent.Create(new { artistId = sanatciId });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
    }

    public static async Task<IReadOnlyList<GrupBasvuruSatiri>> GrupBasvurulariniGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/community/group-requests", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<GrupBasvuruSatiri>>(cancellationToken: cancellationToken) ?? [];
    }

    public static async Task GrupBasvurusuKarariVerAsync(AdminOturumu session, int requestId, bool approve, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, $"api/admin/community/group-requests/{requestId}/decision", session);
        request.Content = JsonContent.Create(new { approve });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
    }

    public static async Task<string> VideoyuIndirAsync(AdminOturumu session, VideoIncelemeSatiri video, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, $"api/admin/videos/{video.Id}/content", session);
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var extension = video.IcerikTuru switch { "video/quicktime" => ".mov", "video/webm" => ".webm", _ => ".mp4" };
        var path = Path.Combine(Path.GetTempPath(), $"cal-bakalim-video-{Guid.NewGuid():N}{extension}");
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await source.CopyToAsync(destination, cancellationToken);
        return path;
    }

    public static async Task VideoKarariVerAsync(AdminOturumu session, int videoId, string decision, string note, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, $"api/admin/videos/{videoId}/decision", session);
        var apiDecision = decision == "Onaylandi" ? "approve" : "reject";
        request.Content = JsonContent.Create(new { decision = apiDecision, note });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
    }

    public static async Task<IReadOnlyList<GrupOzetSatiri>> GruplariGetirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Get, "api/admin/groups", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<GrupOzetSatiri>>(cancellationToken: cancellationToken) ?? [];
    }

    public static async Task<YeniGrupYanit> GrupOlusturAsync(AdminOturumu session, string name, string genre, string email, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, "api/admin/groups", session);
        request.Content = JsonContent.Create(new { name, genre, email });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<YeniGrupYanit>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Backend yeni grup yanıtı vermedi.");
    }

    public static async Task<string> YoneticiOzetiAlAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, "api/admin/ai/summary", session);
        request.Content = JsonContent.Create(new { });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<SummaryResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Backend AI özeti yanıtı vermedi.");
        return payload.Summary;
    }

    /// <summary>Moderasyon ajanını çalıştırır. Ajan yalnız öneri döndürür; hiçbir kaydı değiştirmez.</summary>
    public static async Task<ModerasyonAjaniYaniti> ModerasyonAjaniniCalistirAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, "api/admin/ai/moderation-agent", session);
        request.Content = JsonContent.Create(new { });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<ModerasyonAjaniYaniti>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Moderasyon ajanı yanıt vermedi.");
    }

    public static async Task<string> AdminAiSohbetAsync(AdminOturumu session, string message, CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = Authenticated(HttpMethod.Post, "api/admin/ai/chat", session);
            request.Content = JsonContent.Create(new { message });
            using var response = await Http.SendAsync(request, cancellationToken);
            await EnsureSuccess(response, cancellationToken);
            var payload = await response.Content.ReadFromJsonAsync<AdminChatResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Backend AI yanıtı vermedi.");
            return payload.Reply;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
        {
            throw new InvalidOperationException("AI Yardımcı'ya bağlanılamadı. Backend bağlantısını kontrol edip yeniden deneyin.", ex);
        }
    }

    public static async Task YoneticiOturumunuKapatAsync(AdminOturumu session, CancellationToken cancellationToken = default)
    {
        using var request = Authenticated(HttpMethod.Post, "api/admin/logout", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string relativeUrl, AdminOturumu session)
    {
        var request = new HttpRequestMessage(method, new Uri(BaseUrl(), relativeUrl));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return request;
    }

    private static HttpRequestMessage ArtistAuthenticated(HttpMethod method, string relativeUrl, ArtistApiSession session)
    {
        if (session.ExpiresAtUtc <= DateTime.UtcNow) throw new UnauthorizedAccessException("Sanatçı oturumunun süresi doldu. Yeniden giriş yapın.");
        var request = new HttpRequestMessage(method, new Uri(BaseUrl(), relativeUrl));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return request;
    }

    private static Uri BaseUrl()
    {
        var configured = Environment.GetEnvironmentVariable("KONSERSETLIST_API_BASE_URL") ?? "http://127.0.0.1:5147/";
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException("KONSERSETLIST_API_BASE_URL geçerli bir http/https adresi olmalı.");
        if (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)
            throw new InvalidOperationException("Uzak backend adresi HTTPS kullanmalı.");
        return YerelApiGuveni.Denetle(new Uri(uri.AbsoluteUri.EndsWith('/') ? uri.AbsoluteUri : uri.AbsoluteUri + "/", UriKind.Absolute));
    }

    private static async Task EnsureSuccess(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("Admin oturumunun süresi doldu. Yeniden giriş yapın.");
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("message", out var message) && message.ValueKind == System.Text.Json.JsonValueKind.String)
                throw new InvalidOperationException(message.GetString());
        }
        catch (System.Text.Json.JsonException) { }
        throw new HttpRequestException($"Backend isteği başarısız oldu ({(int)response.StatusCode}).");
    }

    private sealed record LoginResponse(string AccessToken, int ExpiresInSeconds, int AdminId, string Email);
    private sealed record ArtistLoginResponse(string AccessToken, int ExpiresInSeconds, int ArtistId, string ArtistName, bool MustChangePassword);
    private sealed record SummaryResponse(string Summary);
    private sealed record AdminChatResponse(string Reply, bool AdvisoryOnly);
    private sealed record TitleSuggestionsResponse(string Suggestions);
    private sealed record SongSuggestionsResponse(List<SongSuggestionItem> Suggestions);
    private sealed record VideoUploadResponse(int Id, string Baslik, string AiRisk, string AiReason, string ReviewStatus);
    private sealed record ArtistSetlistAdviceResponse(string Advice, bool AdvisoryOnly);
    private sealed record ArtistCoverSuggestionsResponse(string Suggestions);
}

internal sealed record GrupOzetSatiri(int Id, string Ad, string Tur, string Eposta, int KonserSayisi, int SarkiSayisi, int BiletSayisi, int OySayisi);
internal sealed record YeniGrupYanit(int Id, string Ad, string? Email, bool InvitationEmailSent, string? TemporaryPassword, bool MustChangePasswordAtFirstLogin);
public sealed record ArtistApiSession(string AccessToken, DateTime ExpiresAtUtc, int ArtistId, string Name, bool MustChangePasswordAtFirstLogin);
internal sealed record AdminHesabiYanit(int Id, string Eposta, DateTime OlusturulduUtc);
internal sealed record AdminHesabiSatiri(int Id, string Eposta, DateTime OlusturulduUtc, bool EtkinMi);
internal sealed record ToplulukUyesiSatiri(int Id, string Eposta, DateTime OlusturulduUtc, string Rol, int? SanatciId, string? SanatciAdi, bool EtkinMi);
internal sealed record AdminOyRiskYanit(string Summary, IReadOnlyList<AdminOyRiskOlcusu> Metrics);
internal sealed record AdminOyRiskOlcusu(string Concert, int VoteCount, int VoterCount, int BusiestMinuteVoteCount, int LargestRepeatedSelectionGroup, int RepeatedSelectionGroups);
internal sealed record VideoIncelemeSatiri(int Id, int KonserId, string? Concert, string? Artist, string Baslik, string IcerikTuru, long BoyutBayt, DateTime YuklenmeUtc, string AiRisk, string AiGerekce);
internal sealed record VideoSikayetSatiri(int Id, int VideoId, string? Title, string Reason, string? Reporter, DateTime CreatedAtUtc);
internal sealed record GrupBasvuruSatiri(int Id, string GrupAdi, string Tur, string Mesaj, string Durum, DateTime OlusturulduUtc, string? Eposta);
internal sealed record SongSuggestionItem(int Id, string Reason);
internal sealed record ModerasyonAjaniYaniti(string Report, bool Completed, IReadOnlyList<string> Steps, IReadOnlyList<ModerasyonOneriYaniti> Proposals);
internal sealed record ModerasyonOneriYaniti(string Queue, int TargetId, string Target, string Action, string Priority, string Reason);
internal sealed record SetlistAjaniYaniti(string Report, bool Completed, IReadOnlyList<string> Steps, SetlistTaslakYaniti? Draft);
internal sealed record SetlistTaslakYaniti(string Summary, string TotalDuration, IReadOnlyList<SetlistTaslakSarkiYaniti> Songs);
internal sealed record SetlistTaslakSarkiYaniti(int Id, string Name, string Duration, int Votes, string Reason);
