using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace KonserSetlist.UI;

internal static class BiletSifrePdfRaporu
{
    public static string DosyaYolu => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KonserSetlist",
        "Biletler-ve-Sifreler.pdf");

    public static void Guncelle(DbContextOptions<KonserDbContext> options)
    {
        using var db = new KonserDbContext(options);
        KonserDbContext.GecmisKonserBiletleriniSifirla(db);
        var artists = db.Sanatcilar.OrderBy(x => x.Ad).ToList();
        var ticketRows = (from ticket in db.Biletler.AsNoTracking()
                          join concert in db.Konserler.AsNoTracking() on ticket.KonserId equals concert.Id
                          join artist in db.Sanatcilar.AsNoTracking() on concert.SanatciId equals artist.Id
                          orderby artist.Ad, concert.KonserTarihi, concert.Id, ticket.Id
                          select new
                          {
                              concert.Id,
                              Artist = artist.Ad,
                              concert.KonserAdi,
                              concert.KonserTarihi,
                              concert.Mekan,
                              ticket.SeriNo,
                              ticket.OncekiSeriNo,
                              ticket.GecersizMi,
                              ticket.OyKullanildiMi
                          }).ToList();

        using var pdf = new PdfYazici("Bilet ve giriş bilgileri", landscape: true, margin: 24);
        var width = (float)pdf.Genislik;
        pdf.Metin("ÇAL BAKALIM - BİLET VE GİRİŞ BİLGİLERİ", new RectangleF(0, 0, width, 28), 16, FontStyle.Bold, Lacivert);
        pdf.Metin($"Oluşturulma: {DateTime.Now:dd.MM.yyyy HH:mm}   |   Grup: {artists.Count}   |   Bilet: {ticketRows.Count}",
            new RectangleF(0, 32, width, 18), 8, FontStyle.Regular, Color.DimGray);
        pdf.Metin("SANATÇI / GRUP ŞİFRELERİ", new RectangleF(0, 58, width, 20), 10, FontStyle.Bold, Lacivert);
        var y = SifreleriYaz(pdf, artists, 82);
        pdf.Metin("Demo giriş şifreleri içerir. Tarihi geçen konserlerin kodları arşivlenir ve oy vermede kullanılamaz.",
            new RectangleF(0, y + 2, width, 15), 7, FontStyle.Italic, Color.DimGray);
        y += 24;

        var bottom = (float)pdf.Yukseklik - 22;
        foreach (var concert in ticketRows.GroupBy(row => row.Id))
        {
            var first = concert.First();
            var headline = $"{first.Artist}  |  {first.KonserAdi}  |  {first.KonserTarihi:dd.MM.yyyy}  |  {first.Mekan}";
            // Başlık sayfa sonunda tek başına kalmaz; en az bir bilet satırıyla birlikte yazılır.
            if (y + 42 + SatirYuksekligi > bottom) { pdf.YeniSayfa(); y = 0; }
            y = KonserBasligi(pdf, headline, y);
            foreach (var ticket in concert)
            {
                if (y + SatirYuksekligi > bottom) { pdf.YeniSayfa(); y = KonserBasligi(pdf, headline, 0); }
                var status = ticket.GecersizMi ? "Süresi doldu" : ticket.OyKullanildiMi ? "Oy kullanıldı" : "Oy kullanılabilir";
                Satir(pdf, y, SatirYuksekligi, FontStyle.Regular, null, ticket.SeriNo, ticket.OncekiSeriNo, status);
                y += SatirYuksekligi;
            }
        }
        pdf.HerSayfada((page, count) => pdf.Metin($"Sayfa {page} / {count}", new RectangleF(width - 130, (float)pdf.Yukseklik - 16, 130, 16),
            8, FontStyle.Regular, Color.DimGray, HorizontalAlignment.Right));

        Directory.CreateDirectory(Path.GetDirectoryName(DosyaYolu)!);
        pdf.Kaydet(DosyaYolu);
    }

    private const float SatirYuksekligi = 17;
    private static readonly Color Lacivert = Color.FromArgb(29, 48, 74);

    /// <summary>Sanatçıları iki sütun halinde şifreleriyle yazar; bittiği yüksekliği döndürür.</summary>
    private static float SifreleriYaz(PdfYazici pdf, List<Sanatci> artists, float top)
    {
        var rows = (artists.Count + 1) / 2;
        var height = Math.Max(SatirYuksekligi, 112f / Math.Max(1, rows));
        var pair = (float)pdf.Genislik / 2;
        for (var i = 0; i < rows; i++)
            for (var side = 0; side < 2; side++)
            {
                var artist = artists.ElementAtOrDefault(i + side * rows);
                var name = new RectangleF(side * pair, top + i * height, pair * .55f, height);
                var password = new RectangleF(name.Right, name.Y, pair * .45f, height);
                pdf.Kutu(name, null, Color.LightGray);
                pdf.Kutu(password, null, Color.LightGray);
                if (artist is null) continue;
                pdf.Metin(artist.Ad, name, 8, FontStyle.Regular, Color.Black, padding: 4);
                pdf.Metin(artist.SifreyiCoz() ?? "Yerel şifre kopyası yok", password, 8, FontStyle.Bold, Color.Black, padding: 4);
            }
        return top + rows * height;
    }

    private static float KonserBasligi(PdfYazici pdf, string headline, float y)
    {
        var area = new RectangleF(0, y, (float)pdf.Genislik, 22);
        pdf.Kutu(area, Color.FromArgb(235, 241, 247), null);
        pdf.Metin(headline, area, 9, FontStyle.Bold, Lacivert, padding: 5);
        Satir(pdf, y + 24, 18, FontStyle.Bold, Color.FromArgb(245, 247, 250), "Güncel seri no", "Önceki seri no (geçmiş bilet)", "Bilet durumu");
        return y + 42;
    }

    private static void Satir(PdfYazici pdf, float y, float height, FontStyle style, Color? fill, params string?[] cells)
    {
        float[] shares = [.31f, .31f, .38f];
        float x = 0;
        for (var i = 0; i < shares.Length; i++)
        {
            var area = new RectangleF(x, y, shares[i] * (float)pdf.Genislik, height);
            pdf.Kutu(area, fill, Color.LightGray);
            pdf.Metin(cells[i], area, 8, style, Color.Black, padding: 4);
            x += area.Width;
        }
    }
}
