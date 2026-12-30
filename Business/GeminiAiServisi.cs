using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using KonserSetlist.Entities;
using KonserSetlist.Interfaces;

namespace KonserSetlist.Business;

public sealed class GeminiAiServisi(HttpClient http, string? apiKey, string model = "gemini-3.8-flash") : IYapayZekaServisi
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/";

    public Task<string> SetlistOptimizeEtAsync(Konser konser, List<Sarki> secilenSarkilar)
    {
        ArgumentNullException.ThrowIfNull(konser);
        ArgumentNullException.ThrowIfNull(secilenSarkilar);
        if (secilenSarkilar.Count == 0)
            return Task.FromResult("Sıralanacak şarkı yok. Önce repertuvara şarkı ekleyin.");
        var liste = string.Join("\n", secilenSarkilar.Select((s, i) =>
            $"{i + 1}. id={s.Id} | {s.Ad} ({s.SureFormatliGetir()}, {s.Tur}, {s.SahneBilgisiGetir()})"));
        var prompt = $"Konser: {konser.KonserAdi}, {konser.Mekan}. " +
            "Aşağıdaki şarkıları konser enerjisi ve tempo geçişlerine göre ideal sahne sırasına diz. " +
            "Güçlü bir açılış ve etkili bir kapanış/encore oluştur. Yanıtta yalnız JSON kullan: " +
            "{\"songs\":[{\"id\":123,\"reason\":\"Türkçe kısa sahne geçişi açıklaması\"}]}. " +
            "Verilen her şarkı kimliğini tam bir kez kullan; yeni kimlik veya şarkı ekleme. " +
            "İlk açıklama açılış etkisini, diğer açıklamalar önceki parçadan geçişi ve son açıklama kapanışı anlatsın. " +
            "Şarkı adlarını ve kimliklerini değiştirme.\n" + liste;
        return SorAsync(prompt, null, SahneSirasiSemasi);
    }

    public Task<string> CoverOnerisiGetirAsync(Sanatci sanatci)
    {
        ArgumentNullException.ThrowIfNull(sanatci);
        var existingCovers = string.Join(", ", sanatci.Sarkilar.OfType<CoverSarki>().Select(x => x.Ad));
        return SorAsync($"{sanatci.Tur} türündeki {sanatci.Ad} grubu için, mevcut coverları tekrarlamadan " +
            "sahneye uygun 5 cover şarkı öner. Her öneride şarkı adını ve orijinal sanatçıyı belirt. " +
            $"Mevcut coverlar: {existingCovers}");
    }

    public Task<string> SistemOzetiniAnalizEtAsync(string ozet)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ozet);
        if (ozet.Length > 24_000)
            return Task.FromResult("Yönetim özeti çok uzun. Daha az grup verisiyle tekrar deneyin.");

        return SorAsync(
            "Konser yönetimi admin asistanı olarak aşağıdaki grup düzeyindeki özet istatistikleri Türkçe " +
            "özetle. Düşük bilet, oy veya repertuvar sayılarına göre uygulanabilir öneriler ver; veri olmayan alanlarda " +
            "varsayım kurma. Hesapları, konserleri veya oyları değiştirme. En fazla 5 kısa madde yaz.\n" + ozet);
    }

    public Task<string> YoneticiSohbetiAsync(string videoVeSikayetOzeti, string soru)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoVeSikayetOzeti);
        ArgumentException.ThrowIfNullOrWhiteSpace(soru);
        if (videoVeSikayetOzeti.Length > 24_000 || soru.Length > 1_000)
            return Task.FromResult("İnceleme verisi veya soru çok uzun.");
        return SorAsync("Türkçe admin moderasyon yardımcısısın. Yalnız sağlanan Videos ve VideoReports özetini kullan. " +
            "İncelenmesi gereken veya AI tarafından işaretlenen kayıtları video kimliğiyle özetle; riskli içerikler için inceleme/kaldırma önerisi sun. " +
            "Öneriler danışma niteliğindedir; video veya kayıt üzerinde işlem yapma, kararı admin verir. En fazla 8 kısa madde yaz.\n" +
            $"Kayıt özeti: {videoVeSikayetOzeti}\nAdmin sorusu: {soru}");
    }

    public Task<string> VideoBaslikOnerileriGetirAsync(string sanatci, string konser, string aciklama)
    {
        var safeDescription = Sinirla(aciklama, 1_000);
        return SorAsync(
            "Türkçe konser topluluğuna yüklenen kısa konser videosu için üç kısa, açıklayıcı ve yanıltıcı olmayan başlık öner. " +
            "Hashtag, doğrulanmamış iddia veya telifli şarkı sözü kullanma. Yalnız numaralı başlıkları döndür. " +
            $"Sanatçı: {Sinirla(sanatci, 120)}. Konser: {Sinirla(konser, 160)}. Kullanıcının notu: {safeDescription}");
    }

    public Task<string> SarkiOnerileriGetirAsync(string sanatci, string tur, string secilenlerJson, string katalogJson)
    {
        if (secilenlerJson.Length > 8_000 || katalogJson.Length > 20_000)
            return Task.FromResult("Öneri için gönderilen şarkı listesi çok uzun.");
        return SorAsync(
            "Konser seyircisi oylamada bazı şarkıları seçti. Aşağıdaki aday listesi aynı sanatçının repertuvarından, seçimlere benzerliğe göre " +
            "puanlanıp sıralanmıştır. Alanlar: album/yil (aynı albüm veya dönem), ayniAlbumdenSecilen, birlikteSecilme (bu şarkıları seçen " +
            "diğer seyircilerden kaçının bu adayı da seçtiği), tip (orijinal/cover), sure, oy ve puan. En fazla beş aday seç. Yüksek puanlı " +
            "adayları tercih et; puanı düşük bir adayı yalnız şarkıyı tanıdığın için daha uygun olduğundan eminsen seç. Gerekçeyi bu " +
            "sinyallere dayandır (aynı albüm, aynı dönem, birlikte seçilme, cover) ve seçilen şarkıların adını an; tempo, ruh hali gibi " +
            "veride olmayan bilgileri uydurma. Yalnız JSON döndür: {\"songs\":[{\"id\":123,\"reason\":\"Türkçe tek cümle\"}]}. " +
            "Yalnız adaylardaki id değerlerini kullan. " +
            $"Sanatçı: {Sinirla(sanatci, 120)}, tür: {Sinirla(tur, 100)}. Seçimler: {secilenlerJson}. Adaylar: {katalogJson}");
    }

    public Task<string> OySupheleriniOzetleAsync(string ozetJson)
    {
        if (ozetJson.Length > 20_000) return Task.FromResult("Oy analizi özeti çok uzun.");
        return SorAsync(
            "Konser oylarında olağandışı örüntü olup olmadığını yalnızca aşağıdaki anonim toplu ölçülere göre değerlendir. " +
            "Seri numarası veya kişi kimliği isteme. Küçük örneklemi kesin kanıt sayma. En fazla 4 kısa Türkçe maddeyle " +
            "olası işareti ve admin insanın neyi kontrol edebileceğini yaz. Oyları, biletleri veya setlisti değiştirme; " +
            "nihai karar her zaman insandadır.\n" + ozetJson);
    }

    public Task<string> VideoIceriginiInceleAsync(string fileUri, string mimeType, string title)
        => VideoIceriginiInceleAsync(fileUri, mimeType, title, "Konser belirtilmedi");

    public Task<string> VideoIceriginiInceleAsync(string fileUri, string mimeType, string title, string concert)
    {
        if (string.IsNullOrWhiteSpace(fileUri) || !fileUri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult("AI video dosyası referansını doğrulayamadı.");
        var prompt = "Bu konser topluluğuna yüklenen videoyu içerik güvenliği açısından ön incele. " +
            "Yalnız JSON döndür: {\"risk\":\"dusuk|orta|yuksek\",\"reason\":\"Türkçe kısa gerekçe\"}. " +
            "Açık cinsel içerik, şiddet/tehdit, nefret veya taciz, kişisel bilgi ifşası ya da konserle ilgisiz zararlı içerik varsa belirt. " +
            "Belirsiz durumda belirsizliği yaz; bu karar yalnızca öneridir ve hiçbir videoyu otomatik yayımlama veya reddetme. " +
            $"Kullanıcının başlığı: {Sinirla(title, 160)}. Seçilen konser: {Sinirla(concert, 200)}. " +
            "Görüntünün konser kaydıyla ve belirtilen konserle ilgisini de değerlendir; ilgisiz veya yanıltıcı görünüyorsa gerekçede açıkla.";
        return SorAsync(prompt, new { fileData = new { mimeType, fileUri } });
    }

    private static string Sinirla(string? value, int maxLength)
    {
        var safe = (value ?? string.Empty).Trim();
        return safe.Length <= maxLength ? safe : safe[..maxLength];
    }

    private Task<string> SorAsync(string prompt) => SorAsync(prompt, null);

    /// <summary>Gemini'nin sahne sırasını serbest metin yerine bu JSON biçiminde döndürmesini sağlar.</summary>
    private static readonly object SahneSirasiSemasi = new
    {
        type = "OBJECT",
        properties = new
        {
            songs = new
            {
                type = "ARRAY",
                items = new
                {
                    type = "OBJECT",
                    properties = new { id = new { type = "INTEGER" }, reason = new { type = "STRING" } },
                    required = new[] { "id", "reason" }
                }
            }
        },
        required = new[] { "songs" }
    };

    private async Task<string> SorAsync(string prompt, object? mediaPart, object? jsonSemasi = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return "Gemini API anahtarı bulunamadı. GEMINI_API_KEY ortam değişkenini tanımlayın.";
        if (string.IsNullOrWhiteSpace(model) || model.Any(char.IsWhiteSpace) || model.Contains('/'))
            return "Gemini model adı geçersiz. GEMINI_MODEL ayarını kontrol edin.";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Endpoint}{Uri.EscapeDataString(model)}:generateContent");
            request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            object[] requestParts = mediaPart is null ? [new { text = prompt }] : [mediaPart, new { text = prompt }];
            request.Content = new StringContent(
                jsonSemasi is null
                    ? JsonSerializer.Serialize(new { contents = new[] { new { parts = requestParts } } })
                    : JsonSerializer.Serialize(new
                    {
                        contents = new[] { new { parts = requestParts } },
                        generationConfig = new { responseMimeType = "application/json", responseSchema = jsonSemasi }
                    }),
                Encoding.UTF8,
                "application/json");

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            var json = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                return ApiHatasi(response.StatusCode, json);

            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
            {
                var reason = document.RootElement.TryGetProperty("promptFeedback", out var feedback) &&
                    feedback.TryGetProperty("blockReason", out var blockReason)
                    ? $" İstek engelleme nedeni: {blockReason.GetString()}."
                    : "";
                return $"Gemini bu istek için yanıt üretmedi.{reason}";
            }

            if (!candidates[0].TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
                return "Gemini yanıtında okunabilir metin bulunamadı.";
            // JSON yanıt parçalara bölünürse araya satır sonu eklemek metni bozar.
            var answer = string.Join(jsonSemasi is null ? "\n" : "", parts.EnumerateArray()
                .Where(part => part.TryGetProperty("text", out _) &&
                    !(part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True))
                .Select(part => part.GetProperty("text").GetString())
                .Where(text => !string.IsNullOrWhiteSpace(text)));
            return string.IsNullOrWhiteSpace(answer) ? "Gemini boş yanıt döndürdü." : answer;
        }
        catch (TaskCanceledException)
        {
            return "Gemini isteği zaman aşımına uğradı. İnternet bağlantısını kontrol edip tekrar deneyin.";
        }
        catch (HttpRequestException)
        {
            return "Gemini servisine bağlanılamadı. İnternet bağlantısını kontrol edip tekrar deneyin.";
        }
        catch (JsonException)
        {
            return "Gemini yanıtı okunamadı. Bir süre sonra tekrar deneyin.";
        }
        catch (InvalidOperationException)
        {
            return "Gemini beklenen biçimde yanıt vermedi. Bir süre sonra tekrar deneyin.";
        }
    }

    internal static string ApiHatasi(HttpStatusCode statusCode, string responseBody)
    {
        var detail = "";
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var message))
                detail = message.GetString() ?? "";
        }
        catch (JsonException) { }

        var explanation = statusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "API anahtarı geçersiz veya bu model için yetkisiz.",
            HttpStatusCode.TooManyRequests => "Gemini kullanım sınırına ulaşıldı. Biraz bekleyip tekrar deneyin.",
            HttpStatusCode.NotFound => "Gemini modeli bulunamadı. GEMINI_MODEL ayarını kontrol edin.",
            _ => "Gemini isteği başarısız oldu."
        };
        return string.IsNullOrWhiteSpace(detail) ? explanation : $"{explanation} ({detail})";
    }
}
