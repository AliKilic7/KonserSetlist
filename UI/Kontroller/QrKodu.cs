using System.Drawing.Drawing2D;
using QRCoder;

namespace KonserSetlist.UI;

/// <summary><see cref="Control.Text"/> değerini QR kodu olarak çizer. Kamera okuyabilsin diye her temada beyaz üstüne siyahtır.</summary>
internal sealed class QrKodu : Control
{
    private string _encoded = "";
    private bool[,]? _modules;

    public QrKodu()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Oylama QR kodu";
    }

    /// <summary>Metnin QR karelerini üretir; <c>true</c> siyah karedir ve çevredeki boş kenar dahil değildir.</summary>
    internal static bool[,] Moduller(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M, forceUtf8: true);
        const int quiet = 4; // QRCoder standardın istediği 4 karelik boş kenarı matrise ekler.
        var size = data.ModuleMatrix.Count - 2 * quiet;
        var modules = new bool[size, size];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                modules[y, x] = data.ModuleMatrix[y + quiet][x + quiet];
        return modules;
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);
        if (Text.Length == 0) return;
        if (_modules is null || _encoded != Text) { _modules = Moduller(Text); _encoded = Text; }
        var count = _modules.GetLength(0);
        var area = Math.Min(Width - Padding.Horizontal, Height - Padding.Vertical);
        // Kareler tam piksele oturur; bulanık kenar kamerayı zorlaştırır. Kenarda en az dört kare boşluk kalır.
        var module = Math.Max(1, Math.Min(area / count, Math.Min(Width, Height) / (count + 8)));
        int left = (Width - module * count) / 2, top = (Height - module * count) / 2;
        g.SmoothingMode = SmoothingMode.None;
        for (var y = 0; y < count; y++)
            for (var x = 0; x < count; x++)
                if (_modules[y, x]) g.FillRectangle(Brushes.Black, left + x * module, top + y * module, module, module);
    }
}
