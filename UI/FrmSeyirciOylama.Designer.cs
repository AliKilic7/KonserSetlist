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
    private SimpleButton _songAi = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Oylaması";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(720, 560);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);

        // Shared content-page header: step eyebrow, concert as the page title and
        // artist · venue · rule as the description.
        var header = SayfaDuzeni.BaslikBandi("Seyirci · Adım 2 / 2", "Konser yükleniyor…", "Şarkılar hazırlanıyor.", out konserBaslik, out var detail);
        konserDetay = detail!;

        // Page body: the song card fills it. On short windows the body scrolls rather than squeezing
        // the grid; the vote bar below stays pinned to the bottom edge.
        var body = new KonserArkaPlanPanel { Padding = new Padding(48, 24, 48, 24) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 16) };

        var listTitle = SayfaDuzeni.Baslik("Şarkılarını seç", SayfaDuzeni.BolumBasligiYazisi);
        listTitle.Dock = DockStyle.Top;
        listTitle.Height = 40;

        grid = new GridControl { Dock = DockStyle.Fill, MinimumSize = new Size(0, 160) };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsSelection.MultiSelect = true;
        view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsBehavior.Editable = false;

        // Sticky vote bar: selection count on the left, AI help and the primary
        // vote button on the right. Docked to the form, so it is visible at every
        // window size.
        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            Padding = new Padding(48, 16, 48, 16),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.White }
        };
        footer.Appearance.Options.UseBackColor = true;
        var footerRule = new PanelControl { Dock = DockStyle.Top, Height = 1, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.FromArgb(229, 229, 229) } };
        footerRule.Appearance.Options.UseBackColor = true;
        secimBilgisi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "0 şarkı seçildi",
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        secimBilgisi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        secimBilgisi.Appearance.Options.UseTextOptions = true;
        secimBilgisi.ToolTip = "En az bir, konserin belirlediği en fazla şarkı sayısı kadar seçim yapabilirsiniz.";
        _songAi = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Benzer şarkı öner", Dock = DockStyle.Right, Width = 192 });
        UiTheme.SetSvgIcon(_songAi, "svgimages/miscellaneous/ai.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        gonder = SayfaDuzeni.Birincil(new SimpleButton { Text = "Oyları gönder", Dock = DockStyle.Right, Width = 192, Enabled = false });
        UiTheme.SetSvgIcon(gonder, "svgimages/arrows/next.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        var footerGap = new PanelControl { Dock = DockStyle.Right, Width = 8, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        footer.Controls.Add(secimBilgisi);
        footer.Controls.Add(_songAi);
        footer.Controls.Add(footerGap);
        footer.Controls.Add(gonder);
        footer.Controls.Add(footerRule);

        card.Controls.Add(grid);
        card.Controls.Add(listTitle);
        body.Controls.Add(card);
        // Song card keeps at least 32 (padding) + 40 (title) + 160 (grid) px.
        Controls.Add(SayfaDuzeni.KaydirilabilirGovde(body, 232));
        Controls.Add(footer);
        Controls.Add(header);
    }
}
