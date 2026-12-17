using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using KonserSetlist.Interfaces;

namespace KonserSetlist.DataAccess;

/// <summary>Oy akışını backend API'sinin /api/tickets/validate ve /api/votes uçları üzerinden yürütür.</summary>
public sealed class ApiOyKanali(HttpClient http, Uri temelAdres) : IOyKanali
{
    public string KanalAdi => "API";

    public async Task<OyOturumu> BiletDogrulaAsync(int konserId, string seriNo, CancellationToken cancellationToken = default)
    {
        var serial = (seriNo ?? "").Trim().ToUpperInvariant();
        if (serial.Length == 0) throw new BiletDogrulanamadiException("Biletindeki seri numarasını gir.");

        using var response = await GonderAsync("api/tickets/validate", new { serial, concertId = konserId }, cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            throw new BiletDogrulanamadiException(await MesajOkuAsync(response, "Bilet bulunamadı veya kullanılamıyor.", cancellationToken));
        if (!response.IsSuccessStatusCode)
            throw new OyKanaliErisilemezException($"API bilet doğrulamasını tamamlayamadı ({(int)response.StatusCode}).");

        TicketValidateResponse payload;
        try
        {
            payload = await response.Content.ReadFromJsonAsync<TicketValidateResponse>(cancellationToken: cancellationToken)
                ?? throw new JsonException("Boş yanıt.");
        }
        catch (JsonException ex)
        {
            throw new OyKanaliErisilemezException("API bilet doğrulama yanıtı okunamadı.", ex);
        }
        if (payload.ConcertId != konserId)
            throw new BiletDogrulanamadiException("Bu bilet seçtiğin konsere ait değil. Biletindeki seri numarasını ve konser seçimini kontrol et.");

        return new OyOturumu(
            KanalAdi,
            payload.VoteToken,
            serial,
            payload.ConcertId,
            payload.KonserAdi,
            payload.Artist ?? "",
            payload.Mekan ?? "",
            payload.MaxSetlistSarkiSayisi,
            (payload.Songs ?? [])
                .OrderBy(song => song.Ad)
                .Select(song => new OyOturumuSarkisi(song.Id, song.Ad, song.Tur ?? "", song.SureSaniye, song.CoverMi))
                .ToList());
    }

    public async Task OyGonderAsync(OyOturumu oturum, IReadOnlyCollection<int> sarkiIdleri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oturum);
        ArgumentNullException.ThrowIfNull(sarkiIdleri);
        if (oturum.KanalAdi != KanalAdi)
            throw new InvalidOperationException("Bu oy oturumu API üzerinden açılmadı. Biletini yeniden gir.");

        using var response = await GonderAsync("api/votes", new { voteToken = oturum.Anahtar, songIds = sarkiIdleri.Distinct().ToArray() }, cancellationToken);
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new OyOturumuDolduException("Oy oturumunun süresi doldu veya bu biletle oy zaten kullanıldı. Biletini yeniden girip tekrar dene.");
        if (response.StatusCode == HttpStatusCode.BadRequest)
            throw new InvalidOperationException(await MesajOkuAsync(response, "Oy kaydedilemedi.", cancellationToken));
        throw new InvalidOperationException($"API oyu kaydedemedi ({(int)response.StatusCode}). Biletini yeniden girip tekrar dene.");
    }

    private async Task<HttpResponseMessage> GonderAsync(string relativeUrl, object body, CancellationToken cancellationToken)
    {
        try
        {
            return await http.PostAsJsonAsync(new Uri(temelAdres, relativeUrl), body, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new OyKanaliErisilemezException("API sunucusuna bağlanılamadı.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OyKanaliErisilemezException("API sunucusu zamanında yanıt vermedi.", ex);
        }
    }

    private static async Task<string> MesajOkuAsync(HttpResponseMessage response, string fallback, CancellationToken cancellationToken)
    {
        try
        {
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(message.GetString()))
                return message.GetString()!;
        }
        catch (JsonException) { }
        return fallback;
    }

    private sealed record TicketValidateResponse(
        string VoteToken,
        int ConcertId,
        string KonserAdi,
        string? Artist,
        string? Mekan,
        int MaxSetlistSarkiSayisi,
        List<TicketSong>? Songs);

    private sealed record TicketSong(int Id, string Ad, string? Tur, int SureSaniye, bool CoverMi);
}
