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
        Width = 900;
        Height = 650;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(20) };
        var card = new GlassCardPanel
        {
            Dock = DockStyle.Fill
        };

        bilgi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Color.White }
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
            Text = "Oyları Gönder  →",
            Dock = DockStyle.Right,
            Size = new Size(180, 38),
            Enabled = false,
            Appearance = { BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White, Font = new Font("Segoe UI", 10, FontStyle.Bold) }
        };
        gonder.Appearance.Options.UseBackColor = true;
        gonder.Appearance.Options.UseForeColor = true;
        gonder.Appearance.Options.UseFont = true;

        var footer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 4, 0, 0), BackColor = Color.Transparent };
        footer.Controls.Add(secimBilgisi);
        footer.Controls.Add(gonder);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(18)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.Controls.Add(bilgi, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(footer, 0, 2);
        card.Controls.Add(layout);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
    }
}
