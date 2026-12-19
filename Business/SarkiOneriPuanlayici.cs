using KonserSetlist.Entities;

namespace KonserSetlist.Business;

/// <summary>Benzer şarkı önerisi için bir adayın ölçülebilir sinyalleri ve kısa Türkçe gerekçesi.</summary>
public sealed record SarkiOneriAdayi(
    int Id, string Ad, string Tip, string Album, int? Yil, string Sure,
    string? OrijinalSanatci, int AyniAlbumdenSecilen, int BirlikteSecilme, int Oy, int Puan, string Neden);

/// <summary>
/// Seyircinin seçtiği şarkılara göre repertuvardaki adayları puanlar: aynı albüm, yakın çıkış yılı,
/// aynı kayıt tipi (orijinal / cover), yakın süre, başka seyircilerin birlikte seçmesi ve genel oy.
/// Sonuç deterministiktir; AI bu sıralanmış kısa listeden seçer, AI yoksa ilk adaylar doğrudan önerilir.
/// </summary>
public static class SarkiOneriPuanlayici
{
    public static IReadOnlyList<SarkiOneriAdayi> Sirala(
        IReadOnlyCollection<Sarki> secilenler,
        IReadOnlyCollection<Sarki> adaylar,
        IReadOnlyDictionary<int, int> birlikteSecilme,
        IReadOnlyDictionary<int, int> oySayilari,
        int enFazla = 25)
    {
        ArgumentNullException.ThrowIfNull(secilenler);
        ArgumentNullException.ThrowIfNull(adaylar);
        if (secilenler.Count == 0 || adaylar.Count == 0 || enFazla <= 0) return [];

        var secilenIdler = secilenler.Select(x => x.Id).ToHashSet();
        var albumler = secilenler.OfType<OrijinalSarki>().Where(x => !string.IsNullOrWhiteSpace(x.AlbumAdi))
            .GroupBy(x => x.AlbumAdi.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var yillar = secilenler.OfType<OrijinalSarki>().Where(x => x.CikisYili.HasValue).Select(x => x.CikisYili!.Value).ToList();
        var coverOrani = secilenler.Count(x => x is CoverSarki) / (double)secilenler.Count;
        var ortalamaSure = secilenler.Average(x => x.SureSaniye);

        return adaylar
            .Where(x => !secilenIdler.Contains(x.Id))
            .Select(aday =>
            {
                var nedenler = new List<string>();
                var puan = 0;
                var orijinal = aday as OrijinalSarki;
                var cover = aday as CoverSarki;
                var albumAdi = orijinal?.AlbumAdi?.Trim() ?? "";

                var ayniAlbum = albumAdi.Length > 0 && albumler.TryGetValue(albumAdi, out var albumdekiler) ? albumdekiler : null;
                if (ayniAlbum is not null)
                {
                    puan += 30 + 5 * Math.Min(ayniAlbum.Count - 1, 3);
                    nedenler.Add($"seçtiğin {Liste(ayniAlbum.Select(x => x.Ad))} ile aynı albümden ({albumAdi}{(orijinal!.CikisYili is { } y ? $", {y}" : "")})");
                }
                else if (orijinal?.CikisYili is { } yil && yillar.Count > 0)
                {
                    var fark = yillar.Min(x => Math.Abs(x - yil));
                    if (fark <= 3)
                    {
                        puan += 15 - 3 * fark;
                        nedenler.Add($"seçtiklerinle aynı dönemden ({yil})");
                    }
                }

                var birlikte = birlikteSecilme.GetValueOrDefault(aday.Id);
                if (birlikte > 0)
                {
                    puan += 6 * Math.Min(birlikte, 10);
                    nedenler.Add($"bu şarkıları seçen {birlikte} seyirci bunu da seçti");
                }

                if (cover is not null && coverOrani >= 0.5)
                {
                    puan += 10;
                    nedenler.Add($"sevdiğin coverlar gibi bir cover ({cover.OrijinalSanatci})");
                }
                else if (orijinal is not null && coverOrani < 0.5) puan += 5;

                var sureFarki = Math.Abs(aday.SureSaniye - ortalamaSure);
                puan += Math.Max(0, 10 - (int)(sureFarki / 30));

                var oy = oySayilari.GetValueOrDefault(aday.Id);
                puan += Math.Min(oy, 10);
                if (nedenler.Count == 0 && oy > 0) nedenler.Add($"seyircilerden {oy} oy almış");
                if (nedenler.Count == 0) nedenler.Add("seçtiklerine yakın süre ve tarzda");

                var neden = char.ToUpper(nedenler[0][0], new System.Globalization.CultureInfo("tr-TR")) + string.Join("; ", nedenler)[1..] + ".";
                return new SarkiOneriAdayi(aday.Id, aday.Ad, cover is null ? "orijinal" : "cover", albumAdi, orijinal?.CikisYili,
                    aday.SureFormatliGetir(), cover?.OrijinalSanatci, ayniAlbum?.Count ?? 0, birlikte, oy, puan, neden);
            })
            .OrderByDescending(x => x.Puan)
            .ThenByDescending(x => x.BirlikteSecilme)
            .ThenBy(x => x.Ad, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true))
            .ThenBy(x => x.Id)
            .Take(enFazla)
            .ToList();
    }

    private static string Liste(IEnumerable<string> adlar)
    {
        var liste = adlar.Take(2).Select(x => $"\"{x}\"").ToList();
        return string.Join(" ve ", liste);
    }
}
