using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Http;

namespace KonserSetlist.UI;

internal sealed record MemberSession(string AccessToken, DateTime ExpiresAtUtc, int UserId, string Email,
    int? SanatciId = null, string? SanatciAdi = null)
{
    public bool IsExpired => ExpiresAtUtc <= DateTime.UtcNow;
}

internal static class CommunityApiClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(4) };

    public static async Task<MemberSession> RegisterAsync(string email, string password, CancellationToken cancellationToken = default)
        => await AuthenticateAsync("api/members/register", email, password, cancellationToken);

    public static async Task<MemberSession> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
        => await AuthenticateAsync("api/members/login", email, password, cancellationToken);

    public static async Task<string> AiSohbetAsync(MemberSession? session, string message,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = Authorized(HttpMethod.Post, "api/community/ai/chat", session);
            request.Content = JsonContent.Create(new { message, history = Array.Empty<object>() });
            using var response = await Http.SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("AI asistanından yanıt alınamadı.");
            return result.Reply;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
        {
            throw new InvalidOperationException("Konser Asistanı'na bağlanılamadı. Backend bağlantısını kontrol edip yeniden deneyin.", ex);
        }
    }

    public static async Task GroupRequestAsync(MemberSession session, string name, string genre, string message,
        CancellationToken cancellationToken = default)
    {
        using var request = Authorized(HttpMethod.Post, "api/group-requests", session);
        request.Content = JsonContent.Create(new { name, genre, message });
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    /// <summary>Üyenin bağlı olduğu grubun sanatçı oturumunu açar; hangi grup olduğuna sunucu karar verir.</summary>
    public static async Task<ArtistApiSession> GrupOturumuAcAsync(MemberSession session, CancellationToken cancellationToken = default)
    {
        using var request = Authorized(HttpMethod.Post, "api/members/artist-session", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<GroupSessionResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Grup oturumu açılamadı.");
        return new ArtistApiSession(payload.AccessToken, DateTime.UtcNow.AddSeconds(payload.ExpiresInSeconds), payload.ArtistId, payload.ArtistName, payload.MustChangePassword);
    }

    public static async Task LogoutAsync(MemberSession session, CancellationToken cancellationToken = default)
    {
        using var request = Authorized(HttpMethod.Post, "api/members/logout", session);
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private static async Task<MemberSession> AuthenticateAsync(string route, string email, string password, CancellationToken cancellationToken)
    {
        using var response = await Http.PostAsJsonAsync(new Uri(BaseUrl(), route), new { email, password }, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("E-posta veya parola yanlış. Art arda 5 hatalı denemeden sonra hesap 15 dakika kilitlenir.");
        await EnsureSuccessAsync(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<MemberLoginResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Backend oturum yanıtı vermedi.");
        return new MemberSession(payload.AccessToken, DateTime.UtcNow.AddSeconds(payload.ExpiresInSeconds), payload.UserId, payload.Email,
            payload.ArtistId, payload.ArtistName);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string route, MemberSession? session, bool required = true)
    {
        if (required && (session is null || session.IsExpired))
            throw new UnauthorizedAccessException("Bu işlem için üye girişi gerekli. Oturum açıp yeniden deneyin.");
        var request = new HttpRequestMessage(method, new Uri(BaseUrl(), route));
        if (session is { IsExpired: false }) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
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

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("E-posta veya parola yanlış, ya da oturumun süresi doldu.");
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("message", out var message) && message.ValueKind == System.Text.Json.JsonValueKind.String)
                throw new InvalidOperationException(message.GetString());
        }
        catch (System.Text.Json.JsonException) { }
        throw new HttpRequestException($"Sunucu isteği başarısız oldu ({(int)response.StatusCode}).");
    }

    private sealed record GroupSessionResponse(string AccessToken, int ExpiresInSeconds, int ArtistId, string ArtistName, bool MustChangePassword);
    private sealed record MemberLoginResponse(string AccessToken, int ExpiresInSeconds, int UserId, string Email, int? ArtistId, string? ArtistName);
    private sealed record ChatResponse(string Reply);
}
