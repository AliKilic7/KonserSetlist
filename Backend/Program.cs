using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using KonserSetlist.Backend;

var builder = WebApplication.CreateBuilder(args);
var dataDirectory = Environment.GetEnvironmentVariable("KONSERSETLIST_DATA_DIRECTORY")
    ?? Environment.GetEnvironmentVariable("KONSER_SETLIST_DATA_DIR")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KonserSetlist");
Directory.CreateDirectory(dataDirectory);
var databasePath = Path.Combine(dataDirectory, "konser-setlist.db");
var videoStorageDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("KONSERSETLIST_VIDEO_DIRECTORY") ?? Path.Combine(dataDirectory, "videos"));
var dbOptions = new DbContextOptionsBuilder<KonserDbContext>()
    .UseSqlite($"Data Source={databasePath};Default Timeout=10")
    .Options;
var aiHttpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
var adminPassword = Environment.GetEnvironmentVariable("KONSERSETLIST_ADMIN_PASSWORD");
var adminEmail = Environment.GetEnvironmentVariable("KONSERSETLIST_ADMIN_EMAIL")?.Trim();
if (string.IsNullOrWhiteSpace(adminEmail))
{
    if (builder.Environment.IsDevelopment()) adminEmail = "admin@local";
    else if (!string.IsNullOrWhiteSpace(adminPassword)) throw new InvalidOperationException("Production ortamında KONSERSETLIST_ADMIN_EMAIL tanımlanmalı.");
}
var adminSessions = new ConcurrentDictionary<string, AdminSession>(StringComparer.Ordinal);
var artistSessions = new ConcurrentDictionary<string, ArtistSession>(StringComparer.Ordinal);
var ticketVoteSessions = new ConcurrentDictionary<string, TicketVoteSession>(StringComparer.Ordinal);
// Masaüstü uygulaması API'yi yerel ağda telefon oylaması için açtığında bu bayrağı verir.
// Bu modda bilgisayar dışından gelen istekler yalnız seyirci oylama sayfasına ve oy uçlarına ulaşabilir.
var guvenlikGunlugu = new GuvenlikGunlugu(dataDirectory);
var seyirciAgModu = string.Equals(Environment.GetEnvironmentVariable("KONSERSETLIST_SEYIRCI_AGI"), "1", StringComparison.Ordinal);
if (!builder.Environment.IsDevelopment() && !string.IsNullOrEmpty(adminPassword) && adminPassword.Length < 16)
    throw new InvalidOperationException("Production ortamında yönetici parolası en az 16 karakter olmalı.");

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownProxies.Clear();
    foreach (var proxyAddress in (Environment.GetEnvironmentVariable("KONSERSETLIST_TRUSTED_PROXIES") ?? "")
                 .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (!IPAddress.TryParse(proxyAddress, out var address))
            throw new InvalidOperationException("KONSERSETLIST_TRUSTED_PROXIES yalnızca virgülle ayrılmış proxy IP adresleri içermeli.");
        options.KnownProxies.Add(address);
    }
});

builder.WebHost.ConfigureKestrel(options =>
{
    // Sunucu yazılımının adını ve sürümünü yanıtlarda açığa vermez.
    options.AddServerHeader = false;
        options.Limits.MaxRequestBodySize = 42 * 1024 * 1024;
    options.Limits.MaxConcurrentConnections = 200;
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(30);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
});
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 42 * 1024 * 1024);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(ClientAddress(context), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 120,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(ClientAddress(context), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = 5,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true
    }));
    options.AddPolicy("ticket", context => RateLimitPartition.GetFixedWindowLimiter(ClientAddress(context), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = 20,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true
    }));
    options.AddPolicy("ai", context => RateLimitPartition.GetFixedWindowLimiter(ClientAddress(context), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = 10,
        Window = TimeSpan.FromHours(1),
        QueueLimit = 0,
        AutoReplenishment = true
    }));
    options.AddPolicy("video", context => RateLimitPartition.GetFixedWindowLimiter(ClientAddress(context), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true
    }));
    options.AddPolicy("social", context => RateLimitPartition.GetFixedWindowLimiter(ClientAddress(context), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
    }));
});

var app = builder.Build();
app.UseForwardedHeaders();
// Her yanıtta (JSON, hata, video) temel güvenlik başlıkları. Statik sayfalar kendi CSP'lerini
// UseStaticFiles içinde belirler; burada yalnız CSP tanımlanmamışsa en kısıtlı politika eklenir.
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (!headers.ContainsKey("Cache-Control")) headers.CacheControl = "no-store";
        if (!headers.ContainsKey("Content-Security-Policy"))
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        return Task.CompletedTask;
    });
    await next();
});
if (seyirciAgModu)
{
    app.Use(async (context, next) =>
    {
        var remote = context.Connection.RemoteIpAddress;
        if (remote is { IsIPv4MappedToIPv6: true }) remote = remote.MapToIPv4();
        if (remote is not null && !IPAddress.IsLoopback(remote) && !SeyirciAgYoluIzinli(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next();
    });
}
app.Use(async (context, next) =>
{
    var sizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
    if (sizeFeature is { IsReadOnly: false })
    {
        var isVideoUpload = HttpMethods.IsPost(context.Request.Method) && context.Request.Path.Equals("/api/tickets/videos", StringComparison.OrdinalIgnoreCase);
        var isCommunityVideoUpload = HttpMethods.IsPost(context.Request.Method) && context.Request.Path.Equals("/api/community/videos", StringComparison.OrdinalIgnoreCase);
        sizeFeature.MaxRequestBodySize = isVideoUpload ? 26 * 1024 * 1024 : isCommunityVideoUpload ? 42 * 1024 * 1024 : 2 * 1024 * 1024;
    }
    await next();
});
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
// Güvenlik olaylarını (giriş denemeleri, yetkisiz erişim, hız sınırı) logs klasörüne yazar.
// Hız sınırı yanıtlarını da görebilmesi için rate limiter'dan önce çalışır.
app.Use(async (context, next) =>
{
    await next();
    var path = context.Request.Path;
    var status = context.Response.StatusCode;
    var hesap = context.Items.TryGetValue("guvenlik-hesap", out var h) ? h as string : null;
    var adres = ClientAddress(context);
    var yol = path.Value;
    var girisYolu = HttpMethods.IsPost(context.Request.Method) &&
                    (path.Equals("/api/admin/login", StringComparison.OrdinalIgnoreCase) ||
                     path.Equals("/api/artists/login", StringComparison.OrdinalIgnoreCase) ||
                     path.Equals("/api/artists/login-by-email", StringComparison.OrdinalIgnoreCase) ||
                     path.Equals("/api/members/login", StringComparison.OrdinalIgnoreCase));
    if (status == StatusCodes.Status429TooManyRequests) guvenlikGunlugu.Yaz(GuvenlikGunlugu.HizSiniri, hesap, adres, yol);
    else if (girisYolu && status == StatusCodes.Status200OK) guvenlikGunlugu.Yaz(GuvenlikGunlugu.BasariliGiris, hesap, adres, yol);
    else if (girisYolu && status == StatusCodes.Status401Unauthorized)
        guvenlikGunlugu.Yaz(context.Items.ContainsKey("guvenlik-kilitli") ? GuvenlikGunlugu.KilitliHesap : GuvenlikGunlugu.BasarisizGiris, hesap, adres, yol);
    else if (status is StatusCodes.Status401Unauthorized or StatusCodes.Status404NotFound && HttpMethods.IsPost(context.Request.Method) &&
             (path.Equals("/api/tickets/validate", StringComparison.OrdinalIgnoreCase) || path.Equals("/api/votes", StringComparison.OrdinalIgnoreCase)))
        guvenlikGunlugu.Yaz(GuvenlikGunlugu.BiletDogrulamaBasarisiz, null, adres, yol);
    else if (status is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden &&
             (path.StartsWithSegments("/api/admin", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/api/artist", StringComparison.OrdinalIgnoreCase)))
        guvenlikGunlugu.Yaz(GuvenlikGunlugu.YetkisizErisim, null, adres, yol);
});
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        var headers = context.Context.Response.Headers;
        headers.CacheControl = "no-store";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-Frame-Options"] = "DENY";
        headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; media-src 'self' blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    }
});

using (var db = new KonserDbContext(dbOptions))
{
    db.Database.EnsureCreated();
    db.EnsureSchemaUpdates();
    if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
    {
        var normalizedEmail = AdminHesabiGuvenligi.EpostayiNormallestir(adminEmail);
        if (!db.AdminHesaplari.Any(account => account.EpostaNorm == normalizedEmail))
        {
            db.AdminHesaplari.Add(new AdminHesabi
            {
                Eposta = adminEmail,
                EpostaNorm = normalizedEmail,
                SifreHash = AdminHesabiGuvenligi.SifreHashle(adminPassword)
            });
            db.SaveChanges();
        }
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Masaüstü uygulaması bu API'yi kendisinin başlattığını doğrular (port gaspına karşı). Anahtar yalnız
// masaüstünün verdiği ortam değişkenindedir; uç yalnız bu bilgisayardan gelen isteklere yanıt verir.
var yerelKimlikAnahtari = Environment.GetEnvironmentVariable(YerelApiKimligi.AnahtarOrtamDegiskeni);
if (!string.IsNullOrEmpty(yerelKimlikAnahtari))
{
    app.MapGet(YerelApiKimligi.KimlikYolu, (HttpContext context, string? meydan) =>
    {
        var remote = context.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote))
            return Results.NotFound();
        return YerelApiKimligi.MeydanOkumaGecerli(meydan)
            ? Results.Ok(new { kanit = YerelApiKimligi.KanitHesapla(yerelKimlikAnahtari, meydan!) })
            : Results.BadRequest();
    });
}
// Masaüstü uygulaması kapanır ya da çökerse API de kapanır; portta sahipsiz süreç kalmaz.
if (int.TryParse(Environment.GetEnvironmentVariable(YerelApiKimligi.EbeveynSurecOrtamDegiskeni), out var ebeveynSurecId))
{
    _ = Task.Run(async () =>
    {
        try
        {
            using var ebeveyn = System.Diagnostics.Process.GetProcessById(ebeveynSurecId);
            await ebeveyn.WaitForExitAsync();
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { return; }
        app.Lifetime.StopApplication();
    });
}

app.MapPost("/api/admin/login", async (AdminLoginRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    context.Items["guvenlik-hesap"] = "admin:" + (request.Email ?? "");
    if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password)) return Results.Unauthorized();
    await using var db = new KonserDbContext(dbOptions);
    var email = AdminHesabiGuvenligi.EpostayiNormallestir(request.Email);
    var account = await db.AdminHesaplari.AsNoTracking().SingleOrDefaultAsync(x => x.EpostaNorm == email && x.EtkinMi, cancellationToken);
    if (account is null)
    {
        // Same PBKDF2 cost as a real account, so response time does not reveal which e-mails exist.
        AdminHesabiGuvenligi.SahteDogrulamaYap(request.Password);
        return Results.Unauthorized();
    }
    var loginResult = await HesapGirisKilidi.DogrulaAsync(db.AdminHesaplari, account,
        () => AdminHesabiGuvenligi.SifreyiDogrula(request.Password, account.SifreHash), cancellationToken: cancellationToken);
    // Locked and wrong-password answers look the same, so lock state does not confirm an account.
    if (loginResult == HesapGirisDurumu.Kilitli) context.Items["guvenlik-kilitli"] = true;
    if (loginResult != HesapGirisDurumu.Basarili) return Results.Unauthorized();
    if (AdminHesabiGuvenligi.YenidenOzetlenmeli(account.SifreHash))
    {
        // Eski tur sayısıyla saklanan özet, doğru parola elimizdeyken 600.000 tura yükseltilir.
        var yeniOzet = AdminHesabiGuvenligi.SifreHashle(request.Password);
        await db.AdminHesaplari.Where(x => x.Id == account.Id && x.SifreHash == account.SifreHash)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.SifreHash, yeniOzet), cancellationToken);
    }

    foreach (var expired in adminSessions.Where(pair => pair.Value.ExpiresAtUtc <= DateTime.UtcNow).Select(pair => pair.Key))
        adminSessions.TryRemove(expired, out _);
    var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    adminSessions[token] = new AdminSession(account.Id, account.Eposta, DateTime.UtcNow.AddMinutes(30));
    return Results.Ok(new AdminLoginResponse(token, 1800, account.Id, account.Eposta));
}).RequireRateLimiting("login");

app.MapGet("/api/artists", () =>
{
    using var db = new KonserDbContext(dbOptions);
    var artists = db.Sanatcilar.AsNoTracking().OrderBy(x => x.Ad)
        .Select(x => new { x.Id, x.Ad, x.Tur }).ToList();
    return Results.Ok(artists);
});

app.MapPost("/api/artists/login", async (ArtistLoginRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    context.Items["guvenlik-hesap"] = $"sanatci#{request.ArtistId}";
    await using var db = new KonserDbContext(dbOptions);
    var result = await new SanatciGirisServisi(db).GirisDogrulaAsync(request.ArtistId, request.Password ?? "");
    if (!result.Basarili) return Results.Unauthorized();
    foreach (var expired in artistSessions.Where(pair => pair.Value.ExpiresAtUtc <= DateTime.UtcNow).Select(pair => pair.Key))
        artistSessions.TryRemove(expired, out _);
    var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    artistSessions[token] = new ArtistSession(request.ArtistId, DateTime.UtcNow.AddMinutes(30), result.IlkGirisSifreDegisimiZorunlu);
    var artist = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == request.ArtistId)
        .Select(x => new { x.Id, x.Ad, x.IlkGirisSifreDegisimiZorunlu }).SingleAsync(cancellationToken);
    return Results.Ok(new ArtistLoginResponse(token, 1800, artist.Id, artist.Ad, artist.IlkGirisSifreDegisimiZorunlu));
}).RequireRateLimiting("login");

app.MapPost("/api/artists/login-by-email", async (ArtistEmailLoginRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    context.Items["guvenlik-hesap"] = "sanatci:" + (request.Email ?? "");
    var email = AdminHesabiGuvenligi.EpostayiNormallestir(request.Email ?? "");
    await using var db = new KonserDbContext(dbOptions);
    var artist = await db.Sanatcilar.AsNoTracking().SingleOrDefaultAsync(x => x.EpostaNorm == email && email != "", cancellationToken);
    if (artist is null)
    {
        AdminHesabiGuvenligi.SahteDogrulamaYap(request.Password);
        return Results.Unauthorized();
    }
    var result = await new SanatciGirisServisi(db).GirisDogrulaAsync(artist.Id, request.Password ?? "");
    if (!result.Basarili) return Results.Unauthorized();
    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    artistSessions[token] = new ArtistSession(artist.Id, DateTime.UtcNow.AddMinutes(30), result.IlkGirisSifreDegisimiZorunlu);
    return Results.Ok(new ArtistLoginResponse(token, 1800, artist.Id, artist.Ad, result.IlkGirisSifreDegisimiZorunlu));
}).RequireRateLimiting("login");

var artistApi = app.MapGroup("/api/artist").AddEndpointFilter(async (context, next) =>
{
    var header = context.HttpContext.Request.Headers.Authorization.ToString();
    var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : string.Empty;
    if (!artistSessions.TryGetValue(token, out var session) || session.ExpiresAtUtc <= DateTime.UtcNow)
    {
        artistSessions.TryRemove(token, out _);
        return Results.Unauthorized();
    }
    var currentPath = context.HttpContext.Request.Path.Value ?? string.Empty;
    if (session.MustChangePassword && !currentPath.EndsWith("/password", StringComparison.OrdinalIgnoreCase) &&
        !currentPath.EndsWith("/logout", StringComparison.OrdinalIgnoreCase))
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    context.HttpContext.Items["artist-id"] = session.ArtistId;
    return await next(context);
});

artistApi.MapPost("/ai/setlist-order", async (ArtistSetlistAiRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    if (request.SelectedSongIds is null || request.SelectedSongIds.Count is < 1 or > 50 || request.SelectedSongIds.Distinct().Count() != request.SelectedSongIds.Count)
        return Results.BadRequest(new { message = "Setlist için 1–50 benzersiz şarkı seçin." });
    await using var db = new KonserDbContext(dbOptions);
    var concert = await db.Konserler.SingleOrDefaultAsync(x => x.Id == request.ConcertId && x.SanatciId == artistId, cancellationToken);
    if (concert is null) return Results.NotFound(new { message = "Konser bulunamadı." });
    if (request.SelectedSongIds.Count > concert.MaxSetlistSarkiSayisi)
        return Results.BadRequest(new { message = "Seçilen şarkı sayısı konserin setlist limitini aşamaz." });
    var songs = await db.Sarkilar.AsNoTracking().Where(x => request.SelectedSongIds.Contains(x.Id) && x.SanatciId == artistId).ToListAsync(cancellationToken);
    if (songs.Count != request.SelectedSongIds.Count) return Results.BadRequest(new { message = "Yalnızca bu grubun repertuvarındaki şarkılar kullanılabilir." });
    var ai = new GeminiAiServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    var advice = await ai.SetlistOptimizeEtAsync(concert, request.SelectedSongIds.Select(id => songs.Single(song => song.Id == id)).ToList());
    return Results.Ok(new { advice, advisoryOnly = true });
}).RequireRateLimiting("ai");

artistApi.MapPost("/ai/cover-suggestions", async (HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    await using var db = new KonserDbContext(dbOptions);
    var artist = await db.Sanatcilar.AsNoTracking().Include(x => x.Sarkilar).SingleOrDefaultAsync(x => x.Id == artistId, cancellationToken);
    if (artist is null) return Results.NotFound();
    var ai = new GeminiAiServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    return Results.Ok(new { suggestions = await ai.CoverOnerisiGetirAsync(artist) });
}).RequireRateLimiting("ai");

artistApi.MapPost("/ai/setlist-agent", async (ArtistSetlistAgentRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    await using var db = new KonserDbContext(dbOptions);
    var concert = await db.Konserler.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.ConcertId && x.SanatciId == artistId, cancellationToken);
    if (concert is null) return Results.NotFound(new { message = "Konser bulunamadı." });
    if (await db.KesinlesmisSetlistSarkilari.AnyAsync(x => x.KonserId == concert.Id, cancellationToken))
        return Results.Conflict(new { message = "Bu konserin setlisti kesinleşmiş; ajan yeni taslak hazırlamaz." });
    var candidates = new SetlistYoneticisi(db).SetlistAdaylariniGetir(concert);
    if (candidates.Count == 0) return Results.BadRequest(new { message = "Repertuvarda şarkı yok. Önce repertuvara şarkı ekleyin." });
    var agent = new KonserSetlist.Business.Ajanlar.SetlistTaslakAjani(
        new KonserSetlist.Business.Ajanlar.GeminiAjanModeli(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash"),
        concert, candidates);
    var result = await agent.CalistirAsync($"{concert.KonserAdi} konseri için oylara dayalı setlist taslağı hazırla.", cancellationToken);
    var draft = result.Oneriler.LastOrDefault();
    return Results.Ok(new
    {
        report = result.Rapor,
        completed = result.Tamamlandi,
        steps = result.Adimlar,
        draft = draft is null ? null : new
        {
            summary = draft.Ozet,
            totalDuration = draft.ToplamSure,
            songs = draft.Sarkilar.Select(x => new { id = x.SarkiId, name = x.Ad, duration = x.Sure, votes = x.Oy, reason = x.Neden })
        },
        advisoryOnly = true
    });
}).RequireRateLimiting("ai");

artistApi.MapPost("/logout", (HttpContext context) =>
{
    artistSessions.TryRemove(BearerToken(context), out _);
    return Results.NoContent();
});

artistApi.MapGet("/me", async (HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    await using var db = new KonserDbContext(dbOptions);
    var artist = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == artistId)
        .Select(x => new { x.Id, x.Ad, x.Tur, x.IlkGirisSifreDegisimiZorunlu }).SingleOrDefaultAsync(cancellationToken);
    return artist is null ? Results.NotFound() : Results.Ok(artist);
});

artistApi.MapPost("/password", async (PasswordChangeRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    await using var db = new KonserDbContext(dbOptions);
    var result = await new SanatciSifreDegistirmeServisi(db).SifreDegistirAsync(
        artistId, request.CurrentPassword ?? "", request.NewPassword ?? "", request.ConfirmPassword ?? "",
        cancellationToken, kurtarilabilirKopyaSakla: false);
    if (!result.Basarili) return Results.BadRequest(new { message = result.Mesaj });
    var artistPasswordHash = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == artistId).Select(x => x.SifreHash).SingleAsync(cancellationToken);
    var linkedAccount = await db.ToplulukHesaplari.SingleOrDefaultAsync(x => x.SanatciId == artistId, cancellationToken);
    if (linkedAccount is not null)
    {
        linkedAccount.SifreHash = artistPasswordHash;
        await db.SaveChangesAsync(cancellationToken);
    }
    var token = BearerToken(context);
    if (artistSessions.TryGetValue(token, out var session))
        artistSessions[token] = session with { MustChangePassword = false };
    return Results.Ok(new { message = result.Mesaj });
});

artistApi.MapGet("/dashboard", async (HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    await using var db = new KonserDbContext(dbOptions);
    var concerts = await db.Konserler.AsNoTracking().Where(x => x.SanatciId == artistId)
        .OrderBy(x => x.KonserTarihi)
        .Select(x => new
        {
            x.Id,
            x.KonserAdi,
            x.Mekan,
            x.KonserTarihi,
            x.MaxSetlistSarkiSayisi,
            BiletSayisi = db.Biletler.Count(ticket => ticket.KonserId == x.Id),
            OyKullananBilet = db.Biletler.Count(ticket => ticket.KonserId == x.Id && ticket.OyKullanildiMi),
            OySayisi = db.Oylar.Count(vote => vote.KonserId == x.Id)
        }).ToListAsync(cancellationToken);
    return Results.Ok(new { concerts });
});

// Web sanatçı paneli için salt okunur canlı oy sıralaması; masaüstündeki SetlistYoneticisi kurallarını (eşitlik bozma, hariç tutulan şarkılar, kesinleşmiş liste) aynen kullanır.
artistApi.MapGet("/concerts/{id:int}/ranking", async (int id, HttpContext context, CancellationToken cancellationToken) =>
{
    var artistId = (int)context.Items["artist-id"]!;
    await using var db = new KonserDbContext(dbOptions);
    var concert = await db.Konserler.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.SanatciId == artistId, cancellationToken);
    if (concert is null) return Results.NotFound(new { message = "Konser bulunamadı." });
    var setlist = new SetlistYoneticisi(db);
    var candidates = setlist.SetlistAdaylariniGetir(concert);
    var setlistIds = setlist.DinamikSetlistGetir(concert).Select(song => song.Id).ToList();
    var finalized = await db.KesinlesmisSetlistSarkilari.AsNoTracking().AnyAsync(x => x.KonserId == concert.Id, cancellationToken);
    return Results.Ok(new
    {
        concert.Id,
        concert.KonserAdi,
        concert.Mekan,
        concert.KonserTarihi,
        concert.MaxSetlistSarkiSayisi,
        votingStatus = OylamaZamanPenceresi.DurumOzetGetir(concert, DateTime.UtcNow),
        finalized,
        setlist = setlistIds,
        songs = candidates.Select(item => new
        {
            item.Sarki.Id,
            item.Sarki.Ad,
            item.Sarki.Tur,
            item.Sarki.SureSaniye,
            votes = item.Oy,
            pastVotes = item.GecmisOy,
            included = item.Dahil,
            inSetlist = setlistIds.Contains(item.Sarki.Id)
        })
    });
});

// Oturum geçerli olsa bile hesap pasifleştirilmişse ya da silinmişse erişim hemen kesilir.
int? AktifYoneticiId(HttpContext context)
{
    var token = BearerToken(context);
    if (!adminSessions.TryGetValue(token, out var session) || session.ExpiresAtUtc <= DateTime.UtcNow)
    {
        adminSessions.TryRemove(token, out _);
        return null;
    }
    using var db = new KonserDbContext(dbOptions);
    if (db.AdminHesaplari.AsNoTracking().Any(x => x.Id == session.AdminId && x.EtkinMi)) return session.AdminId;
    foreach (var pasif in adminSessions.Where(pair => pair.Value.AdminId == session.AdminId).Select(pair => pair.Key))
        adminSessions.TryRemove(pasif, out _);
    return null;
}

var admin = app.MapGroup("/api/admin").AddEndpointFilter(async (context, next) =>
    AktifYoneticiId(context.HttpContext) is null ? Results.Unauthorized() : await next(context));

admin.MapPost("/logout", (HttpContext context) =>
{
    adminSessions.TryRemove(BearerToken(context), out _);
    return Results.NoContent();
});

admin.MapGet("/admins", () =>
{
    using var db = new KonserDbContext(dbOptions);
    var accounts = db.AdminHesaplari.AsNoTracking().OrderBy(x => x.Eposta)
        .Select(x => new { x.Id, x.Eposta, x.OlusturulduUtc, x.EtkinMi }).ToList();
    return Results.Ok(accounts);
});

admin.MapGet("/community/members", async (CancellationToken cancellationToken) =>
{
    await using var db = new KonserDbContext(dbOptions);
    var members = await db.ToplulukHesaplari.AsNoTracking().OrderBy(x => x.EpostaNorm)
        .Select(x => new
        {
            x.Id,
            x.Eposta,
            x.OlusturulduUtc,
            Rol = x.Rol == "Sanatci" ? "Sanatçı" : x.Rol == "Uye" ? "Üye" : x.Rol,
            x.SanatciId,
            SanatciAdi = db.Sanatcilar.Where(artist => artist.Id == x.SanatciId).Select(artist => artist.Ad).FirstOrDefault(),
            x.EtkinMi
        }).ToListAsync(cancellationToken);
    return Results.Ok(members);
});

admin.MapPut("/community/members/{id:int}/artist", async (int id, AssignCommunityArtistRequest request, CancellationToken cancellationToken) =>
{
    await using var db = new KonserDbContext(dbOptions);
    var member = await db.ToplulukHesaplari.SingleOrDefaultAsync(x => x.Id == id && x.EtkinMi, cancellationToken);
    if (member is null) return Results.NotFound(new { message = "Etkin kullanıcı hesabı bulunamadı." });
    if (member.Rol == "Admin") return Results.Conflict(new { message = "Admin hesabı sanatçı hesabına atanamaz." });

    var artist = await db.Sanatcilar.SingleOrDefaultAsync(x => x.Id == request.ArtistId, cancellationToken);
    if (artist is null) return Results.NotFound(new { message = "Sanatçı hesabı bulunamadı." });
    if (string.IsNullOrWhiteSpace(member.EpostaNorm) || member.EpostaNorm != artist.EpostaNorm)
        return Results.Conflict(new { message = "Atama için kullanıcı ve sanatçı hesabının e-posta adresleri aynı olmalıdır." });
    if (member.SanatciId.HasValue && member.SanatciId != artist.Id)
        return Results.Conflict(new { message = "Kullanıcı başka bir sanatçı hesabına atanmış." });
    if (await db.ToplulukHesaplari.AnyAsync(x => x.Id != member.Id && x.SanatciId == artist.Id, cancellationToken))
        return Results.Conflict(new { message = "Bu sanatçı hesabına başka bir kullanıcı atanmış." });

    await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
    member.Rol = "Sanatci";
    member.SanatciId = artist.Id;
    artist.SifreHashiniAyarla(member.SifreHash);
    await db.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
    foreach (var token in artistSessions.Where(pair => pair.Value.ArtistId == artist.Id).Select(pair => pair.Key))
        artistSessions.TryRemove(token, out _);
    return Results.Ok(new { member.Id, member.Eposta, member.Rol, member.SanatciId, artist.Ad });
});

admin.MapPost("/ai/chat", async (AdminChatRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 1000)
        return Results.BadRequest(new { message = "Mesaj 1–1000 karakter arasında olmalı." });
    await using var db = new KonserDbContext(dbOptions);
    var videos = await db.KullaniciVideolari.AsNoTracking()
        .Where(x => x.IncelemeDurumu == VideoIncelemeDurumu.Bekliyor || x.AiRiskSeviyesi != VideoRiskSeviyesi.Dusuk)
        .OrderBy(x => x.YuklenmeUtc).Take(100)
        .Select(x => new { x.Id, x.Baslik, Status = x.IncelemeDurumu.ToString(), Risk = x.AiRiskSeviyesi.ToString(), x.AiGerekce, x.KonserId })
        .ToListAsync(cancellationToken);
    var reports = await db.VideoSikayetleri.AsNoTracking().Where(x => !x.IncelendiMi)
        .OrderBy(x => x.OlusturulduUtc).Take(200)
        .Select(x => new { x.VideoId, x.Neden, x.OlusturulduUtc }).ToListAsync(cancellationToken);
    var context = System.Text.Json.JsonSerializer.Serialize(new { videos, openReports = reports });
    var ai = new GeminiAiServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    var reply = await ai.YoneticiSohbetiAsync(context, request.Message);
    return Results.Ok(new { reply, advisoryOnly = true });
}).RequireRateLimiting("ai");

admin.MapPost("/ai/moderation-agent", async (CancellationToken cancellationToken) =>
{
    await using var db = new KonserDbContext(dbOptions);
    var agent = new KonserSetlist.Business.Ajanlar.ModerasyonAjani(
        new KonserSetlist.Business.Ajanlar.GeminiAjanModeli(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash"),
        new EfModerasyonVeriKaynagi(db));
    var result = await agent.CalistirAsync("Bekleyen videoları, açık şikayetleri ve sanatçı / grup başvurularını incele; her biri için admin onayına karar önerisi hazırla.", cancellationToken);
    return Results.Ok(new
    {
        report = result.Rapor,
        completed = result.Tamamlandi,
        steps = result.Adimlar,
        proposals = result.Oneriler.Select(x => new
        {
            queue = x.Kuyruk.ToString(),
            targetId = x.HedefId,
            target = x.Hedef,
            action = x.Eylem.ToString(),
            priority = x.Oncelik,
            reason = x.Gerekce
        }),
        advisoryOnly = true
    });
}).RequireRateLimiting("ai");

admin.MapGet("/videos/pending", async (CancellationToken cancellationToken) =>
{
    await using var db = new KonserDbContext(dbOptions);
    var pending = await db.KullaniciVideolari.AsNoTracking()
        .Where(video => video.IncelemeDurumu == VideoIncelemeDurumu.Bekliyor)
        .OrderBy(video => video.YuklenmeUtc)
        .Select(video => new
        {
            video.Id,
            video.KonserId,
            Concert = db.Konserler.Where(concert => concert.Id == video.KonserId).Select(concert => concert.KonserAdi).FirstOrDefault(),
            Artist = db.Konserler.Where(concert => concert.Id == video.KonserId).Select(concert => concert.Sanatci!.Ad).FirstOrDefault(),
            video.Baslik,
            video.IcerikTuru,
            video.BoyutBayt,
            video.YuklenmeUtc,
            AiRisk = video.AiRiskSeviyesi.ToString(),
            video.AiGerekce
        }).ToListAsync(cancellationToken);
    return Results.Ok(pending);
});

admin.MapGet("/videos/{id:int}/content", async Task<IResult> (int id, CancellationToken cancellationToken) =>
{
    await using var db = new KonserDbContext(dbOptions);
    var video = await db.KullaniciVideolari.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    if (video is null) return Results.NotFound(new { message = "Video bulunamadı." });
    var safeName = Path.GetFileName(video.DepolamaAnahtari);
    var path = Path.Combine(videoStorageDirectory, safeName);
    if (!File.Exists(path)) return Results.NotFound(new { message = "Video dosyası depolamada bulunamadı." });
    return Results.File(path, video.IcerikTuru, enableRangeProcessing: true);
});

admin.MapPost("/videos/{id:int}/decision", async (int id, VideoDecisionRequest request, HttpContext context, CancellationToken cancellationToken) =>
{
    if (request.Note?.Length > 500) return Results.BadRequest(new { message = "Admin notu en fazla 500 karakter olabilir." });
    var decision = request.Decision?.Trim().ToLowerInvariant();
    if (decision is not ("approve" or "reject")) return Results.BadRequest(new { message = "Karar approve veya reject olmalı." });
    await using var db = new KonserDbContext(dbOptions);
    var video = await db.KullaniciVideolari.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    if (video is null) return Results.NotFound(new { message = "Video bulunamadı." });
    if (video.IncelemeDurumu != VideoIncelemeDurumu.Bekliyor) return Results.Conflict(new { message = "Video için insan admin kararı daha önce verilmiş." });
    var session = adminSessions.GetValueOrDefault(BearerToken(context));
    if (session is null) return Results.Unauthorized();
    video.IncelemeDurumu = decision == "approve" ? VideoIncelemeDurumu.Onaylandi : VideoIncelemeDurumu.Reddedildi;
    video.KararNotu = request.Note?.Trim() ?? "";
    video.KararVerenAdminId = session.AdminId;
    video.KararUtc = DateTime.UtcNow;
    await db.SaveChangesAsync(cancellationToken);
    return Results.Ok(new { video.Id, decision = video.IncelemeDurumu.ToString(), message = "Admin kararı kaydedildi." });
});

CommunityApi.Map(app, dbOptions, videoStorageDirectory, aiHttpClient, AktifYoneticiId);

admin.MapPost("/admins", (CreateAdminRequest request) =>
{
    var email = request.Email?.Trim() ?? "";
    if (email.Length > 254 || !MailAddress.TryCreate(email, out var address) || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new { message = "Geçerli bir e-posta adresi yazın." });
    if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length is < 12 or > 128)
        return Results.BadRequest(new { message = "Admin parolası 12–128 karakter arasında olmalı." });
    using var db = new KonserDbContext(dbOptions);
    var normalizedEmail = AdminHesabiGuvenligi.EpostayiNormallestir(email);
    if (db.AdminHesaplari.Any(account => account.EpostaNorm == normalizedEmail))
        return Results.Conflict(new { message = "Bu e-posta için admin hesabı zaten var." });
    var adminAccount = new AdminHesabi
    {
        Eposta = email,
        EpostaNorm = normalizedEmail,
        SifreHash = AdminHesabiGuvenligi.SifreHashle(request.Password)
    };
    db.AdminHesaplari.Add(adminAccount);
    db.SaveChanges();
    return Results.Created($"/api/admin/admins/{adminAccount.Id}", new { adminAccount.Id, adminAccount.Eposta, adminAccount.OlusturulduUtc });
});

admin.MapGet("/security-summary", () => Results.Ok(guvenlikGunlugu.Ozet(TimeSpan.FromHours(24))));

admin.MapGet("/dashboard", () =>
{
    using var db = new KonserDbContext(dbOptions);
    return Results.Ok(new
    {
        groups = db.Sanatcilar.Count(),
        concerts = db.Konserler.Count(),
        tickets = db.Biletler.Count(),
        votes = db.Oylar.Count()
    });
});

admin.MapGet("/groups", () =>
{
    using var db = new KonserDbContext(dbOptions);
    var groups = db.Sanatcilar.AsNoTracking().OrderBy(x => x.Ad).Select(x => new
    {
        x.Id,
        x.Ad,
        x.Tur,
        Eposta = x.Eposta,
        KonserSayisi = x.Konserler.Count,
        SarkiSayisi = x.Sarkilar.Count,
        BiletSayisi = db.Biletler.Count(ticket => ticket.Konser != null && ticket.Konser.SanatciId == x.Id),
        OySayisi = db.Oylar.Count(vote => db.Konserler.Any(concert => concert.Id == vote.KonserId && concert.SanatciId == x.Id))
    }).ToList();
    return Results.Ok(groups);
});

admin.MapPost("/groups", async (CreateGroupRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
        return Results.BadRequest(new { message = "Grup adı 1–120 karakter arasında olmalı." });
    if ((request.Genre?.Trim().Length ?? 0) > KonserYonetimServisi.EnFazlaTurUzunlugu)
        return Results.BadRequest(new { message = $"Müzik türü en fazla {KonserYonetimServisi.EnFazlaTurUzunlugu} karakter olabilir." });
    var email = request.Email?.Trim() ?? "";
    if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsedEmail) || !string.Equals(parsedEmail.Address, email, StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new { message = "Grup hesabı için geçerli bir e-posta adresi zorunlu." });
    using var db = new KonserDbContext(dbOptions);
    var name = request.Name.Trim();
    if (await GrupAdiKarsilastirici.KayitliMiAsync(db, name, cancellationToken))
        return Results.Conflict(new { message = "Bu grup adı zaten kayıtlı." });
    var normalizedEmail = AdminHesabiGuvenligi.EpostayiNormallestir(email);
    if (db.Sanatcilar.Any(x => x.EpostaNorm == normalizedEmail && x.EpostaNorm != ""))
        return Results.Conflict(new { message = "Bu e-posta başka bir grup hesabına bağlı." });

    var temporaryPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
    var group = new Sanatci
    {
        Ad = name,
        Eposta = email,
        EpostaNorm = normalizedEmail,
        Tur = string.IsNullOrWhiteSpace(request.Genre) ? "Belirtilmedi" : request.Genre.Trim(),
        YeniGrupMu = true
    };
    group.SifreBelirle(temporaryPassword, ilkGirisSifreDegisimiZorunlu: true, kurtarilabilirKopyaSakla: false);
    db.Sanatcilar.Add(group);
    await db.SaveChangesAsync(cancellationToken);
    var emailSent = await MailGonderimServisi.GrupDavetiniGonderAsync(email, name, temporaryPassword, cancellationToken);
    return Results.Created($"/api/admin/groups/{group.Id}", new
    {
        group.Id,
        group.Ad,
        email = group.Eposta,
        invitationEmailSent = emailSent,
        temporaryPassword = emailSent ? null : temporaryPassword,
        mustChangePasswordAtFirstLogin = true
    });
});

admin.MapPost("/concerts", (CreateConcertRequest request) =>
{
    if (KonserYonetimServisi.KonserBilgisiHatasi(request.Name, request.Venue, request.Date, request.MaxSongs, DateTime.Today) is { } hata)
        return Results.BadRequest(new { message = hata });
    using var db = new KonserDbContext(dbOptions);
    if (!db.Sanatcilar.Any(x => x.Id == request.ArtistId)) return Results.NotFound(new { message = "Grup bulunamadı." });
    var concert = new Konser
    {
        KonserAdi = request.Name.Trim(),
        Mekan = request.Venue.Trim(),
        KonserTarihi = request.Date.Date,
        MaxSetlistSarkiSayisi = request.MaxSongs,
        SanatciId = request.ArtistId
    };
    db.Konserler.Add(concert);
    db.SaveChanges();
    return Results.Created($"/api/admin/concerts/{concert.Id}", new { concert.Id, concert.KonserAdi });
});

admin.MapPost("/ai/summary", async (CancellationToken cancellationToken) =>
{
    using var db = new KonserDbContext(dbOptions);
    var overview = db.Sanatcilar.AsNoTracking().OrderBy(x => x.Ad).Select(x => new
    {
        x.Ad,
        x.Tur,
        Concerts = x.Konserler.Count,
        Songs = x.Sarkilar.Count,
        Tickets = db.Biletler.Count(ticket => ticket.Konser != null && ticket.Konser.SanatciId == x.Id),
        Votes = db.Oylar.Count(vote => db.Konserler.Any(concert => concert.Id == vote.KonserId && concert.SanatciId == x.Id))
    }).ToList();
    var ai = new GeminiAiServisi(aiHttpClient,
        Environment.GetEnvironmentVariable("GEMINI_API_KEY"),
        Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    var response = await ai.SistemOzetiniAnalizEtAsync(System.Text.Json.JsonSerializer.Serialize(overview));
    return Results.Ok(new { summary = response });
}).RequireRateLimiting("ai");

admin.MapPost("/ai/vote-review", async (CancellationToken cancellationToken) =>
{
    await using var db = new KonserDbContext(dbOptions);
    var concerts = await db.Konserler.AsNoTracking().OrderByDescending(concert => concert.KonserTarihi).ToListAsync(cancellationToken);
    var metrics = new List<object>();
    foreach (var concert in concerts)
    {
        var votes = await db.Oylar.AsNoTracking().Where(vote => vote.KonserId == concert.Id)
            .Select(vote => new { vote.BiletId, vote.SarkiId, vote.OyTarihi }).ToListAsync(cancellationToken);
        if (votes.Count == 0) continue;
        var sameSelectionGroups = votes.GroupBy(vote => vote.BiletId)
            .Select(group => string.Join(',', group.Select(vote => vote.SarkiId).OrderBy(id => id)))
            .GroupBy(selection => selection).Select(group => group.Count()).ToList();
        var busiestMinute = votes.GroupBy(vote => new DateTime(vote.OyTarihi.Year, vote.OyTarihi.Month, vote.OyTarihi.Day, vote.OyTarihi.Hour, vote.OyTarihi.Minute, 0, vote.OyTarihi.Kind))
            .Select(group => group.Count()).DefaultIfEmpty(0).Max();
        metrics.Add(new
        {
            concert = concert.KonserAdi,
            voteCount = votes.Count,
            voterCount = votes.Select(vote => vote.BiletId).Distinct().Count(),
            busiestMinuteVoteCount = busiestMinute,
            largestRepeatedSelectionGroup = sameSelectionGroups.DefaultIfEmpty(0).Max(),
            repeatedSelectionGroups = sameSelectionGroups.Count(group => group > 1)
        });
    }
    var json = System.Text.Json.JsonSerializer.Serialize(new { concerts = metrics });
    var ai = new GeminiAiServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    var summary = await ai.OySupheleriniOzetleAsync(json);
    return Results.Ok(new { summary, metrics });
}).RequireRateLimiting("ai");

app.MapPost("/api/tickets/validate", async (TicketRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Serial)) return Results.BadRequest(new { message = "Seri numarası gerekli." });
    await using var db = new KonserDbContext(dbOptions);
    var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(request.Serial, cancellationToken);
    // Tüm red nedenleri aynı genel mesajı döndürür; böylece istemci geçerli seri numaralarını deneme yoluyla ayırt edemez.
    if (ticket?.Konser is null || ticket.GecersizMi || ticket.OyKullanildiMi || ticket.Konser.KonserTarihi.Date < DateTime.Today
        || (request.ConcertId is int requestedConcertId && ticket.KonserId != requestedConcertId)
        || OylamaZamanPenceresi.MesajGetir(ticket.Konser, DateTime.UtcNow) is not null)
        return Results.NotFound(new { message = "Bilet bulunamadı veya kullanılamıyor." });
    foreach (var expired in ticketVoteSessions.Where(pair => pair.Value.ExpiresAtUtc <= DateTime.UtcNow).Select(pair => pair.Key))
        ticketVoteSessions.TryRemove(expired, out _);
    var voteToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    ticketVoteSessions[voteToken] = new TicketVoteSession(ticket.Id, ticket.KonserId, DateTime.UtcNow.AddMinutes(10));
    var concert = ticket.Konser;
    var songs = await db.Sarkilar.AsNoTracking().Where(song => song.SanatciId == concert.SanatciId)
        .OrderBy(song => song.Ad)
        .Select(song => new { song.Id, song.Ad, song.Tur, song.SureSaniye, coverMi = song is CoverSarki })
        .ToListAsync(cancellationToken);
    return Results.Ok(new
    {
        voteToken,
        expiresInSeconds = 600,
        concertId = concert.Id,
        concert.KonserAdi,
        concert.Mekan,
        concert.KonserTarihi,
        artist = concert.Sanatci == null ? "" : concert.Sanatci.Ad,
        concert.MaxSetlistSarkiSayisi,
        songs
    });
}).RequireRateLimiting("ticket");

app.MapPost("/api/tickets/ai/video-titles", async (TicketTitleSuggestionRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Serial) || request.Description?.Length > 1_000)
        return Results.BadRequest(new { message = "Bilet seri numarası gerekli; açıklama en fazla 1.000 karakter olabilir." });
    await using var db = new KonserDbContext(dbOptions);
    var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(request.Serial, cancellationToken);
    if (!VideoBiletGecerli(ticket, request.Serial)) return Results.NotFound(new { message = "Geçerli bilet bulunamadı." });
    var concert = ticket!.Konser!;
    var ai = new GeminiAiServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    var suggestions = await ai.VideoBaslikOnerileriGetirAsync(concert.Sanatci?.Ad ?? "Sanatçı", concert.KonserAdi, request.Description ?? "");
    return Results.Ok(new { suggestions });
}).RequireRateLimiting("ai");

app.MapPost("/api/tickets/ai/song-suggestions", async (SongSuggestionRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Serial) || request.SelectedSongIds is null || request.SelectedSongIds.Count is < 1 or > 50)
        return Results.BadRequest(new { message = "Bilet seri numarası ve en az bir seçilmiş şarkı gerekli." });
    await using var db = new KonserDbContext(dbOptions);
    var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(request.Serial, cancellationToken);
    if (!VideoBiletGecerli(ticket, request.Serial) || ticket!.OyKullanildiMi)
        return Results.NotFound(new { message = "Öneri almak için kullanılmamış geçerli bilet gerekli." });
    var concert = ticket.Konser!;
    var selectedIds = request.SelectedSongIds.Distinct().ToArray();
    if (selectedIds.Length != request.SelectedSongIds.Count || selectedIds.Length > concert.MaxSetlistSarkiSayisi)
        return Results.BadRequest(new { message = "Şarkı seçimi konser limitini aşıyor veya tekrar içeriyor." });
    var catalog = await db.Sarkilar.AsNoTracking().Where(song => song.SanatciId == concert.SanatciId).ToListAsync(cancellationToken);
    var chosen = catalog.Where(song => selectedIds.Contains(song.Id)).ToList();
    if (chosen.Count != selectedIds.Length) return Results.BadRequest(new { message = "Seçimde konsere ait olmayan şarkı var." });
    var candidates = catalog.Where(song => !selectedIds.Contains(song.Id)).ToList();
    if (candidates.Count == 0) return Results.Ok(new { suggestions = Array.Empty<object>() });

    // Bu grubun tüm konserlerindeki anonim oylar: seçilen şarkılara oy veren biletlerin başka neleri seçtiği
    // ("birlikte seçilme") ve her şarkının toplam oyu. Bilet kimliği veya seri numarası AI'ya gönderilmez.
    var artistVotes = await db.Oylar.AsNoTracking()
        .Where(vote => db.Konserler.Any(k => k.Id == vote.KonserId && k.SanatciId == concert.SanatciId))
        .Select(vote => new { vote.BiletId, vote.SarkiId }).ToListAsync(cancellationToken);
    var likeMindedTickets = artistVotes.Where(vote => selectedIds.Contains(vote.SarkiId) && vote.BiletId != ticket.Id)
        .Select(vote => vote.BiletId).ToHashSet();
    var coSelection = artistVotes.Where(vote => likeMindedTickets.Contains(vote.BiletId) && !selectedIds.Contains(vote.SarkiId))
        .GroupBy(vote => vote.SarkiId).ToDictionary(g => g.Key, g => g.Select(v => v.BiletId).Distinct().Count());
    var voteCounts = artistVotes.GroupBy(vote => vote.SarkiId).ToDictionary(g => g.Key, g => g.Count());
    var ranked = SarkiOneriPuanlayici.Sirala(chosen, candidates, coSelection, voteCounts, 25);
    var chosenSummary = chosen.Select(song => new
    {
        song.Id, song.Ad,
        tip = song is CoverSarki ? "cover" : "orijinal",
        album = (song as OrijinalSarki)?.AlbumAdi,
        yil = (song as OrijinalSarki)?.CikisYili,
        sure = song.SureFormatliGetir()
    });
    var candidateSummary = ranked.Select(c => new { c.Id, c.Ad, c.Tip, c.Album, c.Yil, c.Sure, c.OrijinalSanatci, c.AyniAlbumdenSecilen, c.BirlikteSecilme, c.Oy, c.Puan });

    var ai = new GeminiAiServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
    var raw = await ai.SarkiOnerileriGetirAsync(
        concert.Sanatci?.Ad ?? "Sanatçı",
        concert.Sanatci?.Tur ?? "Belirtilmedi",
        System.Text.Json.JsonSerializer.Serialize(chosenSummary),
        System.Text.Json.JsonSerializer.Serialize(candidateSummary));
    var safeSuggestions = ParseSongSuggestions(raw, ranked.Select(song => song.Id).ToHashSet());
    // AI yanıt vermezse (anahtar yok, kota, yoğunluk) puanlamanın ilk beş adayı gerekçeleriyle döner.
    if (safeSuggestions.Count == 0)
        safeSuggestions = ranked.Take(5).Select(c => (object)new { id = c.Id, reason = c.Neden }).ToList();
    return Results.Ok(new { suggestions = safeSuggestions });
}).RequireRateLimiting("ai");

app.MapPost("/api/tickets/videos", async (HttpContext context, CancellationToken cancellationToken) =>
{
    if (!context.Request.HasFormContentType) return Results.BadRequest(new { message = "Video ve form alanları multipart olarak gönderilmeli." });
    var form = await context.Request.ReadFormAsync(cancellationToken);
    var serial = form["serial"].ToString();
    var title = form["title"].ToString().Trim();
    var consent = bool.TryParse(form["aiConsent"], out var consentValue) && consentValue;
    if (!consent) return Results.BadRequest(new { message = "AI ön incelemesi için video gönderme onayı gerekli." });
    if (title.Length is < 3 or > 120) return Results.BadRequest(new { message = "Video başlığı 3–120 karakter arasında olmalı." });
    if (form.Files.Count != 1) return Results.BadRequest(new { message = "Tek bir video dosyası seçin." });
    var file = form.Files[0];
    if (file.Length is <= 0 or > 25 * 1024 * 1024) return Results.BadRequest(new { message = "Video 1 bayt ile 25 MB arasında olmalı." });

    await using var db = new KonserDbContext(dbOptions);
    var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(serial, cancellationToken);
    if (!VideoBiletGecerli(ticket, serial)) return Results.NotFound(new { message = "Geçerli bilet bulunamadı." });
    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
    var mimeType = extension switch { ".mp4" => "video/mp4", ".mov" => "video/quicktime", ".webm" => "video/webm", _ => "" };
    if (mimeType.Length == 0) return Results.BadRequest(new { message = "Yalnız MP4, MOV veya WebM videoları kabul edilir." });

    Directory.CreateDirectory(videoStorageDirectory);
    var storageKey = $"{Guid.NewGuid():N}{extension}";
    var fullPath = Path.Combine(videoStorageDirectory, storageKey);
    try
    {
        await using (var source = file.OpenReadStream())
        {
            var signature = new byte[12];
            var read = await source.ReadAsync(signature, cancellationToken);
            if (!VideoImzasiGecerli(extension, signature, read))
                return Results.BadRequest(new { message = "Dosya uzantısı içerik türüyle uyuşmuyor." });
            source.Position = 0;
            await using var destination = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await source.CopyToAsync(destination, cancellationToken);
        }

        var ai = new GeminiVideoDenetimServisi(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
        var rawReview = await ai.InceleAsync(fullPath, storageKey, storageKey, mimeType, title, cancellationToken);
        var (risk, reason) = ParseVideoRisk(rawReview);
        var video = new KullaniciVideosu
        {
            BiletId = ticket!.Id,
            KonserId = ticket.KonserId,
            Baslik = title,
            DepolamaAnahtari = storageKey,
            IcerikTuru = mimeType,
            BoyutBayt = file.Length,
            AiRiskSeviyesi = risk,
            AiGerekce = reason,
            IncelemeDurumu = VideoIncelemeDurumu.Bekliyor
        };
        db.KullaniciVideolari.Add(video);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Accepted($"/api/tickets/videos/{video.Id}", new
        {
            video.Id,
            video.Baslik,
            aiRisk = risk.ToString(),
            aiReason = reason,
            reviewStatus = "Admin kararı bekliyor"
        });
    }
    catch
    {
        try { if (File.Exists(fullPath)) File.Delete(fullPath); } catch (IOException) { }
        throw;
    }
}).RequireRateLimiting("ai");

app.MapPost("/api/votes", async (VoteRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.VoteToken) || request.SongIds is null || request.SongIds.Count == 0)
        return Results.BadRequest(new { message = "Bilet doğrulaması ve en az bir şarkı seçimi gerekli." });
    if (!ticketVoteSessions.TryRemove(request.VoteToken, out var voteSession) || voteSession.ExpiresAtUtc <= DateTime.UtcNow)
        return Results.Unauthorized();
    await using var db = new KonserDbContext(dbOptions);
    var ticket = await db.Biletler.AsNoTracking().SingleOrDefaultAsync(x => x.Id == voteSession.TicketId && x.KonserId == voteSession.ConcertId, cancellationToken);
    if (ticket is null || ticket.GecersizMi || ticket.OyKullanildiMi) return Results.Unauthorized();
    try
    {
        await new OyKullanmaServisi(db).OyVerAsync(ticket.Id, request.SongIds, cancellationToken);
        return Results.Ok(new { message = "Oylar kaydedildi." });
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
}).RequireRateLimiting("ticket");

app.Run();

static bool SeyirciAgYoluIzinli(HttpRequest request)
{
    var path = request.Path;
    if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        return path.Equals("/oy", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/oy", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/health", StringComparison.OrdinalIgnoreCase);
    return HttpMethods.IsPost(request.Method) &&
           (path.Equals("/api/tickets/validate", StringComparison.OrdinalIgnoreCase) || path.Equals("/api/votes", StringComparison.OrdinalIgnoreCase));
}

static bool VideoBiletGecerli(Bilet? ticket, string suppliedSerial) =>
    ticket?.Konser is not null &&
    string.Equals(ticket.SeriNo, suppliedSerial.Trim().ToUpperInvariant(), StringComparison.Ordinal) &&
    !ticket.GecersizMi && ticket.Konser.KonserTarihi.Date >= DateTime.Today;

static bool VideoImzasiGecerli(string extension, byte[] bytes, int read) => extension switch
{
    ".mp4" or ".mov" => read >= 8 && bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p',
    ".webm" => read >= 4 && bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3,
    _ => false
};

static IReadOnlyList<object> ParseSongSuggestions(string response, HashSet<int> allowedIds)
{
    try
    {
        var start = response.IndexOf('{');
        var end = response.LastIndexOf('}');
        if (start < 0 || end < start) return [];
        using var document = System.Text.Json.JsonDocument.Parse(response[start..(end + 1)]);
        if (!document.RootElement.TryGetProperty("songs", out var songs) || songs.ValueKind != System.Text.Json.JsonValueKind.Array) return [];
        var suggestions = new List<object>();
        var seen = new HashSet<int>();
        foreach (var item in songs.EnumerateArray())
        {
            if (!item.TryGetProperty("id", out var idValue) || !idValue.TryGetInt32(out var id) || !allowedIds.Contains(id) || !seen.Add(id)) continue;
            var reason = item.TryGetProperty("reason", out var reasonValue) ? (reasonValue.GetString() ?? "").Trim() : "";
            if (reason.Length > 240) reason = reason[..240];
            suggestions.Add(new { id, reason });
            if (suggestions.Count == 5) break;
        }
        return suggestions;
    }
    catch (System.Text.Json.JsonException) { return []; }
}

static (VideoRiskSeviyesi Risk, string Reason) ParseVideoRisk(string response)
{
    try
    {
        var start = response.IndexOf('{');
        var end = response.LastIndexOf('}');
        if (start < 0 || end < start) return (VideoRiskSeviyesi.Bilinmiyor, response.Length > 500 ? response[..500] : response);
        using var document = System.Text.Json.JsonDocument.Parse(response[start..(end + 1)]);
        if (!document.RootElement.TryGetProperty("risk", out var riskElement) || riskElement.ValueKind != System.Text.Json.JsonValueKind.String)
            return (VideoRiskSeviyesi.Bilinmiyor, "AI sonucu doğrulanamadı; insan admin incelemesi gerekli.");
        var risk = riskElement.GetString()?.Trim().ToLowerInvariant() switch
        {
            "dusuk" or "low" => VideoRiskSeviyesi.Dusuk,
            "orta" or "medium" => VideoRiskSeviyesi.Orta,
            "yuksek" or "high" => VideoRiskSeviyesi.Yuksek,
            _ => VideoRiskSeviyesi.Bilinmiyor
        };
        var reason = document.RootElement.TryGetProperty("reason", out var reasonElement) ? reasonElement.GetString() ?? "" : "";
        return (risk, reason.Length > 500 ? reason[..500] : reason);
    }
    catch (System.Text.Json.JsonException) { return (VideoRiskSeviyesi.Bilinmiyor, "AI sonucu doğrulanamadı; insan admin incelemesi gerekli."); }
}

static string ClientAddress(HttpContext context) =>
    context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

static string BearerToken(HttpContext context)
{
    var header = context.Request.Headers.Authorization.ToString();
    return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : string.Empty;
}

internal sealed record AdminLoginRequest(string Email, string Password);
internal sealed record AdminChatRequest(string Message);
internal sealed record AdminLoginResponse(string AccessToken, int ExpiresInSeconds, int AdminId, string Email);
internal sealed record AdminSession(int AdminId, string Email, DateTime ExpiresAtUtc);
internal sealed record CreateAdminRequest(string Email, string Password);
internal sealed record AssignCommunityArtistRequest(int ArtistId);
internal sealed record ArtistLoginRequest(int ArtistId, string Password);
internal sealed record ArtistEmailLoginRequest(string? Email, string? Password);
internal sealed record ArtistSetlistAiRequest(int ConcertId, List<int>? SelectedSongIds);
internal sealed record ArtistSetlistAgentRequest(int ConcertId);
internal sealed record ArtistLoginResponse(string AccessToken, int ExpiresInSeconds, int ArtistId, string ArtistName, bool MustChangePassword);
internal sealed record PasswordChangeRequest(string CurrentPassword, string NewPassword, string ConfirmPassword);
internal sealed record ArtistSession(int ArtistId, DateTime ExpiresAtUtc, bool MustChangePassword);
internal sealed record CreateGroupRequest(string Name, string? Genre, string? Email);
internal sealed record CreateConcertRequest(int ArtistId, string Name, string Venue, DateTime Date, int MaxSongs = 15);
internal sealed record TicketRequest(string Serial, int? ConcertId = null);
internal sealed record VoteRequest(string VoteToken, List<int> SongIds);
internal sealed record TicketVoteSession(int TicketId, int ConcertId, DateTime ExpiresAtUtc);
internal sealed record TicketTitleSuggestionRequest(string Serial, string? Description);
internal sealed record SongSuggestionRequest(string Serial, List<int> SelectedSongIds);
internal sealed record VideoDecisionRequest(string Decision, string? Note);
