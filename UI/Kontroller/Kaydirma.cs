using System.ComponentModel;

namespace KonserSetlist.UI;

/// <summary>Dikey kaydırma çubuğu. <see cref="Ince"/> iken fare üstüne gelene kadar dar tutamaç gösterir.</summary>
internal sealed class DikeyCubuk : Control
{
    private int _maximum, _viewport = 1, _value, _dragOffset;
    private bool _dragging, _hovered;
    private readonly System.Windows.Forms.Timer _repeat = new() { Interval = 60 };
    private int _repeatDelta;

    public event Action? Kaydirildi;

    public DikeyCubuk()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        AccessibleRole = AccessibleRole.ScrollBar;
        Width = Genislik(this);
        _repeat.Tick += (_, _) => { _repeat.Interval = 60; Kaydir(_repeatDelta); };
    }

    public static int Genislik(Control control) => Cizim.Olcek(control, 17);

    [DefaultValue(false)] public bool Ince { get; set; }
    [DefaultValue(40)] public int KucukAdim { get; set; } = 40;
    public int Deger => _value;
    public int EnFazla => _maximum;

    public void Olcu(int maximum, int viewport)
    {
        _maximum = Math.Max(0, maximum);
        _viewport = Math.Max(1, viewport);
        _value = Math.Clamp(_value, 0, _maximum);
        Invalidate();
    }

    /// <summary>Konumu olay yükseltmeden ayarlar.</summary>
    public void Konumla(int value) { _value = Math.Clamp(value, 0, _maximum); Invalidate(); }

    public void Kaydir(int delta)
    {
        var next = Math.Clamp(_value + delta, 0, _maximum);
        if (next == _value) return;
        _value = next;
        Invalidate();
        Kaydirildi?.Invoke();
    }

    private int OkBoyu => Width;

    private Rectangle Tutamac()
    {
        var track = Height - 2 * OkBoyu;
        if (track <= 0 || _maximum <= 0) return Rectangle.Empty;
        var length = Math.Min(track, Math.Max(Cizim.Olcek(this, 17), (int)((long)track * _viewport / (_viewport + (long)_maximum))));
        return new Rectangle(0, OkBoyu + (int)((long)(track - length) * _value / _maximum), Width, length);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Palet.CubukYolu);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var narrow = Ince && !_hovered && !_dragging;
        using var brush = new SolidBrush(_hovered || _dragging ? Palet.CubukTutamaciUzerinde : Palet.CubukTutamaci);
        var thumb = Tutamac();
        if (!thumb.IsEmpty)
        {
            float width = Cizim.Olcek(this, narrow ? 3 : 7);
            using var path = Cizim.YuvarlakYol(new RectangleF((Width - width) / 2, thumb.Y, width, thumb.Height), width / 2);
            g.FillPath(brush, path);
        }
        if (narrow) return;
        float c = Width / 2f, s = Cizim.Olcek(this, 4), top = OkBoyu / 2f, bottom = Height - OkBoyu / 2f;
        g.FillPolygon(brush, [new PointF(c, top - s * .7f), new PointF(c + s, top + s * .7f), new PointF(c - s, top + s * .7f)]);
        g.FillPolygon(brush, [new PointF(c - s, bottom - s * .7f), new PointF(c + s, bottom - s * .7f), new PointF(c, bottom + s * .7f)]);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _maximum == 0) return;
        var thumb = Tutamac();
        if (thumb.Contains(e.X, e.Y)) { _dragging = true; _dragOffset = e.Y - thumb.Y; return; }
        _repeatDelta = e.Y < OkBoyu ? -KucukAdim : e.Y > Height - OkBoyu ? KucukAdim : e.Y < thumb.Y ? -_viewport : _viewport;
        Kaydir(_repeatDelta);
        _repeat.Interval = 350;
        _repeat.Start();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;
        var travel = Height - 2 * OkBoyu - Tutamac().Height;
        if (travel > 0) Kaydir((int)Math.Round((e.Y - _dragOffset - OkBoyu) * (double)_maximum / travel) - _value);
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = false; _repeat.Stop(); Invalidate(); }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); _dragging = false; _repeat.Stop(); }
    protected override void Dispose(bool disposing) { if (disposing) _repeat.Dispose(); base.Dispose(disposing); }
}

public sealed class KaydirmaDurumu
{
    public bool Visible { get; internal set; }
}

/// <summary>
/// İçeriği sığmadığında dikey kaydıran alan. Çubuk içeriğin üstünde sağ kenarda durur;
/// <see cref="Control.ClientSize"/> çubuk için daralmaz, yerleşim kodu <see cref="VerticalScroll"/> değerine bakar.
/// </summary>
public class KaydirmaControl : PanelControl
{
    private readonly DikeyCubuk _bar = new() { Visible = false };
    private int _offset;
    private bool _busy;

    public KaydirmaControl()
    {
        BorderStyle = BorderStyles.NoBorder;
        Controls.Add(_bar);
        _bar.Kaydirildi += () => Kaydir(_bar.Deger);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AlwaysScrollActiveControlIntoView { get; set; } = true;
    public new KaydirmaDurumu VerticalScroll { get; } = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public new Point AutoScrollPosition { get => new(0, -_offset); set => Kaydir(value.Y); }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (e.Control is not { } child || child == _bar) return;
        child.SizeChanged += Yenile;
        child.LocationChanged += Yenile;
        child.VisibleChanged += Yenile;
        Olc();
    }

    protected override void OnControlRemoved(ControlEventArgs e)
    {
        base.OnControlRemoved(e);
        if (e.Control is not { } child || child == _bar) return;
        child.SizeChanged -= Yenile;
        child.LocationChanged -= Yenile;
        child.VisibleChanged -= Yenile;
        Olc();
    }

    private void Yenile(object? sender, EventArgs e) => Olc();
    protected override void OnLayout(LayoutEventArgs levent) { base.OnLayout(levent); Olc(); }

    private IEnumerable<Control> Icerik => Controls.Cast<Control>().Where(control => control != _bar && control.Dock == DockStyle.None);

    private void Olc()
    {
        if (_busy || IsDisposed || Height <= 0) return;
        var extent = Icerik.Select(control => control.Bottom + _offset).DefaultIfEmpty(0).Max();
        var maximum = Math.Max(0, extent - Height);
        var needed = maximum > 0;
        var changed = needed != VerticalScroll.Visible;
        VerticalScroll.Visible = needed;
        var width = DikeyCubuk.Genislik(this);
        _bar.SetBounds(Width - width, 0, width, Height);
        _bar.KucukAdim = Cizim.Olcek(this, 48);
        _bar.Olcu(maximum, Height);
        if (_bar.Visible != needed) _bar.Visible = needed;
        if (needed && Controls.GetChildIndex(_bar) != 0) _bar.BringToFront();
        if (_offset > maximum) Kaydir(maximum);
        // Genişliği çubuğa göre hesaplayan yerleşimler yeniden çalışsın.
        if (changed) OnResize(EventArgs.Empty);
    }

    private void Kaydir(int offset)
    {
        offset = Math.Clamp(offset, 0, _bar.EnFazla);
        if (offset == _offset) return;
        var delta = _offset - offset;
        _busy = true;
        _offset = offset;
        foreach (var control in Icerik.ToList()) control.Top += delta;
        _busy = false;
        _bar.Konumla(offset);
        Update();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!VerticalScroll.Visible) return;
        Kaydir(_offset - Math.Sign(e.Delta) * Cizim.Olcek(this, 96));
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    // WinForms'un kendi kaydırması kullanılmaz.
    protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;

    /// <summary>Klavyeyle ekran dışındaki bir alana geçilince o alanı görünür yapar.</summary>
    internal void GorunurYap(Control control)
    {
        if (!VerticalScroll.Visible) return;
        var top = PointToClient(control.PointToScreen(Point.Empty)).Y;
        var margin = Cizim.Olcek(this, 16);
        if (top < 0) Kaydir(_offset + top - margin);
        else if (top + control.Height > Height) Kaydir(_offset + top + control.Height - Height + margin);
    }
}
