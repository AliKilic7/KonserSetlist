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
    private GridControl biletIslemGrid = null!;
    private GridView biletIslemView = null!;
    private XtraTabControl tabs = null!;
    private LabelControl panelBasligi = null!;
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
    private SimpleButton yenile = null!, limitKaydet = null!, limitVazgec = null!, ekle = null!, duzenle = null!, sil = null!, optimize = null!, setlistAjani = null!, cover = null!, pdf = null!, excel = null!, sifreDegistir = null!, biletCsvAktar = null!, biletCsvSablon = null!, biletIptalCsv = null!;

    private void InitializeComponent()
    {
        Text = "Sanatçı Yönetim Paneli";
        ClientSize = new Size(1240, 800);
        // Embedded in FrmGiris; the shared header band and the responsive
        // toolbars keep everything reachable down to the shell's minimum size.
        MinimumSize = new Size(640, 400);
        AutoScaleMode = AutoScaleMode.Font;
        Padding = Padding.Empty;
        StartPosition = FormStartPosition.CenterParent;

        sifreDegistir = new SimpleButton { Text = "Şifremi değiştir", Width = 176 };
        SayfaDuzeni.Ikincil(sifreDegistir);
        UiTheme.SetSvgIcon(sifreDegistir, "svgimages/icon%20builder/security_key.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        var header = SayfaDuzeni.BaslikBandi("Sanatçı paneli", "Sanatçı / grup yönetimi",
            "Canlı setlisti izle, repertuvarını düzenle, biletleri aktar ve yeni konser planla.", out panelBasligi, out _, sifreDegistir);

        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(48, 16, 48, 24) };
        tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var setlistPage = new XtraTabPage { Text = "Canlı setlist", Padding = new Padding(0, 16, 0, 0) };
        var repertuvarPage = new XtraTabPage { Text = "Repertuvar", Padding = new Padding(0, 16, 0, 0) };
        var biletPage = new XtraTabPage { Text = "Bilet aktarım kapısı", Padding = new Padding(0, 16, 0, 0) };
        var biletGecmisPage = new XtraTabPage { Text = "Bilet işlem geçmişi", Padding = new Padding(0, 16, 0, 0) };
        var concertPage = new XtraTabPage { Text = "Konser planla", Padding = new Padding(0, 16, 0, 0) };
        tabs.TabPages.AddRange([setlistPage, repertuvarPage, biletPage, biletGecmisPage, concertPage]);

        // ── Canlı setlist ────────────────────────────────────────────────
        konserSec = new LookUpEdit { Width = 280 };
        konserSec.Properties.DisplayMember = "KonserAdi";
        konserSec.Properties.ValueMember = "Id";
        konserSec.Properties.NullText = "Konser seçin";
        var limitLabel = SayfaDuzeni.Etiket("Şarkı limiti", SayfaDuzeni.AlanEtiketiYazisi, Color.FromArgb(20, 20, 20), 20);
        limitLabel.Width = 88;
        limit = new SpinEdit { Width = 72, Enabled = false };
        limit.Properties.MinValue = 1;
        limit.Properties.MaxValue = 50;
        limit.Value = 15;
        limitKaydet = MakeButton("Kaydet", 88);
        limitVazgec = MakeButton("Vazgeç", 88);
        limitKaydet.Enabled = false;
        limitVazgec.Enabled = false;
        yenile = MakeButton("Yenile · 5 sn", 136);
        UiTheme.SetSvgIcon(yenile, "svgimages/icon%20builder/actions_refresh.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        pdf = MakeButton("PDF", 96);
        UiTheme.SetSvgIcon(pdf, "svgimages/export/exporttopdf.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        pdf.ToolTip = "Setlisti PDF olarak dışa aktar";
        excel = MakeButton("Excel", 104);
        UiTheme.SetSvgIcon(excel, "svgimages/export/exporttoxlsx.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        excel.ToolTip = "Setlisti Excel olarak dışa aktar";
        oylamaQrGoster = MakeButton("Telefonla oylama QR", 192);
        UiTheme.SetSvgIcon(oylamaQrGoster, "svgimages/content/barcode.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        oylamaQrGoster.Enabled = false;
        oylamaQrGoster.ToolTip = "Seyircinin telefondan okutacağı QR kodunu gösterir. QR bilet bilgisi taşımaz; seyirci seri numarasını telefonda girer.";
        var setlistToolbar = SayfaDuzeni.AracCubugu([konserSec, limitLabel, limit, limitKaydet, limitVazgec], [oylamaQrGoster, yenile, pdf, excel]);

        var oyKullanimKarti = CreateMetricCard("OY KULLANAN BİLET", out oyKullanimDegeri);
        var toplamOyKarti = CreateMetricCard("TOPLAM OY", out toplamOyDegeri);
        var setlistKarti = CreateMetricCard("SETLİST", out setlistSayisiDegeri);
        optimize = MakeButton("AI ile sırala", 160, primary: false);
        UiTheme.SetSvgIcon(optimize, "svgimages/icon%20builder/business_idea.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        setlistAjani = MakeButton("Setlist ajanı", 160, primary: false);
        UiTheme.SetSvgIcon(setlistAjani, "svgimages/miscellaneous/ai.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        setlistAjani.ToolTip = "AI ajanı oyları ve repertuvarı okuyup limit içinde, sahne sırasıyla bir setlist taslağı hazırlar. Taslak setlisti değiştirmez.";
        setlistKesinlestir = MakeButton("Setlisti kesinleştir", 200, primary: true);
        setlistKesinlestir.Enabled = false;
        setlistKesinlestir.ToolTip = "Oylamayı kapatır ve sıralamayı bu konser için kalıcı olarak sabitler.";
        sarkiCalindiIsaretle = MakeButton("Şarkı çalındı", 176);
        sarkiCalindiIsaretle.Enabled = false;
        sarkiCalindiIsaretle.Visible = false;
        sarkiCalindiIsaretle.ToolTip = "Kesinleşmiş setlistte seçili şarkının çalındı durumunu işaretler veya geri alır.";
        UiTheme.SetSvgIcon(sarkiCalindiIsaretle, "svgimages/diagramicons/check.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        esitOylarinTamaminiDahilEt = new CheckEdit { Text = "Eşit oyları dahil et · limit aşılabilir", Enabled = false };
        esitOylarinTamaminiDahilEt.ToolTip = "Açıkken, şarkı limiti sonundaki eşit oy alan tüm şarkılar setliste eklenir. Setlist limiti aşabilir; eşitlik geçmiş konser oylarıyla sıralanır.";
        oylamaAcik = new CheckEdit { Text = "Oylama açık", Enabled = false };
        oylamaAcik.ToolTip = "Kapalıyken seyirciler yeni oy gönderemez. Daha önce oy kullanan bilet tekrar kullanılamaz.";

        // KPI strip: three metric tiles on the left, voting switches in the
        // middle, the setlist decisions on the right.
        var setlistMetrics = new PanelControl { Dock = DockStyle.Top, Height = 96, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        setlistMetrics.Controls.AddRange([oyKullanimKarti, toplamOyKarti, setlistKarti, oylamaAcik, esitOylarinTamaminiDahilEt, setlistAjani, optimize, setlistKesinlestir, sarkiCalindiIsaretle]);
        void LayoutMetrics()
        {
            int S(int value) => SayfaDuzeni.Olcekle(setlistMetrics, value);
            var width = setlistMetrics.ClientSize.Width;
            var tileWidth = S(176);
            var tileHeight = S(72);
            var cards = new[] { oyKullanimKarti, toplamOyKarti, setlistKarti };
            for (var i = 0; i < cards.Length; i++) cards[i].SetBounds(i * (tileWidth + S(8)), 0, tileWidth, tileHeight);
            var switchesLeft = 3 * (tileWidth + S(8)) + S(16);
            var actionsWidth = S(160) + S(8) + S(160) + S(8) + S(200);
            var stacked = width - switchesLeft - actionsWidth - S(24) < S(280);
            // Stacked (narrower windows): both switches share one row beside the
            // decision buttons, so the grid below keeps more visible rows.
            var switchesTop = stacked ? tileHeight + S(16) + S(6) : S(4);
            var switchesX = stacked ? 0 : switchesLeft;
            oylamaAcik.SetBounds(switchesX, switchesTop, S(160), S(28));
            esitOylarinTamaminiDahilEt.SetBounds(stacked ? switchesX + S(168) : switchesX, stacked ? switchesTop : switchesTop + S(36), S(280), S(28));
            // Switch row (160 + 8 + 280) and the decision buttons must not overlap.
            var actionsBelow = stacked && width < S(448) + S(24) + actionsWidth;
            var actionsTop = actionsBelow ? switchesTop + S(28) + S(12) : stacked ? tileHeight + S(16) : S(16);
            setlistKesinlestir.SetBounds(width - S(200), actionsTop, S(200), S(40));
            sarkiCalindiIsaretle.SetBounds(width - S(176), actionsTop, S(176), S(40));
            var rightEdge = setlistKesinlestir.Visible || !setlistMetrics.Visible ? setlistKesinlestir.Left : sarkiCalindiIsaretle.Left;
            optimize.SetBounds(rightEdge - S(8) - S(160), actionsTop, S(160), S(40));
            setlistAjani.SetBounds(optimize.Left - S(8) - S(160), actionsTop, S(160), S(40));
            var total = (stacked ? actionsTop + S(40) : tileHeight) + S(16);
            if (setlistMetrics.Height != total) setlistMetrics.Height = total;
        }
        setlistMetrics.Resize += (_, _) => LayoutMetrics();
        setlistMetrics.DpiChangedAfterParent += (_, _) => LayoutMetrics();
        setlistKesinlestir.VisibleChanged += (_, _) => LayoutMetrics();
        sarkiCalindiIsaretle.VisibleChanged += (_, _) => LayoutMetrics();

        oylamaBaslangicDuzenle = CreateVotingDateEdit("Başlangıç (yerel saat)");
        oylamaBaslangicDuzenle.Width = 224;
        oylamaBaslangicDuzenle.Enabled = false;
        oylamaBitisDuzenle = CreateVotingDateEdit("Bitiş (yerel saat)");
        oylamaBitisDuzenle.Width = 224;
        oylamaBitisDuzenle.Enabled = false;
        oylamaSaatleriKaydet = MakeButton("Saatleri kaydet", 152);
        oylamaSaatleriKaydet.Enabled = false;
        oylamaSaatleriVazgec = MakeButton("Vazgeç", 88);
        oylamaSaatleriVazgec.Enabled = false;
        oylamaDurumLabel = SayfaDuzeni.Etiket("Oylama durumu", SayfaDuzeni.NotYazisi, Color.FromArgb(104, 104, 104), 20);
        oylamaDurumLabel.Width = 280;
        // Right-hand toolbar label: flush with the buttons' right edge.
        oylamaDurumLabel.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;
        var scheduleLabel = SayfaDuzeni.Etiket("Oylama saatleri", SayfaDuzeni.AlanEtiketiYazisi, Color.FromArgb(20, 20, 20), 20);
        scheduleLabel.Width = 120;
        var scheduleRow = SayfaDuzeni.AracCubugu([scheduleLabel, oylamaBaslangicDuzenle, oylamaBitisDuzenle, oylamaSaatleriKaydet, oylamaSaatleriVazgec], [oylamaDurumLabel]);

        grid = new GridControl { Dock = DockStyle.Fill, MinimumSize = new Size(0, 160) };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsBehavior.Editable = true;
        view.OptionsBehavior.EditorShowMode = DevExpress.Utils.EditorShowMode.MouseDown;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsView.ShowIndicator = false;
        view.Columns.Clear();
        output = new MemoEdit { Dock = DockStyle.Bottom, Height = 176, MinimumSize = new Size(0, 120) };
        output.Properties.ReadOnly = true;
        output.Properties.ScrollBars = ScrollBars.Vertical;
        output.Visible = false;
        setlistSure = new LabelControl
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        setlistSure.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        setlistSure.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        setlistSure.Appearance.Options.UseTextOptions = true;
        grid.MinimumSize = new Size(0, 128);
        var gridCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        gridCard.Controls.Add(grid);
        gridCard.Controls.Add(setlistSure);
        gridCard.Controls.Add(output);
        // The setlist tab scrolls on short windows so the grid card keeps a
        // usable height under the toolbars instead of collapsing to nothing.
        var setlistContent = new PanelControl { BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        setlistContent.Controls.Add(gridCard);
        setlistContent.Controls.Add(scheduleRow);
        setlistContent.Controls.Add(setlistMetrics);
        setlistContent.Controls.Add(setlistToolbar);
        // Grid card keeps 32 padding + 40 duration line + ~3 rows before the tab scrolls.
        setlistPage.Controls.Add(SayfaDuzeni.KaydirilabilirGovde(setlistContent, 200));

        // ── Bilet aktarım kapısı ─────────────────────────────────────────
        biletKonserSec = new LookUpEdit { Enabled = false };
        biletKonserSec.Properties.DisplayMember = "KonserAdi";
        biletKonserSec.Properties.ValueMember = "Id";
        biletKonserSec.Properties.NullText = "Önce konser seçin";
        biletCsvSablon = MakeButton("CSV şablonu indir", 192);
        UiTheme.SetSvgIcon(biletCsvSablon, "svgimages/export/exporttocsv.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        biletCsvAktar = MakeButton("Bilet CSV dosyası yükle", 232, primary: true);
        UiTheme.SetSvgIcon(biletCsvAktar, "svgimages/scheduling/import.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        biletIptalCsv = MakeButton("İptal / iade CSV uygula", 224);
        UiTheme.SetSvgIcon(biletIptalCsv, "svgimages/xaf/action_localizationimport.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        var ticketButtons = SayfaDuzeni.AracCubugu([biletCsvAktar, biletCsvSablon, biletIptalCsv], [], bottomGap: 0);
        ticketButtons.Dock = DockStyle.None;
        biletDurumu = SayfaDuzeni.Etiket("", SayfaDuzeni.AlanEtiketiYazisi, Color.FromArgb(20, 20, 20), 24);
        var ticketCard = new GlassCardPanel { Location = Point.Empty, Size = new Size(720, 480) };
        new DikeyYigin(ticketCard)
            .Ekle(SayfaDuzeni.Baslik("Bilet aktarım kapısı", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Bilet sağlayıcından aldığın CSV dosyasını seçili konsere güvenli biçimde aktar. Önce dosya denetlenir ve önizlenir; sen onaylamadan veritabanına kayıt yapılmaz."), SayfaDuzeni.Bosluk1)
            .Alan("Biletleri bağlayacağın konser", biletKonserSec)
            .Ekle(ticketButtons, SayfaDuzeni.Bosluk3, null)
            .Ekle(biletDurumu, SayfaDuzeni.Bosluk3, 24)
            .Ekle(SayfaDuzeni.Not("CSV biçimi: SeriNo başlıklı tek sütun. En fazla 10.000 bilet / 2 MB. Aktarım yalnızca sağlayıcının yetkili dışa aktarım dosyalarıyla yapılmalıdır."), SayfaDuzeni.Bosluk2)
            .Yerlestir();
        biletPage.Controls.Add(OrtaliKartAlani(ticketCard, 760));

        // ── Bilet işlem geçmişi ──────────────────────────────────────────
        biletGecmisYenile = MakeButton("Geçmişi yenile", 160);
        UiTheme.SetSvgIcon(biletGecmisYenile, "svgimages/icon%20builder/actions_refresh.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        var historyIntro = SayfaDuzeni.Aciklama("Seçili konser için son 100 CSV aktarımı ve iptal/iade işlemi. Seri numaraları bu geçmişte saklanmaz.");
        historyIntro.Width = 640;
        var historyToolbar = SayfaDuzeni.AracCubugu([historyIntro], [biletGecmisYenile]);
        biletIslemGrid = new GridControl { Name = "biletIslemGrid", Dock = DockStyle.Fill, MinimumSize = new Size(0, 160) };
        biletIslemView = new GridView();
        biletIslemGrid.MainView = biletIslemView;
        biletIslemGrid.ViewCollection.Add(biletIslemView);
        biletIslemView.OptionsView.ShowGroupPanel = false;
        biletIslemView.OptionsView.EnableAppearanceEvenRow = true;
        biletIslemView.OptionsView.ShowIndicator = false;
        biletIslemView.OptionsView.ColumnAutoWidth = true;
        biletIslemView.OptionsBehavior.Editable = false;
        var historyCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        historyCard.Controls.Add(biletIslemGrid);
        biletGecmisPage.Controls.Add(historyCard);
        biletGecmisPage.Controls.Add(historyToolbar);

        // ── Konser planla ────────────────────────────────────────────────
        yeniKonserAdi = new TextEdit();
        yeniKonserAdi.Properties.NullValuePrompt = "Örnek: Yaz Konseri";
        yeniKonserAdi.Properties.NullValuePromptShowForEmptyValue = true;
        yeniKonserMekani = new TextEdit();
        yeniKonserMekani.Properties.NullValuePrompt = "Örnek: KüçükÇiftlik Park";
        yeniKonserMekani.Properties.NullValuePromptShowForEmptyValue = true;
        yeniKonserTarihi = new DateEdit { EditValue = DateTime.Today.AddDays(30) };
        yeniKonserTarihi.Properties.Mask.EditMask = "dd.MM.yyyy";
        yeniKonserTarihi.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        yeniKonserTarihi.Properties.EditFormat.FormatString = "dd.MM.yyyy";
        yeniOylamaBaslangic = CreateVotingDateEdit("Başlangıç (yerel saat)");
        yeniOylamaBitis = CreateVotingDateEdit("Bitiş (yerel saat)");
        yeniKonserLimiti = new SpinEdit();
        yeniKonserLimiti.Properties.MinValue = 1;
        yeniKonserLimiti.Properties.MaxValue = 50;
        // Set after the range: the int EditValue given before it showed as 1.
        yeniKonserLimiti.Value = 15;
        // Numbers start at the left edge like the other fields in this card.
        yeniKonserLimiti.Properties.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
        yeniKonserLimiti.Properties.Appearance.Options.UseTextOptions = true;
        konserOlustur = MakeButton("Konseri oluştur", 200, primary: true);
        var concertCard = new GlassCardPanel { Location = Point.Empty, Size = new Size(560, 640) };
        new DikeyYigin(concertCard)
            .Ekle(SayfaDuzeni.Baslik("Yeni konser planla", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Etkinlik bilgilerini kaydet. Oylama saatleri isteğe bağlıdır; girilirse bu bilgisayarın yerel saatine göre uygulanır. Biletleri sonra CSV ile ekleyebilirsin."), SayfaDuzeni.Bosluk1)
            .Alan("Konser adı", yeniKonserAdi)
            .Alan("Mekan", yeniKonserMekani)
            .Alan("Tarih", yeniKonserTarihi)
            .Alan("Oylama başlangıcı · isteğe bağlı", yeniOylamaBaslangic)
            .Alan("Oylama bitişi · isteğe bağlı", yeniOylamaBitis)
            .Alan("Setlist şarkı limiti · 1–50", yeniKonserLimiti)
            .Ekle(konserOlustur, SayfaDuzeni.Bosluk3, SayfaDuzeni.BirincilButonYuksekligi)
            .Yerlestir();
        concertPage.Controls.Add(OrtaliKartAlani(concertCard, 600));

        // ── Repertuvar ───────────────────────────────────────────────────
        ekle = MakeButton("Şarkı / cover ekle", 176, primary: true);
        UiTheme.SetSvgIcon(ekle, "svgimages/actions/new.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        duzenle = MakeButton("Seçileni düzenle", 152);
        sil = MakeButton("Seçileni sil", 128);
        cover = MakeButton("AI cover önerisi al", 184);
        UiTheme.SetSvgIcon(cover, "svgimages/icon%20builder/business_idea.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        repertuvarGrid = new GridControl { Name = "repertuvarGrid", Dock = DockStyle.Fill, MinimumSize = new Size(0, 160) };
        repertuvarView = new GridView();
        repertuvarGrid.MainView = repertuvarView;
        repertuvarGrid.ViewCollection.Add(repertuvarView);
        repertuvarView.OptionsView.ShowGroupPanel = false;
        repertuvarView.OptionsView.EnableAppearanceEvenRow = true;
        repertuvarView.OptionsBehavior.Editable = false;
        repertuvarView.OptionsView.ColumnAutoWidth = true;
        repertuvarView.OptionsView.ShowIndicator = false;
        var repertuvarToolbar = SayfaDuzeni.AracCubugu([ekle, duzenle, sil], [cover]);
        var repertuvarCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        repertuvarCard.Controls.Add(repertuvarGrid);
        repertuvarPage.Controls.Add(repertuvarCard);
        repertuvarPage.Controls.Add(repertuvarToolbar);

        body.Controls.Add(tabs);
        Controls.Add(body);
        Controls.Add(header);
        UiTheme.Apply(this);
    }

    /// <summary>Centres a fixed-width form card horizontally at the top of a scrollable tab page.</summary>
    private static XtraScrollableControl OrtaliKartAlani(GlassCardPanel card, int maxWidth)
    {
        var host = new XtraScrollableControl { Dock = DockStyle.Fill, AlwaysScrollActiveControlIntoView = false };
        host.Appearance.BackColor = Color.Transparent;
        host.Appearance.Options.UseBackColor = true;
        host.Controls.Add(card);
        void Layout()
        {
            var scrollbar = host.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
            card.Width = Math.Min(SayfaDuzeni.Olcekle(host, maxWidth), Math.Max(SayfaDuzeni.Olcekle(host, 320), host.ClientSize.Width - scrollbar));
            var free = host.ClientSize.Width - scrollbar - card.Width;
            card.Location = new Point(host.AutoScrollPosition.X + Math.Max(0, free / 2), host.AutoScrollPosition.Y);
        }
        host.Resize += (_, _) => Layout();
        host.DpiChangedAfterParent += (_, _) => Layout();
        Layout();
        return host;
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
        edit.EditValue = null; // İsteğe bağlı alan: bugünün tarihiyle değil boş açılır.
        return edit;
    }

    private static SimpleButton MakeButton(string text, int width, bool primary = false)
    {
        var button = new SimpleButton { Text = text, Width = width, Height = SayfaDuzeni.IkincilButonYuksekligi };
        if (primary) SayfaDuzeni.Birincil(button);
        else SayfaDuzeni.Ikincil(button);
        return button;
    }

    /// <summary>KPI tile: paper surface, red accent rule, small caps caption and a large value.</summary>
    private static PanelControl CreateMetricCard(string title, out LabelControl valueLabel)
    {
        var card = new PanelControl
        {
            Size = new Size(176, 72),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(244, 241, 236) }
        };
        card.Appearance.Options.UseBackColor = true;
        var accent = new PanelControl
        {
            Dock = DockStyle.Left,
            Width = 4,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(215, 38, 30) }
        };
        accent.Appearance.Options.UseBackColor = true;
        var caption = SayfaDuzeni.Etiket(title, SayfaDuzeni.UstEtiketYazisi, Color.FromArgb(104, 104, 104), 20);
        valueLabel = SayfaDuzeni.Etiket("—", new Font("Segoe UI", 18F, FontStyle.Bold), Color.FromArgb(20, 20, 20), 32);
        var value = valueLabel;
        card.Controls.AddRange([accent, caption, valueLabel]);
        // Laid out now and on every size/DPI change: SetBounds on an unchanged
        // size raises no Resize, which left the labels at (0, 0) under the accent.
        void Layout()
        {
            int S(int v) => SayfaDuzeni.Olcekle(card, v);
            accent.Width = S(4);
            var left = S(4) + S(12);
            var width = Math.Max(1, card.ClientSize.Width - left - S(8));
            caption.SetBounds(left, S(10), width, S(20));
            value.SetBounds(left, S(30), width, Math.Max(S(32), card.ClientSize.Height - S(34)));
        }
        card.Resize += (_, _) => Layout();
        card.DpiChangedAfterParent += (_, _) => Layout();
        card.HandleCreated += (_, _) => Layout();
        Layout();
        return card;
    }
}
