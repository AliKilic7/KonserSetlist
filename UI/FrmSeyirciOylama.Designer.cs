using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace KonserSetlist.UI;

partial class FrmSeyirciOylama
{
    private GridControl grid = null!;
    private GridView view = null!;
    private SimpleButton gonder = null!;
    private LabelControl bilgi = null!;
    private LabelControl secimBilgisi = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Oylaması";
        ClientSize = new Size(900, 650);
        MinimumSize = new Size(860, 580);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var card = new GlassCardPanel
        {
            Dock = DockStyle.Fill
        };

        bilgi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.White }
        };
        bilgi.Appearance.Options.UseForeColor = true;

        grid = new GridControl
        {
            Dock = DockStyle.Fill
        };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsSelection.MultiSelect = true;
        view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsBehavior.Editable = false;

        secimBilgisi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "0 şarkı seçildi",
            Appearance = { Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.White }
        };
        secimBilgisi.Appearance.Options.UseForeColor = true;
        secimBilgisi.Appearance.Options.UseFont = true;

        gonder = new SimpleButton
        {
            Text = "Oyları Gönder",
            Dock = DockStyle.Right,
            Size = new Size(180, 38),
            Enabled = false,
            Appearance = { BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White, Font = new Font("Segoe UI", 10, FontStyle.Bold) }
        };
        gonder.Appearance.Options.UseBackColor = true;
        gonder.Appearance.Options.UseForeColor = true;
        gonder.Appearance.Options.UseFont = true;
        UiTheme.SetSvgIcon(gonder, "svgimages/arrows/next.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        gonder.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.RightCenter;

        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            Padding = new Padding(8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent
        };
        footer.Controls.Add(secimBilgisi);
        footer.Controls.Add(gonder);
        secimBilgisi.Dock = DockStyle.Fill;
        gonder.Dock = DockStyle.Right;
        grid.Dock = DockStyle.Fill;
        bilgi.Dock = DockStyle.Top;
        bilgi.Height = 64;
        card.Padding = new Padding(24);
        card.Controls.Add(grid);
        card.Controls.Add(footer);
        card.Controls.Add(bilgi);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
    }
}
