using KonserSetlist.Entities;

namespace KonserSetlist.Business;

public static class SetlistSureHesaplayici
{
    public static int ToplamSaniye(IEnumerable<Sarki> sarkilar) =>
        sarkilar.Aggregate(0, (toplam, sarki) => checked(toplam + sarki.SureSaniye));

    public static string Formatla(int toplamSaniye)
    {
        if (toplamSaniye < 0)
            throw new ArgumentOutOfRangeException(nameof(toplamSaniye));

        var sure = TimeSpan.FromSeconds(toplamSaniye);
        return sure.TotalHours >= 1
            ? $"{(int)sure.TotalHours} sa {sure.Minutes} dk {sure.Seconds} sn"
            : sure.Minutes > 0
                ? $"{sure.Minutes} dk {sure.Seconds} sn"
                : $"{sure.Seconds} sn";
    }
}
