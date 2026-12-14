using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

partial class FrmSanatciPaneli
{
    private LookUpEdit konserSec = null!;
    private SpinEdit limit = null!;
    private GridControl grid = null!;
    private GridView view = null!;
    private GridControl repertuvarGrid = null!;
    private GridView repertuvarView = null!;
    private XtraTabControl tabs = null!;
    private MemoEdit output = null!;
    private LabelControl setlistSure = null!;
    private LabelControl biletDurumu = null!;
    private SimpleButton yenile = null!, limitKaydet = null!, limitVazgec = null!, ekle = null!, duzenle = null!, sil = null!, optimize = null!, cover = null!, pdf = null!, excel = null!, sifreDegistir = null!, biletCsvAktar = null!, biletCsvSablon = null!, biletIptalCsv = null!;

    private void InitializeComponent()
    {
        Text = "Sanatçı Yönetim Paneli";
        Width = 1240;
        Height = 900;
        MinimumSize = new Size(1160, 820);
        AutoScaleMode = AutoScaleMode.Font;
        Padding = new Padding(0, 48, 0, 0);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        Controls.Add(backdrop);

        sifreDegistir = new SimpleButton
        {
            Text = "Şifremi değiştir",
            Location = new Point(915, 8),
            Width = 160,
            Height = 32,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Appearance = { BackColor = Color.FromArgb(73, 59, 128), ForeColor = Color.White }
        };
        sifreDegistir.Appearance.Options.UseBackColor = true;
        sifreDegistir.Appearance.Options.UseForeColor = true;
        Controls.Add(sifreDegistir);

        tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var setlistPage = new XtraTabPage { Text = "Canlı setlist" };
        var repertuvarPage = new XtraTabPage { Text = "Repertuvar" };
        tabs.TabPages.AddRange([setlistPage, repertuvarPage]);

        konserSec = new LookUpEdit { Location = new Point(20, 18), Width = 270 };
        konserSec.Properties.DisplayMember = "KonserAdi";
        konserSec.Properties.ValueMember = "Id";
        konserSec.Properties.NullText = "Konser seçin";
        var limitLabel = new LabelControl { Text = "Şarkı limiti", Location = new Point(300, 25), Appearance = { ForeColor = Color.White } };
        limitLabel.Appearance.Options.UseForeColor = true;
        limit = new SpinEdit { Location = new Point(365, 18), Width = 65, Enabled = false };
        limit.Properties.MinValue = 1;
        limit.Properties.MaxValue = 50;
        limit.Value = 15;

        limitKaydet = MakeButton("Kaydet", new Point(440, 17), 72);
        limitVazgec = MakeButton("Vazgeç", new Point(518, 17), 72);
        limitKaydet.Enabled = false;
        limitVazgec.Enabled = false;
        yenile = MakeButton("Yenile (5 sn)", new Point(596, 17), 84, Color.FromArgb(73, 59, 128));
        pdf = MakeButton("PDF dışa aktar", new Point(686, 17), 108);
        excel = MakeButton("Excel dışa aktar", new Point(800, 17), 112);
        optimize = MakeButton("AI ile sırala", new Point(918, 17), 166, Color.FromArgb(191, 48, 111));

        biletCsvAktar = MakeButton("Bilet CSV aktar", new Point(20, 62), 140, Color.FromArgb(73, 59, 128));
        biletCsvSablon = MakeButton("CSV şablonu kaydet", new Point(168, 62), 170);
        biletIptalCsv = MakeButton("İptal/iade CSV uygula", new Point(346, 62), 160, Color.FromArgb(112, 48, 65));
        biletDurumu = new LabelControl
        {
            Location = new Point(510, 70),
            Size = new Size(536, 24),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.White }
        };
        biletDurumu.Appearance.Options.UseForeColor = true;
        biletDurumu.Appearance.Options.UseFont = true;

        grid = new GridControl { Location = new Point(20, 108), Size = new Size(1055, 347), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsBehavior.Editable = false;
        output = new MemoEdit { Location = new Point(20, 470), Size = new Size(1055, 220) };
        output.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        output.Properties.ReadOnly = true;
        setlistSure = new LabelControl
        {
            Location = new Point(22, 459),
            Size = new Size(1000, 20),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.White }
        };
        setlistSure.Appearance.Options.UseForeColor = true;
        setlistSure.Appearance.Options.UseFont = true;
        output.Location = new Point(20, 486);
        output.Height = 204;
        setlistPage.Controls.AddRange([konserSec, limitLabel, limit, limitKaydet, limitVazgec, yenile, pdf, excel, optimize, biletCsvAktar, biletCsvSablon, biletIptalCsv, biletDurumu, grid, setlistSure, output]);

        ekle = MakeButton("Şarkı / Cover ekle", new Point(20, 18), 170, Color.FromArgb(73, 59, 128));
        duzenle = MakeButton("Seçileni düzenle", new Point(205, 18), 130);
        sil = MakeButton("Seçileni sil", new Point(350, 18), 130);
        cover = MakeButton("AI cover önerisi al", new Point(495, 18), 170, Color.FromArgb(191, 48, 111));
        repertuvarGrid = new GridControl { Name = "repertuvarGrid", Location = new Point(20, 65), Size = new Size(1055, 600), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        repertuvarView = new GridView();
        repertuvarGrid.MainView = repertuvarView;
        repertuvarGrid.ViewCollection.Add(repertuvarView);
        repertuvarView.OptionsView.ShowGroupPanel = false;
        repertuvarView.OptionsView.EnableAppearanceEvenRow = true;
        repertuvarView.OptionsBehavior.Editable = false;
        repertuvarPage.Controls.AddRange([ekle, duzenle, sil, cover, repertuvarGrid]);

        UiTheme.Apply(tabs);
        UiTheme.Apply(setlistPage);
        UiTheme.Apply(repertuvarPage);
        Controls.Add(tabs);
        backdrop.SendToBack();
    }

    private static SimpleButton MakeButton(string text, Point location, int width, Color? backColor = null)
    {
        var button = new SimpleButton { Text = text, Location = location, Width = width, Height = 38 };
        if (backColor.HasValue)
        {
            button.Appearance.BackColor = backColor.Value;
            button.Appearance.ForeColor = Color.White;
            button.Appearance.Options.UseBackColor = true;
            button.Appearance.Options.UseForeColor = true;
        }
        return button;
    }
}
