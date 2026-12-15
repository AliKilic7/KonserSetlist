using System.IO;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Displays a licensed concert photograph behind the login controls.</summary>
internal sealed class KonserArkaPlanPanel : PanelControl
{
    private readonly Image? _backgroundImage;

    public KonserArkaPlanPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(9, 12, 27);
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", "concert-background.jpg");
        if (File.Exists(imagePath))
        {
            using var stream = File.OpenRead(imagePath);
            using var source = Image.FromStream(stream);
            _backgroundImage = new Bitmap(source);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var bounds = ClientRectangle;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        var g = e.Graphics;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

        if (_backgroundImage is null)
        {
            using var fallback = new System.Drawing.Drawing2D.LinearGradientBrush(
                bounds, Color.FromArgb(8, 12, 29), Color.FromArgb(47, 20, 58), 28f);
            g.FillRectangle(fallback, bounds);
            return;
        }

        var sourceRatio = (float)_backgroundImage.Width / _backgroundImage.Height;
        var targetRatio = (float)bounds.Width / bounds.Height;
        Rectangle sourceBounds;
        if (sourceRatio > targetRatio)
        {
            var cropWidth = (int)(_backgroundImage.Height * targetRatio);
            sourceBounds = new Rectangle((_backgroundImage.Width - cropWidth) / 2, 0, cropWidth, _backgroundImage.Height);
        }
        else
        {
            var cropHeight = (int)(_backgroundImage.Width / targetRatio);
            sourceBounds = new Rectangle(0, (_backgroundImage.Height - cropHeight) / 2, _backgroundImage.Width, cropHeight);
        }

        g.DrawImage(_backgroundImage, bounds, sourceBounds, GraphicsUnit.Pixel);

        // Dark glass overlay keeps the title and login card readable over bright stage lights.
        using var overlay = new System.Drawing.Drawing2D.LinearGradientBrush(
            bounds,
            Color.FromArgb(150, 5, 8, 20),
            Color.FromArgb(115, 8, 10, 24),
            System.Drawing.Drawing2D.LinearGradientMode.Horizontal);
        g.FillRectangle(overlay, bounds);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _backgroundImage?.Dispose();
        base.Dispose(disposing);
    }
}
