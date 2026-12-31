using System.Collections;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace KonserSetlist.UI;

public enum TextEditStyles { Standard, DisableTextEditor }
public enum EditValueChangedFiringMode { Default, Buffered }
public enum ButtonPredefines { Glyph, Combo }
public enum PictureSizeMode { Normal, Zoom }

public sealed class EditorButtonImageOptions
{
    private readonly Action _changed;
    private SvgImage? _image;
    internal EditorButtonImageOptions(Action changed) => _changed = changed;
    public SvgImage? SvgImage { get => _image; set { _image = value; _changed(); } }
    public Size SvgImageSize { get; set; } = new(16, 16);
}

/// <summary>Alanın sağındaki küçük düğme (ör. şifreyi göster).</summary>
public sealed class EditorButton
{
    internal Action? Changed;
    public EditorButton(ButtonPredefines kind)
    {
        Kind = kind;
        ImageOptions = new EditorButtonImageOptions(() => Changed?.Invoke());
    }
    public ButtonPredefines Kind { get; }
    public EditorButtonImageOptions ImageOptions { get; }
    public string? ToolTip { get; set; }
}

public sealed class FormatInfo { public string FormatString { get; set; } = ""; }

/// <summary>Bir düzenleyicinin ayarları. Her düzenleyici yalnız kendini ilgilendirenleri kullanır.</summary>
public sealed class DuzenleyiciAyarlari
{
    internal event Action? Changed;
    private void Degisti() => Changed?.Invoke();

    private string _nullValuePrompt = "", _nullText = "", _displayMember = "", _valueMember = "";
    private bool _autoHeight = true, _readOnly, _useSystemPasswordChar;
    private int _maxLength;
    private object? _dataSource;
    private ScrollBars _scrollBars = ScrollBars.Vertical;
    private CharacterCasing _casing;
    private PictureSizeMode _sizeMode;
    private TextEditStyles _textEditStyle;

    internal DuzenleyiciAyarlari()
    {
        Appearance.Changed += Degisti;
        AppearanceFocused.Changed += Degisti;
        Items = new BindingList<object>();
        ((BindingList<object>)Items).ListChanged += (_, _) => Degisti();
        Buttons = new BindingList<EditorButton>();
        ((BindingList<EditorButton>)Buttons).ListChanged += (_, _) => { foreach (var button in Buttons) button.Changed = Degisti; Degisti(); };
    }

    public AppearanceObject Appearance { get; } = new();
    public AppearanceObject AppearanceFocused { get; } = new();
    public BorderStyles BorderStyle { get; set; }
    public string NullValuePrompt { get => _nullValuePrompt; set { _nullValuePrompt = value; Degisti(); } }
    public string NullText { get => _nullText; set { _nullText = value; Degisti(); } }
    public bool AutoHeight { get => _autoHeight; set { _autoHeight = value; Degisti(); } }
    public bool ReadOnly { get => _readOnly; set { _readOnly = value; Degisti(); } }
    public bool UseSystemPasswordChar { get => _useSystemPasswordChar; set { _useSystemPasswordChar = value; Degisti(); } }
    public int MaxLength { get => _maxLength; set { _maxLength = value; Degisti(); } }
    public ScrollBars ScrollBars { get => _scrollBars; set { _scrollBars = value; Degisti(); } }
    public CharacterCasing CharacterCasing { get => _casing; set { _casing = value; Degisti(); } }
    public PictureSizeMode SizeMode { get => _sizeMode; set { _sizeMode = value; Degisti(); } }
    public TextEditStyles TextEditStyle { get => _textEditStyle; set { _textEditStyle = value; Degisti(); } }

    // Seçim listeleri
    public object? DataSource { get => _dataSource; set { _dataSource = value; Degisti(); } }
    public string DisplayMember { get => _displayMember; set { _displayMember = value; Degisti(); } }
    public string ValueMember { get => _valueMember; set { _valueMember = value; Degisti(); } }
    public IList<object> Items { get; }
    public IList<EditorButton> Buttons { get; }

    // Sayı ve tarih
    public decimal MinValue { get; set; }
    public decimal MaxValue { get; set; }
    /// <summary>Tarih alanlarının hem gösterim hem yazım biçimi.</summary>
    public string EditMask { get; set; } = "dd.MM.yyyy";

    public EditValueChangedFiringMode EditValueChangedFiringMode { get; set; }
    public int EditValueChangedDelay { get; set; } = 300;
}

internal static class ListeUzantilari
{
    public static void AddRange(this IList<object> list, IEnumerable<string> values) { foreach (var value in values) list.Add(value); }
}

/// <summary>Bütün alanların tabanı: değer, ipucu, çerçeve ve odak çizimi.</summary>
public abstract class BaseEdit : Control
{
    private object? _editValue;
    private string? _toolTip;

    protected BaseEdit()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Properties.Changed += AyarlarDegisti;
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DuzenleyiciAyarlari Properties { get; } = new();

    public event EventHandler? EditValueChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public virtual object? EditValue
    {
        get => _editValue;
        set
        {
            if (Equals(_editValue, value)) return;
            _editValue = value;
            DegerDegisti();
        }
    }

    [DefaultValue(false)]
    public bool ReadOnly { get => Properties.ReadOnly; set => Properties.ReadOnly = value; }

    [DefaultValue(null)]
    public virtual string? ToolTip { get => _toolTip; set { _toolTip = value; Ipucu.Ayarla(this, value); } }

    public override Color BackColor
    {
        get => Properties is null || !Properties.Appearance.Options.UseBackColor ? Color.White : Properties.Appearance.BackColor;
        set => Properties.Appearance.BackColor = value;
    }

    protected virtual void AyarlarDegisti() => Invalidate();
    protected virtual void DegerDegisti() { Invalidate(); OnEditValueChanged(); }
    protected virtual void OnEditValueChanged() => EditValueChanged?.Invoke(this, EventArgs.Empty);

    protected int S(int value) => Cizim.Olcek(this, value);
    protected Font Yazi => Properties.Appearance.FontOr(Font);
    protected Color AlanZemini => !Enabled ? Properties.Appearance.BackOr(UiTheme.Surface)
        : ContainsFocus && !ReadOnly ? Properties.AppearanceFocused.BackOr(UiTheme.Surface) : Properties.Appearance.BackOr(UiTheme.Surface);
    protected Color AlanMetni => Enabled ? Properties.Appearance.ForeOr(Palet.AlanMetni) : Palet.PasifMetin;

    /// <summary>Yuvarlak köşeli alan: ince çerçeve, koyu alt çizgi; odakta mavi alt çizgi.</summary>
    protected void CerceveCiz(Graphics g)
    {
        g.Clear(Parent is null ? UiTheme.Surface : Parent is GlassCardPanel ? UiTheme.Surface : Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new RectangleF(0, 0, Width - 1, Height - 1);
        using var path = Cizim.YuvarlakYol(bounds, S(4));
        using (var fill = new SolidBrush(AlanZemini)) g.FillPath(fill, path);
        using (var border = new Pen(Palet.AlanKenari)) g.DrawPath(border, path);
        var focused = ContainsFocus && Enabled && !ReadOnly;
        var thickness = focused ? S(2) : 1;
        g.SmoothingMode = SmoothingMode.Default;
        using var bottom = new SolidBrush(focused ? Palet.Vurgu : this is MemoEdit ? Palet.AlanKenari : Palet.AlanAltKenari);
        g.FillRectangle(bottom, S(2), Height - thickness, Width - 2 * S(2), thickness);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); AyarlarDegisti(); }

    protected void OdakDegisti() { AyarlarDegisti(); }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        for (var parent = Parent; parent is not null; parent = parent.Parent)
            if (parent is KaydirmaControl scroll) { scroll.GorunurYap(this); break; }
    }
}

/// <summary>Tek satırlık metin alanı. Yazma, seçme, pano ve IME için içinde çerçevesiz yerel metin kutusu vardır.</summary>
public class TextEdit : BaseEdit
{
    private protected readonly IcMetinKutusu Kutu;
    private readonly System.Windows.Forms.Timer _delay = new();
    private bool _syncing;

    public TextEdit() : this(false) { }

    private protected TextEdit(bool multiline)
    {
        Kutu = new IcMetinKutusu { BorderStyle = BorderStyle.None, Multiline = multiline, AcceptsReturn = multiline };
        SetStyle(ControlStyles.Selectable, false);
        Size = new Size(160, 32);
        Controls.Add(Kutu);
        Kutu.TextChanged += (_, _) =>
        {
            if (!_syncing) KutudanAl();
            OnTextChanged(EventArgs.Empty);
        };
        Kutu.GotFocus += (_, _) => OdakDegisti();
        Kutu.LostFocus += (_, _) => OdakDegisti();
        Kutu.KeyDown += (_, e) => OnKeyDown(e);
        Kutu.KeyPress += (_, e) => OnKeyPress(e);
        Kutu.KeyUp += (_, e) => OnKeyUp(e);
        Kutu.MouseWheel += (_, e) => OnMouseWheel(e);
        _delay.Tick += (_, _) => { _delay.Stop(); base.OnEditValueChanged(); };
        Cursor = Cursors.IBeam;
    }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => Kutu is null ? "" : Kutu.Text;
        set => EditValue = value ?? "";
    }

    public override string? ToolTip { get => base.ToolTip; set { base.ToolTip = value; Ipucu.Ayarla(Kutu, value); } }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SelectedText { get => Kutu.SelectedText; set => Kutu.SelectedText = value; }
    public void SelectAll() => Kutu.SelectAll();

    protected virtual void KutudanAl() => EditValue = Kutu.Text;
    protected virtual string DegerMetni() => EditValue?.ToString() ?? "";

    private protected void KutuyaYaz(string text)
    {
        if (Kutu.Text == text) return;
        _syncing = true;
        try { Kutu.Text = text; } finally { _syncing = false; }
    }

    protected override void DegerDegisti()
    {
        KutuyaYaz(DegerMetni());
        base.DegerDegisti();
    }

    protected override void OnEditValueChanged()
    {
        if (Properties.EditValueChangedFiringMode == EditValueChangedFiringMode.Buffered)
        {
            _delay.Stop();
            _delay.Interval = Math.Max(1, Properties.EditValueChangedDelay);
            _delay.Start();
        }
        else base.OnEditValueChanged();
    }

    protected override void AyarlarDegisti()
    {
        base.AyarlarDegisti();
        if (Kutu is null) return;
        Kutu.Font = Yazi;
        Kutu.BackColor = AlanZemini;
        Kutu.ForeColor = AlanMetni;
        Kutu.ReadOnly = Properties.ReadOnly;
        Kutu.MaxLength = Properties.MaxLength > 0 ? Properties.MaxLength : 32767;
        Kutu.CharacterCasing = Properties.CharacterCasing;
        if (Kutu.UseSystemPasswordChar != Properties.UseSystemPasswordChar) Kutu.UseSystemPasswordChar = Properties.UseSystemPasswordChar;
        Kutu.Ipucu = Properties.NullValuePrompt;
        Kutu.TextAlign = Properties.Appearance.TextOptions.HAlignment switch { HorzAlignment.Far => HorizontalAlignment.Right, HorzAlignment.Center => HorizontalAlignment.Center, HorzAlignment.Near => HorizontalAlignment.Left, _ => VarsayilanHiza };
        if (Properties.AutoHeight && !Kutu.Multiline) SetBounds(0, 0, 0, OtomatikYukseklik, BoundsSpecified.Height);
        Yerlestir();
    }

    private protected virtual HorizontalAlignment VarsayilanHiza => HorizontalAlignment.Left;
    private protected virtual int SagPay => S(6);
    private int OtomatikYukseklik => Yazi.Height + S(14);

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (Kutu is { Multiline: false } && Properties.AutoHeight) height = OtomatikYukseklik;
        base.SetBoundsCore(x, y, width, height, specified);
    }

    private protected virtual void Yerlestir()
    {
        if (Kutu is null) return;
        var height = Kutu.PreferredHeight;
        Kutu.SetBounds(S(7), Math.Max(1, (Height - height) / 2), Math.Max(1, Width - S(7) - SagPay), height);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Yerlestir(); }
    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); AyarlarDegisti(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); if (Kutu.Visible) Kutu.Focus(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (Kutu.Visible) Kutu.Focus(); }
    protected override void OnPaint(PaintEventArgs e) => CerceveCiz(e.Graphics);
    protected override void Dispose(bool disposing) { if (disposing) _delay.Dispose(); base.Dispose(disposing); }
}

/// <summary>Boşken ipucu metni gösteren yerel metin kutusu.</summary>
internal sealed class IcMetinKutusu : TextBox
{
    private string _ipucu = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Ipucu { get => _ipucu; set { if (_ipucu == value) return; _ipucu = value; AccessibleDescription = value; Invalidate(); } }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x000F || TextLength > 0 || _ipucu.Length == 0) return; // WM_PAINT
        using var g = Graphics.FromHwnd(Handle);
        Cizim.Yaz(g, _ipucu, Font, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), KonserSetlist.UI.Palet.Ipucu,
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | (Multiline ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis));
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (TextLength == 0) Invalidate(); }
}

/// <summary>Çok satırlı metin alanı; kaydırma çubuğu temayla aynı çizilir.</summary>
public class MemoEdit : TextEdit
{
    private readonly DikeyCubuk _bar = new() { Visible = false, KucukAdim = 1 };

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    public MemoEdit() : base(true)
    {
        Size = new Size(240, 96);
        Kutu.WordWrap = true;
        Controls.Add(_bar);
        _bar.Kaydirildi += () =>
        {
            var first = (int)SendMessage(Kutu.Handle, 0x00CE, 0, 0); // EM_GETFIRSTVISIBLELINE
            SendMessage(Kutu.Handle, 0x00B6, 0, _bar.Deger - first); // EM_LINESCROLL
        };
        Kutu.TextChanged += (_, _) => CubuguYenile();
        Kutu.KeyUp += (_, _) => CubuguYenile();
        Kutu.MouseWheel += (_, e) => { _bar.Kaydir(-Math.Sign(e.Delta) * 3); if (e is HandledMouseEventArgs handled) handled.Handled = _bar.Visible; };
        Kutu.HandleCreated += (_, _) => CubuguYenile();
    }

    private protected override void Yerlestir()
    {
        if (Kutu is null || _bar is null) return;
        var bar = DikeyCubuk.Genislik(this);
        Kutu.SetBounds(S(5), S(7), Math.Max(1, Width - S(5) - S(6) - (_bar.Visible ? bar : 0)), Math.Max(1, Height - S(13)));
        _bar.SetBounds(Width - bar - 1, 1, bar, Math.Max(1, Height - 3));
        CubuguYenile();
    }

    private void CubuguYenile()
    {
        if (!Kutu.IsHandleCreated || Kutu.ClientSize.Height <= 0) return;
        var lines = (int)SendMessage(Kutu.Handle, 0x00BA, 0, 0); // EM_GETLINECOUNT
        var visible = Math.Max(1, Kutu.ClientSize.Height / Math.Max(1, Kutu.Font.Height));
        var needed = lines > visible && Properties.ScrollBars != ScrollBars.None;
        _bar.Olcu(lines - visible, visible);
        _bar.Konumla((int)SendMessage(Kutu.Handle, 0x00CE, 0, 0));
        if (_bar.Visible == needed) return;
        _bar.Visible = needed;
        Yerlestir();
    }
}

/// <summary>Sağında bir veya daha çok düğme olan metin alanı.</summary>
public class ButtonEdit : TextEdit
{
    private int _hoveredButton = -1;
    public event EventHandler? ButtonClick;

    private int DugmeGenisligi => S(30);
    private protected virtual int DugmeSayisi => Properties.Buttons.Count;
    private protected override int SagPay => DugmeSayisi * DugmeGenisligi + S(2);
    private protected Rectangle DugmeAlani(int index) => new(Width - S(2) - (DugmeSayisi - index) * DugmeGenisligi, S(2), DugmeGenisligi, Height - S(5));

    private protected virtual void DugmeyeBasildi(int index, Point location) => ButtonClick?.Invoke(this, EventArgs.Empty);
    private protected virtual void DugmeCiz(Graphics g, int index, Rectangle area)
    {
        var options = Properties.Buttons[index].ImageOptions;
        var size = new Size(S(options.SvgImageSize.Width), S(options.SvgImageSize.Height));
        options.SvgImage?.Ciz(g, new RectangleF(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height), AlanMetni);
    }

    private int DugmeBul(Point location)
    {
        for (var i = 0; i < DugmeSayisi; i++) if (DugmeAlani(i).Contains(location)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = DugmeBul(e.Location);
        if (index == _hoveredButton) return;
        _hoveredButton = index;
        Cursor = index >= 0 ? Cursors.Default : Cursors.IBeam;
        if (index >= 0 && index < Properties.Buttons.Count) Ipucu.Ayarla(this, Properties.Buttons[index].ToolTip);
        else Ipucu.Ayarla(this, ToolTip);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hoveredButton = -1; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && DugmeBul(e.Location) is >= 0 and var index) DugmeyeBasildi(index, e.Location);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        for (var i = 0; i < DugmeSayisi; i++)
        {
            var area = DugmeAlani(i);
            if (i == _hoveredButton && Enabled)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Cizim.YuvarlakYol(area, S(3));
                using var brush = new SolidBrush(Color.FromArgb(24, AlanMetni));
                e.Graphics.FillPath(brush, path);
            }
            DugmeCiz(e.Graphics, i, area);
        }
    }
}

/// <summary>Açılır penceresi olan alanların tabanı.</summary>
public abstract class AcilirAlan : ButtonEdit
{
    private ToolStripDropDown? _popup;
    private DateTime _closedAt;

    protected bool Acik => _popup is { Visible: true };
    private protected override int DugmeSayisi => 1;
    private protected override void DugmeCiz(Graphics g, int index, Rectangle area) =>
        Cizim.Ok(g, AlanMetni, area.X + area.Width / 2f, area.Y + area.Height / 2f, S(4), thickness: Math.Max(1.2f, S(1)));

    private protected abstract Control AcilirIcerik();
    private protected override void DugmeyeBasildi(int index, Point location) => AcKapa();

    protected void AcKapa()
    {
        if (Acik) { Kapat(); return; }
        // Açıkken alana basmak önce açılır pencereyi kapatır; aynı basış yeniden açmasın.
        if (!Enabled || ReadOnly || (DateTime.UtcNow - _closedAt).TotalMilliseconds < 200) return;
        var content = AcilirIcerik();
        content.Font = Yazi;
        var host = new ToolStripControlHost(content) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = content.Size };
        _popup = new ToolStripDropDown { Padding = new Padding(1), Margin = Padding.Empty, AutoSize = false, Size = content.Size + new Size(2, 2), BackColor = Palet.KutuKenari, DropShadowEnabled = true };
        _popup.Items.Add(host);
        var closing = _popup;
        _popup.Closed += (_, _) =>
        {
            _closedAt = DateTime.UtcNow;
            if (_popup == closing) _popup = null;
            if (IsHandleCreated && !IsDisposed) BeginInvoke(closing.Dispose);
            Invalidate();
        };
        _popup.Show(this, new Point(0, Height + S(2)), ToolStripDropDownDirection.BelowRight);
        content.Focus();
    }

    protected void Kapat() => _popup?.Close(ToolStripDropDownCloseReason.ItemClicked);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F4 || e.Alt && e.KeyCode == Keys.Down) { AcKapa(); e.Handled = true; }
    }

    protected override void Dispose(bool disposing) { if (disposing) _popup?.Dispose(); base.Dispose(disposing); }
}

/// <summary>Listeden seçim yapılan alanların ortak davranışı: klavyeyle gezinme ve yazarak bulma.</summary>
public abstract class SecimAlani : AcilirAlan
{
    private string _typed = "";
    private DateTime _typedAt;

    protected SecimAlani()
    {
        Kutu.Visible = false;
        SetStyle(ControlStyles.Selectable, true);
        Cursor = Cursors.Default;
        AccessibleRole = AccessibleRole.ComboBox;
    }

    private protected abstract IReadOnlyList<string> Metinler { get; }
    private protected abstract int SeciliSira { get; }
    private protected abstract void SiraSec(int index);
    private string Gosterilen => SeciliSira is >= 0 and var index && index < Metinler.Count ? Metinler[index] : "";

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text { get => Kutu is null ? "" : Gosterilen; set { } }

    protected override void DegerDegisti() { Invalidate(); OnTextChanged(EventArgs.Empty); OnEditValueChanged(); }

    private protected override Control AcilirIcerik()
    {
        var list = new AcilirListe(Metinler, SeciliSira) { Font = Yazi, SatirYuksekligi = S(32) };
        list.Size = new Size(Width - 2, Math.Min(Math.Max(1, Metinler.Count), 9) * S(32) + S(4));
        list.Secildi += index => { Kapat(); SiraSec(index); Focus(); };
        return list;
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Cursor = Cursors.Default; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if (e.Button == MouseButtons.Left) AcKapa();
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); OdakDegisti(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); OdakDegisti(); }
    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || ReadOnly || Metinler.Count == 0) return;
        int? target = e.KeyCode switch
        {
            Keys.Down => Math.Min(SeciliSira + 1, Metinler.Count - 1),
            Keys.Up => Math.Max(SeciliSira - 1, 0),
            Keys.Home => 0,
            Keys.End => Metinler.Count - 1,
            _ => null
        };
        if (target is { } index) { SiraSec(index); e.Handled = true; }
        else if (e.KeyCode == Keys.Space && _typed.Length == 0) { AcKapa(); e.Handled = e.SuppressKeyPress = true; }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (ReadOnly || char.IsControl(e.KeyChar)) return;
        if ((DateTime.UtcNow - _typedAt).TotalSeconds > 1) _typed = "";
        _typed += e.KeyChar;
        _typedAt = DateTime.UtcNow;
        for (var i = 0; i < Metinler.Count; i++)
            if (Metinler[i].StartsWith(_typed, true, CultureInfo.GetCultureInfo("tr-TR"))) { SiraSec(i); break; }
        e.Handled = true;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Sayfa kaydırılırken seçim yanlışlıkla değişmesin: tekerlek üst alana bırakılır.
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var text = Gosterilen;
        var empty = SeciliSira < 0;
        Cizim.Yaz(e.Graphics, empty ? Properties.NullText.Length > 0 ? Properties.NullText : Properties.NullValuePrompt : text, Yazi,
            new Rectangle(S(7), 0, Math.Max(1, Width - S(7) - SagPay), Height - 1), empty && Enabled && Properties.NullText.Length == 0 ? Palet.Ipucu : AlanMetni,
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Nesne listesinden seçim: ekranda <c>DisplayMember</c>, değerde <c>ValueMember</c> kullanılır.</summary>
public sealed class LookUpEdit : SecimAlani
{
    private List<object> _rows = [];
    private List<string> _texts = [];
    private object? _source;
    private string _key = "";

    private void Esitle()
    {
        var key = Properties.DisplayMember + "|" + Properties.ValueMember;
        if (ReferenceEquals(_source, Properties.DataSource) && key == _key) return;
        _source = Properties.DataSource;
        _key = key;
        _rows = (_source as IEnumerable)?.Cast<object>().ToList() ?? [];
        _texts = _rows.Select(row => Oku(row, Properties.DisplayMember)?.ToString() ?? "").ToList();
    }

    private static object? Oku(object row, string member) => member.Length == 0 ? row : row.GetType().GetProperty(member)?.GetValue(row);

    private protected override IReadOnlyList<string> Metinler { get { Esitle(); return _texts; } }
    private protected override int SeciliSira
    {
        get
        {
            Esitle();
            return EditValue is null ? -1 : _rows.FindIndex(row => Equals(Oku(row, Properties.ValueMember), EditValue));
        }
    }
    private protected override void SiraSec(int index) => EditValue = Oku(_rows[index], Properties.ValueMember);
}

/// <summary>Sabit metin seçenekleri arasından seçim.</summary>
public sealed class ComboBoxEdit : SecimAlani
{
    private int _selectedIndex = -1;
    public event EventHandler? SelectedIndexChanged;

    [DefaultValue(-1)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            value = value < Properties.Items.Count ? Math.Max(-1, value) : -1;
            var changed = value != _selectedIndex;
            _selectedIndex = value;
            EditValue = value < 0 ? null : Properties.Items[value];
            if (changed) SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void AyarlarDegisti()
    {
        base.AyarlarDegisti();
        if (_selectedIndex >= Properties.Items.Count) SelectedIndex = -1;
    }

    private protected override IReadOnlyList<string> Metinler => Properties.Items.Select(item => item.ToString() ?? "").ToList();
    private protected override int SeciliSira => _selectedIndex;
    private protected override void SiraSec(int index) => SelectedIndex = index;
}

/// <summary>Seçim alanlarının açılır listesi.</summary>
internal sealed class AcilirListe : Control
{
    private readonly IReadOnlyList<string> _texts;
    private readonly DikeyCubuk _bar = new() { Ince = true, KucukAdim = 1 };
    private int _hot;

    public event Action<int>? Secildi;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SatirYuksekligi { get; set; } = 32;

    public AcilirListe(IReadOnlyList<string> texts, int selected)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        _texts = texts;
        _hot = selected;
        AccessibleRole = AccessibleRole.List;
        Controls.Add(_bar);
        _bar.Kaydirildi += Invalidate;
    }

    private int Pay => Cizim.Olcek(this, 2);
    private int Gorunen => Math.Max(1, (Height - 2 * Pay) / SatirYuksekligi);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var width = DikeyCubuk.Genislik(this);
        _bar.SetBounds(Width - width, 0, width, Height);
        _bar.Olcu(_texts.Count - Gorunen, Gorunen);
        _bar.Visible = _texts.Count > Gorunen;
        GorunurYap();
    }

    private void GorunurYap()
    {
        if (_hot < 0) return;
        if (_hot < _bar.Deger) _bar.Konumla(_hot);
        else if (_hot >= _bar.Deger + Gorunen) _bar.Konumla(_hot - Gorunen + 1);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.Surface);
        int S(int value) => Cizim.Olcek(this, value);
        if (_texts.Count == 0)
            Cizim.Yaz(g, "Seçenek yok", Font, ClientRectangle, Palet.Ipucu, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        var width = Width - (_bar.Visible ? _bar.Width : 0);
        for (var i = _bar.Deger; i < Math.Min(_texts.Count, _bar.Deger + Gorunen + 1); i++)
        {
            var row = new Rectangle(Pay, Pay + (i - _bar.Deger) * SatirYuksekligi, width - 2 * Pay, SatirYuksekligi);
            if (i == _hot)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Cizim.YuvarlakYol(row, S(4));
                using var brush = new SolidBrush(UiTheme.PaperColor);
                g.FillPath(brush, path);
            }
            Cizim.Yaz(g, _texts[i], Font, new Rectangle(row.X + S(6), row.Y, row.Width - S(12), row.Height), UiTheme.TextColor,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = _bar.Deger + (e.Y - Pay) / SatirYuksekligi;
        if (index == _hot || index < 0 || index >= _texts.Count) return;
        _hot = index;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var index = _bar.Deger + (e.Y - Pay) / SatirYuksekligi;
        if (e.Button == MouseButtons.Left && index >= 0 && index < _texts.Count) Secildi?.Invoke(index);
    }

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); _bar.Kaydir(-Math.Sign(e.Delta) * 3); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Enter || base.IsInputKey(keyData);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var next = keyData switch
        {
            Keys.Down => _hot + 1, Keys.Up => _hot - 1, Keys.PageDown => _hot + Gorunen, Keys.PageUp => _hot - Gorunen,
            Keys.Home => 0, Keys.End => _texts.Count - 1, _ => int.MinValue
        };
        if (keyData == Keys.Enter && _hot >= 0) { Secildi?.Invoke(_hot); return true; }
        if (next == int.MinValue || _texts.Count == 0) return base.ProcessCmdKey(ref msg, keyData);
        _hot = Math.Clamp(next, 0, _texts.Count - 1);
        GorunurYap();
        return true;
    }
}

/// <summary>Yukarı/aşağı oklu sayı alanı.</summary>
public sealed class SpinEdit : ButtonEdit
{
    private static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("tr-TR");

    public SpinEdit()
    {
        AccessibleRole = AccessibleRole.SpinButton;
        base.EditValue = 0m;
        KutuyaYaz("0");
        Kutu.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
        Kutu.Leave += (_, _) => KutuyaYaz(DegerMetni());
        AyarlarDegisti();
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Value { get => EditValue is null ? 0 : Convert.ToDecimal(EditValue, Kultur); set => EditValue = value; }

    public override object? EditValue
    {
        get => base.EditValue;
        set => base.EditValue = Sinirla(value is null or "" ? 0 : Convert.ToDecimal(value, Kultur));
    }

    private decimal Sinirla(decimal value) => Properties.MaxValue > Properties.MinValue ? Math.Clamp(value, Properties.MinValue, Properties.MaxValue) : value;
    protected override string DegerMetni() => Value.ToString("0.##", Kultur);

    protected override void KutudanAl()
    {
        // Yazarken yalnız geçerli sayı değere geçer; boş veya sınır dışı metin alandan çıkınca eski değere döner.
        if (decimal.TryParse(Kutu.Text, NumberStyles.Integer, Kultur, out var typed) && Sinirla(typed) == typed) EditValue = typed;
    }

    protected override void DegerDegisti()
    {
        if (!(Kutu.Focused && decimal.TryParse(Kutu.Text, NumberStyles.Integer, Kultur, out var typed) && typed == Value)) KutuyaYaz(DegerMetni());
        Invalidate();
        OnEditValueChanged();
    }

    private void Adim(int delta) { if (Enabled && !ReadOnly) { Value += delta; Kutu.SelectAll(); } }

    private protected override HorizontalAlignment VarsayilanHiza => HorizontalAlignment.Right;
    private protected override int DugmeSayisi => 1;
    private protected override void DugmeyeBasildi(int index, Point location) => Adim(location.Y < Height / 2 ? 1 : -1);
    private protected override void DugmeCiz(Graphics g, int index, Rectangle area)
    {
        var offset = Math.Min(S(6), area.Height / 4f);
        Cizim.Ok(g, AlanMetni, area.X + area.Width / 2f, Height / 2f - offset, S(4), up: true);
        Cizim.Ok(g, AlanMetni, area.X + area.Width / 2f, Height / 2f + offset, S(4));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Up or Keys.Down)) return;
        Adim(e.KeyCode == Keys.Up ? 1 : -1);
        e.Handled = true;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Kutu.Focused) return;
        Adim(Math.Sign(e.Delta));
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
}

/// <summary>Metinli işaret kutusu.</summary>
public sealed class CheckEdit : BaseEdit
{
    private bool _hovered;
    public event EventHandler? CheckedChanged;

    public CheckEdit()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        base.EditValue = false;
        Size = new Size(160, 28);
        AccessibleRole = AccessibleRole.CheckButton;
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) =>
        base.SetBoundsCore(x, y, width, Properties.AutoHeight ? S(24) : height, specified);

    [DefaultValue(false)]
    public bool Checked { get => EditValue is true; set => EditValue = value; }

    protected override void DegerDegisti()
    {
        base.DegerDegisti();
        CheckedChanged?.Invoke(this, EventArgs.Empty);
        AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new Erisim(this);
    private sealed class Erisim(CheckEdit owner) : ControlAccessibleObject(owner)
    {
        public override AccessibleStates State => base.State | (owner.Checked ? AccessibleStates.Checked : AccessibleStates.None);
        public override string DefaultAction => owner.Checked ? "İşareti kaldır" : "İşaretle";
        public override void DoDefaultAction() => owner.OnClick(EventArgs.Empty);
    }

    protected override void OnClick(EventArgs e) { if (Enabled && !ReadOnly) Checked = !Checked; base.OnClick(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Focus(); base.OnMouseDown(e); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent is GlassCardPanel ? UiTheme.Surface : Parent?.BackColor ?? UiTheme.Background);
        var size = S(18);
        Cizim.IsaretKutusu(g, new Rectangle(0, (Height - size) / 2, size, size), Checked, Enabled, _hovered);
        var text = new Rectangle(size + S(6), 0, Math.Max(1, Width - size - S(6)), Height);
        Cizim.Yaz(g, Text, Yazi, text, AlanMetni, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, new Rectangle(text.X - S(2), S(4), Math.Min(text.Width, Cizim.Olc(Text, Yazi).Width + S(4)), Height - S(8)));
    }
}

/// <summary>Oranını koruyarak görsel gösterir.</summary>
public sealed class PictureEdit : BaseEdit
{
    private Image? _image;

    public PictureEdit() => SetStyle(ControlStyles.Selectable, true);

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Image? Image { get => _image; set { _image = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_image is null) return;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var scale = Properties.SizeMode == PictureSizeMode.Zoom ? Math.Min(Width / (float)_image.Width, Height / (float)_image.Height) : 1;
        var size = new SizeF(_image.Width * scale, _image.Height * scale);
        g.DrawImage(_image, (Width - size.Width) / 2, (Height - size.Height) / 2, size.Width, size.Height);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }

    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty); }
    protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void Dispose(bool disposing) { if (disposing) _image?.Dispose(); base.Dispose(disposing); }
}
