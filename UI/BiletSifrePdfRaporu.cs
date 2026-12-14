using DevExpress.XtraReports.UI;
using DevExpress.Drawing.Printing;
using DevExpress.Drawing;
using DevExpress.XtraPrinting;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;
using System.Data;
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

        var data = new DataTable("Biletler");
        data.Columns.Add("KonserId", typeof(int));
        data.Columns.Add("EtkinlikBasligi", typeof(string));
        data.Columns.Add("SeriNo", typeof(string));
        data.Columns.Add("OncekiSeriNo", typeof(string));
        data.Columns.Add("Durum", typeof(string));
        foreach (var row in ticketRows)
        {
            var headline = $"{row.Artist}  |  {row.KonserAdi}  |  {row.KonserTarihi:dd.MM.yyyy}  |  {row.Mekan}";
            var status = row.GecersizMi ? "Süresi doldu" : row.OyKullanildiMi ? "Oy kullanıldı" : "Oy kullanılabilir";
            data.Rows.Add(row.Id, headline, row.SeriNo, row.OncekiSeriNo, status);
        }

        var report = new XtraReport
        {
            PaperKind = DXPaperKind.A4,
            Landscape = true,
            Margins = new DXMargins(24, 24, 24, 24),
            DataSource = data
        };
        var printableWidth = (float)report.PageWidth - report.Margins.Left - report.Margins.Right;
        var header = new ReportHeaderBand { HeightF = 204 };
        header.Controls.Add(new XRLabel
        {
            Text = "KONSER SETLİSTİ - BİLET VE GİRİŞ BİLGİLERİ",
            BoundsF = new RectangleF(0, 0, printableWidth, 28),
            Font = new Font("Arial", 16, FontStyle.Bold),
            ForeColor = Color.FromArgb(29, 48, 74),
            Padding = new DevExpress.XtraPrinting.PaddingInfo(0, 0, 1, 1)
        });
        header.Controls.Add(new XRLabel
        {
            Text = $"Oluşturulma: {DateTime.Now:dd.MM.yyyy HH:mm}   |   Grup: {artists.Count}   |   Bilet: {ticketRows.Count}",
            BoundsF = new RectangleF(0, 32, printableWidth, 18), Font = new Font("Arial", 8), ForeColor = Color.DimGray
        });
        header.Controls.Add(new XRLabel
        {
            Text = "SANATÇI / GRUP ŞİFRELERİ",
            BoundsF = new RectangleF(0, 58, printableWidth, 20),
            Font = new Font("Arial", 10, FontStyle.Bold),
            ForeColor = Color.FromArgb(29, 48, 74)
        });

        var credentialTable = new XRTable
        {
            BoundsF = new RectangleF(0, 82, printableWidth, 112),
            Borders = DevExpress.XtraPrinting.BorderSide.All,
            BorderColor = Color.LightGray,
            Font = new Font("Arial", 8)
        };
        var credentialRows = (artists.Count + 1) / 2;
        var credentialRowHeight = 112f / Math.Max(1, credentialRows);
        var half = (artists.Count + 1) / 2;
        for (var i = 0; i < credentialRows; i++)
        {
            var tableRow = new XRTableRow { HeightF = credentialRowHeight };
            AddCredentialPair(tableRow, artists.ElementAtOrDefault(i), printableWidth / 2);
            AddCredentialPair(tableRow, artists.ElementAtOrDefault(i + half), printableWidth / 2);
            credentialTable.Rows.Add(tableRow);
        }
        credentialTable.EndInit();
        header.Controls.Add(credentialTable);
        header.Controls.Add(new XRLabel
        {
            Text = "Demo giriş şifreleri içerir. Tarihi geçen konserlerin kodları arşivlenir ve oy vermede kullanılamaz.",
            BoundsF = new RectangleF(0, 196, printableWidth, 15),
            Font = new Font("Arial", 7, FontStyle.Italic),
            ForeColor = Color.DimGray
        });

        var groupHeader = new GroupHeaderBand { HeightF = 42, RepeatEveryPage = true };
        groupHeader.GroupFields.Add(new GroupField("KonserId"));
        var eventLabel = new XRLabel
        {
            BoundsF = new RectangleF(0, 0, printableWidth, 22),
            Font = new Font("Arial", 9, FontStyle.Bold),
            ForeColor = Color.FromArgb(29, 48, 74),
            BackColor = Color.FromArgb(235, 241, 247),
            Padding = new DevExpress.XtraPrinting.PaddingInfo(5, 5, 2, 2)
        };
        eventLabel.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", "[EtkinlikBasligi]"));
        groupHeader.Controls.Add(eventLabel);

        var columnHeader = new XRTable
        {
            BoundsF = new RectangleF(0, 24, printableWidth, 18),
            Borders = DevExpress.XtraPrinting.BorderSide.All,
            BorderColor = Color.LightGray,
            BackColor = Color.FromArgb(245, 247, 250)
        };
        var columnRow = new XRTableRow { HeightF = 18 };
        AddHeaderCell(columnRow, "Güncel seri no", printableWidth * .31f);
        AddHeaderCell(columnRow, "Önceki seri no (geçmiş bilet)", printableWidth * .31f);
        AddHeaderCell(columnRow, "Bilet durumu", printableWidth * .38f);
        columnHeader.Rows.Add(columnRow);
        columnHeader.EndInit();
        groupHeader.Controls.Add(columnHeader);

        var detail = new DetailBand { HeightF = 17, KeepTogether = true };
        var ticketTable = new XRTable
        {
            BoundsF = new RectangleF(0, 0, printableWidth, 17),
            Borders = DevExpress.XtraPrinting.BorderSide.Left | DevExpress.XtraPrinting.BorderSide.Right | DevExpress.XtraPrinting.BorderSide.Bottom,
            BorderColor = Color.LightGray,
            Font = new Font("Arial", 8)
        };
        var ticketRow = new XRTableRow { HeightF = 17 };
        AddDataCell(ticketRow, "[SeriNo]", printableWidth * .31f);
        AddDataCell(ticketRow, "[OncekiSeriNo]", printableWidth * .31f);
        AddDataCell(ticketRow, "[Durum]", printableWidth * .38f);
        ticketTable.Rows.Add(ticketRow);
        ticketTable.EndInit();
        detail.Controls.Add(ticketTable);

        var footer = new PageFooterBand { HeightF = 18 };
        footer.Controls.Add(new XRPageInfo
        {
            BoundsF = new RectangleF(printableWidth - 130, 0, 130, 16),
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "Sayfa {0} / {1}",
            TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,
            Font = new Font("Arial", 8),
            ForeColor = Color.DimGray
        });
        report.Bands.AddRange([header, groupHeader, detail, footer]);

        var path = DosyaYolu;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tempPath = path + ".tmp";
        try
        {
            report.ExportToPdf(tempPath);
            File.Move(tempPath, path, true);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            report.Dispose();
        }
    }

    private static void AddCredentialPair(XRTableRow row, Sanatci? artist, float pairWidth)
    {
        if (artist is null)
        {
            row.Cells.Add(new XRTableCell { WidthF = pairWidth * .55f });
            row.Cells.Add(new XRTableCell { WidthF = pairWidth * .45f });
            return;
        }
        row.Cells.Add(new XRTableCell
        {
            Text = artist.Ad,
            WidthF = pairWidth * .55f,
            Padding = new DevExpress.XtraPrinting.PaddingInfo(4, 4, 1, 1)
        });
        row.Cells.Add(new XRTableCell
        {
            Text = artist.SifreyiCoz() ?? "Yerel şifre kopyası yok",
            WidthF = pairWidth * .45f,
            Font = new Font("Arial", 8, FontStyle.Bold),
            Padding = new DevExpress.XtraPrinting.PaddingInfo(4, 4, 1, 1)
        });
    }

    private static void AddHeaderCell(XRTableRow row, string text, float width) =>
        row.Cells.Add(new XRTableCell
        {
            Text = text,
            WidthF = width,
            Font = new Font("Arial", 8, FontStyle.Bold),
            Padding = new DevExpress.XtraPrinting.PaddingInfo(4, 4, 1, 1)
        });

    private static void AddDataCell(XRTableRow row, string expression, float width)
    {
        var cell = new XRTableCell { WidthF = width, Padding = new DevExpress.XtraPrinting.PaddingInfo(4, 4, 1, 1) };
        cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expression));
        row.Cells.Add(cell);
    }
}
