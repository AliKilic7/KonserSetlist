using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace KonserSetlist.UI;

/// <summary>
/// A4 sayfalara metin ve tablo hücresi yazan küçük yardımcı. Ölçüler inçin yüzde biridir ve kenar
/// boşluğunun içinden başlar. Yazı tipi PDF'e gömülür; Türkçe karakterler her bilgisayarda doğru görünür.
/// </summary>
internal sealed class PdfYazici : IDisposable
{
    private const double Birim = 0.72; // 1/100 inç → punto
    private readonly PdfDocument _document = new();
    private readonly Dictionary<(double, XFontStyleEx), XFont> _fonts = [];
    private readonly bool _landscape;
    private readonly double _margin;
    private XGraphics? _g;

    static PdfYazici() => GlobalFontSettings.UseWindowsFontsUnderWindows = true;

    public PdfYazici(string title, bool landscape, double margin)
    {
        _landscape = landscape;
        _margin = margin;
        _document.Info.Title = title;
        _document.Info.Creator = "Çal Bakalım";
        YeniSayfa();
    }

    /// <summary>Kenar boşlukları arasındaki kullanılabilir alan.</summary>
    public double Genislik { get; private set; }
    public double Yukseklik { get; private set; }
    public int SayfaSayisi => _document.PageCount;

    public void YeniSayfa()
    {
        _g?.Dispose();
        // Yatay sayfa, Rotate işareti yerine gerçek ölçüyle açılır; her PDF okuyucu aynı gösterir.
        var page = _document.AddPage();
        page.Width = XUnit.FromMillimeter(_landscape ? 297 : 210);
        page.Height = XUnit.FromMillimeter(_landscape ? 210 : 297);
        Ac(page);
    }

    private void Ac(PdfPage page)
    {
        _g = XGraphics.FromPdfPage(page);
        _g.TranslateTransform(_margin * Birim, _margin * Birim);
        Genislik = page.Width.Point / Birim - 2 * _margin;
        Yukseklik = page.Height.Point / Birim - 2 * _margin;
    }

    /// <summary>Bütün sayfalar bittikten sonra her birinin üstüne yazmak için (ör. "Sayfa 1 / 4").</summary>
    public void HerSayfada(Action<int, int> draw)
    {
        for (var i = 0; i < _document.PageCount; i++)
        {
            _g?.Dispose();
            Ac(_document.Pages[i]);
            draw(i + 1, _document.PageCount);
        }
    }

    private XFont Yazi(double size, FontStyle style)
    {
        var key = (size, (XFontStyleEx)(int)style);
        if (!_fonts.TryGetValue(key, out var font))
            _fonts[key] = font = new XFont("Arial", size, key.Item2, new XPdfFontOptions(PdfFontEncoding.Unicode));
        return font;
    }

    private static XColor Renk(Color color) => XColor.FromArgb(color.R, color.G, color.B);

    public void Kutu(RectangleF area, Color? fill, Color? border)
    {
        var bounds = new XRect(area.X * Birim, area.Y * Birim, area.Width * Birim, area.Height * Birim);
        if (fill is { } back) _g!.DrawRectangle(new XSolidBrush(Renk(back)), bounds);
        if (border is { } line) _g!.DrawRectangle(new XPen(Renk(line), .72), bounds);
    }

    /// <summary>Tek satır yazar; alana sığmayan metnin sonuna "…" koyar.</summary>
    public void Metin(string? text, RectangleF area, double size, FontStyle style, Color color, HorizontalAlignment align = HorizontalAlignment.Left, float padding = 0)
    {
        if (string.IsNullOrEmpty(text)) return;
        var font = Yazi(size, style);
        var bounds = new XRect((area.X + padding) * Birim, area.Y * Birim, Math.Max(1, area.Width - 2 * padding) * Birim, area.Height * Birim);
        text = Kisalt(text.ReplaceLineEndings(" "), font, bounds.Width);
        _g!.DrawString(text, font, new XSolidBrush(Renk(color)), bounds, new XStringFormat
        {
            LineAlignment = XLineAlignment.Center,
            Alignment = align switch { HorizontalAlignment.Center => XStringAlignment.Center, HorizontalAlignment.Right => XStringAlignment.Far, _ => XStringAlignment.Near }
        });
    }

    private string Kisalt(string text, XFont font, double width)
    {
        if (_g!.MeasureString(text, font).Width <= width) return text;
        int low = 0, high = text.Length;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (_g.MeasureString(text[..middle].TrimEnd() + "…", font).Width <= width) low = middle; else high = middle - 1;
        }
        return text[..low].TrimEnd() + "…";
    }

    /// <summary>Metni verilen genişlikte satırlara böler; genişlikten uzun tek kelimeyi de böler.</summary>
    public List<string> Satirlar(string text, double size, FontStyle style, double width)
    {
        var font = Yazi(size, style);
        bool Sigar(string value) => _g!.MeasureString(value, font).Width <= width * Birim;
        var lines = new List<string>();
        foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = "";
            foreach (var source in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var word = source;
                if (line.Length > 0 && Sigar(line + " " + word)) { line += " " + word; continue; }
                if (line.Length > 0) { lines.Add(line); line = ""; }
                while (!Sigar(word) && word.Length > 1)
                {
                    var count = word.Length - 1;
                    while (count > 1 && !Sigar(word[..count])) count--;
                    lines.Add(word[..count]);
                    word = word[count..];
                }
                line = word;
            }
            lines.Add(line);
        }
        return lines;
    }

    public void Isaret(RectangleF area, bool isChecked)
    {
        const float size = 11;
        var box = new RectangleF(area.X + (area.Width - size) / 2, area.Y + (area.Height - size) / 2, size, size);
        Kutu(box, null, Color.DimGray);
        if (!isChecked) return;
        XPoint Nokta(double x, double y) => new((box.X + x * size) * Birim, (box.Y + y * size) * Birim);
        _g!.DrawLines(new XPen(XColors.Black, 1.3), [Nokta(.22, .5), Nokta(.43, .72), Nokta(.8, .26)]);
    }

    /// <summary>Önce geçici dosyaya yazar; yarım kalan yazım var olan dosyayı bozmaz.</summary>
    public void Kaydet(string path)
    {
        _g?.Dispose();
        _g = null;
        TabloAktarimi.GuvenliYaz(path, _document.Save);
    }

    public void Dispose() { _g?.Dispose(); _document.Dispose(); }
}
