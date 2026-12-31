using System.Collections.ObjectModel;
using System.ComponentModel;

namespace KonserSetlist.UI;

/// <summary>Bir sekmenin içeriği; başlığı <see cref="Control.Text"/> değeridir.</summary>
public sealed class SekmePage : PanelControl
{
    public SekmePage() { BorderStyle = BorderStyles.NoBorder; Visible = false; }

    [System.Diagnostics.CodeAnalysis.AllowNull, Browsable(true)]
    public override string Text { get => base.Text; set { base.Text = value; Parent?.Invalidate(); } }
    /// <summary>Başlığın 96 DPI'daki genişliği; 0 ise metne göre hesaplanır.</summary>
    [DefaultValue(0)] public int BaslikGenisligi { get; set; }
}

public sealed class SekmePageCollection : Collection<SekmePage>
{
    private readonly SekmeControl _owner;
    internal SekmePageCollection(SekmeControl owner) => _owner = owner;
    public void AddRange(IEnumerable<SekmePage> pages) { foreach (var page in pages) Add(page); }
    protected override void InsertItem(int index, SekmePage item) { base.InsertItem(index, item); _owner.SayfaEklendi(item); }
}

/// <summary>Üstte kırmızı etkin başlığı olan sekmeli alan.</summary>
public sealed class SekmeControl : Control
{
    private int _selected = -1, _hovered = -1;

    public SekmeControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabPages = new SekmePageCollection(this);
        AccessibleRole = AccessibleRole.PageTabList;
    }

    public event EventHandler? SelectedPageChanged;
    [Browsable(false)] public SekmePageCollection TabPages { get; }
    public SekmePage SelectedTabPage => TabPages[Math.Max(0, _selected)];

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedTabPageIndex
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= TabPages.Count) return;
            var old = _selected;
            _selected = value;
            var page = TabPages[value];
            page.Visible = true;
            page.BringToFront();
            SeciliyiGoster();
            if (old >= 0) TabPages[old].Visible = false;
            Invalidate();
            if (old >= 0) SelectedPageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void SayfaEklendi(SekmePage page)
    {
        page.Dock = DockStyle.Fill;
        Controls.Add(page);
        if (_selected < 0) SelectedTabPageIndex = 0;
    }

    private int S(int value) => Cizim.Olcek(this, value);
    public override Rectangle DisplayRectangle => new(0, S(26), Width, Math.Max(0, Height - S(26)));
    private static readonly Font Yazi = new("Segoe UI", 10F, FontStyle.Bold);

    private int _ilk; // Başlıklar sığmayınca soldan gizlenen sekme sayısı
    private int Genislik(int index) => TabPages[index].BaslikGenisligi > 0 ? S(TabPages[index].BaslikGenisligi + 9) : Cizim.Olc(TabPages[index].Text, Yazi).Width + S(48);
    private bool Tasiyor => Enumerable.Range(0, TabPages.Count).Sum(Genislik) + S(1) > Width;
    private int BaslikAlani => Tasiyor ? Width - S(48) : Width;
    private Rectangle OncekiOku => new(Width - S(44), S(3), S(20), S(21));
    private Rectangle SonrakiOku => new(Width - S(22), S(3), S(20), S(21));

    private Rectangle Baslik(int index)
    {
        var x = S(1) - Enumerable.Range(0, Math.Min(_ilk, TabPages.Count)).Sum(Genislik);
        for (var i = 0; i < index; i++) x += Genislik(i);
        return new Rectangle(x, S(3), Genislik(index), S(21));
    }

    private bool SonGorunur => Baslik(TabPages.Count - 1).Right <= BaslikAlani;

    private void SeciliyiGoster()
    {
        if (!Tasiyor || _selected < 0) { _ilk = 0; return; }
        _ilk = Math.Min(_ilk, _selected);
        while (_ilk < _selected && Baslik(_selected).Right > BaslikAlani) _ilk++;
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); if (TabPages is not null) SeciliyiGoster(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.Background);
        g.SetClip(new Rectangle(0, 0, BaslikAlani, Height));
        for (var i = _ilk; i < TabPages.Count; i++)
        {
            var bounds = Baslik(i);
            var active = i == _selected;
            if (active)
            {
                using var red = new SolidBrush(UiTheme.Primary);
                g.FillRectangle(red, new Rectangle(bounds.X + S(1), bounds.Y, bounds.Width - S(1), bounds.Height));
            }
            else
            {
                using var separator = new Pen(Palet.SekmeAyraci);
                g.DrawLine(separator, bounds.Right - 1, bounds.Y + S(1), bounds.Right - 1, bounds.Bottom - S(2));
            }
            Cizim.Yaz(g, TabPages[i].Text, Yazi, bounds, active ? Color.White : i == _hovered ? UiTheme.TextColor : UiTheme.MutedTextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (active && Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -S(4), -S(2)));
        }
        g.ResetClip();
        if (!Tasiyor) return;
        OkCiz(g, OncekiOku, sola: true, _ilk > 0);
        OkCiz(g, SonrakiOku, sola: false, !SonGorunur);
    }

    private void OkCiz(Graphics g, Rectangle area, bool sola, bool etkin)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float x = area.X + area.Width / 2f, y = area.Y + area.Height / 2f, s = S(4), d = sola ? s / 2 : -s / 2;
        using var pen = new Pen(etkin ? UiTheme.TextColor : Palet.SekmeAyraci, 1.5f * DeviceDpi / 96);
        g.DrawLines(pen, [new PointF(x + d, y - s), new PointF(x - d, y), new PointF(x + d, y + s)]);
    }

    // Başlıklar 21 px yüksek ama tıklama alanı bütün başlık şerididir.
    private int BaslikBul(Point location)
    {
        if (location.Y < S(26) && location.X < BaslikAlani)
            for (var i = _ilk; i < TabPages.Count; i++) { var b = Baslik(i); if (location.X >= b.X && location.X < b.Right) return i; }
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (Tasiyor && OncekiOku.Contains(e.Location)) { if (_ilk > 0) _ilk--; Invalidate(); }
        else if (Tasiyor && SonrakiOku.Contains(e.Location)) { if (!SonGorunur) _ilk++; Invalidate(); }
        else if (BaslikBul(e.Location) is >= 0 and var i) { Focus(); SelectedTabPageIndex = i; }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = BaslikBul(e.Location); if (i == _hovered) return; _hovered = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = -1; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Right) { SelectedTabPageIndex = _selected + (e.KeyCode == Keys.Left ? -1 : 1); e.Handled = true; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is not ((Keys.Control | Keys.Tab) or (Keys.Control | Keys.Shift | Keys.Tab)) || TabPages.Count == 0) return base.ProcessCmdKey(ref msg, keyData);
        SelectedTabPageIndex = (_selected + (keyData.HasFlag(Keys.Shift) ? TabPages.Count - 1 : 1)) % TabPages.Count;
        return true;
    }
}
