using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>A warm concert card with a crisp Tracklist-style frame.</summary>
internal sealed class GlassCardPanel : PanelControl
{
    private const int LogicalCornerRadius = 3;
    private bool _useAccentFrame;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool UseAccentFrame
    {
        get => _useAccentFrame;
        set { _useAccentFrame = value; Invalidate(); }
    }

    public GlassCardPanel()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor,
            true);
        BackColor = Color.Transparent;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        DpiChangedAfterParent += (_, _) => UpdateRoundedRegion();
        UpdateRoundedRegion();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        UpdateRoundedRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 2 || Height <= 2) return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = DeviceDpi / 96f;
        var radius = Math.Max(1, (int)Math.Round(LogicalCornerRadius * scale));
        var bounds = ClientRectangle;
        bounds.Inflate(-1, -1);
        using var path = CreateRoundedPath(bounds, radius);
        using var fill = new SolidBrush(UiTheme.Surface);
        using var border = new Pen(
            UseAccentFrame ? UiTheme.Primary : UiTheme.Hairline,
            UseAccentFrame ? Math.Max(1.5f, 1.5f * scale) : Math.Max(1f, scale));
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(border, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Region?.Dispose();
        base.Dispose(disposing);
    }

    private void UpdateRoundedRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        var radius = Math.Max(1, (int)Math.Round(LogicalCornerRadius * DeviceDpi / 96f));
        using var path = CreateRoundedPath(ClientRectangle, radius);
        var previousRegion = Region;
        Region = new Region(path);
        previousRegion?.Dispose();
    }

    private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
