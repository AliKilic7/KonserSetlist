using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using KonserSetlist.Business;

internal sealed class GeminiVideoDenetimServisi(HttpClient http, string? apiKey, string model)
{
    private const string ApiRoot = "https://generativelanguage.googleapis.com";
    private const int ChunkSize = 8 * 1024 * 1024;

    public Task<string> InceleAsync(string path, string displayName, string mimeType, string title, CancellationToken cancellationToken)
        => InceleAsync(path, displayName, mimeType, title, "Konser belirtilmedi", cancellationToken);

    public async Task<string> InceleAsync(string path, string displayName, string mimeType, string title, string concert, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return "AI anahtarı ayarlı değil; video admin tarafından elle incelenmeli.";
        string? fileName = null;
        try
        {
            var uploadUrl = await YuklemeBaglantisiAlAsync(path, displayName, mimeType, cancellationToken);
            var uploaded = await DosyayiYukleAsync(uploadUrl, path, cancellationToken);
            fileName = uploaded.Name;
            var activeUri = await IslenmisDosyaUriGetirAsync(uploaded.Name, cancellationToken);
            var ai = new GeminiAiServisi(http, apiKey, model);
            return await ai.VideoIceriginiInceleAsync(activeUri, mimeType, title, concert);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return "AI video incelemesi zaman aşımına uğradı; video insan admin incelemesine bırakıldı.";
        }
        catch (HttpRequestException)
        {
            return "AI video incelemesi başarısız oldu; video insan admin incelemesine bırakıldı.";
        }
        catch (JsonException)
        {
            return "AI video incelemesi yanıtı okunamadı; video insan admin incelemesine bırakıldı.";
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(fileName)) await GeminiDosyasiniSilAsync(fileName, cancellationToken);
        }
    }

    private async Task<string> YuklemeBaglantisiAlAsync(string path, string displayName, string mimeType, CancellationToken cancellationToken)
    {
        var length = new FileInfo(path).Length;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiRoot}/upload/v1beta/files");
        request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        request.Headers.TryAddWithoutValidation("X-Goog-Upload-Protocol", "resumable");
        request.Headers.TryAddWithoutValidation("X-Goog-Upload-Command", "start");
        request.Headers.TryAddWithoutValidation("X-Goog-Upload-Header-Content-Length", length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.TryAddWithoutValidation("X-Goog-Upload-Header-Content-Type", mimeType);
        request.Content = new StringContent(JsonSerializer.Serialize(new { file = new { displayName } }), Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (!response.Headers.TryGetValues("x-goog-upload-url", out var values))
            throw new HttpRequestException("Gemini resumable upload URL yanıt vermedi.");
        return values.First();
    }

    private async Task<UploadedGeminiFile> DosyayiYukleAsync(string uploadUrl, string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, ChunkSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = new byte[ChunkSize];
        var offset = 0L;
        while (true)
        {
            var count = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (count == 0) throw new InvalidDataException("Yüklenen video boş.");
            var finalChunk = stream.Position == stream.Length;
            using var request = new HttpRequestMessage(HttpMethod.Post, uploadUrl);
            request.Headers.TryAddWithoutValidation("X-Goog-Upload-Offset", offset.ToString(System.Globalization.CultureInfo.InvariantCulture));
            request.Headers.TryAddWithoutValidation("X-Goog-Upload-Command", finalChunk ? "upload, finalize" : "upload");
            request.Content = new ByteArrayContent(buffer, 0, count);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            offset += count;
            if (!finalChunk) continue;
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var file = document.RootElement.GetProperty("file");
            return new UploadedGeminiFile(file.GetProperty("name").GetString()!, file.GetProperty("uri").GetString()!);
        }
    }

    private async Task<string> IslenmisDosyaUriGetirAsync(string name, CancellationToken cancellationToken)
    {
        var escapedName = string.Join('/', name.Split('/').Select(Uri.EscapeDataString));
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiRoot}/v1beta/{escapedName}");
            request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var file = document.RootElement.GetProperty("file");
            var state = file.GetProperty("state").GetString();
            if (string.Equals(state, "ACTIVE", StringComparison.OrdinalIgnoreCase)) return file.GetProperty("uri").GetString()!;
            if (string.Equals(state, "FAILED", StringComparison.OrdinalIgnoreCase)) throw new HttpRequestException("Gemini videoyu işleyemedi.");
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
        throw new HttpRequestException("Gemini video işleme süresi aşıldı.");
    }

    private async Task GeminiDosyasiniSilAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            var escapedName = string.Join('/', name.Split('/').Select(Uri.EscapeDataString));
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{ApiRoot}/v1beta/{escapedName}");
            request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
            using var response = await http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException) { }
    }

    private sealed record UploadedGeminiFile(string Name, string Uri);
}
