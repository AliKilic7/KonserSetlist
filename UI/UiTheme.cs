using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.IO;
using DevExpress.Images;
using DevExpress.LookAndFeel;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

internal static class UiTheme
{
    private static bool _darkMode = ReadSavedMode();
    // Light mode is a warm cream canvas with slightly lighter cream cards (Ali, 2026-12-16).
    private static readonly Color CreamCanvas = Color.FromArgb(248, 243, 233);
    private static readonly Color CreamCard = Color.FromArgb(255, 252, 246);
    private static readonly Color CreamPaper = Color.FromArgb(239, 231, 216);
    private static readonly Color CreamRaised = Color.FromArgb(231, 222, 205);
    private static readonly Color CreamHairline = Color.FromArgb(226, 217, 201);
    internal static Color Background => _darkMode ? Color.FromArgb(20, 20, 20) : CreamCanvas;
    private static Color HeaderSurface => _darkMode ? Color.FromArgb(20, 20, 20) : CreamCanvas;
    internal static Color Surface => _darkMode ? Color.FromArgb(28, 28, 28) : CreamCard;
    // Dark "paper" must differ from the dark card (28) so a light → dark → light
    // round trip can tell the two apart again.
    private static Color SurfaceAlternate => _darkMode ? Color.FromArgb(35, 35, 35) : CreamPaper;
    private static Color SurfaceRaised => _darkMode ? Color.FromArgb(42, 42, 42) : CreamRaised;
    internal static Color Primary => Color.FromArgb(215, 38, 30);
    /// <summary>Red used for text (eyebrows, step markers). Dark mode lifts it so small bold labels keep 4.5:1 on anthracite.</summary>
    internal static Color PrimaryText => _darkMode ? Color.FromArgb(240, 84, 76) : Color.FromArgb(215, 38, 30);
    private static Color Secondary => _darkMode ? Color.FromArgb(183, 187, 192) : Color.FromArgb(20, 20, 20);
    private static Color QuietButton => _darkMode ? Color.FromArgb(57, 61, 66) : CreamPaper;
    internal static Color Hairline => _darkMode ? Color.FromArgb(42, 42, 42) : CreamHairline;
    private static Color Text => _darkMode ? Color.White : Color.FromArgb(20, 20, 20);
    private static Color MutedText => _darkMode ? Color.FromArgb(176, 176, 176) : Color.FromArgb(104, 104, 104);
    /// <summary>Primary readable text color for the active light/dark mode.</summary>
    internal static Color TextColor => Text;
    /// <summary>Secondary label color that keeps readable contrast in both modes.</summary>
    internal static Color MutedTextColor => MutedText;
    /// <summary>Quiet "paper" fill for secondary buttons and strips.</summary>
    internal static Color PaperColor => QuietButton;
    /// <summary>Paper surface for tiles and strips (cream in light mode).</summary>
    internal static Color PaperSurface => SurfaceAlternate;
    private static readonly Color LegacyPrimary = Color.FromArgb(191, 48, 111);
    private static readonly Font BodyFont = new("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
    private static readonly Font GridHeaderFont = new("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
    private static readonly ConditionalWeakTable<Control, object> StyledControls = new();

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    public static bool IsDarkMode => _darkMode;

    /// <summary>Raised after the light/dark mode changes and every open form is restyled.</summary>
    public static event Action? ModeChanged;

    /// <summary>
    /// Switches the WXI skin between its light and dark ("Darkness") palettes, so
    /// skin-drawn parts the theme cannot recolour one by one (window caption,
    /// scrollbars, dropdown arrows, grid frames) follow the light/dark mode.
    /// </summary>
    public static void ApplySkinPalette()
    {
        try
        {
            UserLookAndFeel.Default.SetSkinStyle(_darkMode ? SkinSvgPalette.WXI.Darkness : SkinSvgPalette.WXI.Default);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            // Palette not available in this skin build: keep the base WXI palette.
        }
    }

    public static void ToggleMode()
    {
        SetMode(!_darkMode);
    }

    public static void SetMode(bool isDark)
    {
        if (_darkMode == isDark) return;
        _darkMode = isDark;
        SaveMode();
        // Freeze painting on every open window while the skin palette and each
        // control are restyled, then paint once. Otherwise the skin repaints
        // first and panels, buttons and the logo catch up one by one.
        var forms = Application.OpenForms.OfType<XtraForm>().Where(f => f.IsHandleCreated).ToList();
        foreach (var form in forms) SendMessage(form.Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
        try
        {
            ApplySkinPalette();
            foreach (XtraForm form in Application.OpenForms)
                Apply(form);
            ModeChanged?.Invoke();
        }
        finally
        {
            foreach (var form in forms)
            {
                if (form.IsDisposed || !form.IsHandleCreated) continue;
                SendMessage(form.Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
                RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero,
                    RdwInvalidate | RdwErase | RdwFrame | RdwAllChildren | RdwUpdateNow);
            }
        }
    }

    private const int WmSetRedraw = 0x000B;
    private const uint RdwInvalidate = 0x0001, RdwErase = 0x0004, RdwFrame = 0x0400, RdwAllChildren = 0x0080, RdwUpdateNow = 0x0100;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr updateRect, IntPtr updateRegion, uint flags);

    public static void Apply(Control root)
    {
        foreach (Control control in Traverse(root))
        {
            if (control is XtraForm form) ApplyForm(form);
            else _ = MarkStyled(control);
            NormalizeLegacyPalette(control);
            if (control is SimpleButton button) StyleButton(button);
            if (control is BaseEdit editor) StyleEditor(editor);
            if (control is GridControl grid) StyleGrid(grid);
            if (control is XtraTabControl tabs) StyleTabs(tabs);
            if (control is MemoEdit memo) StyleMemo(memo);
            if (control is PanelControl panel && control is not GlassCardPanel && control is not KonserArkaPlanPanel)
                StylePanel(panel);
            // Flat panels pass their Flat look down to children. Editors, grids
            // and scroll hosts follow the app skin directly, so dropdown arrows,
            // borders and scrollbars use the WXI light/dark palette everywhere.
            if (control is BaseEdit or GridControl or XtraScrollableControl &&
                control is DevExpress.LookAndFeel.ISupportLookAndFeel skinned &&
                control is not PictureEdit)
            {
                skinned.LookAndFeel.UseDefaultLookAndFeel = true;
                skinned.LookAndFeel.ParentLookAndFeel = UserLookAndFeel.Default;
            }
        }
    }

    private static void ApplyForm(XtraForm form)
    {
        if (MarkStyled(form)) form.HandleCreated += (_, _) => ApplyWindowChrome(form);
        if (form.IsHandleCreated) ApplyWindowChrome(form);
        form.Font = BodyFont;
        form.BackColor = Background;
    }

    private static void StylePanel(PanelControl panel)
    {
        panel.LookAndFeel.UseDefaultLookAndFeel = false;
        panel.LookAndFeel.Style = LookAndFeelStyle.Flat;
        var color = panel.Appearance.Options.UseBackColor ? panel.Appearance.BackColor : panel.BackColor;
        // Transparent rows inside a card (dialog button bars, card toolbars) take
        // the card surface; elsewhere they take the page canvas. A transparent
        // panel reads back the inherited canvas colour, which showed as a darker
        // band beside the buttons in dark mode.
        var insideCard = IsInsideCard(panel);
        if (color.A == 0 || insideCard && ColorsAreClose(color, Background))
        {
            var fill = insideCard ? Surface : Background;
            panel.BackColor = fill;
            panel.Appearance.BackColor = fill;
            panel.Appearance.Options.UseBackColor = true;
            return;
        }
        panel.Appearance.BackColor = NormalizeSurface(color);
        panel.Appearance.Options.UseBackColor = true;
    }

    private static bool IsInsideCard(Control control)
    {
        for (var parent = control.Parent; parent is not null and not Form; parent = parent.Parent)
            if (parent is GlassCardPanel) return true;
        return false;
    }

    private static void NormalizeLegacyPalette(Control control)
    {
        if (control.BackColor.A == byte.MaxValue)
            control.BackColor = NormalizeSurface(control.BackColor);

        if (control is PanelControl panel && panel.Appearance.Options.UseBackColor)
            panel.Appearance.BackColor = NormalizeSurface(panel.Appearance.BackColor);

        // Labels without an explicit color would otherwise inherit the light WXI
        // skin text color and disappear on the anthracite dark-mode surfaces.
        if (control is LabelControl plainLabel && !plainLabel.Appearance.Options.UseForeColor)
        {
            plainLabel.Appearance.ForeColor = Text;
            plainLabel.Appearance.Options.UseForeColor = true;
        }

        // Fixed-size labels must wrap long Turkish copy instead of clipping it
        // at the right edge of narrow cards.
        if (control is LabelControl fixedLabel && fixedLabel.AutoSizeMode == LabelAutoSizeMode.None &&
            !fixedLabel.Appearance.Options.UseTextOptions)
        {
            fixedLabel.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            fixedLabel.Appearance.Options.UseTextOptions = true;
        }

        if (control is LabelControl label && label.Appearance.Options.UseForeColor &&
            !string.Equals(label.Tag as string, "preserve-foreground", StringComparison.Ordinal))
        {
            var parentColor = label.Parent is PanelControl parent && parent.Appearance.Options.UseBackColor ? parent.Appearance.BackColor : Color.Empty;
            var whiteOnRed = ColorsAreClose(parentColor, Primary) && label.Appearance.ForeColor.R > 235;
            if (!whiteOnRed) label.Appearance.ForeColor = NormalizeTextColor(label.Appearance.ForeColor);
        }
    }

    private static Color NormalizeSurface(Color color)
    {
        if (ColorsAreClose(color, LegacyPrimary) || ColorsAreClose(color, Color.FromArgb(224, 45, 32))) return Primary;
        // Theme normalization must be reversible. These are the exact values
        // written by this theme on the preceding toggle, so map them before the
        // legacy palette or a second toggle leaves stale dark surfaces behind.
        if (ColorsAreClose(color, Color.FromArgb(20, 20, 20))) return Background;
        if (ColorsAreClose(color, Color.FromArgb(28, 28, 28))) return Surface;
        if (ColorsAreClose(color, Color.FromArgb(35, 35, 35))) return SurfaceAlternate;
        if (ColorsAreClose(color, Color.FromArgb(42, 42, 42)) || ColorsAreClose(color, Color.FromArgb(229, 229, 229)) || ColorsAreClose(color, CreamHairline)) return Hairline;
        if (ColorsAreClose(color, CreamCanvas)) return Background;
        if (ColorsAreClose(color, CreamCard)) return Surface;
        if (ColorsAreClose(color, CreamPaper)) return SurfaceAlternate;
        if (ColorsAreClose(color, Color.FromArgb(9, 12, 27)) || ColorsAreClose(color, Color.FromArgb(44, 47, 51))) return Background;
        if (ColorsAreClose(color, Color.FromArgb(12, 15, 31)) || ColorsAreClose(color, Color.FromArgb(16, 18, 37)) || ColorsAreClose(color, Color.FromArgb(37, 40, 44))) return HeaderSurface;
        if (ColorsAreClose(color, Color.White)) return _darkMode ? Background : Surface;
        if (ColorsAreClose(color, Color.FromArgb(17, 20, 32)) || ColorsAreClose(color, Color.FromArgb(50, 54, 59))) return Surface;
        if (ColorsAreClose(color, Color.FromArgb(23, 26, 40)) || ColorsAreClose(color, Color.FromArgb(57, 61, 66)) || color.R < 85 && color.G < 80 && color.B > color.R + 10 || ColorsAreClose(color, Color.FromArgb(244, 241, 236))) return SurfaceAlternate;
        return color;
    }

    private static Color NormalizeTextColor(Color color)
    {
        if (ColorsAreClose(color, LegacyPrimary) || color.R > color.G + 40 && color.R > color.B + 25)
            return PrimaryText;
        if (color.B > color.R + 10 && color.B > color.G + 12)
            return MutedText;
        if (color.R < 80 && color.G < 80 && color.B < 90 || color.R > 235 && color.G > 235 && color.B > 235) return Text;
        if (Math.Abs(color.R - color.G) <= 10 && Math.Abs(color.G - color.B) <= 10 && color.R is >= 80 and <= 230)
            return MutedText;
        if (color.ToArgb() == Color.FromArgb(185, 190, 196).ToArgb() || color.ToArgb() == Color.FromArgb(184, 190, 211).ToArgb() || color.ToArgb() == Color.FromArgb(187, 194, 216).ToArgb() || color.ToArgb() == Color.FromArgb(95, 95, 95).ToArgb()) return MutedText;
        if (color.ToArgb() == Color.FromArgb(224, 225, 239).ToArgb() || color.ToArgb() == Color.FromArgb(211, 214, 232).ToArgb())
            return MutedText;
        return color;
    }

    private static bool MarkStyled(Control control)
    {
        if (StyledControls.TryGetValue(control, out _)) return false;
        StyledControls.Add(control, new object());
        return true;
    }

    public static SvgImage GetSvgImage(string resourceKey) => ImageResourceCache.Default.GetSvgImage(resourceKey);

    private static readonly Dictionary<(string Key, int Color), SvgImage?> TintedIcons = new();
    private static readonly ConditionalWeakTable<SimpleButton, string> ButtonIconKeys = new();

    /// <summary>
    /// Returns a single-colour copy of a DevExpress SVG icon. White cut-outs become
    /// transparent so the button surface shows through. The result is still an
    /// <see cref="SvgImage"/>, so it stays sharp at every DPI.
    /// </summary>
    public static SvgImage? GetTintedSvgImage(string resourceKey, Color color) => GetTintedSvgImage(resourceKey, color, null);

    /// <summary>
    /// Like <see cref="GetTintedSvgImage(string, Color)"/>, but white details
    /// become <paramref name="cutout"/> instead of transparent. Status icons use
    /// white so the "!" inside a warning triangle stays visible.
    /// </summary>
    public static SvgImage? GetTintedSvgImage(string resourceKey, Color color, Color? cutout)
    {
        var cacheKey = (resourceKey + (cutout is { } c ? "|" + c.ToArgb() : ""), color.ToArgb());
        if (TintedIcons.TryGetValue(cacheKey, out var cached)) return cached;
        SvgImage? tinted = null;
        var source = GetSvgImage(resourceKey);
        if (source is not null)
        {
            using var original = new MemoryStream();
            source.Save(original);
            var xml = System.Text.Encoding.UTF8.GetString(original.ToArray());
            var hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            var cut = cutout is { } white ? $"#{white.R:X2}{white.G:X2}{white.B:X2}" : "none";
            // Status icons draw their inner glyph ("!" in warning.svg) with the
            // DevExpress grey "Black" class (#727272): in cutout mode that grey
            // becomes the cutout colour so the glyph stays visible on the tint.
            xml = System.Text.RegularExpressions.Regex.Replace(xml, "#[0-9A-Fa-f]{6}\\b",
                match => string.Equals(match.Value, "#FFFFFF", StringComparison.OrdinalIgnoreCase) ? cut
                    : cutout is not null && string.Equals(match.Value, "#727272", StringComparison.OrdinalIgnoreCase) ? cut
                    : hex);
            // Fluent icons use named colours (fill="black"); tint those too.
            xml = System.Text.RegularExpressions.Regex.Replace(xml, "(fill|stroke)(=\"|:\\s*)(black|currentColor)\\b", match => match.Groups[1].Value + match.Groups[2].Value + hex,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            xml = System.Text.RegularExpressions.Regex.Replace(xml, "(fill|stroke)(=\"|:\\s*)white\\b", match => match.Groups[1].Value + match.Groups[2].Value + cut,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            // Shapes without a fill attribute default to black: give the root a
            // fill so they inherit the tint (some fluent icons stayed black in dark mode).
            xml = System.Text.RegularExpressions.Regex.Replace(xml, "<svg\\b(?![^>]*\\bfill=)", $"<svg fill=\"{hex}\"", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
            using var recolored = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
            tinted = SvgImage.FromStream(recolored);
        }
        TintedIcons[cacheKey] = tinted;
        return tinted;
    }

    public static void SetSvgIcon(SimpleButton button, string resourceKey, Size size, ImageLocation location = ImageLocation.MiddleCenter)
    {
        ButtonIconKeys.AddOrUpdate(button, resourceKey);
        // Icons take the button's own text colour (white on red, near-black on
        // paper) instead of the SVG's built-in blue/green palette; StyleButton
        // re-tints them whenever the theme changes.
        var foreground = button.Appearance.Options.UseForeColor ? button.Appearance.ForeColor : Text;
        button.ImageOptions.SvgImage = GetTintedSvgImage(resourceKey, foreground) ?? GetSvgImage(resourceKey);
        button.ImageOptions.SvgImageSize = size;
        button.ImageOptions.Location = location;
        button.ImageOptions.SvgImageColorizationMode = DevExpress.Utils.SvgImageColorizationMode.None;
        if (location is ImageLocation.MiddleLeft or ImageLocation.MiddleRight)
            button.ImageOptions.ImageToTextAlignment = location == ImageLocation.MiddleLeft ? ImageAlignToText.LeftCenter : ImageAlignToText.RightCenter;
    }

    public static void ApplyRoundedWindowCorners(XtraForm form, int logicalRadius = 4)
    {
        void UpdateRegion()
        {
            if (form.IsDisposed || form.Width <= 0 || form.Height <= 0) return;
            var scale = form.DeviceDpi / 96f;
            var radius = Math.Max(1, (int)Math.Round(logicalRadius * scale));
            var bounds = new Rectangle(0, 0, form.Width, form.Height);
            var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            using var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            var previousRegion = form.Region;
            form.Region = new Region(path);
            previousRegion?.Dispose();
        }

        form.Resize += (_, _) => UpdateRegion();
        form.DpiChanged += (_, _) => UpdateRegion();
        UpdateRegion();
    }

    private static void ApplyWindowChrome(XtraForm form)
    {
        // Keep the native caption controls, but match their color to the app's
        // concert palette. Unsupported Windows builds simply keep their default.
        try
        {
            var darkMode = _darkMode ? 1 : 0;
            var caption = ToColorRef(HeaderSurface);
            var captionText = ToColorRef(Text);
            var border = ToColorRef(Hairline);
            _ = DwmSetWindowAttribute(form.Handle, 20, ref darkMode, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 36, ref captionText, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    private static int ToColorRef(Color color) => color.R | color.G << 8 | color.B << 16;

    private static bool ReadSavedMode()
    {
        try
        {
            var path = ThemePreferencePath();
            return System.IO.File.Exists(path) && string.Equals(System.IO.File.ReadAllText(path).Trim(), "dark", StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static void SaveMode()
    {
        try
        {
            var path = ThemePreferencePath();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, _darkMode ? "dark" : "light");
        }
        catch (IOException ex) { System.Diagnostics.Trace.TraceWarning($"Tema tercihi kaydedilemedi: {ex.Message}"); }
        catch (UnauthorizedAccessException ex) { System.Diagnostics.Trace.TraceWarning($"Tema tercihi kaydedilemedi: {ex.Message}"); }
    }

    private static string ThemePreferencePath() => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KonserSetlist", "ui-theme.txt");

    private static IEnumerable<Control> Traverse(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (var descendant in Traverse(child))
                yield return descendant;
    }

    private static void StyleButton(SimpleButton button)
    {
        var configuredColor = button.Appearance.Options.UseBackColor ? button.Appearance.BackColor : Secondary;
        var isPrimaryAction = ColorsAreClose(configuredColor, Primary) || ColorsAreClose(configuredColor, LegacyPrimary);
        var color = isPrimaryAction ? Primary : QuietButton;
        var hoverColor = isPrimaryAction
            ? Color.FromArgb(196, 38, 27)
            : SurfaceRaised;
        var pressedColor = isPrimaryAction
            ? Color.FromArgb(176, 32, 24)
            : _darkMode ? Color.FromArgb(48, 51, 56) : Color.FromArgb(222, 212, 193);

        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        button.AllowFocus = true;
        button.TabStop = true;
        button.ShowFocusRectangle = DevExpress.Utils.DefaultBoolean.False;
        if (!button.Appearance.Options.UseFont)
        {
            button.Appearance.Font = new Font(BodyFont, FontStyle.Bold);
            button.Appearance.Options.UseFont = true;
        }
        button.Appearance.BackColor = color;
        button.Appearance.BorderColor = isPrimaryAction ? Color.Transparent : Hairline;
        button.Appearance.ForeColor = isPrimaryAction ? Color.White : Text;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseBorderColor = !isPrimaryAction;
        button.Appearance.Options.UseForeColor = true;
        button.AppearanceHovered.BackColor = hoverColor;
        button.AppearanceHovered.BorderColor = Color.Transparent;
        button.AppearanceHovered.ForeColor = isPrimaryAction ? Color.White : Text;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseBorderColor = false;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearancePressed.BackColor = pressedColor;
        button.AppearancePressed.BorderColor = Color.Transparent;
        button.AppearancePressed.ForeColor = isPrimaryAction ? Color.White : Text;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseBorderColor = false;
        button.AppearancePressed.Options.UseForeColor = true;

        var disabled = _darkMode ? Color.FromArgb(67, 70, 75) : Color.FromArgb(232, 232, 232);
        button.AppearanceDisabled.BackColor = disabled;
        button.AppearanceDisabled.BorderColor = Color.Transparent;
        button.AppearanceDisabled.ForeColor = _darkMode ? Color.FromArgb(145, 150, 156) : Color.FromArgb(140, 140, 140);
        button.AppearanceDisabled.Options.UseBackColor = true;
        button.AppearanceDisabled.Options.UseBorderColor = false;
        button.AppearanceDisabled.Options.UseForeColor = true;

        if (ButtonIconKeys.TryGetValue(button, out var iconKey) &&
            GetTintedSvgImage(iconKey, isPrimaryAction ? Color.White : Text) is { } icon)
        {
            button.ImageOptions.SvgImage = icon;
            button.ImageOptions.SvgImageColorizationMode = DevExpress.Utils.SvgImageColorizationMode.None;
        }

        ApplyRoundedRegion(button, 4);
    }

    private static readonly ConditionalWeakTable<GridView, object> HeaderPaintedViews = new();

    /// <summary>
    /// Skins ignore the header BackColor, which left a cold white header row on
    /// cream pages. Paint the theme surface, a hairline, then the caption and
    /// sort/filter glyphs.
    /// </summary>
    private static void PaintColumnHeader(object? sender, DevExpress.XtraGrid.Views.Grid.ColumnHeaderCustomDrawEventArgs e)
    {
        if (e.Column is null) return;
        e.Cache.FillRectangle(HeaderSurface, e.Bounds);
        e.Cache.FillRectangle(Hairline, new Rectangle(e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Width, 1));
        e.Appearance.ForeColor = Text;
        e.Appearance.DrawString(e.Cache, e.Info.Caption, e.Info.CaptionRect);
        foreach (DevExpress.Utils.Drawing.DrawElementInfo item in e.Info.InnerElements)
            if (item.Visible && item.ElementInfo is not null)
                DevExpress.Utils.Drawing.ObjectPainter.DrawObject(e.Cache, item.ElementPainter, item.ElementInfo);
        e.Handled = true;
    }

    private static bool ColorsAreClose(Color first, Color second) =>
        Math.Abs(first.R - second.R) <= 2 &&
        Math.Abs(first.G - second.G) <= 2 &&
        Math.Abs(first.B - second.B) <= 2;

    private static void StyleEditor(BaseEdit editor)
    {
        if (editor is CheckEdit check)
        {
            // Check boxes sit directly on cards and canvases: no lighter box behind the label.
            check.BackColor = Color.Transparent;
            check.Properties.Appearance.BackColor = Color.Transparent;
            check.Properties.Appearance.Options.UseBackColor = true;
            check.Properties.Appearance.ForeColor = Text;
            check.Properties.Appearance.Options.UseForeColor = true;
            check.Properties.Appearance.Font = BodyFont;
            check.Properties.Appearance.Options.UseFont = true;
            return;
        }
        if (editor is PictureEdit picture)
        {
            picture.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            picture.BackColor = Background;
            picture.Properties.Appearance.BackColor = Background;
            picture.Properties.Appearance.BorderColor = Background;
            picture.Properties.Appearance.Options.UseBackColor = true;
            picture.Properties.Appearance.Options.UseBorderColor = true;
            return;
        }

        // Dropdowns/date pickers keep skin borders so their arrow buttons are
        // drawn by the WXI palette (Simple style left a dark box with a dark arrow).
        editor.Properties.BorderStyle = editor is ButtonEdit
            ? DevExpress.XtraEditors.Controls.BorderStyles.Default
            : DevExpress.XtraEditors.Controls.BorderStyles.Simple;
        editor.Properties.Appearance.Font = BodyFont;
        editor.Properties.Appearance.Options.UseFont = true;
        editor.Properties.Appearance.BackColor = Surface;
        editor.Properties.Appearance.BorderColor = Hairline;
        // Text colour comes from the skin palette: an explicit ForeColor also
        // painted the NullValuePrompt at full strength, so hints read like input.
        editor.Properties.Appearance.Options.UseBackColor = true;
        editor.Properties.Appearance.Options.UseBorderColor = true;
        editor.Properties.Appearance.Options.UseForeColor = false;
        editor.Properties.AppearanceFocused.BackColor = SurfaceRaised;
        editor.Properties.AppearanceFocused.BorderColor = Primary;
        editor.Properties.AppearanceFocused.ForeColor = Text;
        editor.Properties.AppearanceFocused.Font = BodyFont;
        editor.Properties.AppearanceFocused.Options.UseBackColor = true;
        editor.Properties.AppearanceFocused.Options.UseBorderColor = true;
        editor.Properties.AppearanceFocused.Options.UseForeColor = false;
        editor.Properties.AppearanceFocused.Options.UseFont = true;
    }

    private static void StyleGrid(GridControl grid)
    {
        // Skin-drawn (not Flat): frames, header separators and scrollbars then
        // follow the WXI light/dark palette; row colours still come from below.
        grid.LookAndFeel.UseDefaultLookAndFeel = true;
        grid.BackColor = Background;
        if (grid.MainView is not GridView view) return;

        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.RowAutoHeight = false;
        view.RowHeight = 40;
        view.ColumnPanelRowHeight = 44;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False;
        view.OptionsView.ShowHorizontalLines = DevExpress.Utils.DefaultBoolean.True;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsSelection.EnableAppearanceHotTrackedRow = DevExpress.Utils.DefaultBoolean.True;
        view.FocusRectStyle = DrawFocusRectStyle.None;
        view.Appearance.HorzLine.BackColor = Hairline;
        view.Appearance.HorzLine.Options.UseBackColor = true;
        view.Appearance.Empty.BackColor = Background;
        view.Appearance.Empty.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.BackColor = HeaderSurface;
        view.Appearance.HeaderPanel.ForeColor = Text;
        view.Appearance.HeaderPanel.Font = GridHeaderFont;
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseFont = true;
        view.Appearance.Row.BackColor = Surface;
        view.Appearance.Row.ForeColor = Text;
        view.Appearance.Row.Font = BodyFont;
        view.Appearance.Row.Options.UseBackColor = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.Row.Options.UseFont = true;
        view.Appearance.EvenRow.BackColor = SurfaceAlternate;
        view.Appearance.EvenRow.ForeColor = Text;
        view.Appearance.EvenRow.Font = BodyFont;
        view.Appearance.EvenRow.Options.UseBackColor = true;
        view.Appearance.EvenRow.Options.UseForeColor = true;
        view.Appearance.EvenRow.Options.UseFont = true;
        view.Appearance.FocusedRow.BackColor = _darkMode ? Color.FromArgb(83, 51, 49) : Color.FromArgb(250, 234, 232);
        view.Appearance.FocusedRow.ForeColor = Text;
        view.Appearance.FocusedRow.Font = BodyFont;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;
        view.Appearance.FocusedRow.Options.UseFont = true;
        view.Appearance.SelectedRow.BackColor = _darkMode ? Color.FromArgb(104, 47, 43) : Color.FromArgb(247, 220, 216);
        view.Appearance.SelectedRow.ForeColor = Text;
        view.Appearance.SelectedRow.Font = BodyFont;
        view.Appearance.SelectedRow.Options.UseBackColor = true;
        view.Appearance.SelectedRow.Options.UseForeColor = true;
        view.Appearance.SelectedRow.Options.UseFont = true;
        if (HeaderPaintedViews.TryGetValue(view, out _) is false)
        {
            HeaderPaintedViews.Add(view, new object());
            view.CustomDrawColumnHeader += PaintColumnHeader;
        }
        // Selection while the grid is not focused (was the skin's light blue).
        view.Appearance.HideSelectionRow.BackColor = view.Appearance.SelectedRow.BackColor;
        view.Appearance.HideSelectionRow.ForeColor = Text;
        view.Appearance.HideSelectionRow.Options.UseBackColor = true;
        view.Appearance.HideSelectionRow.Options.UseForeColor = true;
        view.Appearance.HotTrackedRow.BackColor = SurfaceRaised;
        view.Appearance.HotTrackedRow.ForeColor = Text;
        view.Appearance.HotTrackedRow.Font = BodyFont;
        view.Appearance.HotTrackedRow.Options.UseBackColor = true;
        view.Appearance.HotTrackedRow.Options.UseForeColor = true;
        view.Appearance.HotTrackedRow.Options.UseFont = true;
        view.Appearance.FooterPanel.BackColor = Background;
        view.Appearance.FooterPanel.ForeColor = Text;
        view.Appearance.FooterPanel.Options.UseBackColor = true;
        view.Appearance.FooterPanel.Options.UseForeColor = true;
    }

    // Wording follows Ali's admin pages ("Sanatçı / grup", full Turkish labels).
    private static readonly Dictionary<string, string> ColumnCaptions = new(StringComparer.Ordinal)
    {
        ["Ad"] = "Sanatçı / grup", ["Tur"] = "Tür", ["KonserSayisi"] = "Konser sayısı", ["SarkiSayisi"] = "Şarkı sayısı",
        ["BiletSayisi"] = "Bilet sayısı", ["OySayisi"] = "Oy sayısı",
        ["Concert"] = "Konser", ["Artist"] = "Sanatçı / grup", ["Baslik"] = "Başlık", ["Title"] = "Video başlığı",
        ["BoyutBayt"] = "Dosya boyutu (bayt)", ["YuklenmeUtc"] = "Yüklenme tarihi", ["AiRisk"] = "Yapay zekâ risk işareti",
        ["AiGerekce"] = "Ön inceleme notu", ["Reason"] = "Bildirim nedeni", ["Reporter"] = "Bildiren e-posta",
        ["CreatedAtUtc"] = "Bildirim tarihi", ["GrupAdi"] = "Sanatçı / grup", ["Mesaj"] = "Başvuru notu", ["Durum"] = "Durum",
        ["OlusturulduUtc"] = "Başvuru tarihi", ["Eposta"] = "E-posta", ["VoteCount"] = "Oy sayısı",
        ["VoterCount"] = "Oy kullanan kişi sayısı", ["BusiestMinuteVoteCount"] = "En yoğun dakikadaki oy",
        ["LargestRepeatedSelectionGroup"] = "En büyük tekrar grubu", ["RepeatedSelectionGroups"] = "Tekrarlanan seçim grubu",
        ["Sarki"] = "Şarkı", ["Neden"] = "Neden", ["Rol"] = "Rol", ["SanatciAdi"] = "Sanatçı / grup", ["EtkinMi"] = "Etkin",
    };

    /// <summary>
    /// Gives API/record columns readable Turkish captions and hides technical
    /// identifier columns (Id, VideoId, KonserId, IcerikTuru).
    /// </summary>
    private static readonly ConditionalWeakTable<GridView, object> LocalTimeViews = new();

    public static void ApplyTurkishCaptions(GridView view)
    {
        // Columns stored in UTC ("…Utc") are shown in local time, matching the
        // rest of the app (comments, feed).
        if (!LocalTimeViews.TryGetValue(view, out _))
        {
            LocalTimeViews.Add(view, new object());
            view.CustomColumnDisplayText += (_, e) =>
            {
                if (e.Column?.FieldName.EndsWith("Utc", StringComparison.Ordinal) == true && e.Value is DateTime utc)
                    e.DisplayText = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
            };
        }
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in view.Columns)
        {
            if (column.FieldName is "Id" or "VideoId" or "KonserId" or "IcerikTuru" or "SanatciId") { column.Visible = false; continue; }
            if (ColumnCaptions.TryGetValue(column.FieldName, out var caption)) column.Caption = caption;
            if (column.ColumnType == typeof(DateTime) || column.ColumnType == typeof(DateTime?))
            {
                column.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                column.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
            }
        }
    }

    /// <summary>
    /// Keeps numeric and check columns compact and centred so a lone number does
    /// not float at the far edge of a wide column (e.g. "Sıra", "Oy").
    /// </summary>
    public static void CompactNumericColumns(GridView view)
    {
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in view.Columns)
        {
            if (!column.Visible) continue;
            var type = Nullable.GetUnderlyingType(column.ColumnType) ?? column.ColumnType;
            if (type != typeof(int) && type != typeof(bool)) continue;
            column.OptionsColumn.FixedWidth = true;
            column.Width = Math.Max(88, TextRenderer.MeasureText(column.GetCaption(), GridHeaderFont).Width + 32);
            column.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            column.AppearanceCell.Options.UseTextOptions = true;
            column.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            column.AppearanceHeader.Options.UseTextOptions = true;
        }
    }

    private static void StyleTabs(XtraTabControl tabs)
    {
        tabs.LookAndFeel.UseDefaultLookAndFeel = false;
        tabs.LookAndFeel.Style = LookAndFeelStyle.Flat;
        tabs.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        tabs.BackColor = Background;
        tabs.Appearance.BackColor = Background;
        tabs.Appearance.Options.UseBackColor = true;

        tabs.AppearancePage.Header.BackColor = HeaderSurface;
        tabs.AppearancePage.Header.ForeColor = MutedText;
        tabs.AppearancePage.Header.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
        tabs.AppearancePage.Header.Options.UseBackColor = true;
        tabs.AppearancePage.Header.Options.UseForeColor = true;
        tabs.AppearancePage.Header.Options.UseFont = true;
        tabs.AppearancePage.Header.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        tabs.AppearancePage.Header.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        tabs.AppearancePage.Header.Options.UseTextOptions = true;
        tabs.AppearancePage.HeaderActive.BackColor = Primary;
        tabs.AppearancePage.HeaderActive.ForeColor = Color.White;
        tabs.AppearancePage.HeaderActive.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
        tabs.AppearancePage.HeaderActive.Options.UseBackColor = true;
        tabs.AppearancePage.HeaderActive.Options.UseForeColor = true;
        tabs.AppearancePage.HeaderActive.Options.UseFont = true;
        tabs.AppearancePage.HeaderActive.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        tabs.AppearancePage.HeaderActive.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        tabs.AppearancePage.HeaderActive.Options.UseTextOptions = true;
        // Use centered captions and text-sized 8pt-grid headers. Wider labels get
        // enough breathing room without making every short tab look oversized.
        tabs.HeaderAutoFill = DevExpress.Utils.DefaultBoolean.False;
        tabs.TabPageWidth = 0;
        tabs.AppearancePage.PageClient.BackColor = Background;
        tabs.AppearancePage.PageClient.Options.UseBackColor = true;

        foreach (XtraTabPage page in tabs.TabPages)
        {
            page.LookAndFeel.UseDefaultLookAndFeel = false;
            page.LookAndFeel.Style = LookAndFeelStyle.Flat;
            page.TabPageWidth = page.Text switch
            {
                "Canlı setlist" => 176,
                "Repertuvar" => 160,
                "Bilet aktarım kapısı" => 232,
                "Bilet işlem geçmişi" => 232,
                "Konser planla" => 200,
                _ => 208
            };
            page.Appearance.PageClient.BackColor = Background;
            page.Appearance.PageClient.Options.UseBackColor = true;
            page.Appearance.PageClient.ForeColor = Text;
            page.Appearance.PageClient.Options.UseForeColor = true;
        }
    }

    private static void StyleMemo(MemoEdit memo)
    {
        memo.Properties.Appearance.Font = BodyFont;
        memo.Properties.Appearance.Options.UseFont = true;
        memo.Properties.Appearance.BackColor = Surface;
        memo.Properties.Appearance.ForeColor = Text;
        memo.Properties.Appearance.Options.UseBackColor = true;
        memo.Properties.Appearance.Options.UseForeColor = true;
    }

    private static void ApplyRoundedRegion(Control control, int radius)
    {
        void UpdateRegion()
        {
            if (control.Width <= 0 || control.Height <= 0) return;
            // Keep the rounded clip just inside the native button bounds. This
            // clips the faint one-pixel frame some DevExpress themes paint outside
            // the button surface, including nested XtraForm pages.
            var bounds = Rectangle.Inflate(control.ClientRectangle, -2, -2);
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            var scale = control.DeviceDpi / 96f;
            var scaledRadius = Math.Max(1, (int)Math.Round(radius * scale));
            using var path = new GraphicsPath();
            var diameter = Math.Min(scaledRadius * 2, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            var oldRegion = control.Region;
            control.Region = new Region(path);
            oldRegion?.Dispose();
        }

        UpdateRegion();
        control.Resize += (_, _) => UpdateRegion();
        control.DpiChangedAfterParent += (_, _) => UpdateRegion();
        control.Disposed += (_, _) => control.Region?.Dispose();
    }
}
