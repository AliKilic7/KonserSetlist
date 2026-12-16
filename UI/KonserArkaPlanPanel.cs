using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Provides the clean paper canvas used by the supplied concert reference.</summary>
internal sealed class KonserArkaPlanPanel : PanelControl
{
    private bool _useConcertPhoto;
    private bool _useWoodTexture;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UseConcertPhoto
    {
        get => _useConcertPhoto;
        set { _useConcertPhoto = value; Invalidate(); }
    }

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UseWoodTexture
    {
        get => _useWoodTexture;
        set { _useWoodTexture = value; Invalidate(); }
    }

    public KonserArkaPlanPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = UiTheme.Background;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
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

        var topColor = UiTheme.Background;
        var bottomColor = UiTheme.IsDarkMode ? Color.FromArgb(39, 42, 46) : Color.FromArgb(250, 249, 247);
        using (var fallback = new LinearGradientBrush(bounds, topColor, bottomColor, LinearGradientMode.Vertical))
        {
            g.FillRectangle(fallback, bounds);
        }

        if (UseWoodTexture)
        {
            using var grain = new Pen(UiTheme.IsDarkMode ? Color.FromArgb(22, 215, 38, 30) : Color.FromArgb(24, 170, 139, 92), Math.Max(1f, DeviceDpi / 96f));
            using var highlight = new Pen(UiTheme.IsDarkMode ? Color.FromArgb(14, 255, 255, 255) : Color.FromArgb(50, 255, 255, 255), Math.Max(1f, DeviceDpi / 96f));
            var step = Math.Max(16, (int)Math.Round(24 * DeviceDpi / 96f));
            for (var x = bounds.Left + step; x < bounds.Right; x += step)
            {
                g.DrawLine(grain, x, bounds.Top, x, bounds.Bottom);
                if (x + 2 < bounds.Right) g.DrawLine(highlight, x + 2, bounds.Top, x + 2, bounds.Bottom);
            }
        }
    }
}
