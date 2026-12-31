namespace KonserSetlist.UI;

// Uygulamanın kendi kontrollerinin ortak görünüm modeli. Hiçbir dış arayüz kitaplığı kullanılmaz.

public enum BorderStyles { Default, NoBorder, Simple }
public enum WordWrap { Default, NoWrap, Wrap }
public enum Trimming { Default, None, EllipsisCharacter }
public enum HorzAlignment { Default, Near, Center, Far }
public enum VertAlignment { Default, Top, Center, Bottom }
public enum DefaultBoolean { Default, True, False }

/// <summary>Metnin satır kaydırma, kısaltma ve hizalama ayarları.</summary>
public sealed class TextOptions
{
    private readonly Action _changed;
    private WordWrap _wordWrap;
    private Trimming _trimming;
    private HorzAlignment _horizontal;
    private VertAlignment _vertical;

    internal TextOptions(Action changed) => _changed = changed;

    public WordWrap WordWrap { get => _wordWrap; set { if (_wordWrap == value) return; _wordWrap = value; _changed(); } }
    public Trimming Trimming { get => _trimming; set { if (_trimming == value) return; _trimming = value; _changed(); } }
    public HorzAlignment HAlignment { get => _horizontal; set { if (_horizontal == value) return; _horizontal = value; _changed(); } }
    public VertAlignment VAlignment { get => _vertical; set { if (_vertical == value) return; _vertical = value; _changed(); } }
}

/// <summary>Hangi görünüm değerlerinin bilerek ayarlandığını tutar; ayarlanmayanlar varsayılana düşer.</summary>
public sealed class AppearanceOptions
{
    public bool UseFont { get; set; }
    public bool UseForeColor { get; set; }
    public bool UseBackColor { get; set; }
    public bool UseBorderColor { get; set; }
    public bool UseTextOptions { get; set; }
}

/// <summary>Bir kontrolün (veya bir durumunun) yazı tipi, renk ve metin ayarları.</summary>
public sealed class AppearanceObject
{
    internal static readonly Font VarsayilanYazi = new("Segoe UI", 9F);
    private Font? _font;
    private Color _fore, _back, _border;

    public AppearanceObject()
    {
        TextOptions = new TextOptions(() => { Options!.UseTextOptions = true; Changed?.Invoke(); });
    }

    internal event Action? Changed;

    public AppearanceOptions Options { get; } = new();
    public TextOptions TextOptions { get; }

    public Font Font
    {
        get => _font ?? VarsayilanYazi;
        set { _font = value; Options.UseFont = true; Changed?.Invoke(); }
    }

    public Color ForeColor
    {
        get => _fore;
        set { if (_fore == value && Options.UseForeColor) return; _fore = value; Options.UseForeColor = !value.IsEmpty; Changed?.Invoke(); }
    }

    public Color BackColor
    {
        get => _back;
        set { if (_back == value && Options.UseBackColor) return; _back = value; Options.UseBackColor = !value.IsEmpty; Changed?.Invoke(); }
    }

    public Color BorderColor
    {
        get => _border;
        set { if (_border == value && Options.UseBorderColor) return; _border = value; Options.UseBorderColor = !value.IsEmpty; Changed?.Invoke(); }
    }

    internal Font FontOr(Font fallback) => Options.UseFont && _font is not null ? _font : fallback;
    internal Color ForeOr(Color fallback) => Options.UseForeColor ? _fore : fallback;
    internal Color BackOr(Color fallback) => Options.UseBackColor ? _back : fallback;
    internal Color BorderOr(Color fallback) => Options.UseBorderColor ? _border : fallback;
}

/// <summary>Kontrollerin aydınlık ve karanlık moddaki sabit çerçeve, vurgu ve kaydırma çubuğu renkleri.</summary>
internal static class Palet
{
    private static bool Koyu => UiTheme.IsDarkMode;
    public static Color Vurgu => Koyu ? Color.FromArgb(76, 194, 255) : Color.FromArgb(0, 103, 192);
    public static Color VurguUstu => Koyu ? Color.FromArgb(20, 20, 20) : Color.White;
    public static Color AlanKenari => Koyu ? Color.FromArgb(51, 51, 51) : Color.FromArgb(230, 227, 221);
    public static Color AlanAltKenari => Koyu ? Color.FromArgb(96, 96, 96) : Color.FromArgb(178, 176, 172);
    public static Color AlanMetni => Koyu ? Color.White : Color.FromArgb(36, 36, 36);
    public static Color Ipucu => Koyu ? Color.FromArgb(150, 150, 150) : Color.FromArgb(92, 92, 92);
    public static Color PasifMetin => Koyu ? Color.FromArgb(120, 120, 120) : Color.FromArgb(140, 140, 140);
    public static Color KutuKenari => Koyu ? Color.FromArgb(64, 64, 64) : Color.FromArgb(208, 208, 208);
    public static Color KutuZemini => Koyu ? Color.FromArgb(44, 44, 44) : Color.White;
    public static Color CubukYolu => Koyu ? Color.FromArgb(32, 32, 32) : Color.FromArgb(244, 244, 244);
    public static Color CubukTutamaci => Koyu ? Color.FromArgb(128, 128, 128) : Color.FromArgb(156, 156, 156);
    public static Color CubukTutamaciUzerinde => Koyu ? Color.FromArgb(160, 160, 160) : Color.FromArgb(118, 118, 118);
    public static Color TabloKosesi => Koyu ? Color.FromArgb(40, 40, 40) : Color.FromArgb(250, 250, 250);
    public static Color SekmeAyraci => Koyu ? Color.FromArgb(110, 110, 110) : Color.FromArgb(160, 160, 160);
}

/// <summary>Kontrollerin ortak çizim yardımcıları.</summary>
internal static class Cizim
{
    public static int Olcek(Control control, int logical) => (int)Math.Round(logical * control.DeviceDpi / 96f);

    public static System.Drawing.Drawing2D.GraphicsPath YuvarlakYol(RectangleF bounds, float radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var d = Math.Max(1f, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static readonly float EkranDpi = EkranDpisi();
    private static readonly Dictionary<(string, float, FontStyle), Font> EkranYazilari = [];
    private static float EkranDpisi() { using var g = Graphics.FromHwnd(IntPtr.Zero); return g.DpiY; }

    /// <summary>
    /// TextRenderer punto → piksel çevirirken yukarı yuvarlar (10 pt = 13,3 → 14 px); Windows'un metin kutuları ve
    /// diğer yazılar 13 px kullanır. Tam piksele oturan eş yazı tipi, bütün metinleri aynı boyda tutar.
    /// </summary>
    private static Font EkranYazisi(Font font)
    {
        var key = (font.Name, font.SizeInPoints, font.Style);
        if (!EkranYazilari.TryGetValue(key, out var exact))
        {
            var pixels = Math.Max(1f, MathF.Round(font.SizeInPoints * EkranDpi / 72));
            EkranYazilari[key] = exact = new Font(font.FontFamily, pixels * 72 / EkranDpi - .01f, font.Style, GraphicsUnit.Point);
        }
        return exact;
    }

    public static void Yaz(Graphics g, string? text, Font font, Rectangle bounds, Color color, TextFormatFlags flags) =>
        TextRenderer.DrawText(g, text, EkranYazisi(font), bounds, color, flags);

    /// <summary>Metni hizalama, kaydırma ve kısaltma ayarlarına göre çizer.</summary>
    public static void Metin(Graphics g, string? text, Font font, Color color, Rectangle bounds, TextOptions options,
        HorzAlignment defaultHorizontal = HorzAlignment.Near, VertAlignment defaultVertical = VertAlignment.Center)
    {
        if (string.IsNullOrEmpty(text) || bounds.Width <= 0 || bounds.Height <= 0) return;
        var wrap = options.WordWrap == WordWrap.Wrap;
        var flags = Bayraklar(text, wrap);
        if (options.Trimming == Trimming.EllipsisCharacter) flags |= TextFormatFlags.EndEllipsis;
        flags |= (options.HAlignment == HorzAlignment.Default ? defaultHorizontal : options.HAlignment) switch
        {
            HorzAlignment.Center => TextFormatFlags.HorizontalCenter,
            HorzAlignment.Far => TextFormatFlags.Right,
            _ => TextFormatFlags.Left
        };
        var vertical = options.VAlignment == VertAlignment.Default ? defaultVertical : options.VAlignment;
        if (vertical != VertAlignment.Top)
        {
            var height = TextRenderer.MeasureText(g, text, EkranYazisi(font), new Size(bounds.Width, int.MaxValue), flags & ~TextFormatFlags.EndEllipsis).Height;
            var free = bounds.Height - height;
            // Sığmayan metin üstten başlar; ortalanınca ilk satır kaybolurdu.
            if (free > 0) bounds = new Rectangle(bounds.X, bounds.Y + (vertical == VertAlignment.Center ? free / 2 : free), bounds.Width, height);
        }
        Yaz(g, text, font, bounds, color, flags | TextFormatFlags.PreserveGraphicsClipping);
    }

    public static Size Olc(string text, Font font, int width = int.MaxValue, bool wrap = false) =>
        TextRenderer.MeasureText(text, EkranYazisi(font), new Size(width, int.MaxValue), Bayraklar(text, wrap));

    private static TextFormatFlags Bayraklar(string text, bool wrap) =>
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
        (wrap ? TextFormatFlags.WordBreak : text.Contains('\n') ? TextFormatFlags.Default : TextFormatFlags.SingleLine);

    /// <summary>Aşağı (veya yukarı) bakan ince ok.</summary>
    public static void Ok(Graphics g, Color color, float centerX, float centerY, float halfWidth, bool up = false, float thickness = 1.2f)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(color, thickness);
        var dy = (up ? -1 : 1) * halfWidth / 2;
        g.DrawLines(pen, [new PointF(centerX - halfWidth, centerY - dy), new PointF(centerX, centerY + dy), new PointF(centerX + halfWidth, centerY - dy)]);
        g.SmoothingMode = old;
    }

    /// <summary>18 piksellik işaret kutusu; tablo hücreleri ve <see cref="CheckEdit"/> aynı çizimi kullanır.</summary>
    public static void IsaretKutusu(Graphics g, Rectangle box, bool isChecked, bool enabled, bool hovered = false, bool partial = false)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var scale = box.Width / 18f;
        using var path = YuvarlakYol(new RectangleF(box.X, box.Y, box.Width - 1, box.Height - 1), 3.5f * scale);
        var filled = isChecked || partial;
        var fill = !filled ? Palet.KutuZemini : enabled ? Palet.Vurgu : Palet.PasifMetin;
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        using (var pen = new Pen(filled ? fill : hovered && enabled ? Palet.AlanAltKenari : Palet.KutuKenari)) g.DrawPath(pen, path);
        if (filled)
        {
            using var mark = new Pen(Palet.VurguUstu, 1.3f * scale);
            if (partial) g.DrawLine(mark, box.X + 5 * scale, box.Y + 9 * scale, box.X + 13 * scale, box.Y + 9 * scale);
            else g.DrawLines(mark, [new PointF(box.X + 4.5f * scale, box.Y + 9.2f * scale), new PointF(box.X + 7.6f * scale, box.Y + 12.3f * scale), new PointF(box.X + 13.7f * scale, box.Y + 6.2f * scale)]);
        }
        g.SmoothingMode = old;
    }
}

/// <summary>Uygulama genelinde tek ipucu balonu; kontroller metni buradan bağlar.</summary>
internal static class Ipucu
{
    private static readonly ToolTip Balon = new() { AutoPopDelay = 15000, InitialDelay = 450, ReshowDelay = 100, ShowAlways = true };
    public static void Ayarla(Control control, string? text) => Balon.SetToolTip(control, string.IsNullOrWhiteSpace(text) ? null : text);
}
