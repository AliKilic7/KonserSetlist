using System.Collections.Concurrent;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

internal static class CommunityApi
{
    private static readonly ConcurrentDictionary<string, MemberSession> Sessions = new(StringComparer.Ordinal);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    private static DbContextOptions<KonserDbContext>? _dbOptions;

    public static void Map(WebApplication app, DbContextOptions<KonserDbContext> dbOptions, HttpClient aiHttpClient, Func<HttpContext, int?> getAdminId,
        Func<Sanatci, object> createArtistSession)
    {
        _dbOptions = dbOptions;
        app.MapPost("/api/members/register", async (MemberRegisterRequest request, CancellationToken ct) =>
        {
            var email = NormalizeEmail(request.Email);
            if (!ValidEmail(email)) return Results.BadRequest(new { message = "Geçerli e-posta adresi girin." });
            if (request.Password is null || request.Password.Length is < 10 or > 128)
                return Results.BadRequest(new { message = "Şifre 10–128 karakter arasında olmalı." });
            await using var db = new KonserDbContext(dbOptions);
            if (await db.ToplulukHesaplari.AnyAsync(x => x.EpostaNorm == email, ct)) return Results.Conflict(new { message = "Bu e-posta için hesap zaten var." });
            var member = new ToplulukHesabi { Eposta = email, EpostaNorm = email, SifreHash = AdminHesabiGuvenligi.SifreHashle(request.Password) };
            db.ToplulukHesaplari.Add(member);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return Results.Conflict(new { message = "Bu e-posta için hesap zaten var." }); }
            return Results.Ok(CreateSession(member));
        }).RequireRateLimiting("login");

        app.MapPost("/api/members/login", async (MemberLoginRequest request, HttpContext context, CancellationToken ct) =>
        {
            context.Items["guvenlik-hesap"] = "uye:" + (request.Email ?? "");
            var email = NormalizeEmail(request.Email);
            await using var db = new KonserDbContext(dbOptions);
            var member = await db.ToplulukHesaplari.AsNoTracking().SingleOrDefaultAsync(x => x.EpostaNorm == email && x.EtkinMi, ct);
            if (member is null)
            {
                AdminHesabiGuvenligi.SahteDogrulamaYap(request.Password ?? "");
                return Results.Unauthorized();
            }
            var loginResult = await HesapGirisKilidi.DogrulaAsync(db.ToplulukHesaplari, member,
                () => AdminHesabiGuvenligi.SifreyiDogrula(request.Password ?? "", member.SifreHash), cancellationToken: ct);
            if (loginResult == HesapGirisDurumu.Kilitli) context.Items["guvenlik-kilitli"] = true;
            if (loginResult != HesapGirisDurumu.Basarili) return Results.Unauthorized();
            if (AdminHesabiGuvenligi.YenidenOzetlenmeli(member.SifreHash))
            {
                var yeniOzet = AdminHesabiGuvenligi.SifreHashle(request.Password ?? "");
                await db.ToplulukHesaplari.Where(x => x.Id == member.Id && x.SifreHash == member.SifreHash)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.SifreHash, yeniOzet), ct);
            }
            var artistName = member.SanatciId is int artistId
                ? await db.Sanatcilar.AsNoTracking().Where(x => x.Id == artistId).Select(x => x.Ad).SingleOrDefaultAsync(ct)
                : null;
            return Results.Ok(CreateSession(member, artistName));
        }).RequireRateLimiting("login");

        app.MapPost("/api/members/logout", (HttpContext context) =>
        {
            Sessions.TryRemove(Token(context), out _);
            return Results.NoContent();
        }).AddEndpointFilter(MemberAuth);

        // Yönetici onayıyla gruba bağlanan üye, ikinci kez şifre yazmadan kendi grubunun panelini açar.
        app.MapPost("/api/members/artist-session", async (HttpContext context, CancellationToken ct) =>
        {
            var memberId = GetMemberId(context)!.Value;
            await using var db = new KonserDbContext(dbOptions);
            var artistId = await db.ToplulukHesaplari.AsNoTracking()
                .Where(x => x.Id == memberId && x.EtkinMi && x.Rol == "Sanatci").Select(x => x.SanatciId).SingleOrDefaultAsync(ct);
            var artist = artistId is null ? null : await db.Sanatcilar.AsNoTracking().SingleOrDefaultAsync(x => x.Id == artistId, ct);
            return artist is null
                ? Results.Conflict(new { message = "Bu hesaba bağlı bir grup bulunamadı." })
                : Results.Ok(createArtistSession(artist));
        }).AddEndpointFilter(MemberAuth);

        app.MapPost("/api/group-requests", async (GroupRequest request, HttpContext context, CancellationToken ct) =>
        {
            var name = request.Name?.Trim() ?? ""; var genre = request.Genre?.Trim() ?? ""; var message = request.Message?.Trim() ?? "";
            if (name.Length is < 2 or > 120 || genre.Length > 80 || message.Length > 2000)
                return Results.BadRequest(new { message = "Sanatçı / grup adı 2–120, tür en fazla 80, açıklama en fazla 2000 karakter olmalı." });
            await using var db = new KonserDbContext(dbOptions);
            var requestRow = new GrupBasvurusu { KullaniciId = GetMemberId(context)!.Value, GrupAdi = name, Tur = genre, Mesaj = message };
            db.GrupBasvurulari.Add(requestRow);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/group-requests/{requestRow.Id}", new { id = requestRow.Id, status = requestRow.Durum });
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("social");

        var admin = app.MapGroup("/api/admin/community").AddEndpointFilter(async (ctx, next) => getAdminId(ctx.HttpContext).HasValue ? await next(ctx) : Results.Unauthorized());
        admin.MapGet("/group-requests", async (CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            return Results.Ok(await db.GrupBasvurulari.AsNoTracking().OrderByDescending(x => x.OlusturulduUtc)
                .Select(x => new { x.Id, x.GrupAdi, x.Tur, x.Mesaj, x.Durum, x.OlusturulduUtc, eposta = db.ToplulukHesaplari.Where(u => u.Id == x.KullaniciId).Select(u => u.Eposta).FirstOrDefault() }).ToListAsync(ct));
        });
        admin.MapPost("/group-requests/{id:int}/decision", async (int id, GroupRequestDecision request, CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            var application = await db.GrupBasvurulari.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (application is null) return Results.NotFound();
            if (application.Durum != "Bekliyor") return Results.Conflict(new { message = "Başvuru daha önce karara bağlanmış." });
            if (!request.Approve)
            {
                application.Durum = "Reddedildi";
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { application.Id, application.Durum });
            }

            var applicant = await db.ToplulukHesaplari.SingleOrDefaultAsync(x => x.Id == application.KullaniciId && x.EtkinMi, ct);
            if (applicant is null) return Results.Conflict(new { message = "Başvuran kullanıcı hesabı bulunamadı veya devre dışı." });
            if (applicant.SanatciId.HasValue || applicant.Rol == "Sanatci") return Results.Conflict(new { message = "Bu hesap zaten bir gruba atanmış." });
            if (await GrupAdiKarsilastirici.KayitliMiAsync(db, application.GrupAdi, ct))
                return Results.Conflict(new { message = "Bu sanatçı / grup adı zaten kayıtlı; başvuruyu düzenleyin veya reddedin." });
            if (await db.Sanatcilar.AnyAsync(x => x.EpostaNorm == applicant.EpostaNorm && x.EpostaNorm != "", ct))
                return Results.Conflict(new { message = "Bu e-posta zaten başka bir grup hesabına bağlı." });

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var artist = new Sanatci
            {
                Ad = application.GrupAdi,
                Tur = string.IsNullOrWhiteSpace(application.Tur) ? "Belirtilmedi" : application.Tur,
                Eposta = applicant.Eposta,
                EpostaNorm = applicant.EpostaNorm,
                YeniGrupMu = true
            };
            artist.SifreHashiniAyarla(applicant.SifreHash);
            db.Sanatcilar.Add(artist);
            applicant.Rol = "Sanatci";
            application.Durum = "Onaylandı";
            await db.SaveChangesAsync(ct);
            applicant.SanatciId = artist.Id;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new { application.Id, application.Durum, artistId = artist.Id, applicant.Eposta });
        });

        app.MapPost("/api/community/ai/chat", async (CommunityChatRequest request, HttpContext context, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 1000 || request.History is { Count: > 8 } || (request.History?.Any(x => x.Content?.Length > 1000) ?? false))
                return Results.BadRequest(new { message = "Mesaj en fazla 1000, geçmiş en fazla 8 mesaj ve her biri en fazla 1000 karakter olmalı." });
            var contextText = string.Join("\n", (request.History ?? []).Select(x => $"{(x.Role == "assistant" ? "Asistan" : "Kullanıcı")}: {x.Content}"));
            await using var db = new KonserDbContext(dbOptions);
            var concerts = await db.Konserler.AsNoTracking().Include(x => x.Sanatci)
                .OrderBy(x => x.KonserTarihi).Take(100).ToListAsync(ct);
            var catalog = await db.Sarkilar.AsNoTracking().Include(x => x.Sanatci)
                .OrderBy(x => x.Sanatci!.Ad).ThenBy(x => x.Ad).Take(500).ToListAsync(ct);
            var data = string.Join("\n", concerts.Select(x => $"Konser: {x.Sanatci?.Ad} | {x.KonserAdi} | {x.Mekan} | {x.KonserTarihi:dd.MM.yyyy}")) + "\n" +
                string.Join("\n", catalog.Select(x => $"Şarkı: {x.Sanatci?.Ad} | {x.Ad}"));
            var reply = await AskGemini(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"),
                "Sen Türkçe konser ve setlist asistanısın. Verilen yerel konser/şarkı kayıtlarına dayan; kayıt dışı tarih, şarkı veya popülerlik verisi uydurma. Eksik veriyi açıkça söyle. Kısa ve yardımcı yanıt ver.",
                $"Uygulama verileri:\n{data}\nÖnceki konuşma:\n{contextText}\nKullanıcının mesajı: {request.Message}", ct);
            return Results.Ok(new { reply });
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("ai");
    }

    private static async ValueTask<object?> MemberAuth(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var token = Token(ctx.HttpContext);
        if (!Sessions.TryGetValue(token, out var session) || session.ExpiresAtUtc <= DateTime.UtcNow)
        {
            Sessions.TryRemove(token, out _);
            return Results.Unauthorized();
        }
        // A disabled account loses access at once instead of keeping its session until it expires.
        await using (var db = new KonserDbContext(_dbOptions!))
        {
            if (!await db.ToplulukHesaplari.AsNoTracking().AnyAsync(x => x.Id == session.UserId && x.EtkinMi, ctx.HttpContext.RequestAborted))
            {
                Sessions.TryRemove(token, out _);
                return Results.Unauthorized();
            }
        }
        return await next(ctx);
    }
    private static int? GetMemberId(HttpContext context)
    {
        return Sessions.TryGetValue(Token(context), out var session) && session.ExpiresAtUtc > DateTime.UtcNow ? session.UserId : null;
    }
    private static string Token(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : "";
    }
    private static object CreateSession(ToplulukHesabi member, string? artistName = null)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var exp = DateTime.UtcNow.Add(SessionLifetime);
        Sessions[token] = new MemberSession(member.Id, exp);
        return new { accessToken = token, expiresInSeconds = (int)SessionLifetime.TotalSeconds, userId = member.Id, email = member.Eposta,
            artistId = artistName is null ? null : member.SanatciId, artistName };
    }
    private static string NormalizeEmail(string? email) => email?.Trim().ToUpperInvariant() ?? "";
    private static bool ValidEmail(string email) => email.Length <= 254 && MailAddress.TryCreate(email, out var address) && string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
    private static async Task<string> AskGemini(HttpClient client, string? key, string systemPrompt, string prompt, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key)) return "Yapay zeka şu anda kullanıma açık değil. Yönetici GEMINI_API_KEY değerini sunucu ortamında yapılandırmalı.";
        var model = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent");
        request.Headers.TryAddWithoutValidation("x-goog-api-key", key);
        request.Content = JsonContent.Create(new { systemInstruction = new { parts = new[] { new { text = systemPrompt } } }, contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } }, generationConfig = new { temperature = 0.55, maxOutputTokens = 700 } });
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return "Yapay zeka şu anda yanıt veremiyor. Lütfen daha sonra tekrar deneyin.";
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return json.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString()?.Trim() ?? "Yanıt alınamadı.";
    }
    private sealed record MemberSession(int UserId, DateTime ExpiresAtUtc);
    private sealed record MemberRegisterRequest(string? Email, string? Password);
    private sealed record MemberLoginRequest(string? Email, string? Password);
    private sealed record GroupRequest(string? Name, string? Genre, string? Message);
    private sealed record GroupRequestDecision(bool Approve);
    private sealed record CommunityChatRequest(string Message, List<ChatEntry>? History);
    private sealed record ChatEntry(string Role, string Content);
}
