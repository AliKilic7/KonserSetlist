using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
    private static readonly Color Background = Color.FromArgb(18, 22, 40);
    private static readonly Color Surface = Color.FromArgb(27, 31, 52);
    private static readonly Color SurfaceAlternate = Color.FromArgb(35, 38, 62);
    private static readonly Color Primary = Color.FromArgb(191, 48, 111);
    private static readonly Color Secondary = Color.FromArgb(89, 70, 161);
    private static readonly Color Text = Color.FromArgb(239, 238, 248);
    private static readonly Font BodyFont = new("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
    private static readonly Font GridHeaderFont = new("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
    private static readonly ConditionalWeakTable<Control, object> StyledControls = new();

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    public static void Apply(Control root)
    {
        if (root is XtraForm form && MarkStyled(form))
        {
            form.HandleCreated += (_, _) => ApplyWindowChrome(form);
            if (form.IsHandleCreated) ApplyWindowChrome(form);
            form.Font = BodyFont;
        }
        foreach (Control control in Traverse(root))
        {
            if (!MarkStyled(control)) continue;
            if (control is SimpleButton button) StyleButton(button);
            if (control is BaseEdit editor) StyleEditor(editor);
            if (control is GridControl grid) StyleGrid(grid);
            if (control is XtraTabControl tabs) StyleTabs(tabs);
            if (control is MemoEdit memo) StyleMemo(memo);
        }
    }

    private static bool MarkStyled(Control control)
    {
        if (StyledControls.TryGetValue(control, out _)) return false;
        StyledControls.Add(control, new object());
        return true;
    }

    public static SvgImage GetSvgImage(string resourceKey) => ImageResourceCache.Default.GetSvgImage(resourceKey);

    public static void SetSvgIcon(SimpleButton button, string resourceKey, Size size, ImageLocation location = ImageLocation.MiddleCenter)
    {
        button.ImageOptions.SvgImage = GetSvgImage(resourceKey);
        button.ImageOptions.SvgImageSize = size;
        button.ImageOptions.Location = location;
    }

    public static void ApplyRoundedWindowCorners(XtraForm form, int logicalRadius = 24)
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
            var darkMode = 1;
            var caption = ToColorRef(Color.FromArgb(18, 22, 40));
            var captionText = ToColorRef(Text);
            var border = ToColorRef(Color.FromArgb(73, 59, 128));
            _ = DwmSetWindowAttribute(form.Handle, 20, ref darkMode, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 36, ref captionText, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    private static int ToColorRef(Color color) => color.R | color.G << 8 | color.B << 16;

    private static IEnumerable<Control> Traverse(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (var descendant in Traverse(child))
                yield return descendant;
    }

    private static void StyleButton(SimpleButton button)
    {
        var original = button.Appearance.Options.UseBackColor ? button.Appearance.BackColor : Secondary;
        var color = original.ToArgb() == Color.Empty.ToArgb() ? Secondary : original;
        var accent = Color.FromArgb(218, color.R, color.G, color.B);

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
        button.Enter += (_, _) => button.Appearance.BackColor = Color.FromArgb(
            Math.Min(accent.R + 20, 255), Math.Min(accent.G + 20, 255), Math.Min(accent.B + 20, 255));
        button.Leave += (_, _) => button.Appearance.BackColor = accent;
        button.Appearance.BackColor = accent;
        button.Appearance.BorderColor = Color.Transparent;
        button.Appearance.ForeColor = Color.White;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseBorderColor = false;
        button.Appearance.Options.UseForeColor = true;
        button.AppearanceHovered.BackColor = Color.FromArgb(236, Math.Min(color.R + 18, 255), Math.Min(color.G + 18, 255), Math.Min(color.B + 18, 255));
        button.AppearanceHovered.BorderColor = Color.Transparent;
        button.AppearanceHovered.ForeColor = Color.White;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseBorderColor = false;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearancePressed.BackColor = Color.FromArgb(235, color.R, color.G, color.B);
        button.AppearancePressed.BorderColor = Color.Transparent;
        button.AppearancePressed.ForeColor = Color.White;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseBorderColor = false;
        button.AppearancePressed.Options.UseForeColor = true;

        var disabled = Color.FromArgb(145, color.R / 2, color.G / 2, color.B / 2);
        button.AppearanceDisabled.BackColor = disabled;
        button.AppearanceDisabled.BorderColor = Color.Transparent;
        button.AppearanceDisabled.ForeColor = Color.FromArgb(210, 205, 220);
        button.AppearanceDisabled.Options.UseBackColor = true;
        button.AppearanceDisabled.Options.UseBorderColor = false;
        button.AppearanceDisabled.Options.UseForeColor = true;

        ApplyRoundedRegion(button, 14);
    }

    private static void StyleEditor(BaseEdit editor)
    {
        editor.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
        editor.Properties.Appearance.Font = BodyFont;
        editor.Properties.Appearance.Options.UseFont = true;
        editor.Properties.Appearance.BackColor = Surface;
        editor.Properties.Appearance.BorderColor = Color.FromArgb(72, 68, 108);
        editor.Properties.Appearance.ForeColor = Text;
        editor.Properties.Appearance.Options.UseBackColor = true;
        editor.Properties.Appearance.Options.UseBorderColor = true;
        editor.Properties.Appearance.Options.UseForeColor = true;
        editor.Properties.AppearanceFocused.BackColor = Color.FromArgb(39, 35, 66);
        editor.Properties.AppearanceFocused.BorderColor = Primary;
        editor.Properties.AppearanceFocused.ForeColor = Color.White;
        editor.Properties.AppearanceFocused.Font = BodyFont;
        editor.Properties.AppearanceFocused.Options.UseBackColor = true;
        editor.Properties.AppearanceFocused.Options.UseBorderColor = true;
        editor.Properties.AppearanceFocused.Options.UseForeColor = true;
        editor.Properties.AppearanceFocused.Options.UseFont = true;
    }

    private static void StyleGrid(GridControl grid)
    {
        grid.LookAndFeel.UseDefaultLookAndFeel = false;
        grid.LookAndFeel.Style = LookAndFeelStyle.Flat;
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
        view.Appearance.HorzLine.BackColor = Color.FromArgb(54, 51, 77);
        view.Appearance.HorzLine.Options.UseBackColor = true;
        view.Appearance.Empty.BackColor = Background;
        view.Appearance.Empty.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.BackColor = Color.FromArgb(56, 45, 91);
        view.Appearance.HeaderPanel.ForeColor = Color.White;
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
        view.Appearance.FocusedRow.BackColor = Color.FromArgb(83, 57, 130);
        view.Appearance.FocusedRow.ForeColor = Color.White;
        view.Appearance.FocusedRow.Font = BodyFont;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;
        view.Appearance.FocusedRow.Options.UseFont = true;
        view.Appearance.SelectedRow.BackColor = Color.FromArgb(133, 43, 91);
        view.Appearance.SelectedRow.ForeColor = Color.White;
        view.Appearance.SelectedRow.Font = BodyFont;
        view.Appearance.SelectedRow.Options.UseBackColor = true;
        view.Appearance.SelectedRow.Options.UseForeColor = true;
        view.Appearance.SelectedRow.Options.UseFont = true;
        view.Appearance.HotTrackedRow.BackColor = Color.FromArgb(46, 43, 73);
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

    private static void StyleTabs(XtraTabControl tabs)
    {
        tabs.LookAndFeel.UseDefaultLookAndFeel = false;
        tabs.LookAndFeel.Style = LookAndFeelStyle.Flat;
        tabs.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        tabs.BackColor = Background;
        tabs.Appearance.BackColor = Background;
        tabs.Appearance.Options.UseBackColor = true;

        tabs.AppearancePage.Header.BackColor = Color.FromArgb(34, 31, 57);
        tabs.AppearancePage.Header.ForeColor = Color.FromArgb(212, 207, 230);
        tabs.AppearancePage.Header.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
        tabs.AppearancePage.Header.Options.UseBackColor = true;
        tabs.AppearancePage.Header.Options.UseForeColor = true;
        tabs.AppearancePage.Header.Options.UseFont = true;
        tabs.AppearancePage.Header.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        tabs.AppearancePage.Header.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        tabs.AppearancePage.Header.Options.UseTextOptions = true;
        tabs.AppearancePage.HeaderActive.BackColor = Color.FromArgb(83, 57, 130);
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
