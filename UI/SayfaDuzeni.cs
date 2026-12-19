using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>
/// Shared page scaffolding so every screen uses the same spacing, type scale,
/// header band, sign-in composition and card stacking. Colors are written in the
/// light palette; <see cref="UiTheme.Apply"/> maps them for dark mode.
/// </summary>
internal static class SayfaDuzeni
{
    // 8pt spacing scale.
    public const int Bosluk1 = 8;
    public const int Bosluk2 = 16;
    public const int Bosluk3 = 24;
    public const int Bosluk4 = 32;
    public const int Bosluk6 = 48;

    /// <summary>Left/right page margin shared by the home page and every content page.</summary>
    public const int SayfaKenari = 48;
    public const int KartIcBoslugu = 32;
    public const int AlanYuksekligi = 40;
    public const int BirincilButonYuksekligi = 48;
    public const int IkincilButonYuksekligi = 40;
    public const int KimlikKartGenisligi = 400;

    // Type scale (Segoe UI): display › page › card › section › lead › body › label › caption.
    public static readonly Font GorunumYazisi = new("Segoe UI", 32F, FontStyle.Bold);
    public static readonly Font SayfaBasligiYazisi = new("Segoe UI", 24F, FontStyle.Bold);
    public static readonly Font KartBasligiYazisi = new("Segoe UI", 18F, FontStyle.Bold);
    public static readonly Font BolumBasligiYazisi = new("Segoe UI", 14F, FontStyle.Bold);
    public static readonly Font GirisYazisi = new("Segoe UI", 11F);
    public static readonly Font GovdeYazisi = new("Segoe UI", 10F);
    public static readonly Font AlanEtiketiYazisi = new("Segoe UI", 9.5F, FontStyle.Bold);
    public static readonly Font NotYazisi = new("Segoe UI", 9F);
    public static readonly Font UstEtiketYazisi = new("Segoe UI", 9F, FontStyle.Bold);

    // Read at creation time so controls built after a theme switch (feed cards,
    // dialogs) start in the active palette instead of the light one.
    private static Color Metin => UiTheme.TextColor;
    private static Color SoluMetin => UiTheme.MutedTextColor;
    private static Color VurguMetni => UiTheme.PrimaryText;
    private static readonly Color Vurgu = Color.FromArgb(215, 38, 30);

    public static LabelControl UstEtiket(string text) => Etiket(text.ToUpper(new System.Globalization.CultureInfo("tr-TR")), UstEtiketYazisi, VurguMetni, 20);
    public static LabelControl Baslik(string text, Font? font = null) => Etiket(text, font ?? SayfaBasligiYazisi, Metin, (int)Math.Ceiling((font ?? SayfaBasligiYazisi).GetHeight() + 4));
    public static LabelControl Aciklama(string text, Font? font = null) => Etiket(text, font ?? GovdeYazisi, SoluMetin, 24, wrap: true);
    public static LabelControl AlanEtiketi(string text) => Etiket(text, AlanEtiketiYazisi, Metin, 20);
    public static LabelControl Not(string text) => Etiket(text, NotYazisi, SoluMetin, 20, wrap: true);

    public static LabelControl Etiket(string text, Font font, Color color, int height, bool wrap = false)
    {
        var label = new LabelControl
        {
            Text = text,
            AutoSizeMode = LabelAutoSizeMode.None,
            Size = new Size(320, height),
            Appearance = { Font = font, ForeColor = color }
        };
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        label.Appearance.TextOptions.WordWrap = wrap ? DevExpress.Utils.WordWrap.Wrap : DevExpress.Utils.WordWrap.NoWrap;
        label.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        label.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        label.Appearance.Options.UseTextOptions = true;
        return label;
    }

    /// <summary>Marks a button as the screen's primary (red) action.</summary>
    public static T Birincil<T>(T button) where T : SimpleButton
    {
        button.Appearance.BackColor = Vurgu;
        button.Appearance.ForeColor = Color.White;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        return button;
    }

    /// <summary>Marks a button as a quiet secondary action on the warm paper surface.</summary>
    public static T Ikincil<T>(T button) where T : SimpleButton
    {
        button.Appearance.BackColor = UiTheme.PaperColor;
        button.Appearance.ForeColor = Metin;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        return button;
    }

    /// <summary>Scales a logical (96 DPI) pixel value to the control's current DPI.</summary>
    public static int Olcekle(Control control, int logical) => (int)Math.Round(logical * control.DeviceDpi / 96f);

    /// <summary>Height a wrapped label needs for <paramref name="width"/>, rounded up to the 8pt grid.</summary>
    public static int MetinYuksekligi(LabelControl label, int width)
    {
        var font = label.Appearance.Options.UseFont ? label.Appearance.Font : label.Font;
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var size = TextRenderer.MeasureText(label.Text, font, new Size(Math.Max(1, width), int.MaxValue), flags);
        var lineHeight = (int)Math.Ceiling(font.GetHeight());
        var needed = Math.Max(lineHeight, size.Height) + 4;
        var grid = Olcekle(label, 8);
        return (needed + grid - 1) / grid * grid;
    }

    /// <summary>
    /// A transparent toolbar row: <paramref name="left"/> controls flow from the
    /// left edge, <paramref name="right"/> from the right, all 40px tall with 8px
    /// gaps. When both groups do not fit, the right group drops to a second line
    /// and the row grows, so nothing is clipped in narrow windows.
    /// </summary>
    public static PanelControl AracCubugu(Control[] left, Control[] right, int bottomGap = Bosluk2)
    {
        var row = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = IkincilButonYuksekligi + bottomGap,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.Transparent }
        };
        row.Controls.AddRange(left);
        row.Controls.AddRange(right);
        var logicalWidths = left.Concat(right).ToDictionary(control => control, control => control.Width);

        void Layout()
        {
            int S(int value) => Olcekle(row, value);
            int W(Control control) => S(logicalWidths[control]);
            var gap = S(Bosluk1);
            var height = S(IkincilButonYuksekligi);
            // Before the page is shown every child reports Visible = false; lay
            // everything out then and correct it once VisibleChanged fires.
            bool Shown(Control control) => !row.Visible || control.Visible;
            var visibleLeft = left.Where(Shown).ToList();
            var visibleRight = right.Where(Shown).ToList();
            var leftWidth = visibleLeft.Sum(c => W(c) + gap) - (visibleLeft.Count > 0 ? gap : 0);
            var rightWidth = visibleRight.Sum(c => W(c) + gap) - (visibleRight.Count > 0 ? gap : 0);
            var oneLine = leftWidth + S(Bosluk3) + rightWidth <= row.ClientSize.Width;
            var x = 0;
            foreach (var control in visibleLeft)
            {
                var top = control is LabelControl ? (height - S(20)) / 2 : 0;
                control.SetBounds(x, top, W(control), control is LabelControl ? S(20) : height);
                x += W(control) + gap;
            }
            var rightTop = oneLine || visibleLeft.Count == 0 ? 0 : height + gap;
            x = row.ClientSize.Width;
            foreach (var control in Enumerable.Reverse(visibleRight))
            {
                x -= W(control);
                var labelTop = control is LabelControl ? (height - S(20)) / 2 : 0;
                control.SetBounds(Math.Max(0, x), rightTop + labelTop, W(control), control is LabelControl ? S(20) : height);
                x -= gap;
            }
            var total = rightTop + height + S(bottomGap);
            if (row.Height != total) row.Height = total;
        }

        row.Resize += (_, _) => Layout();
        row.DpiChangedAfterParent += (_, _) => Layout();
        foreach (var control in left.Concat(right)) control.VisibleChanged += (_, _) => Layout();
        row.VisibleChanged += (_, _) => Layout();
        Layout();
        return row;
    }

    /// <summary>
    /// Builds the shared header band used by every content page: eyebrow, page
    /// title, one-line description and optional right-aligned actions, with a
    /// hairline below. Actions drop under the title when the window is narrow.
    /// </summary>
    /// <summary>
    /// Hosts <paramref name="content"/> in a vertically scrolling page body. The
    /// content fills the visible area; its docked bars keep their height and the
    /// fill area (grid card) never gets shorter than <paramref name="fillMinimum"/>
    /// logical px. On short windows the page scrolls instead of squeezing the
    /// grid to nothing.
    /// </summary>
    public static XtraScrollableControl KaydirilabilirGovde(Control content, int fillMinimum)
    {
        var host = new XtraScrollableControl { Dock = DockStyle.Fill, AlwaysScrollActiveControlIntoView = false };
        host.Appearance.BackColor = Color.Transparent;
        host.Appearance.Options.UseBackColor = true;
        content.Dock = DockStyle.None;
        host.Controls.Add(content);
        var busy = false;
        void Yerlestir()
        {
            if (busy || host.Width <= 0) return;
            busy = true;
            try
            {
                var min = content.Padding.Vertical + Olcekle(host, fillMinimum);
                var placedBottom = 0;
                foreach (Control child in content.Controls)
                {
                    if (!child.Visible) continue;
                    if (child.Dock is DockStyle.Top or DockStyle.Bottom) min += child.Height;
                    else if (child.Dock == DockStyle.None) placedBottom = Math.Max(placedBottom, child.Bottom);
                }
                // Cards placed by the page itself (not docked) keep a 32px bottom margin.
                if (placedBottom > 0) min = Math.Max(min, placedBottom + Olcekle(host, Bosluk4));
                var needsScroll = host.Height < min;
                // Skinned scrollbars can be a few px wider than the system metric;
                // leave slack so a vertical bar never forces a horizontal one.
                var width = host.Width - (needsScroll ? SystemInformation.VerticalScrollBarWidth + Olcekle(host, 4) : 0);
                content.Bounds = new Rectangle(host.AutoScrollPosition.X, host.AutoScrollPosition.Y, Math.Max(1, width), Math.Max(min, host.Height));
            }
            finally { busy = false; }
        }
        host.Resize += (_, _) => Yerlestir();
        host.DpiChangedAfterParent += (_, _) => Yerlestir();
        // Toolbars that wrap to a second line change the minimum height.
        foreach (Control child in content.Controls)
            if (child.Dock is DockStyle.Top or DockStyle.Bottom or DockStyle.None)
            {
                child.SizeChanged += (_, _) => Yerlestir();
                child.VisibleChanged += (_, _) => Yerlestir();
            }
        Yerlestir();
        return host;
    }

    public static PanelControl BaslikBandi(string eyebrow, string title, string? subtitle, params SimpleButton[] actions)
        => BaslikBandi(eyebrow, title, subtitle, out _, out _, actions);

    /// <summary>Header band that also returns its title and description labels so the page can update them.</summary>
    public static PanelControl BaslikBandi(string eyebrow, string title, string? subtitle,
        out LabelControl titleLabel, out LabelControl? subtitleLabel, params SimpleButton[] actions)
    {
        var band = new PanelControl
        {
            Name = "sayfaBasligi",
            Dock = DockStyle.Top,
            Height = 136,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            // Transparent → UiTheme gives it the page canvas colour (cream / anthracite).
            Appearance = { BackColor = Color.Transparent }
        };
        band.Appearance.Options.UseBackColor = true;
        var over = UstEtiket(eyebrow);
        var heading = Baslik(title);
        var description = subtitle is null ? null : Aciklama(subtitle);
        var rule = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(229, 229, 229) }
        };
        rule.Appearance.Options.UseBackColor = true;
        band.Controls.Add(rule);
        band.Controls.AddRange([over, heading]);
        if (description is not null) band.Controls.Add(description);
        foreach (var action in actions)
        {
            action.Height = IkincilButonYuksekligi;
            if (action.Width < 96) action.Width = 96;
            band.Controls.Add(action);
        }

        void Layout()
        {
            int S(int value) => Olcekle(band, value);
            foreach (var action in actions) action.Height = S(IkincilButonYuksekligi);
            var width = band.ClientSize.Width;
            var left = S(SayfaKenari);
            var right = width - S(SayfaKenari);
            var actionsWidth = actions.Sum(a => a.Width + S(Bosluk1)) - (actions.Length > 0 ? S(Bosluk1) : 0);
            var inline = actions.Length == 0 || right - left - actionsWidth - S(Bosluk3) >= S(360);
            var textWidth = Math.Max(S(160), inline && actions.Length > 0 ? right - left - actionsWidth - S(Bosluk3) : right - left);
            over.SetBounds(left, S(Bosluk4), textWidth, S(20));
            heading.SetBounds(left, over.Bottom + S(Bosluk1), textWidth, (int)Math.Ceiling(heading.Appearance.Font.GetHeight() + S(4)));
            var bottom = heading.Bottom;
            if (description is not null)
            {
                description.SetBounds(left, heading.Bottom + S(4), textWidth, MetinYuksekligi(description, textWidth));
                bottom = description.Bottom;
            }
            var x = right;
            var y = inline ? heading.Top + (heading.Height - S(IkincilButonYuksekligi)) / 2 : bottom + S(Bosluk2);
            foreach (var action in actions.Reverse())
            {
                x -= action.Width;
                action.Location = new Point(Math.Max(left, x), y);
                x -= S(Bosluk1);
            }
            var contentBottom = inline || actions.Length == 0 ? bottom : y + S(IkincilButonYuksekligi);
            var height = contentBottom + S(Bosluk3) + 1;
            if (band.Height != height) band.Height = height;
        }

        band.Resize += (_, _) => Layout();
        band.DpiChangedAfterParent += (_, _) => Layout();
        heading.TextChanged += (_, _) => Layout();
        if (description is not null) description.TextChanged += (_, _) => Layout();
        Layout();
        titleLabel = heading;
        subtitleLabel = description;
        return band;
    }

    /// <summary>
    /// The sign-in composition shared by audience, artist, member and admin
    /// sign-in: editorial copy on the left, a fixed-width card on the right, the
    /// pair centred in the window. Narrow windows keep only the card.
    /// </summary>
    public static void KimlikDuzeni(PanelControl host, LabelControl eyebrow, LabelControl title, LabelControl info, GlassCardPanel card, Action? relayoutCard = null)
    {
        title.Appearance.Font = GorunumYazisi;
        title.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        host.Controls.AddRange([eyebrow, title, info, card]);
        var lastCardHeight = card.Height;

        void Layout()
        {
            int S(int value) => Olcekle(host, value);
            card.Width = S(KimlikKartGenisligi);
            relayoutCard?.Invoke();
            var heroWidth = S(KimlikKartGenisligi);
            var gap = S(64);
            var width = host.ClientSize.Width;
            var twoColumns = width >= heroWidth + gap + card.Width + 2 * S(SayfaKenari);
            eyebrow.Visible = title.Visible = info.Visible = twoColumns;
            var cardTop = Math.Max(S(Bosluk4), (host.ClientSize.Height - card.Height) / 2);
            if (!twoColumns)
            {
                card.Location = new Point(Math.Max(S(Bosluk3), (width - card.Width) / 2), cardTop);
                return;
            }

            var left = (width - (heroWidth + gap + card.Width)) / 2;
            title.Width = info.Width = eyebrow.Width = heroWidth;
            eyebrow.Height = S(20);
            title.Height = MetinYuksekligi(title, heroWidth);
            info.Height = MetinYuksekligi(info, heroWidth);
            var heroHeight = eyebrow.Height + S(Bosluk2) + title.Height + S(Bosluk2) + info.Height;
            var heroTop = cardTop + Math.Max(0, (card.Height - heroHeight) / 2);
            eyebrow.Location = new Point(left, heroTop);
            title.Location = new Point(left, eyebrow.Bottom + S(Bosluk2));
            info.Location = new Point(left, title.Bottom + S(Bosluk2));
            card.Location = new Point(left + heroWidth + gap, cardTop);
        }

        host.Resize += (_, _) => Layout();
        host.DpiChangedAfterParent += (_, _) => Layout();
        host.VisibleChanged += (_, _) => Layout();
        // Cards that grow or shrink (e.g. sign-in ↔ register) stay centred.
        card.SizeChanged += (_, _) => { if (card.Height != lastCardHeight) { lastCardHeight = card.Height; Layout(); } };
        Layout();
    }
}

/// <summary>
/// Stacks controls vertically inside a card with consistent 8pt gaps and sizes
/// the card to its content. Hidden controls take no space.
/// </summary>
internal sealed class DikeyYigin
{
    private readonly Control _host;
    private readonly int _padding;
    private readonly List<(Control Control, int GapBefore, int? Height)> _items = [];
    private readonly HashSet<Control> _hidden = [];

    public DikeyYigin(Control host, int padding = SayfaDuzeni.KartIcBoslugu)
    {
        _host = host;
        _padding = padding;
        host.Resize += (_, _) => Yerlestir();
        host.DpiChangedAfterParent += (_, _) => Yerlestir();
    }

    /// <summary>Adds a control; wrapped labels without <paramref name="height"/> size to their text.</summary>
    public DikeyYigin Ekle(Control control, int gapBefore = 0, int? height = null)
    {
        _items.Add((control, gapBefore, height));
        control.Dock = DockStyle.None;
        // Editors keep their font-based height unless AutoHeight is off, which
        // left 8px less than the 40px field row and pulled the buttons up.
        if (height is not null && control is TextEdit editor) editor.Properties.AutoHeight = false;
        if (!_host.Controls.Contains(control)) _host.Controls.Add(control);
        return this;
    }

    /// <summary>Label + editor pair with the standard 8px label gap and 16px field gap.</summary>
    public DikeyYigin Alan(string label, Control editor, bool first = false, int editorHeight = SayfaDuzeni.AlanYuksekligi)
    {
        Ekle(SayfaDuzeni.AlanEtiketi(label), first ? 0 : SayfaDuzeni.Bosluk2, 20);
        return Ekle(editor, SayfaDuzeni.Bosluk1, editorHeight);
    }

    public bool BoyutAyarla { get; set; } = true;

    /// <summary>Shows or hides a stacked control and closes the gap it leaves.</summary>
    public void Goster(Control control, bool visible)
    {
        control.Visible = visible;
        if (visible) _hidden.Remove(control);
        else _hidden.Add(control);
        Yerlestir();
    }

    public void Yerlestir()
    {
        int S(int value) => SayfaDuzeni.Olcekle(_host, value);
        var width = Math.Max(0, _host.ClientSize.Width - 2 * S(_padding));
        var y = S(_padding);
        var first = true;
        foreach (var (control, gap, height) in _items)
        {
            if (_hidden.Contains(control)) continue;
            if (!first) y += S(gap);
            first = false;
            var h = height is int fixedHeight ? S(fixedHeight)
                : control is LabelControl label && label.Appearance.TextOptions.WordWrap == DevExpress.Utils.WordWrap.Wrap
                    ? SayfaDuzeni.MetinYuksekligi(label, width)
                    : control is LabelControl single ? (int)Math.Ceiling(single.Appearance.Font.GetHeight()) + S(4)
                    : control.Height;
            control.SetBounds(S(_padding), y, width, h);
            y += h;
        }
        if (BoyutAyarla)
        {
            var total = y + S(_padding);
            if (_host.Height != total) _host.Height = total;
        }
    }
}
