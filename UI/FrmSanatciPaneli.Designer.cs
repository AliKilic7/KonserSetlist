using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraLayout;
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
    private GridControl biletIslemGrid = null!;
    private GridView biletIslemView = null!;
    private XtraTabControl tabs = null!;
    private MemoEdit output = null!;
    private LabelControl setlistSure = null!;
    private LabelControl oylamaDurumLabel = null!;
    private LabelControl biletDurumu = null!;
    private CheckEdit esitOylarinTamaminiDahilEt = null!;
    private CheckEdit oylamaAcik = null!;
    private LookUpEdit biletKonserSec = null!;
    private LabelControl oyKullanimDegeri = null!, toplamOyDegeri = null!, setlistSayisiDegeri = null!;
    private TextEdit yeniKonserAdi = null!, yeniKonserMekani = null!;
    private DateEdit yeniKonserTarihi = null!;
    private DateEdit yeniOylamaBaslangic = null!, yeniOylamaBitis = null!;
    private DateEdit oylamaBaslangicDuzenle = null!, oylamaBitisDuzenle = null!;
    private SpinEdit yeniKonserLimiti = null!;
    private SimpleButton konserOlustur = null!, oylamaSaatleriKaydet = null!, oylamaSaatleriVazgec = null!;
    private SimpleButton biletGecmisYenile = null!;
    private SimpleButton setlistKesinlestir = null!, sarkiCalindiIsaretle = null!, oylamaQrGoster = null!;
    private SimpleButton yenile = null!, limitKaydet = null!, limitVazgec = null!, ekle = null!, duzenle = null!, sil = null!, optimize = null!, cover = null!, pdf = null!, excel = null!, sifreDegistir = null!, biletCsvAktar = null!, biletCsvSablon = null!, biletIptalCsv = null!;

    private void InitializeComponent()
    {
        Text = "Sanatçı Yönetim Paneli";
        Width = 1240;
        Height = 900;
        // This XtraForm is embedded in FrmGiris beneath its 54px navigation bar.
        // Keep its minimum within the parent viewport at the app's minimum size.
        MinimumSize = new Size(640, 400);
        AutoScaleMode = AutoScaleMode.Font;
        Padding = Padding.Empty;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        Controls.Add(backdrop);

        sifreDegistir = new SimpleButton
        {
            Text = "Şifremi değiştir",
            Dock = DockStyle.Right,
            Width = 180,
            Height = 40,
            Appearance = { BackColor = Color.FromArgb(42, 38, 64), ForeColor = Color.White }
        };
        sifreDegistir.Appearance.Options.UseBackColor = true;
        sifreDegistir.Appearance.Options.UseForeColor = true;
        var headerStrip = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(16, 8, 16, 8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(13, 17, 34) }
        };
        headerStrip.Appearance.Options.UseBackColor = true;
        var headerTitle = new LabelControl
        {
            Text = "Sanatçı / grup yönetimi",
            Dock = DockStyle.Left,
            Width = 320,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(225, 220, 242) }
        };
        headerTitle.Appearance.Options.UseFont = true;
        headerTitle.Appearance.Options.UseForeColor = true;
        headerTitle.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        headerTitle.Appearance.Options.UseTextOptions = true;
        headerStrip.Controls.Add(sifreDegistir);
        headerStrip.Controls.Add(headerTitle);

        tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var setlistPage = new XtraTabPage { Text = "Canlı setlist" };
        var repertuvarPage = new XtraTabPage { Text = "Repertuvar" };
        var biletPage = new XtraTabPage { Text = "Bilet aktarım kapısı" };
        var biletGecmisPage = new XtraTabPage { Text = "Bilet işlem geçmişi" };
        var concertPage = new XtraTabPage { Text = "Konser planla" };
        tabs.TabPages.AddRange([setlistPage, repertuvarPage, biletPage, biletGecmisPage, concertPage]);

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
        yenile = MakeButton("Yenile · 5 sn", new Point(596, 17), 84, Color.FromArgb(42, 38, 64));
        pdf = MakeButton("PDF dışa aktar", new Point(686, 17), 108);
        UiTheme.SetSvgIcon(pdf, "svgimages/export/exporttopdf.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        pdf.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        excel = MakeButton("Excel dışa aktar", new Point(800, 17), 112);
        UiTheme.SetSvgIcon(excel, "svgimages/export/exporttoxlsx.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        excel.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        optimize = MakeButton("AI ile sırala", new Point(918, 17), 166, Color.FromArgb(191, 48, 111));
        UiTheme.SetSvgIcon(optimize, "svgimages/icon%20builder/business_idea.svg", new Size(20, 20), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        optimize.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;

        esitOylarinTamaminiDahilEt = new CheckEdit
        {
            Text = "Eşit oyları dahil et · limit aşılabilir",
            Location = new Point(520, 64),
            Size = new Size(330, 32),
            Enabled = false
        };
        esitOylarinTamaminiDahilEt.Properties.Appearance.ForeColor = Color.White;
        esitOylarinTamaminiDahilEt.Properties.Appearance.Options.UseForeColor = true;
        esitOylarinTamaminiDahilEt.ToolTip = "Açıkken, şarkı limiti sonundaki eşit oy alan tüm şarkılar setliste eklenir. Setlist limiti aşabilir; eşitlik geçmiş konser oylarıyla sıralanır.";
        oylamaAcik = new CheckEdit
        {
            Text = "Oylama açık",
            Location = new Point(840, 64),
            Size = new Size(180, 32),
            Enabled = false
        };
        oylamaAcik.Properties.Appearance.ForeColor = Color.White;
        oylamaAcik.Properties.Appearance.Options.UseForeColor = true;
        oylamaAcik.ToolTip = "Kapalıyken seyirciler yeni oy gönderemez. Daha önce oy kullanan bilet tekrar kullanılamaz.";
        setlistKesinlestir = MakeButton("Setlisti kesinleştir", new Point(840, 48), 188, Color.FromArgb(191, 48, 111));
        setlistKesinlestir.Enabled = false;
        setlistKesinlestir.ToolTip = "Oylamayı kapatır ve sıralamayı bu konser için kalıcı olarak sabitler.";
        oylamaQrGoster = MakeButton("Telefonla oylama QR", new Point(840, 8), 188, Color.FromArgb(42, 38, 64));
        oylamaQrGoster.Enabled = false;
        oylamaQrGoster.ToolTip = "Seyircinin telefondan okutacağı QR kodunu gösterir. QR bilet bilgisi taşımaz; seyirci seri numarasını telefonda girer.";
        sarkiCalindiIsaretle = MakeButton("Şarkı çalındı", new Point(864, 16), 200, Color.FromArgb(42, 38, 64));
        sarkiCalindiIsaretle.Enabled = false;
        sarkiCalindiIsaretle.Visible = false;
        sarkiCalindiIsaretle.ToolTip = "Kesinleşmiş setlistte seçili şarkının çalındı durumunu işaretler veya geri alır.";
        UiTheme.SetSvgIcon(sarkiCalindiIsaretle, "svgimages/diagramicons/check.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        sarkiCalindiIsaretle.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        oylamaBaslangicDuzenle = CreateVotingDateEdit("Başlangıç (yerel saat)");
        oylamaBaslangicDuzenle.Location = new Point(16, 96);
        oylamaBaslangicDuzenle.Size = new Size(240, 32);
        oylamaBaslangicDuzenle.Enabled = false;
        oylamaBitisDuzenle = CreateVotingDateEdit("Bitiş (yerel saat)");
        oylamaBitisDuzenle.Location = new Point(272, 96);
        oylamaBitisDuzenle.Size = new Size(240, 32);
        oylamaBitisDuzenle.Enabled = false;
        oylamaSaatleriKaydet = MakeButton("Saatleri kaydet", new Point(528, 96), 150, Color.FromArgb(42, 38, 64));
        oylamaSaatleriKaydet.Enabled = false;
        oylamaSaatleriVazgec = MakeButton("Vazgeç", new Point(688, 96), 96);
        oylamaSaatleriVazgec.Enabled = false;
        oylamaDurumLabel = new LabelControl
        {
            Text = "Oylama durumu",
            Location = new Point(792, 96),
            Size = new Size(280, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(210, 213, 230) }
        };
        oylamaDurumLabel.Appearance.Options.UseFont = true;
        oylamaDurumLabel.Appearance.Options.UseForeColor = true;
        oylamaDurumLabel.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        oylamaDurumLabel.Appearance.Options.UseTextOptions = true;
        var oyKullanimKarti = CreateMetricCard("OY KULLANAN BİLET", out oyKullanimDegeri, new Point(20, 61), 145);
        var toplamOyKarti = CreateMetricCard("TOPLAM OY", out toplamOyDegeri, new Point(175, 61), 145);
        var setlistKarti = CreateMetricCard("SETLİST", out setlistSayisiDegeri, new Point(330, 61), 170);
        grid = new GridControl { Dock = DockStyle.Fill, MinimumSize = new Size(0, 220) };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsBehavior.Editable = true;
        view.OptionsBehavior.EditorShowMode = DevExpress.Utils.EditorShowMode.MouseDown;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsView.ShowIndicator = false;
        view.Columns.Clear();
        output = new MemoEdit { Dock = DockStyle.Fill, MinimumSize = new Size(0, 140) };
        output.Properties.ReadOnly = true;
        output.Properties.ScrollBars = ScrollBars.Vertical;
        output.Visible = false;
        setlistSure = new LabelControl
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 28),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.White }
        };
        setlistSure.Appearance.Options.UseForeColor = true;
        setlistSure.Appearance.Options.UseFont = true;

        var setlistToolbar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 62,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(8),
            Appearance = { BackColor = Color.Transparent }
        };
        setlistToolbar.Appearance.Options.UseBackColor = true;
        konserSec.Location = new Point(16, 8);
        limitLabel.Location = new Point(296, 16);
        limit.Location = new Point(360, 8);
        limitKaydet.Location = new Point(432, 8);
        limitVazgec.Location = new Point(512, 8);
        yenile.Location = new Point(592, 8);
        pdf.Location = new Point(680, 8);
        excel.Location = new Point(792, 8);
        optimize.Location = new Point(912, 8);
        setlistToolbar.Controls.AddRange([konserSec, limitLabel, limit, limitKaydet, limitVazgec, yenile, pdf, excel, optimize]);

        var setlistMetrics = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 144,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(8),
            Appearance = { BackColor = Color.Transparent }
        };
        setlistMetrics.Appearance.Options.UseBackColor = true;
        oyKullanimKarti.Location = new Point(16, 8);
        toplamOyKarti.Location = new Point(176, 8);
        setlistKarti.Location = new Point(336, 8);
        esitOylarinTamaminiDahilEt.Location = new Point(520, 16);
        oylamaAcik.Location = new Point(520, 48);
        setlistKesinlestir.Location = new Point(840, 48);
        oylamaQrGoster.Location = new Point(840, 8);
        sarkiCalindiIsaretle.Location = new Point(864, 16);
        setlistMetrics.Controls.AddRange([oyKullanimKarti, toplamOyKarti, setlistKarti, esitOylarinTamaminiDahilEt, oylamaAcik,
            setlistKesinlestir, oylamaQrGoster, sarkiCalindiIsaretle, oylamaBaslangicDuzenle, oylamaBitisDuzenle, oylamaSaatleriKaydet, oylamaSaatleriVazgec, oylamaDurumLabel]);

        var setlistLayout = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(16, 8, 16, 16),
            Appearance = { BackColor = Color.Transparent }
        };
        setlistLayout.Appearance.Options.UseBackColor = true;
        setlistPage.Controls.Add(setlistLayout);
        setlistLayout.Controls.Add(grid);
        setlistLayout.Controls.Add(setlistSure);
        setlistLayout.Controls.Add(output);
        grid.Dock = DockStyle.Fill;
        setlistSure.Dock = DockStyle.Bottom;
        setlistSure.Height = 32;
        output.Dock = DockStyle.Bottom;
        output.Height = 196;
        setlistPage.Controls.Add(setlistMetrics);
        setlistPage.Controls.Add(setlistToolbar);

        var ticketTitle = new LabelControl
        {
            Text = "Bilet aktarım kapısı",
            Location = new Point(26, 34),
            Size = new Size(650, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        ticketTitle.Appearance.Options.UseFont = true;
        ticketTitle.Appearance.Options.UseForeColor = true;
        var ticketInstructions = new LabelControl
        {
            Text = "Bilet sağlayıcından aldığın CSV dosyasını seçili konsere güvenli biçimde aktar. Önce dosya denetlenir ve önizlenir; sen onaylamadan veritabanına kayıt yapılmaz.",
            Location = new Point(30, 88),
            Size = new Size(990, 54),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(220, 225, 239) }
        };
        ticketInstructions.Appearance.Options.UseFont = true;
        ticketInstructions.Appearance.Options.UseForeColor = true;
        var ticketConcertLabel = new LabelControl
        {
            Text = "Biletleri bağlayacağın konser",
            Location = new Point(30, 170),
            Size = new Size(260, 24),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.White }
        };
        ticketConcertLabel.Appearance.Options.UseFont = true;
        ticketConcertLabel.Appearance.Options.UseForeColor = true;
        biletKonserSec = new LookUpEdit { Location = new Point(30, 200), Width = 360, Enabled = false };
        biletKonserSec.Properties.DisplayMember = "KonserAdi";
        biletKonserSec.Properties.ValueMember = "Id";
        biletKonserSec.Properties.NullText = "Önce konser seçin";

        biletCsvSablon = MakeButton("CSV şablonu indir", new Point(30, 260), 190, Color.FromArgb(42, 38, 64));
        UiTheme.SetSvgIcon(biletCsvSablon, "svgimages/export/exporttocsv.svg", new Size(20, 20), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        biletCsvSablon.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        biletCsvAktar = MakeButton("Bilet CSV dosyası yükle", new Point(238, 260), 230, Color.FromArgb(191, 48, 111));
        UiTheme.SetSvgIcon(biletCsvAktar, "svgimages/scheduling/import.svg", new Size(20, 20), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        biletCsvAktar.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        biletIptalCsv = MakeButton("İptal / iade CSV uygula", new Point(486, 260), 220, Color.FromArgb(112, 48, 65));
        UiTheme.SetSvgIcon(biletIptalCsv, "svgimages/xaf/action_localizationimport.svg", new Size(20, 20), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        biletIptalCsv.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        biletDurumu = new LabelControl
        {
            Location = new Point(30, 330),
            Size = new Size(990, 32),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.White }
        };
        biletDurumu.Appearance.Options.UseForeColor = true;
        biletDurumu.Appearance.Options.UseFont = true;
        var ticketNote = new LabelControl
        {
            Text = "CSV biçimi: SeriNo başlıklı tek sütun. En fazla 10.000 bilet / 2 MB. Aktarım yalnızca sağlayıcının yetkili dışa aktarım dosyalarıyla yapılmalıdır.",
            Location = new Point(30, 382),
            Size = new Size(990, 50),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(191, 183, 210) }
        };
        ticketNote.Appearance.Options.UseForeColor = true;
        ticketNote.Appearance.Options.UseFont = true;
        var ticketBackdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var ticketCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        ticketCard.Controls.AddRange([ticketTitle, ticketInstructions, ticketConcertLabel, biletKonserSec, biletCsvSablon, biletCsvAktar, biletIptalCsv, biletDurumu, ticketNote]);
        ticketBackdrop.Controls.Add(ticketCard);
        biletPage.Controls.Add(ticketBackdrop);

        var historyBackdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var historyCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var historyTitle = new LabelControl
        {
            Text = "Bilet işlem geçmişi",
            Dock = DockStyle.Top,
            Height = 48,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        historyTitle.Appearance.Options.UseFont = true;
        historyTitle.Appearance.Options.UseForeColor = true;
        var historyInstructions = new LabelControl
        {
            Text = "Seçili konser için son 100 CSV aktarımını ve iptal/iade işlemini görüntüle. Seri numaraları bu geçmişte saklanmaz.",
            Dock = DockStyle.Top,
            Height = 40,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(210, 213, 230) }
        };
        historyInstructions.Appearance.Options.UseFont = true;
        historyInstructions.Appearance.Options.UseForeColor = true;
        var historyToolbar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(0, 8, 0, 8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.Transparent }
        };
        historyToolbar.Appearance.Options.UseBackColor = true;
        biletGecmisYenile = MakeButton("Geçmişi yenile", Point.Empty, 152, Color.FromArgb(42, 38, 64));
        biletGecmisYenile.Dock = DockStyle.Right;
        historyToolbar.Controls.Add(biletGecmisYenile);
        biletIslemGrid = new GridControl { Name = "biletIslemGrid", Dock = DockStyle.Fill, MinimumSize = new Size(0, 220) };
        biletIslemView = new GridView();
        biletIslemGrid.MainView = biletIslemView;
        biletIslemGrid.ViewCollection.Add(biletIslemView);
        biletIslemView.OptionsView.ShowGroupPanel = false;
        biletIslemView.OptionsView.EnableAppearanceEvenRow = true;
        biletIslemView.OptionsView.ShowIndicator = false;
        biletIslemView.OptionsView.ColumnAutoWidth = true;
        biletIslemView.OptionsBehavior.Editable = false;
        historyCard.Controls.Add(biletIslemGrid);
        historyCard.Controls.Add(historyToolbar);
        historyCard.Controls.Add(historyInstructions);
        historyCard.Controls.Add(historyTitle);
        historyBackdrop.Controls.Add(historyCard);
        biletGecmisPage.Controls.Add(historyBackdrop);

        var concertBackdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var concertCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var concertHeading = new LabelControl
        {
            Text = "Yeni konser planla",
            Dock = DockStyle.Top,
            Height = 48,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        concertHeading.Appearance.Options.UseFont = true;
        concertHeading.Appearance.Options.UseForeColor = true;
        var concertInstructions = new LabelControl
        {
            Text = "Etkinlik bilgilerini kaydet. Oylama saatleri isteğe bağlıdır; girilirse bu bilgisayarın yerel saatine göre uygulanır. Biletleri sonra CSV ile ekleyebilirsin.",
            Dock = DockStyle.Top,
            Height = 40,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(210, 213, 230) }
        };
        concertInstructions.Appearance.Options.UseFont = true;
        concertInstructions.Appearance.Options.UseForeColor = true;

        yeniKonserAdi = new TextEdit();
        yeniKonserAdi.Properties.NullValuePrompt = "Örnek: Yaz Konseri";
        yeniKonserMekani = new TextEdit();
        yeniKonserMekani.Properties.NullValuePrompt = "Örnek: KüçükÇiftlik Park";
        yeniKonserTarihi = new DateEdit { EditValue = DateTime.Today.AddDays(30) };
        yeniKonserTarihi.Properties.Mask.EditMask = "dd.MM.yyyy";
        yeniKonserTarihi.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        yeniKonserTarihi.Properties.EditFormat.FormatString = "dd.MM.yyyy";
        yeniOylamaBaslangic = CreateVotingDateEdit("Başlangıç (yerel saat)");
        yeniOylamaBitis = CreateVotingDateEdit("Bitiş (yerel saat)");
        yeniKonserLimiti = new SpinEdit { EditValue = 15 };
        yeniKonserLimiti.Properties.MinValue = 1;
        yeniKonserLimiti.Properties.MaxValue = 50;
        konserOlustur = MakeButton("Konseri oluştur", Point.Empty, 180, Color.FromArgb(191, 48, 111));
        konserOlustur.Height = 46;

        var concertLayout = new LayoutControl
        {
            Dock = DockStyle.Fill,
            Root = new LayoutControlGroup()
        };
        concertLayout.Root.Padding = new DevExpress.XtraLayout.Utils.Padding(0);
        concertLayout.Root.GroupBordersVisible = false;
        concertLayout.Controls.AddRange([yeniKonserAdi, yeniKonserMekani, yeniKonserTarihi, yeniOylamaBaslangic, yeniOylamaBitis, yeniKonserLimiti, konserOlustur]);
        AddConcertLayoutItem(concertLayout.Root, "Konser adı", yeniKonserAdi);
        AddConcertLayoutItem(concertLayout.Root, "Mekan", yeniKonserMekani);
        AddConcertLayoutItem(concertLayout.Root, "Tarih", yeniKonserTarihi);
        AddConcertLayoutItem(concertLayout.Root, "Oylama başlangıcı · isteğe bağlı", yeniOylamaBaslangic);
        AddConcertLayoutItem(concertLayout.Root, "Oylama bitişi · isteğe bağlı", yeniOylamaBitis);
        AddConcertLayoutItem(concertLayout.Root, "Setlist şarkı limiti · 1–50", yeniKonserLimiti);
        AddConcertLayoutItem(concertLayout.Root, string.Empty, konserOlustur, textVisible: false);
        concertCard.Controls.Add(concertLayout);
        concertCard.Controls.Add(concertInstructions);
        concertCard.Controls.Add(concertHeading);
        concertBackdrop.Controls.Add(concertCard);
        concertPage.Controls.Add(concertBackdrop);

        ekle = MakeButton("Şarkı / Cover ekle", Point.Empty, 170, Color.FromArgb(42, 38, 64));
        UiTheme.SetSvgIcon(ekle, "svgimages/actions/new.svg", new Size(20, 20), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        ekle.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        duzenle = MakeButton("Seçileni düzenle", Point.Empty, 130);
        sil = MakeButton("Seçileni sil", Point.Empty, 130);
        cover = MakeButton("AI cover önerisi al", Point.Empty, 170, Color.FromArgb(191, 48, 111));
        UiTheme.SetSvgIcon(cover, "svgimages/icon%20builder/business_idea.svg", new Size(20, 20), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        cover.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        repertuvarGrid = new GridControl { Name = "repertuvarGrid", Dock = DockStyle.Fill, MinimumSize = new Size(0, 240) };
        repertuvarView = new GridView();
        repertuvarGrid.MainView = repertuvarView;
        repertuvarGrid.ViewCollection.Add(repertuvarView);
        repertuvarView.OptionsView.ShowGroupPanel = false;
        repertuvarView.OptionsView.EnableAppearanceEvenRow = true;
        repertuvarView.OptionsBehavior.Editable = false;
        repertuvarView.OptionsView.ColumnAutoWidth = true;
        repertuvarView.OptionsView.ShowIndicator = false;
        var repertuvarToolbar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 62,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(8),
            Appearance = { BackColor = Color.Transparent }
        };
        repertuvarToolbar.Appearance.Options.UseBackColor = true;
        ekle.Location = new Point(16, 8);
        duzenle.Location = new Point(200, 8);
        sil.Location = new Point(344, 8);
        cover.Location = new Point(488, 8);
        repertuvarToolbar.Controls.AddRange([ekle, duzenle, sil, cover]);
        var repertuvarLayout = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(16, 8, 16, 16),
            Appearance = { BackColor = Color.Transparent }
        };
        repertuvarLayout.Appearance.Options.UseBackColor = true;
        repertuvarLayout.Controls.Add(repertuvarGrid);
        repertuvarPage.Controls.Add(repertuvarLayout);
        repertuvarPage.Controls.Add(repertuvarToolbar);

        UiTheme.Apply(tabs);
        UiTheme.Apply(setlistPage);
        UiTheme.Apply(repertuvarPage);
        UiTheme.Apply(biletPage);
        UiTheme.Apply(biletGecmisPage);
        UiTheme.Apply(concertPage);
        Controls.Add(tabs);
        Controls.Add(headerStrip);
        headerStrip.BringToFront();
        backdrop.SendToBack();
    }

    private static DateEdit CreateVotingDateEdit(string prompt)
    {
        var edit = new DateEdit();
        edit.Properties.NullValuePrompt = prompt;
        edit.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
        edit.Properties.Mask.EditMask = "dd.MM.yyyy HH:mm";
        edit.Properties.Mask.UseMaskAsDisplayFormat = true;
        edit.Properties.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
        edit.Properties.EditFormat.FormatString = "dd.MM.yyyy HH:mm";
        return edit;
    }

    private static void AddConcertLayoutItem(LayoutControlGroup root, string caption, Control control, bool textVisible = true)
    {
        var item = root.AddItem(caption, control);
        item.TextVisible = textVisible;
        item.TextLocation = DevExpress.Utils.Locations.Top;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 8, 8);
        item.MinSize = new Size(0, 64);
        item.SizeConstraintsType = SizeConstraintsType.Custom;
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

    private static PanelControl CreateMetricCard(string title, out LabelControl valueLabel, Point location, int width)
    {
        var card = new PanelControl
        {
            Location = location,
            Size = new Size(width, 52),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(31, 34, 56) }
        };
        card.Appearance.Options.UseBackColor = true;
        var accent = new PanelControl
        {
            Location = new Point(8, 8),
            Size = new Size(3, 36),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(191, 48, 111) }
        };
        accent.Appearance.Options.UseBackColor = true;
        var caption = new LabelControl
        {
            Text = title,
            Location = new Point(19, 5),
            Size = new Size(width - 25, 15),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = Color.FromArgb(178, 177, 200) }
        };
        caption.Appearance.Options.UseFont = true;
        caption.Appearance.Options.UseForeColor = true;
        valueLabel = new LabelControl
        {
            Text = "—",
            Location = new Point(19, 21),
            Size = new Size(width - 25, 26),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 16F, FontStyle.Bold), ForeColor = Color.White }
        };
        valueLabel.Appearance.Options.UseFont = true;
        valueLabel.Appearance.Options.UseForeColor = true;
        card.Controls.AddRange([accent, caption, valueLabel]);
        return card;
    }
}
