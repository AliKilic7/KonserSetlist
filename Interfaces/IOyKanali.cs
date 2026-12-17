namespace KonserSetlist.Interfaces;

/// <summary>
/// Seyirci oy akışının veri kaynağı: bilet doğrulama ve oyu kaydetme.
/// Uygulamaları backend API'si (ApiOyKanali) ve yerel SQLite (YerelOyKanali)'dir;
/// ekranlar yalnızca bu arayüzü bilir.
/// </summary>
public interface IOyKanali
{
    /// <summary>Ekranda gösterilecek kısa ad, ör. "API" veya "Yerel veritabanı".</summary>
    string KanalAdi { get; }

    /// <summary>Bileti seçili konser için doğrular ve oy oturumu açar.</summary>
    /// <exception cref="BiletDogrulanamadiException">Bilet bu konserde oy kullanamıyorsa.</exception>
    /// <exception cref="OyKanaliErisilemezException">Kanala ulaşılamıyorsa.</exception>
    Task<OyOturumu> BiletDogrulaAsync(int konserId, string seriNo, CancellationToken cancellationToken = default);

    /// <summary>Oturumun bileti için oyları tek seferde kaydeder.</summary>
    Task OyGonderAsync(OyOturumu oturum, IReadOnlyCollection<int> sarkiIdleri, CancellationToken cancellationToken = default);
}

/// <summary>Doğrulanmış bir biletin oy oturumu. <see cref="Anahtar"/> yalnızca oturumu açan kanal için anlamlıdır.</summary>
public sealed record OyOturumu(
    string KanalAdi,
    string Anahtar,
    string SeriNo,
    int KonserId,
    string KonserAdi,
    string SanatciAdi,
    string Mekan,
    int MaxSarkiSayisi,
    IReadOnlyList<OyOturumuSarkisi> Sarkilar,
    bool YedekKanalKullanildi = false)
{
    /// <summary>Oy ekranında aynı anda seçilebilecek en fazla şarkı (ekran sınırı 8).</summary>
    public int SecimLimiti => Math.Clamp(MaxSarkiSayisi, 0, 8);
}

public sealed record OyOturumuSarkisi(int Id, string Ad, string Tur, int SureSaniye, bool CoverMi)
{
    public string SureFormatli => $"{SureSaniye / 60}:{SureSaniye % 60:00}";
}

/// <summary>Bilet bulunamadı, başka konsere ait, kullanılmış veya oylama kapalı.</summary>
public sealed class BiletDogrulanamadiException(string message) : InvalidOperationException(message);

/// <summary>Kanala (ör. API sunucusuna) ağ veya yapılandırma nedeniyle ulaşılamadı.</summary>
public sealed class OyKanaliErisilemezException(string message, Exception? inner = null) : InvalidOperationException(message, inner);

/// <summary>Oy oturumunun süresi doldu; seyirci biletini yeniden girmeli.</summary>
public sealed class OyOturumuDolduException(string message) : InvalidOperationException(message);
