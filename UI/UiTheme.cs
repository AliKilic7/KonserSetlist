using System.Drawing.Drawing2D;
using DevExpress.LookAndFeel;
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

    public static void Apply(Control root)
    {
        foreach (Control control in Traverse(root))
        {
            if (control is SimpleButton button) StyleButton(button);
            if (control is BaseEdit editor) StyleEditor(editor);
            if (control is GridControl grid) StyleGrid(grid);
            if (control is XtraTabControl tabs) StyleTabs(tabs);
            if (control is MemoEdit memo) StyleMemo(memo);
        }
    }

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
        editor.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        editor.Properties.Appearance.BackColor = Surface;
        editor.Properties.Appearance.ForeColor = Text;
        editor.Properties.Appearance.Options.UseBackColor = true;
        editor.Properties.Appearance.Options.UseForeColor = true;
        editor.Properties.AppearanceFocused.BackColor = Color.FromArgb(39, 35, 66);
        editor.Properties.AppearanceFocused.ForeColor = Color.White;
        editor.Properties.AppearanceFocused.Options.UseBackColor = true;
        editor.Properties.AppearanceFocused.Options.UseForeColor = true;
    }

    private static void StyleGrid(GridControl grid)
    {
        grid.LookAndFeel.UseDefaultLookAndFeel = false;
        grid.LookAndFeel.Style = LookAndFeelStyle.Flat;
        grid.BackColor = Background;
        if (grid.MainView is not GridView view) return;

        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False;
        view.OptionsView.ShowHorizontalLines = DevExpress.Utils.DefaultBoolean.True;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.FocusRectStyle = DrawFocusRectStyle.None;
        view.Appearance.HorzLine.BackColor = Color.FromArgb(54, 51, 77);
        view.Appearance.HorzLine.Options.UseBackColor = true;
        view.Appearance.Empty.BackColor = Background;
        view.Appearance.Empty.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.BackColor = Color.FromArgb(56, 45, 91);
        view.Appearance.HeaderPanel.ForeColor = Color.White;
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.Row.BackColor = Surface;
        view.Appearance.Row.ForeColor = Text;
        view.Appearance.Row.Options.UseBackColor = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.EvenRow.BackColor = SurfaceAlternate;
        view.Appearance.EvenRow.ForeColor = Text;
        view.Appearance.EvenRow.Options.UseBackColor = true;
        view.Appearance.EvenRow.Options.UseForeColor = true;
        view.Appearance.FocusedRow.BackColor = Color.FromArgb(83, 57, 130);
        view.Appearance.FocusedRow.ForeColor = Color.White;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;
        view.Appearance.SelectedRow.BackColor = Color.FromArgb(133, 43, 91);
        view.Appearance.SelectedRow.ForeColor = Color.White;
        view.Appearance.SelectedRow.Options.UseBackColor = true;
        view.Appearance.SelectedRow.Options.UseForeColor = true;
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
        tabs.AppearancePage.Header.Options.UseBackColor = true;
        tabs.AppearancePage.Header.Options.UseForeColor = true;
        tabs.AppearancePage.HeaderActive.BackColor = Color.FromArgb(83, 57, 130);
        tabs.AppearancePage.HeaderActive.ForeColor = Color.White;
        tabs.AppearancePage.HeaderActive.Options.UseBackColor = true;
        tabs.AppearancePage.HeaderActive.Options.UseForeColor = true;
        tabs.AppearancePage.PageClient.BackColor = Background;
        tabs.AppearancePage.PageClient.Options.UseBackColor = true;

        foreach (XtraTabPage page in tabs.TabPages)
        {
            page.LookAndFeel.UseDefaultLookAndFeel = false;
            page.LookAndFeel.Style = LookAndFeelStyle.Flat;
            page.Appearance.PageClient.BackColor = Background;
            page.Appearance.PageClient.Options.UseBackColor = true;
            page.Appearance.PageClient.ForeColor = Text;
            page.Appearance.PageClient.Options.UseForeColor = true;
        }
    }

    private static void StyleMemo(MemoEdit memo)
    {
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
            using var path = new GraphicsPath();
            var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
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
        control.Disposed += (_, _) => control.Region?.Dispose();
    }
}
