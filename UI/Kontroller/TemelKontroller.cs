using System.ComponentModel;

namespace KonserSetlist.UI;

/// <summary>Uygulamanın bütün pencerelerinin ortak tabanı: titremesiz çizim ve Segoe UI yazı tipi.</summary>
public class KonserForm : Form
{
    public KonserForm()
    {
        DoubleBuffered = true;
        Font = AppearanceObject.VarsayilanYazi;
    }

    /// <summary>Ana pencerenin içine yerleşen sayfa kendi en küçük boyutunu dayatmaz; yoksa küçük pencerede altı kesilirdi.</summary>
    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        if (!TopLevel && Parent is not null) MinimumSize = MaximumSize = Size.Empty;
    }
}

/// <summary>Zemin rengi ve ince çerçevesi tema tarafından yönetilen düz panel.</summary>
public class PanelControl : Panel
{
    private BorderStyles _borderStyle;

    public PanelControl()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Appearance.Changed += () => { OnBackColorChanged(EventArgs.Empty); Invalidate(true); };
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppearanceObject Appearance { get; } = new();

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public new BorderStyles BorderStyle
    {
        get => _borderStyle;
        set { _borderStyle = value; PerformLayout(); Invalidate(); }
    }

    // Rengi verilmemiş veya saydam panel beyaz okunur; UiTheme bunu kart yüzeyine çevirir.
    public override Color BackColor
    {
        get => Appearance is null || Appearance.BackColor.A == 0 ? Color.White : Appearance.BackColor;
        set => Appearance.BackColor = value;
    }

    public override Rectangle DisplayRectangle
    {
        get
        {
            var bounds = base.DisplayRectangle;
            if (_borderStyle != BorderStyles.NoBorder) bounds.Inflate(-1, -1);
            return bounds;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var color = Appearance.BackColor.A == 0 ? Parent?.BackColor ?? UiTheme.Background : Appearance.BackColor;
        using var brush = new SolidBrush(color);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        if (_borderStyle == BorderStyles.NoBorder) return;
        using var pen = new Pen(Appearance.BorderOr(UiTheme.Hairline));
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

public enum LabelAutoSizeMode { Default, None, Horizontal, Vertical }

public sealed class LabelImageOptions
{
    private readonly Action _changed;
    private SvgImage? _image;
    internal LabelImageOptions(Action changed) => _changed = changed;
    public SvgImage? SvgImage { get => _image; set { _image = value; _changed(); } }
    public Size SvgImageSize { get; set; } = new(16, 16);
    public ContentAlignment Alignment { get; set; } = ContentAlignment.MiddleCenter;
}

/// <summary>Saydam zeminli metin (veya tek simge) etiketi.</summary>
public class LabelControl : Control
{
    private LabelAutoSizeMode _autoSizeMode;
    private Size? _istenen;
    private string? _toolTip;

    public LabelControl()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        ImageOptions = new LabelImageOptions(() => { BoyutuAyarla(); Invalidate(); });
        Appearance.Changed += () => { BoyutuAyarla(); Invalidate(); };
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppearanceObject Appearance { get; } = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public LabelImageOptions ImageOptions { get; }

    [DefaultValue(LabelAutoSizeMode.Default)]
    public LabelAutoSizeMode AutoSizeMode
    {
        get => _autoSizeMode;
        set
        {
            if (_autoSizeMode == value) return;
            _autoSizeMode = value;
            // Boyut, otomatik boyut kapatılmadan önce verilmiş olabilir; o boyut geçerli olur.
            if (value == LabelAutoSizeMode.None && _istenen is { } size && Dock == DockStyle.None) Size = size;
            else BoyutuAyarla();
        }
    }

    [DefaultValue(null)]
    public string? ToolTip { get => _toolTip; set { _toolTip = value; Ipucu.Ayarla(this, value); } }

    private Font Yazi => Appearance.FontOr(Font);

    private void BoyutuAyarla()
    {
        if (_autoSizeMode == LabelAutoSizeMode.None || Dock != DockStyle.None) return;
        var requested = _istenen;
        SetBounds(0, 0, 0, 0, BoundsSpecified.Size);
        _istenen = requested;
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (specified.HasFlag(BoundsSpecified.Width) || specified.HasFlag(BoundsSpecified.Height)) _istenen = new Size(width, height);
        if (_autoSizeMode != LabelAutoSizeMode.None && Dock is DockStyle.None)
        {
            var size = ImageOptions?.SvgImage is not null ? new Size(Cizim.Olcek(this, ImageOptions.SvgImageSize.Width), Cizim.Olcek(this, ImageOptions.SvgImageSize.Height)) : Cizim.Olc(string.IsNullOrEmpty(Text) ? " " : Text, Yazi);
            if (_autoSizeMode != LabelAutoSizeMode.Vertical) width = size.Width;
            if (_autoSizeMode != LabelAutoSizeMode.Horizontal) height = size.Height;
            specified |= BoundsSpecified.Size;
        }
        base.SetBoundsCore(x, y, width, height, specified);
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); BoyutuAyarla(); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); BoyutuAyarla(); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ImageOptions.SvgImage is { } image)
        {
            var size = new Size(Cizim.Olcek(this, ImageOptions.SvgImageSize.Width), Cizim.Olcek(this, ImageOptions.SvgImageSize.Height));
            image.Ciz(e.Graphics, new RectangleF((Width - size.Width) / 2, (Height - size.Height) / 2, size.Width, size.Height));
            return;
        }
        var color = Enabled ? Appearance.ForeOr(UiTheme.TextColor) : Palet.PasifMetin;
        Cizim.Metin(e.Graphics, Text, Yazi, color, ClientRectangle, Appearance.TextOptions);
    }
}

public enum ImageLocation { Default, MiddleLeft, MiddleCenter, MiddleRight }

public sealed class ButtonImageOptions
{
    private readonly Action _changed;
    private SvgImage? _image;
    private Size _size = new(16, 16);
    private ImageLocation _location;
    internal ButtonImageOptions(Action changed) => _changed = changed;
    public SvgImage? SvgImage { get => _image; set { _image = value; _changed(); } }
    public Size SvgImageSize { get => _size; set { _size = value; _changed(); } }
    public ImageLocation Location { get => _location; set { _location = value; _changed(); } }
}

/// <summary>Düz, köşeleri yuvarlak, simgeli düğme. Klavye, fare ve varsayılan/iptal düğmesi davranışı vardır.</summary>
public class SimpleButton : Control, IButtonControl
{
    private bool _hovered, _pressed;
    private string? _toolTip;

    public SimpleButton()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Size = new Size(96, 32);
        AccessibleRole = AccessibleRole.PushButton;
        ImageOptions = new ButtonImageOptions(Invalidate);
        foreach (var appearance in new[] { Appearance, AppearanceHovered, AppearancePressed, AppearanceDisabled }) appearance.Changed += Invalidate;
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppearanceObject Appearance { get; } = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppearanceObject AppearanceHovered { get; } = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppearanceObject AppearancePressed { get; } = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppearanceObject AppearanceDisabled { get; } = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonImageOptions ImageOptions { get; }

    [DefaultValue(DialogResult.None)]
    public DialogResult DialogResult { get; set; }

    [DefaultValue(null)]
    public string? ToolTip { get => _toolTip; set { _toolTip = value; Ipucu.Ayarla(this, value); } }

    public override Color BackColor
    {
        get => Appearance is null || Appearance.BackColor.A == 0 ? Color.White : Appearance.BackColor;
        set => Appearance.BackColor = value;
    }

    public void NotifyDefault(bool value) { }

    public void PerformClick()
    {
        if (CanSelect && Enabled && Visible) OnClick(EventArgs.Empty);
    }

    protected override void OnClick(EventArgs e)
    {
        if (DialogResult != DialogResult.None && FindForm() is { } form) form.DialogResult = DialogResult;
        base.OnClick(e);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { Focus(); _pressed = true; Invalidate(); }
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _pressed = false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); _pressed = false; if (!Enabled) _hovered = false; Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        if (e.KeyCode == Keys.Space) { _pressed = true; Invalidate(); e.Handled = true; }
        else if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; PerformClick(); }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode != Keys.Space || !_pressed) return;
        _pressed = false;
        Invalidate();
        PerformClick();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var state = !Enabled ? AppearanceDisabled : _pressed ? AppearancePressed : _hovered ? AppearanceHovered : Appearance;
        var back = state.BackOr(Appearance.BackOr(UiTheme.PaperColor));
        var fore = state.ForeOr(Appearance.ForeOr(UiTheme.TextColor));
        g.Clear(back);
        int S(int value) => Cizim.Olcek(this, value);
        var font = Appearance.FontOr(Font);
        var content = Rectangle.FromLTRB(S(6) + Padding.Left, S(2), Width - S(6) - Padding.Right, Height - S(2));

        if (ImageOptions.SvgImage is { } image)
        {
            var size = new Size(S(ImageOptions.SvgImageSize.Width), S(ImageOptions.SvgImageSize.Height));
            Color? tint = Enabled ? null : fore;
            if (string.IsNullOrEmpty(Text))
                image.Ciz(g, new RectangleF((Width - size.Width) / 2, (Height - size.Height) / 2, size.Width, size.Height), tint);
            else
            {
                // Simge ve metin tek grup olarak ortalanır; sola hizalı metinde grup soldan başlar.
                var gap = S(4);
                var textWidth = Math.Min(Cizim.Olc(Text, font).Width, content.Width - size.Width - gap);
                var left = Appearance.TextOptions.HAlignment == HorzAlignment.Near ? content.Left : content.Left + (content.Width - size.Width - gap - textWidth) / 2;
                var right = ImageOptions.Location == ImageLocation.MiddleRight;
                image.Ciz(g, new RectangleF(right ? left + textWidth + gap : left, (Height - size.Height) / 2, size.Width, size.Height), tint);
                content = new Rectangle(right ? left : left + size.Width + gap, content.Y, textWidth + 1, content.Height);
            }
        }
        Cizim.Metin(g, Text, font, fore, content, Appearance.TextOptions, HorzAlignment.Center);

        if (!Focused || !ShowFocusCues) return;
        // Yalnız klavyeyle gezinirken görünen ince odak çerçevesi.
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var ring = new Pen(fore, Math.Max(1, S(1)));
        using var path = Cizim.YuvarlakYol(new RectangleF(S(4), S(4), Width - 2 * S(4) - 1, Height - 2 * S(4) - 1), S(3));
        g.DrawPath(ring, path);
    }
}
