using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KonserSetlist.Business.Ajanlar;

/// <summary>
/// Gemini function calling ile çalışan ajan modeli. Modelin yanıt içeriği (thoughtSignature dahil) bir sonraki
/// istekte olduğu gibi geri gönderilir; araç sonuçları tek bir kullanıcı turunda, çağrı sırasıyla iletilir.
/// API anahtarı yalnız x-goog-api-key başlığında taşınır.
/// </summary>
public sealed class GeminiAjanModeli(HttpClient http, string? apiKey, string model = "gemini-3.8-flash") : IAjanModeli
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/";
    private static readonly JsonSerializerOptions SonucJson = new(JsonSerializerDefaults.Web);

    public async Task<AjanModelYaniti> SiradakiAdimAsync(string sistemTalimati, IReadOnlyList<AjanTuru> gecmis, IReadOnlyList<IAjanAraci> araclar, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return AjanModelYaniti.HataIle("Gemini API anahtarı bulunamadı. GEMINI_API_KEY ortam değişkenini tanımlayın.");
        if (string.IsNullOrWhiteSpace(model) || model.Any(char.IsWhiteSpace) || model.Contains('/'))
            return AjanModelYaniti.HataIle("Gemini model adı geçersiz. GEMINI_MODEL ayarını kontrol edin.");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Endpoint}{Uri.EscapeDataString(model)}:generateContent");
            request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = new StringContent(IstekGovdesi(sistemTalimati, gecmis, araclar).ToJsonString(), Encoding.UTF8, "application/json");

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return AjanModelYaniti.HataIle(GeminiAiServisi.ApiHatasi(response.StatusCode, json));
            return YanitiCoz(json);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return AjanModelYaniti.HataIle("Gemini isteği zaman aşımına uğradı. İnternet bağlantısını kontrol edip tekrar deneyin.");
        }
        catch (HttpRequestException)
        {
            return AjanModelYaniti.HataIle("Gemini servisine bağlanılamadı. İnternet bağlantısını kontrol edip tekrar deneyin.");
        }
        catch (JsonException)
        {
            return AjanModelYaniti.HataIle("Gemini yanıtı okunamadı. Bir süre sonra tekrar deneyin.");
        }
    }

    internal static JsonObject IstekGovdesi(string sistemTalimati, IReadOnlyList<AjanTuru> gecmis, IReadOnlyList<IAjanAraci> araclar)
    {
        var contents = new JsonArray();
        foreach (var tur in gecmis)
        {
            if (tur.KullaniciMetni is not null)
            {
                contents.Add(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray(new JsonObject { ["text"] = tur.KullaniciMetni }) });
            }
            else if (tur.ModelYaniti is { } yanit)
            {
                contents.Add(yanit.HamIcerik?.DeepClone() ?? ModelTurunuOlustur(yanit));
            }
            else if (tur.AracSonuclari is { } sonuclar)
            {
                var parts = new JsonArray();
                foreach (var sonuc in sonuclar)
                {
                    var functionResponse = new JsonObject
                    {
                        ["name"] = sonuc.Ad,
                        ["response"] = new JsonObject { ["result"] = JsonSerializer.SerializeToNode(sonuc.Sonuc, SonucJson) }
                    };
                    if (!string.IsNullOrEmpty(sonuc.Kimlik)) functionResponse["id"] = sonuc.Kimlik;
                    parts.Add(new JsonObject { ["functionResponse"] = functionResponse });
                }
                contents.Add(new JsonObject { ["role"] = "user", ["parts"] = parts });
            }
        }

        var declarations = new JsonArray();
        foreach (var arac in araclar)
        {
            declarations.Add(new JsonObject
            {
                ["name"] = arac.Ad,
                ["description"] = arac.Aciklama,
                ["parameters"] = JsonSerializer.SerializeToNode(arac.ParametreSemasi)
            });
        }

        return new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = sistemTalimati }) },
            ["contents"] = contents,
            ["tools"] = new JsonArray(new JsonObject { ["functionDeclarations"] = declarations })
        };
    }

    private static JsonObject ModelTurunuOlustur(AjanModelYaniti yanit)
    {
        var parts = new JsonArray();
        foreach (var cagri in yanit.AracCagrilari)
        {
            var functionCall = new JsonObject { ["name"] = cagri.Ad, ["args"] = JsonNode.Parse(cagri.Argumanlar.GetRawText()) };
            if (!string.IsNullOrEmpty(cagri.Kimlik)) functionCall["id"] = cagri.Kimlik;
            parts.Add(new JsonObject { ["functionCall"] = functionCall });
        }
        return new JsonObject { ["role"] = "model", ["parts"] = parts };
    }

    internal static AjanModelYaniti YanitiCoz(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
        if (root["candidates"] is not JsonArray candidates || candidates.Count == 0)
        {
            var reason = root["promptFeedback"]?["blockReason"]?.GetValue<string>();
            return AjanModelYaniti.HataIle($"Gemini bu istek için yanıt üretmedi.{(reason is null ? "" : $" İstek engelleme nedeni: {reason}.")}");
        }
        if (candidates[0]?["content"] is not JsonObject content || content["parts"] is not JsonArray parts)
            return AjanModelYaniti.HataIle("Gemini yanıtında okunabilir içerik bulunamadı.");

        var cagrilar = new List<AjanAracCagrisi>();
        var metin = new StringBuilder();
        foreach (var part in parts.OfType<JsonObject>())
        {
            if (part["functionCall"] is JsonObject call && call["name"]?.GetValue<string>() is { Length: > 0 } ad)
            {
                using var args = JsonDocument.Parse(call["args"]?.ToJsonString() ?? "{}");
                cagrilar.Add(new AjanAracCagrisi(ad, args.RootElement.Clone(), call["id"]?.GetValue<string>()));
            }
            else if (part["text"]?.GetValue<string>() is { } text && part["thought"]?.GetValue<bool>() != true)
            {
                if (metin.Length > 0) metin.Append('\n');
                metin.Append(text);
            }
        }

        if (!content.ContainsKey("role")) content["role"] = "model";
        return new AjanModelYaniti(metin.Length == 0 ? null : metin.ToString(), cagrilar, content.DeepClone());
    }
}
