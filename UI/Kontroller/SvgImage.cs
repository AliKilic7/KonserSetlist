using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace KonserSetlist.UI;

/// <summary>
/// Küçük SVG simgeleri her DPI'da net çizer. Desteklenen öğeler: path, circle, rect, polygon, polyline, line;
/// fill/stroke değerleri kökten ve gruplardan devralınır. Uygulamanın kendi simgeleri için yeterlidir.
/// </summary>
public sealed class SvgImage
{
    private sealed record Sekil(GraphicsPath Yol, Color? Dolgu, Color? Cizgi, float Kalinlik, bool Yuvarlak);

    private readonly string _xml;
    private readonly List<Sekil> _sekiller = [];
    private readonly RectangleF _kutu;

    private SvgImage(string xml)
    {
        _xml = xml;
        var root = XDocument.Parse(xml).Root ?? throw new FormatException("SVG boş.");
        var box = Sayilar((string?)root.Attribute("viewBox") ?? "0 0 32 32");
        _kutu = new RectangleF(box[0], box[1], box[2], box[3]);
        Oku(root, "#000000", "none", 1f, false);
    }

    public static SvgImage FromStream(Stream stream)
    {
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, true, 1024, leaveOpen: true);
        return new SvgImage(reader.ReadToEnd());
    }

    public void Save(Stream stream) => stream.Write(System.Text.Encoding.UTF8.GetBytes(_xml));

    /// <param name="tek">Verilirse bütün şekiller bu renkle çizilir (ör. pasif düğme simgesi).</param>
    public void Ciz(Graphics g, RectangleF hedef, Color? tek = null)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        var scale = Math.Min(hedef.Width / _kutu.Width, hedef.Height / _kutu.Height);
        g.TranslateTransform(hedef.X + (hedef.Width - _kutu.Width * scale) / 2, hedef.Y + (hedef.Height - _kutu.Height * scale) / 2);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-_kutu.X, -_kutu.Y);
        foreach (var shape in _sekiller)
        {
            if (shape.Dolgu is { } fill)
            {
                using var brush = new SolidBrush(tek ?? fill);
                g.FillPath(brush, shape.Yol);
            }
            if (shape.Cizgi is { } stroke)
            {
                using var pen = new Pen(tek ?? stroke, shape.Kalinlik);
                if (shape.Yuvarlak) { pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round; }
                g.DrawPath(pen, shape.Yol);
            }
        }
        g.Restore(state);
    }

    private void Oku(XElement element, string fill, string stroke, float width, bool round)
    {
        fill = (string?)element.Attribute("fill") ?? fill;
        stroke = (string?)element.Attribute("stroke") ?? stroke;
        if ((string?)element.Attribute("stroke-width") is { } w) width = Sayi(w);
        if ((string?)element.Attribute("stroke-linecap") is { } cap) round = cap == "round";
        float A(string name) => (string?)element.Attribute(name) is { } value ? Sayi(value) : 0;

        GraphicsPath? path = null;
        switch (element.Name.LocalName)
        {
            case "path":
                path = SvgYolu.Coz((string?)element.Attribute("d") ?? "");
                path.FillMode = (string?)element.Attribute("fill-rule") == "evenodd" ? FillMode.Alternate : FillMode.Winding;
                break;
            case "circle":
                path = new GraphicsPath();
                path.AddEllipse(A("cx") - A("r"), A("cy") - A("r"), 2 * A("r"), 2 * A("r"));
                break;
            case "rect":
                path = new GraphicsPath();
                if (A("rx") > 0) { using var rounded = Cizim.YuvarlakYol(new RectangleF(A("x"), A("y"), A("width"), A("height")), A("rx")); path.AddPath(rounded, false); }
                else path.AddRectangle(new RectangleF(A("x"), A("y"), A("width"), A("height")));
                break;
            case "polygon":
            case "polyline":
                path = new GraphicsPath();
                var numbers = Sayilar((string?)element.Attribute("points") ?? "");
                path.AddLines(numbers.Chunk(2).Select(pair => new PointF(pair[0], pair[1])).ToArray());
                if (element.Name.LocalName == "polygon") path.CloseFigure();
                break;
            case "line":
                path = new GraphicsPath();
                path.AddLine(A("x1"), A("y1"), A("x2"), A("y2"));
                break;
        }
        if (path is not null) _sekiller.Add(new Sekil(path, Renk(fill), Renk(stroke), width, round));
        foreach (var child in element.Elements()) Oku(child, fill, stroke, width, round);
    }

    private static Color? Renk(string value) => value == "none" ? null : ColorTranslator.FromHtml(value);
    private static float Sayi(string value) => float.Parse(value, CultureInfo.InvariantCulture);
    private static float[] Sayilar(string value) => value.Split([' ', ',', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(Sayi).ToArray();
}

/// <summary>SVG path "d" metnini GDI+ yoluna çevirir (M L H V C S Q A Z ve göreli halleri).</summary>
internal static partial class SvgYolu
{
    [GeneratedRegex(@"[MLHVCSQAZmlhvcsqaz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")]
    private static partial Regex Parcalar();

    public static GraphicsPath Coz(string d)
    {
        var tokens = Parcalar().Matches(d).Select(match => match.Value).ToList();
        var path = new GraphicsPath();
        var index = 0;
        var command = 'M';
        PointF at = default, start = default, control = default;
        float Next() => float.Parse(tokens[index++], CultureInfo.InvariantCulture);
        while (index < tokens.Count)
        {
            if (char.IsLetter(tokens[index][0])) command = tokens[index++][0];
            var relative = char.IsLower(command);
            PointF Point() { var x = Next(); var y = Next(); return relative ? new PointF(at.X + x, at.Y + y) : new PointF(x, y); }
            var previousControl = control;
            switch (char.ToUpperInvariant(command))
            {
                case 'M': path.StartFigure(); at = start = Point(); command = relative ? 'l' : 'L'; control = at; break;
                case 'L': { var to = Point(); path.AddLine(at, to); at = control = to; break; }
                case 'H': { var x = Next(); var to = new PointF(relative ? at.X + x : x, at.Y); path.AddLine(at, to); at = control = to; break; }
                case 'V': { var y = Next(); var to = new PointF(at.X, relative ? at.Y + y : y); path.AddLine(at, to); at = control = to; break; }
                case 'C': { var c1 = Point(); var c2 = Point(); var to = Point(); path.AddBezier(at, c1, c2, to); control = c2; at = to; break; }
                case 'S':
                {
                    var c1 = new PointF(2 * at.X - previousControl.X, 2 * at.Y - previousControl.Y);
                    var c2 = Point(); var to = Point(); path.AddBezier(at, c1, c2, to); control = c2; at = to; break;
                }
                case 'Q':
                {
                    var q = Point(); var to = Point();
                    path.AddBezier(at, new PointF(at.X + 2f / 3 * (q.X - at.X), at.Y + 2f / 3 * (q.Y - at.Y)), new PointF(to.X + 2f / 3 * (q.X - to.X), to.Y + 2f / 3 * (q.Y - to.Y)), to);
                    at = control = to; break;
                }
                case 'A':
                {
                    var rx = Next(); var ry = Next(); _ = Next(); var large = Next() != 0; var sweep = Next() != 0; var to = Point();
                    Yay(path, at, to, rx, ry, large, sweep); at = control = to; break;
                }
                case 'Z': path.CloseFigure(); at = control = start; break;
                default: throw new FormatException($"Desteklenmeyen SVG komutu: {command}");
            }
        }
        return path;
    }

    // SVG 1.1 F.6.5: uç noktalardan merkeze dönüşüm (x ekseni dönüşü kullanılmıyor).
    private static void Yay(GraphicsPath path, PointF from, PointF to, float rx, float ry, bool large, bool sweep)
    {
        if (from == to) return;
        double x = (from.X - to.X) / 2.0, y = (from.Y - to.Y) / 2.0;
        double rx2 = rx, ry2 = ry;
        var lambda = x * x / (rx2 * rx2) + y * y / (ry2 * ry2);
        if (lambda > 1) { rx2 *= Math.Sqrt(lambda); ry2 *= Math.Sqrt(lambda); }
        var denominator = rx2 * rx2 * y * y + ry2 * ry2 * x * x;
        var factor = (large == sweep ? -1 : 1) * Math.Sqrt(Math.Max(0, (rx2 * rx2 * ry2 * ry2 - denominator) / denominator));
        double cx1 = factor * rx2 * y / ry2, cy1 = -factor * ry2 * x / rx2;
        double cx = cx1 + (from.X + to.X) / 2.0, cy = cy1 + (from.Y + to.Y) / 2.0;
        var startAngle = Math.Atan2((y - cy1) / ry2, (x - cx1) / rx2) * 180 / Math.PI;
        var endAngle = Math.Atan2((-y - cy1) / ry2, (-x - cx1) / rx2) * 180 / Math.PI;
        var delta = endAngle - startAngle;
        if (sweep && delta < 0) delta += 360;
        if (!sweep && delta > 0) delta -= 360;
        path.AddArc((float)(cx - rx2), (float)(cy - ry2), (float)(2 * rx2), (float)(2 * ry2), (float)startAngle, (float)delta);
    }
}

/// <summary>UI/Kontroller/Simgeler altındaki, uygulama için çizilmiş gömülü simgeler.</summary>
internal static class SimgeDeposu
{
    private static readonly ConcurrentDictionary<string, SvgImage> Onbellek = new(StringComparer.OrdinalIgnoreCase);

    public static SvgImage Getir(string ad) => Onbellek.GetOrAdd(ad, static key =>
    {
        using var stream = typeof(SimgeDeposu).Assembly.GetManifestResourceStream("Simge." + key)
            ?? throw new FileNotFoundException($"Simge bulunamadı: {key}");
        return SvgImage.FromStream(stream);
    });
}
