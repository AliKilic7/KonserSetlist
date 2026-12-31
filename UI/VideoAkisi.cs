using System.Globalization;

namespace KonserSetlist.UI;

internal enum VideoSiralamasi { EnYeni, EnCokBegenilen, EnCokYorumlanan }

/// <summary>Search, concert filter and sorting of the videos page, kept free of controls so it can be tested.</summary>
internal static class VideoAkisi
{
    private static readonly CompareInfo Turkce = new CultureInfo("tr-TR").CompareInfo;

    public static List<CommunityVideo> Suz(IEnumerable<CommunityVideo> videos, string? arama, int? konserId, VideoSiralamasi siralama)
    {
        var words = (arama ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var matches = videos.Where(video => (konserId is null || video.ConcertId == konserId) &&
            words.All(word => Iceriyor(video.Title, word) || Iceriyor(video.ConcertName, word) || Iceriyor(video.Artist, word)));
        var sorted = siralama switch
        {
            VideoSiralamasi.EnCokBegenilen => matches.OrderByDescending(video => video.Likes).ThenByDescending(video => video.UploadedAtUtc),
            VideoSiralamasi.EnCokYorumlanan => matches.OrderByDescending(video => video.Comments).ThenByDescending(video => video.UploadedAtUtc),
            _ => matches.OrderByDescending(video => video.UploadedAtUtc),
        };
        return sorted.ThenByDescending(video => video.Id).ToList();
    }

    /// <summary>How many equal columns fit; cards never get narrower than <paramref name="enAz"/> unless the page itself is.</summary>
    public static int SutunSayisi(int genislik, int bosluk, int enAz, int enCok = 4) =>
        Math.Clamp((genislik + bosluk) / (enAz + bosluk), 1, enCok);

    private static bool Iceriyor(string? text, string word) =>
        !string.IsNullOrEmpty(text) && Turkce.IndexOf(text, word, CompareOptions.IgnoreCase) >= 0;
}
