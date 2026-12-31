using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace KonserSetlist.UI;

/// <summary>Elle yazılabilen ve takvimden seçilebilen tarih (isteğe bağlı saat) alanı. Boş değer <c>null</c> olur.</summary>
public sealed class DateEdit : AcilirAlan
{
    internal static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("tr-TR");

    public DateEdit()
    {
        Kutu.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && e.KeyChar is not ('.' or ':' or ' ' or '/' or '-')) e.Handled = true; };
        // Eksik veya geçersiz metin alandan çıkınca son geçerli değere döner.
        Kutu.Leave += (_, _) =>
        {
            if (Coz(Kutu.Text, gevsek: true) is { } date) EditValue = date;
            KutuyaYaz(DegerMetni());
        };
    }

    private bool SaatVar => Properties.EditMask.Contains("HH", StringComparison.Ordinal);

    private DateTime? Coz(string text, bool gevsek)
    {
        string[] formats = !gevsek ? [Properties.EditMask]
            : SaatVar ? ["d.M.yyyy H:m", "d/M/yyyy H:m", "d-M-yyyy H:m", "d.M.yyyy"] : ["d.M.yyyy", "d/M/yyyy", "d-M-yyyy"];
        return DateTime.TryParseExact(text.Trim(), formats, Kultur, DateTimeStyles.None, out var date) ? date : null;
    }

    protected override string DegerMetni() => EditValue is DateTime date ? date.ToString(Properties.EditMask, Kultur) : "";

    protected override void KutudanAl()
    {
        // Yazarken tam biçim tutunca değer hemen geçer; böylece Kaydet düğmesi açılır.
        if (string.IsNullOrWhiteSpace(Kutu.Text)) EditValue = null;
        else if (Coz(Kutu.Text, gevsek: false) is { } date) EditValue = date;
    }

    protected override void AyarlarDegisti()
    {
        base.AyarlarDegisti();
        if (Kutu is { Focused: false } && EditValue is not null) KutuyaYaz(DegerMetni());
    }

    private protected override Control AcilirIcerik()
    {
        var calendar = new TakvimAcilir(EditValue as DateTime?, SaatVar) { Font = Yazi };
        calendar.Size = new Size(S(280), S(SaatVar ? 376 : 328));
        calendar.Secildi += date => { EditValue = date; Kapat(); Kutu.Focus(); };
        calendar.Degisti += date => EditValue = date;
        return calendar;
    }
}

/// <summary>Ay görünümü, saat ayarı ve Bugün/Temizle düğmeleri olan açılır takvim.</summary>
internal sealed class TakvimAcilir : Control
{
    private readonly bool _withTime;
    private DateTime? _selected;
    private DateTime _cursor;
    private Point _mouse = new(-1, -1);

    /// <summary>Seçim bitti; pencere kapanmalı.</summary>
    public event Action<DateTime?>? Secildi;
    /// <summary>Değer değişti ama pencere açık kalmalı (saat ayarı).</summary>
    public event Action<DateTime?>? Degisti;

    public TakvimAcilir(DateTime? selected, bool withTime)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        _selected = selected;
        _withTime = withTime;
        _cursor = selected ?? DateTime.Today.AddHours(20);
        if (!withTime) _cursor = _cursor.Date;
        AccessibleName = "Takvim";
    }

    private int S(int value) => Cizim.Olcek(this, value);
    private DateTime AyBasi => new(_cursor.Year, _cursor.Month, 1);
    private DateTime IlkHucre => AyBasi.AddDays(-(((int)AyBasi.DayOfWeek + 6) % 7));
    private Rectangle Geri => new(S(8), S(8), S(32), S(32));
    private Rectangle Ileri => new(Width - S(40), S(8), S(32), S(32));
    private Rectangle Hucre(int index)
    {
        var width = (Width - S(16)) / 7;
        return new Rectangle(S(8) + index % 7 * width, S(72) + index / 7 * S(34), width, S(34));
    }
    private int SaatUstu => S(72) + 6 * S(34) + S(4);
    private Rectangle SaatDugmesi(int part, bool up) => new(Width / 2 + (part == 0 ? -S(8) : S(84)), SaatUstu + (up ? 0 : S(20)), S(24), S(20));
    private Rectangle Bugun => new(S(8), Height - S(44), (Width - S(24)) / 2, S(36));
    private Rectangle SonDugme => new(Bugun.Right + S(8), Bugun.Y, Bugun.Width, Bugun.Height);
    private Rectangle Temizle => _withTime ? new Rectangle(S(8), SaatUstu, S(80), S(40)) : SonDugme;

    private DateTime Birlestir(DateTime day) => _withTime ? day.Date + new TimeSpan(_cursor.Hour, _cursor.Minute, 0) : day.Date;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var bold = new Font(Font, FontStyle.Bold);
        const TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        void Dugme(Rectangle area, string text, Color? back = null, Color? fore = null)
        {
            var hot = area.Contains(_mouse);
            if (back is not null || hot)
            {
                using var path = Cizim.YuvarlakYol(area, S(4));
                using var brush = new SolidBrush(back ?? UiTheme.PaperColor);
                g.FillPath(brush, path);
            }
            Cizim.Yaz(g, text, bold, area, fore ?? UiTheme.TextColor, centre);
        }

        Dugme(Geri, "‹");
        Dugme(Ileri, "›");
        Cizim.Yaz(g, _cursor.ToString("MMMM yyyy", DateEdit.Kultur), bold, new Rectangle(S(40), S(8), Width - S(80), S(32)), UiTheme.TextColor, centre);
        string[] days = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"];
        for (var i = 0; i < 7; i++)
            Cizim.Yaz(g, days[i], Font, new Rectangle(Hucre(i).X, S(44), Hucre(i).Width, S(24)), UiTheme.MutedTextColor, centre);

        for (var i = 0; i < 42; i++)
        {
            var date = IlkHucre.AddDays(i);
            var cell = Hucre(i);
            var circle = new RectangleF(cell.X + (cell.Width - S(30)) / 2f, cell.Y + S(2), S(30), S(30));
            var selected = _selected?.Date == date;
            if (selected) { using var red = new SolidBrush(UiTheme.Primary); g.FillEllipse(red, circle); }
            else if (cell.Contains(_mouse) || date == _cursor.Date) { using var hot = new SolidBrush(UiTheme.PaperColor); g.FillEllipse(hot, circle); }
            if (date == DateTime.Today && !selected) { using var ring = new Pen(UiTheme.Primary); g.DrawEllipse(ring, circle); }
            Cizim.Yaz(g, date.Day.ToString(DateEdit.Kultur), Font, cell, selected ? Color.White : date.Month == _cursor.Month ? UiTheme.TextColor : Palet.PasifMetin, centre);
        }

        if (_withTime)
        {
            Dugme(Temizle, "Temizle");
            for (var part = 0; part < 2; part++)
            {
                var up = SaatDugmesi(part, true);
                var down = SaatDugmesi(part, false);
                var value = part == 0 ? _cursor.Hour : _cursor.Minute;
                Cizim.Yaz(g, value.ToString("00", DateEdit.Kultur) + (part == 0 ? "  :" : ""), bold, new Rectangle(up.Right + S(4), SaatUstu, S(48), S(40)), UiTheme.TextColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                Cizim.Ok(g, UiTheme.TextColor, up.X + up.Width / 2f, up.Y + up.Height / 2f + S(1), S(4), up: true);
                Cizim.Ok(g, UiTheme.TextColor, down.X + down.Width / 2f, down.Y + down.Height / 2f - S(1), S(4));
            }
        }
        Dugme(Bugun, "Bugün", UiTheme.PaperColor);
        if (_withTime) Dugme(SonDugme, "Tamam", UiTheme.Primary, Color.White);
        else Dugme(SonDugme, "Temizle", UiTheme.PaperColor);
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); _mouse = e.Location; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _mouse = new Point(-1, -1); Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        if (Geri.Contains(e.Location)) { Git(_cursor.AddMonths(-1)); return; }
        if (Ileri.Contains(e.Location)) { Git(_cursor.AddMonths(1)); return; }
        if (Temizle.Contains(e.Location)) { Secildi?.Invoke(null); return; }
        if (Bugun.Contains(e.Location)) { GunSec(DateTime.Today); return; }
        if (_withTime && SonDugme.Contains(e.Location)) { Secildi?.Invoke(Birlestir(_cursor)); return; }
        if (_withTime)
            for (var part = 0; part < 2; part++)
                foreach (var up in new[] { true, false })
                    if (SaatDugmesi(part, up).Contains(e.Location))
                    {
                        var step = up ? 1 : -1;
                        var time = part == 0 ? new TimeSpan((_cursor.Hour + step + 24) % 24, _cursor.Minute, 0) : new TimeSpan(_cursor.Hour, (_cursor.Minute / 5 * 5 + step * 5 + 60) % 60, 0);
                        _cursor = _cursor.Date + time;
                        if (_selected is not null) { _selected = _cursor; Degisti?.Invoke(_cursor); }
                        Invalidate();
                        return;
                    }
        for (var i = 0; i < 42; i++)
            if (Hucre(i).Contains(e.Location)) { GunSec(IlkHucre.AddDays(i)); return; }
    }

    private void Git(DateTime date) { _cursor = date; Invalidate(); }

    private void GunSec(DateTime day)
    {
        _cursor = Birlestir(day);
        _selected = _cursor;
        // Saatli alanda gün seçimi pencereyi kapatmaz; saat de ayarlanabilir.
        if (_withTime) { Degisti?.Invoke(_cursor); Invalidate(); }
        else Secildi?.Invoke(_cursor);
    }

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Git(_cursor.AddMonths(-Math.Sign(e.Delta))); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Left: Git(_cursor.AddDays(-1)); return true;
            case Keys.Right: Git(_cursor.AddDays(1)); return true;
            case Keys.Up: Git(_cursor.AddDays(-7)); return true;
            case Keys.Down: Git(_cursor.AddDays(7)); return true;
            case Keys.PageUp: Git(_cursor.AddMonths(-1)); return true;
            case Keys.PageDown: Git(_cursor.AddMonths(1)); return true;
            case Keys.Enter: Secildi?.Invoke(Birlestir(_cursor)); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
