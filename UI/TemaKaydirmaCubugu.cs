using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class TemaKaydirmaCubugu : PanelControl
{
    private int _maximum;
    private int _viewport;
    private int _value;
    private int _dragOffset;
    private bool _dragging;
    private bool _hovered;

    public event Action<int>? ValueChanged;

    public int Value => _value;
    public int Maximum => _maximum;

    public TemaKaydirmaCubugu()
    {
        Width = 16;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        LookAndFeel.UseDefaultLookAndFeel = false;
        LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
        Appearance.Options.UseBackColor = true;
        TabStop = true;
        Cursor = Cursors.Hand;
        Paint += (_, e) => PaintThumb(e.Graphics);
        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { if (!_dragging) { _hovered = false; Invalidate(); } };
        MouseDown += ScrollMouseDown;
        MouseMove += ScrollMouseMove;
        MouseUp += (_, _) => _dragging = false;
        UiTheme.Apply(this);
    }

    public void SetMetrics(int maximum, int viewport)
    {
        _maximum = Math.Max(0, maximum);
        _viewport = Math.Max(1, viewport);
        var clamped = Math.Clamp(_value, 0, _maximum);
        if (_value != clamped)
        {
            _value = clamped;
            ValueChanged?.Invoke(_value);
        }
        Appearance.BackColor = UiTheme.Background;
        BackColor = UiTheme.Background;
        Visible = _maximum > 0;
        Invalidate();
    }

    public void ScrollBy(int delta) => SetValue(_value + delta);

    public void SetPosition(int value)
    {
        var next = Math.Clamp(value, 0, _maximum);
        if (_value == next) return;
        _value = next;
        Invalidate();
    }

    private void SetValue(int value)
    {
        var next = Math.Clamp(value, 0, _maximum);
        if (next == _value) return;
        _value = next;
        Invalidate();
        ValueChanged?.Invoke(_value);
    }

    private Rectangle ThumbBounds()
    {
        var trackHeight = ClientSize.Height;
        if (trackHeight <= 0 || _maximum <= 0) return Rectangle.Empty;
        var thumbHeight = Math.Min(trackHeight, Math.Max(28, (int)Math.Round(trackHeight * (double)_viewport / (_viewport + _maximum))));
        var travel = Math.Max(0, trackHeight - thumbHeight);
        var top = _maximum == 0 ? 0 : (int)Math.Round(travel * (double)_value / _maximum);
        return new Rectangle((ClientSize.Width - 6) / 2, top, 6, thumbHeight);
    }

    private void PaintThumb(Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(UiTheme.Background);
        var thumb = ThumbBounds();
        if (thumb.IsEmpty) return;
        var color = UiTheme.IsDarkMode
            ? (_hovered ? Color.FromArgb(160, 160, 160) : Color.FromArgb(96, 96, 96))
            : (_hovered ? Color.FromArgb(112, 112, 112) : Color.FromArgb(176, 176, 176));
        using var brush = new SolidBrush(color);
        using var path = RoundedRectangle(thumb, 3);
        graphics.FillPath(brush, path);
    }

    private void ScrollMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _maximum == 0) return;
        Focus();
        var thumb = ThumbBounds();
        if (thumb.Contains(e.Location))
        {
            _dragging = true;
            _dragOffset = e.Y - thumb.Top;
            return;
        }
        ScrollBy(e.Y < thumb.Top ? -_viewport : _viewport);
    }

    private void ScrollMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var thumb = ThumbBounds();
        var travel = ClientSize.Height - thumb.Height;
        if (travel <= 0) return;
        var thumbTop = Math.Clamp(e.Y - _dragOffset, 0, travel);
        SetValue((int)Math.Round(thumbTop * (double)_maximum / travel));
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
