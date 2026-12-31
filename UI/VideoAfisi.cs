using System.Drawing.Drawing2D;
using System.IO;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>
/// Cover of a video card: a crop of the app's concert photo, the artist's
/// name and a play badge. Clicking it plays the video.
/// </summary>
internal sealed class VideoAfisi : PanelControl
{
    // Crops of Assets/concert-background.jpg (2400×1600); the video id picks one, so
    // neighbouring cards do not all look the same.
    private static readonly Rectangle[] Kesitler =
    [
        new(1220, 420, 880, 495), new(700, 250, 1600, 900), new(0, 500, 1100, 619), new(1000, 540, 1000, 563), new(300, 640, 1500, 844),
    ];
    private static readonly Lazy<Image?[]> Kapaklar = new(KapaklariYukle);
    private readonly Image? _kapak;
    private readonly string _sanatci;
    private bool _uzerinde;

    public VideoAfisi(int videoId, string? sanatci)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        Cursor = Cursors.Hand;
        _kapak = Kapaklar.Value[Math.Abs(videoId % Kesitler.Length)];
        _sanatci = string.IsNullOrWhiteSpace(sanatci) ? "Topluluk" : sanatci;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _uzerinde = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _uzerinde = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var bounds = ClientRectangle;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        int S(int value) => SayfaDuzeni.Olcekle(this, value);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using (var background = new SolidBrush(Color.FromArgb(28, 28, 28))) g.FillRectangle(background, bounds);
        if (_kapak is not null)
        {
            // Fill the cover without stretching: short windows use a flatter cover than 16:9.
            var zoom = Math.Max(bounds.Width / (float)_kapak.Width, bounds.Height / (float)_kapak.Height);
            float width = bounds.Width / zoom, height = bounds.Height / zoom;
            g.DrawImage(_kapak, bounds, (_kapak.Width - width) / 2, (_kapak.Height - height) / 2, width, height, GraphicsUnit.Pixel);
        }

        // The scrim keeps the white name readable on the bright stage crops.
        var scrim = new Rectangle(0, bounds.Height / 2, bounds.Width, bounds.Height - bounds.Height / 2);
        using (var shade = new LinearGradientBrush(new Rectangle(scrim.X, scrim.Y - 1, scrim.Width, scrim.Height + 2), Color.Transparent, Color.FromArgb(224, 0, 0, 0), LinearGradientMode.Vertical))
            g.FillRectangle(shade, scrim);
        TextRenderer.DrawText(g, _sanatci, SayfaDuzeni.BolumBasligiYazisi,
            new Rectangle(S(16), bounds.Height - S(40), Math.Max(1, bounds.Width - S(32)), S(32)), Color.White,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        var size = S(_uzerinde ? 64 : 56);
        var badge = new Rectangle((bounds.Width - size) / 2, (bounds.Height - size) / 2, size, size);
        using (var red = new SolidBrush(UiTheme.Primary)) g.FillEllipse(red, badge);
        float x = badge.X + size * 0.40f, y = badge.Y + size * 0.30f;
        g.FillPolygon(Brushes.White, [new PointF(x, y), new PointF(x + size * 0.32f, badge.Y + size * 0.5f), new PointF(x, badge.Y + size * 0.70f)]);
    }

    private static Image?[] KapaklariYukle()
    {
        var covers = new Image?[Kesitler.Length];
        try
        {
            using var photo = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "concert-background.jpg"));
            for (var index = 0; index < covers.Length; index++)
            {
                var cover = new Bitmap(800, 450);
                using var graphics = Graphics.FromImage(cover);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(photo, new Rectangle(0, 0, cover.Width, cover.Height), Kesitler[index], GraphicsUnit.Pixel);
                covers[index] = cover;
            }
        }
        catch (Exception ex) when (ex is IOException or OutOfMemoryException or ArgumentException)
        {
            // The page works without the photo: covers fall back to a dark tile.
            System.Diagnostics.Trace.TraceWarning($"Video kapak görseli yüklenemedi: {ex.Message}");
        }
        return covers;
    }
}
