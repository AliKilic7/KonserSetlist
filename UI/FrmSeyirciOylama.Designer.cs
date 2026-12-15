using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace KonserSetlist.UI;

partial class FrmSeyirciOylama
{
    private GridControl grid = null!;
    private GridView view = null!;
    private SimpleButton gonder = null!;
    private LabelControl konserBaslik = null!;
    private LabelControl konserDetay = null!;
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

        var backdrop = new KonserArkaPlanPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24)
        };
        var card = new GlassCardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24)
        };

        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 88,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(8),
            Appearance = { BackColor = Color.Transparent }
        };
        header.Appearance.Options.UseBackColor = true;

        konserBaslik = new LabelControl
        {
            Dock = DockStyle.Top,
            Height = 40,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        konserBaslik.Appearance.Options.UseFont = true;
        konserBaslik.Appearance.Options.UseForeColor = true;

        konserDetay = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(198, 201, 220) }
        };
        konserDetay.Appearance.Options.UseFont = true;
        konserDetay.Appearance.Options.UseForeColor = true;
        header.Controls.Add(konserDetay);
        header.Controls.Add(konserBaslik);

        grid = new GridControl { Dock = DockStyle.Fill, MinimumSize = new Size(0, 220) };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsSelection.MultiSelect = true;
        view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsBehavior.Editable = false;

        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            Padding = new Padding(8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent
        };

        secimBilgisi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "0 şarkı seçildi",
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.White }
        };
        secimBilgisi.Appearance.Options.UseForeColor = true;
        secimBilgisi.Appearance.Options.UseFont = true;
        secimBilgisi.ToolTip = "En az bir, konserin belirlediği en fazla şarkı sayısı kadar seçim yapabilirsiniz.";

        gonder = new SimpleButton
        {
            Text = "Oyları Gönder",
            Dock = DockStyle.Right,
            Size = new Size(176, 44),
            Enabled = false,
            Appearance =
            {
                BackColor = Color.FromArgb(191, 48, 111),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            }
        };
        gonder.Appearance.Options.UseBackColor = true;
        gonder.Appearance.Options.UseForeColor = true;
        gonder.Appearance.Options.UseFont = true;
        UiTheme.SetSvgIcon(gonder, "svgimages/arrows/next.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        gonder.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.RightCenter;

        footer.Controls.Add(secimBilgisi);
        footer.Controls.Add(gonder);
        card.Controls.Add(grid);
        card.Controls.Add(footer);
        card.Controls.Add(header);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
    }
}
