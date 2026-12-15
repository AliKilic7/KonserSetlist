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
        return SorAsync(prompt);
    }

    public Task<string> CoverOnerisiGetirAsync(Sanatci sanatci)
    {
        ArgumentNullException.ThrowIfNull(sanatci);
        var existingCovers = string.Join(", ", sanatci.Sarkilar.OfType<CoverSarki>().Select(x => x.Ad));
        return SorAsync($"{sanatci.Tur} türündeki {sanatci.Ad} grubu için, mevcut coverları tekrarlamadan " +
            "sahneye uygun 5 cover şarkı öner. Her öneride şarkı adını ve orijinal sanatçıyı belirt. " +
            $"Mevcut coverlar: {existingCovers}");
    }

    private async Task<string> SorAsync(string prompt)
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
            request.Content = new StringContent(
                JsonSerializer.Serialize(new { contents = new[] { new { parts = new[] { new { text = prompt } } } } }),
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
            var answer = string.Join("\n", parts.EnumerateArray()
                .Where(part => part.TryGetProperty("text", out _))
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

    private static string ApiHatasi(HttpStatusCode statusCode, string responseBody)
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
