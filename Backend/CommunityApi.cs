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

    public static void Map(WebApplication app, DbContextOptions<KonserDbContext> dbOptions, string videoDirectory, HttpClient aiHttpClient, Func<HttpContext, int?> getAdminId,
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

        app.MapGet("/api/community/videos", async (HttpContext context, CancellationToken ct) =>
        {
            var memberId = GetMemberId(context);
            await using var db = new KonserDbContext(dbOptions);
            var rows = await db.KullaniciVideolari.AsNoTracking()
                .Where(v => v.IncelemeDurumu == VideoIncelemeDurumu.Onaylandi)
                .OrderByDescending(v => v.YuklenmeUtc).Take(100)
                .Select(v => new
                {
                    v.Id, title = v.Baslik, concertId = v.KonserId,
                    concertName = db.Konserler.Where(c => c.Id == v.KonserId).Select(c => c.KonserAdi).FirstOrDefault(),
                    artist = db.Konserler.Where(c => c.Id == v.KonserId).Select(c => c.Sanatci!.Ad).FirstOrDefault(),
                    contentType = v.IcerikTuru, sizeBytes = v.BoyutBayt, uploadedAtUtc = v.YuklenmeUtc,
                    likes = db.VideoBegenileri.Count(x => x.VideoId == v.Id),
                    comments = db.VideoYorumlari.Count(x => x.VideoId == v.Id),
                    likedByMe = memberId.HasValue && db.VideoBegenileri.Any(x => x.VideoId == v.Id && x.KullaniciId == memberId.Value)
                }).ToListAsync(ct);
            return Results.Ok(rows);
        });

        app.MapGet("/api/community/concerts", async (CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            var concerts = await db.Konserler.AsNoTracking().OrderByDescending(x => x.KonserTarihi)
                .Select(x => new { x.Id, name = x.KonserAdi, artist = x.Sanatci!.Ad, x.KonserTarihi })
                .ToListAsync(ct);
            return Results.Ok(concerts);
        });

        app.MapGet("/api/community/videos/{id:int}/content", async Task<IResult> (int id, CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            var key = await db.KullaniciVideolari.AsNoTracking().Where(x => x.Id == id && x.IncelemeDurumu == VideoIncelemeDurumu.Onaylandi)
                .Select(x => new { x.DepolamaAnahtari, x.IcerikTuru }).SingleOrDefaultAsync(ct);
            if (key is null) return Results.NotFound();
            var path = Path.Combine(videoDirectory, Path.GetFileName(key.DepolamaAnahtari));
            return File.Exists(path) ? Results.File(path, key.IcerikTuru, enableRangeProcessing: true) : Results.NotFound();
        });

        app.MapPost("/api/community/videos", async (HttpContext context, CancellationToken ct) =>
        {
            var memberId = GetMemberId(context);
            if (!memberId.HasValue) return Results.Unauthorized();
            if (!context.Request.HasFormContentType) return Results.BadRequest(new { message = "Video multipart form olarak gönderilmeli." });
            var form = await context.Request.ReadFormAsync(ct);
            var title = form["title"].ToString().Trim();
            if (title.Length is < 3 or > 120) return Results.BadRequest(new { message = "Başlık 3–120 karakter arasında olmalı." });
            if (form.Files.Count != 1) return Results.BadRequest(new { message = "Tek bir video dosyası seçin." });
            var file = form.Files[0];
            if (file.Length is <= 0 or > 40 * 1024 * 1024) return Results.BadRequest(new { message = "Video 1 bayt ile 40 MB arasında olmalı." });
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var mime = extension switch { ".mp4" => "video/mp4", ".mov" => "video/quicktime", ".webm" => "video/webm", _ => "" };
            if (mime.Length == 0) return Results.BadRequest(new { message = "Yalnız MP4, MOV veya WebM videoları kabul edilir." });
            int? concertId = int.TryParse(form["concertId"], out var parsedId) && parsedId > 0 ? parsedId : null;
            await using var db = new KonserDbContext(dbOptions);
            if (concertId.HasValue && !await db.Konserler.AnyAsync(x => x.Id == concertId.Value, ct)) return Results.BadRequest(new { message = "Konser bulunamadı." });
            Directory.CreateDirectory(videoDirectory);
            var key = $"{Guid.NewGuid():N}{extension}";
            var fullPath = Path.Combine(videoDirectory, key);
            try
            {
                await using (var source = file.OpenReadStream())
                {
                    var signature = new byte[12];
                    var read = await source.ReadAsync(signature, ct);
                    if (!SignatureMatches(extension, signature, read)) return Results.BadRequest(new { message = "Dosya içeriği, seçilen video türüyle uyuşmuyor." });
                    source.Position = 0;
                    await using var destination = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    await source.CopyToAsync(destination, ct);
                }
                var video = new KullaniciVideosu { BiletId = null, KonserId = concertId, YukleyenKullaniciId = memberId, Baslik = title, DepolamaAnahtari = key, IcerikTuru = mime, BoyutBayt = file.Length, AiRiskSeviyesi = VideoRiskSeviyesi.Bilinmiyor, AiGerekce = "AI incelemesi bekliyor; insan admin incelemesi de gerekli.", IncelemeDurumu = VideoIncelemeDurumu.Bekliyor };
                db.KullaniciVideolari.Add(video);
                await db.SaveChangesAsync(ct);
                var videoId = video.Id;
                var reviewTitle = title;
                var reviewConcert = concertId.HasValue
                    ? await db.Konserler.Where(x => x.Id == concertId.Value).Select(x => x.KonserAdi + " · " + x.Sanatci!.Ad).SingleAsync(ct)
                    : "Konser seçilmedi";
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var (risk, reason) = await ReviewVideo(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"), key, fullPath, mime, reviewTitle, reviewConcert, CancellationToken.None);
                        await using var reviewDb = new KonserDbContext(dbOptions);
                        var stored = await reviewDb.KullaniciVideolari.SingleOrDefaultAsync(x => x.Id == videoId);
                        if (stored is null) return;
                        stored.AiRiskSeviyesi = risk;
                        stored.AiGerekce = reason;
                        await reviewDb.SaveChangesAsync();
                    }
                    catch (Exception ex) when (ex is DbUpdateException or IOException or InvalidOperationException or HttpRequestException)
                    {
                        // Preserve the pending admin review if asynchronous AI review fails.
                    }
                });
                return Results.Accepted($"/api/community/videos/{video.Id}", new { video.Id, title, aiRisk = "Bilinmiyor", reviewStatus = "AI ve admin incelemesi sürüyor" });
            }
            catch
            {
                try { if (File.Exists(fullPath)) File.Delete(fullPath); } catch (IOException) { }
                throw;
            }
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("video");

        app.MapPost("/api/community/videos/{id:int}/like", async (int id, HttpContext context, CancellationToken ct) =>
        {
            var uid = GetMemberId(context)!.Value;
            await using var db = new KonserDbContext(dbOptions);
            if (!await IsPublicVideo(db, id, ct)) return Results.NotFound();
            if (!await db.VideoBegenileri.AnyAsync(x => x.VideoId == id && x.KullaniciId == uid, ct))
            {
                db.VideoBegenileri.Add(new VideoBegenisi { VideoId = id, KullaniciId = uid });
                try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { }
            }
            return Results.NoContent();
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("social");

        app.MapDelete("/api/community/videos/{id:int}/like", async (int id, HttpContext context, CancellationToken ct) =>
        {
            var uid = GetMemberId(context)!.Value;
            await using var db = new KonserDbContext(dbOptions);
            var like = await db.VideoBegenileri.SingleOrDefaultAsync(x => x.VideoId == id && x.KullaniciId == uid, ct);
            if (like is not null) { db.VideoBegenileri.Remove(like); await db.SaveChangesAsync(ct); }
            return Results.NoContent();
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("social");

        app.MapGet("/api/community/videos/{id:int}/comments", async (int id, CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            if (!await IsPublicVideo(db, id, ct)) return Results.NotFound();
            var comments = await db.VideoYorumlari.AsNoTracking().Where(x => x.VideoId == id).OrderBy(x => x.OlusturulduUtc)
                .Take(200).Select(x => new { x.Id, author = "Kullanıcı", content = x.Icerik, createdAtUtc = x.OlusturulduUtc }).ToListAsync(ct);
            return Results.Ok(comments);
        });

        app.MapPost("/api/community/videos/{id:int}/comments", async (int id, CommentRequest request, HttpContext context, CancellationToken ct) =>
        {
            var content = request.Content?.Trim() ?? "";
            if (content.Length is < 1 or > 1000) return Results.BadRequest(new { message = "Yorum 1–1000 karakter olmalı." });
            await using var db = new KonserDbContext(dbOptions);
            if (!await IsPublicVideo(db, id, ct)) return Results.NotFound();
            var comment = new VideoYorumu { VideoId = id, KullaniciId = GetMemberId(context)!.Value, Icerik = content };
            db.VideoYorumlari.Add(comment);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/community/videos/{id}/comments/{comment.Id}", new { comment.Id, author = "Kullanıcı", content, createdAtUtc = comment.OlusturulduUtc });
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("social");

        app.MapPost("/api/community/videos/{id:int}/reports", async (int id, ReportRequest request, HttpContext context, CancellationToken ct) =>
        {
            var reason = request.Reason?.Trim() ?? "";
            if (reason.Length is < 3 or > 500) return Results.BadRequest(new { message = "Bildirim nedeni 3–500 karakter olmalı." });
            await using var db = new KonserDbContext(dbOptions);
            if (!await IsPublicVideo(db, id, ct)) return Results.NotFound();
            var uid = GetMemberId(context)!.Value;
            if (await db.VideoSikayetleri.AnyAsync(x => x.VideoId == id && x.KullaniciId == uid, ct)) return Results.Conflict(new { message = "Bu video için daha önce bildirim gönderdiniz." });
            db.VideoSikayetleri.Add(new VideoSikayeti { VideoId = id, KullaniciId = uid, Neden = reason });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return Results.Conflict(new { message = "Bu video için daha önce bildirim gönderdiniz." }); }
            return Results.Accepted(value: new { status = "Admin incelemesine eklendi" });
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("social");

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
        admin.MapGet("/reports", async (CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            var reports = await db.VideoSikayetleri.AsNoTracking().Where(x => !x.IncelendiMi).OrderBy(x => x.OlusturulduUtc)
                .Select(x => new { x.Id, x.VideoId, title = db.KullaniciVideolari.Where(v => v.Id == x.VideoId).Select(v => v.Baslik).FirstOrDefault(), reason = x.Neden, reporter = db.ToplulukHesaplari.Where(u => u.Id == x.KullaniciId).Select(u => u.Eposta).FirstOrDefault(), createdAtUtc = x.OlusturulduUtc }).ToListAsync(ct);
            return Results.Ok(reports);
        });
        admin.MapGet("/group-requests", async (CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            return Results.Ok(await db.GrupBasvurulari.AsNoTracking().OrderByDescending(x => x.OlusturulduUtc)
                .Select(x => new { x.Id, x.GrupAdi, x.Tur, x.Mesaj, x.Durum, x.OlusturulduUtc, eposta = db.ToplulukHesaplari.Where(u => u.Id == x.KullaniciId).Select(u => u.Eposta).FirstOrDefault() }).ToListAsync(ct));
        });
        admin.MapPost("/reports/{id:int}/decision", async (int id, ReportDecision request, CancellationToken ct) =>
        {
            await using var db = new KonserDbContext(dbOptions);
            var report = await db.VideoSikayetleri.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (report is null) return Results.NotFound();
            report.IncelendiMi = true;
            if (request.RemoveVideo)
            {
                var video = await db.KullaniciVideolari.SingleOrDefaultAsync(x => x.Id == report.VideoId, ct);
                if (video is not null) { video.IncelemeDurumu = VideoIncelemeDurumu.Reddedildi; video.KararNotu = "Kullanıcı bildirimi sonrası admin kararı."; video.KararUtc = DateTime.UtcNow; }
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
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

        app.MapPost("/api/community/ai/video-titles", async (CommunityVideoTitleRequest request, HttpContext context, CancellationToken ct) =>
        {
            if (request.Title?.Length > 120 || request.Description?.Length > 500) return Results.BadRequest(new { message = "Başlık/açıklama sınırı aşıldı." });
            var result = await AskGemini(aiHttpClient, Environment.GetEnvironmentVariable("GEMINI_API_KEY"),
                "Türkçe konser videosu için 5 kısa, saygılı başlık öner. Yalnız her satırda tek öneri döndür.",
                $"Başlık: {request.Title}\nAçıklama: {request.Description}", ct);
            return Results.Ok(new { suggestions = result.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5).Select(x => x.TrimStart('-', '•', '1','2','3','4','5','.', ' ')).Where(x => x.Length > 0).ToArray() });
        }).AddEndpointFilter(MemberAuth).RequireRateLimiting("ai");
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
    private static Task<bool> IsPublicVideo(KonserDbContext db, int id, CancellationToken ct) => db.KullaniciVideolari.AnyAsync(x => x.Id == id && x.IncelemeDurumu == VideoIncelemeDurumu.Onaylandi, ct);
    private static bool SignatureMatches(string ext, byte[] bytes, int read) => ext switch
    {
        ".mp4" or ".mov" => read >= 8 && bytes[4] == 'f' && bytes[5] == 't' && bytes[6] == 'y' && bytes[7] == 'p',
        ".webm" => read >= 4 && bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3,
        _ => false
    };
    private static async Task<(VideoRiskSeviyesi, string)> ReviewVideo(HttpClient client, string? key, string storageKey, string path, string mime, string title, string concert, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key)) return (VideoRiskSeviyesi.Bilinmiyor, "AI anahtarı sunucuda yapılandırılmamış; insan admin incelemesi gerekiyor.");
        try
        {
            var service = new GeminiVideoDenetimServisi(client, key, Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");
            var raw = await service.InceleAsync(path, storageKey, mime, title, concert, ct);
            var start = raw.IndexOf('{'); var end = raw.LastIndexOf('}');
            if (start < 0 || end < start) return (VideoRiskSeviyesi.Bilinmiyor, "AI değerlendirmesi alınamadı; insan admin incelemesi gerekiyor.");
            using var json = JsonDocument.Parse(raw[start..(end + 1)]);
            var risk = json.RootElement.TryGetProperty("risk", out var r) ? r.GetString()?.ToLowerInvariant() switch { "low" or "dusuk" => VideoRiskSeviyesi.Dusuk, "medium" or "orta" => VideoRiskSeviyesi.Orta, "high" or "yuksek" => VideoRiskSeviyesi.Yuksek, _ => VideoRiskSeviyesi.Bilinmiyor } : VideoRiskSeviyesi.Bilinmiyor;
            var reason = json.RootElement.TryGetProperty("reason", out var why) ? why.GetString() ?? "" : "";
            return (risk, reason.Length > 500 ? reason[..500] : reason);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        { return (VideoRiskSeviyesi.Bilinmiyor, "AI hizmeti yanıt vermedi; insan admin incelemesi gerekiyor."); }
    }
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
    private sealed record CommentRequest(string? Content);
    private sealed record ReportRequest(string? Reason);
    private sealed record GroupRequest(string? Name, string? Genre, string? Message);
    private sealed record GroupRequestDecision(bool Approve);
    private sealed record ReportDecision(bool RemoveVideo);
    private sealed record CommunityVideoTitleRequest(string? Title, string? Description);
    private sealed record CommunityChatRequest(string Message, List<ChatEntry>? History);
    private sealed record ChatEntry(string Role, string Content);
}
