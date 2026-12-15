using System.Text.Json;
using KonserSetlist.Entities;

namespace KonserSetlist.Business;

public sealed record SetlistSahneSiraOnerisi(int SarkiId, string GecisNedeni);

/// <summary>Validates that an AI response is an exact ordering of the selected setlist.</summary>
public static class SetlistSahneSiraCozumleyici
{
    public static IReadOnlyList<SetlistSahneSiraOnerisi> Coz(string response, IReadOnlyCollection<Sarki> songs)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(songs);
        if (songs.Count == 0) throw new InvalidOperationException("Sıralanacak şarkı yok.");

        var allowedIds = songs.Select(song => song.Id).ToHashSet();
        if (allowedIds.Count != songs.Count)
            throw new InvalidOperationException("Setlist içinde yinelenen şarkı kimliği var.");

        var firstBrace = response.IndexOf('{');
        var lastBrace = response.LastIndexOf('}');
        if (firstBrace < 0 || lastBrace <= firstBrace)
            throw new FormatException("Yapay zeka sıralama yanıtı beklenen JSON biçiminde değil.");

        using var document = JsonDocument.Parse(response.AsMemory(firstBrace, lastBrace - firstBrace + 1));
        if (!document.RootElement.TryGetProperty("songs", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new FormatException("Yapay zeka sıralama yanıtında songs listesi bulunamadı.");

        var result = new List<SetlistSahneSiraOnerisi>(songs.Count);
        var seen = new HashSet<int>();
        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("id", out var idValue) || !idValue.TryGetInt32(out var id))
                throw new FormatException("Yapay zeka sıralama yanıtında geçerli bir şarkı kimliği bulunamadı.");
            if (!allowedIds.Contains(id))
                throw new InvalidOperationException("Yapay zeka yanıtında seçili setliste ait olmayan şarkı var.");
            if (!seen.Add(id))
                throw new InvalidOperationException("Yapay zeka yanıtında aynı şarkı birden fazla sıralanmış.");
            if (!entry.TryGetProperty("reason", out var reasonValue) || reasonValue.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(reasonValue.GetString()))
                throw new FormatException("Her şarkı için kısa bir sahne geçişi açıklaması gerekli.");

            var reason = reasonValue.GetString()!.Trim();
            if (reason.Length > 500) reason = reason[..500];
            result.Add(new SetlistSahneSiraOnerisi(id, reason));
        }

        if (result.Count != songs.Count)
            throw new InvalidOperationException("Yapay zeka yanıtı seçili şarkıların tamamını tam bir kez sıralamalı.");
        return result;
    }
}
