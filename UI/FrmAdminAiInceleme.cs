using System.Diagnostics;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

internal sealed class FrmAdminAiInceleme : XtraForm
{
    private readonly AdminOturumu _session;
    private readonly List<TemaGridKaydirma> _gridScrollbars = [];
    private readonly GridControl _videos;
    private readonly GridView _videoView;
    private readonly GridControl _votes;
    private readonly GridControl _reports;
    private readonly GridView _reportView;
    private readonly GridControl _groupRequests;
    private readonly GridView _groupRequestView;
    private readonly MemoEdit _voteSummary;
    private readonly TextEdit _note;
    private readonly SimpleButton _open;
    private readonly SimpleButton _approve;
    private readonly SimpleButton _reject;
    private readonly SimpleButton _refresh;
    private readonly SimpleButton _analyze;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmAdminAiInceleme(AdminOturumu session)
    {
        _session = session;
        Text = "Çal Bakalım · AI ve içerik incelemesi";
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(920, 600);
        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 72,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = UiTheme.Surface }
        };
        header.Appearance.Options.UseBackColor = true;
        var title = new LabelControl { Text = "AI ön inceleme · insan admin kararı", Location = new Point(16, 18), Size = new Size(600, 36), Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = UiTheme.IsDarkMode ? Color.White : Color.FromArgb(20, 20, 20) } };
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;
        var back = new SimpleButton { Text = "Geri", Dock = DockStyle.Right, Width = 96 };
        back.Click += (_, _) => BackRequested?.Invoke();
        header.Controls.Add(title);
        header.Controls.Add(back);

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var videoTab = new XtraTabPage { Text = "Videolar" };
        var reportTab = new XtraTabPage { Text = "Video şikayetleri" };
        var requestTab = new XtraTabPage { Text = "Sanatçı / grup başvuruları" };
        var voteTab = new XtraTabPage { Text = "Şüpheli oy örüntüleri" };
        _videos = new GridControl { Dock = DockStyle.Fill };
        _videoView = new GridView(_videos) { OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False }, OptionsBehavior = { Editable = false, ReadOnly = true }, RowHeight = 36 };
        _videos.MainView = _videoView;
        _videos.ViewCollection.Add(_videoView);
        _note = new TextEdit { Dock = DockStyle.Bottom, Height = 36, Properties = { NullValuePrompt = "İnsan admin inceleme notu (isteğe bağlı)" } };
        var videoActions = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        _refresh = Button("Videoları yenile", 136);
        _open = Button("Videoyu aç", 120);
        _approve = Button("Onayla", 104, Color.FromArgb(41, 125, 87));
        _reject = Button("Reddet", 104, Color.FromArgb(180, 56, 70));
        _refresh.Click += async (_, _) => await LoadVideosAsync();
        _open.Click += async (_, _) => await OpenSelectedVideoAsync();
        _approve.Click += async (_, _) => await DecideVideoAsync("Onaylandi");
        _reject.Click += async (_, _) => await DecideVideoAsync("Reddedildi");
        videoActions.Controls.AddRange([_refresh, _open, _approve, _reject]);
        _reject.Location = new Point(384, 4);
        _approve.Location = new Point(272, 4);
        _open.Location = new Point(144, 4);
        _refresh.Location = new Point(0, 4);
        videoTab.Controls.Add(_videos);
        videoTab.Controls.Add(_note);
        videoTab.Controls.Add(videoActions);

        _reports = new GridControl { Dock = DockStyle.Fill };
        _reportView = new GridView(_reports) { OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False }, OptionsBehavior = { Editable = false, ReadOnly = true }, RowHeight = 36 };
        _reports.MainView = _reportView;
        _reports.ViewCollection.Add(_reportView);
        var reportActions = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        var reportRefresh = Button("Şikayetleri yenile", 150);
        var reportReviewed = Button("İncelendi olarak işaretle", 192);
        var reportRemove = Button("Videoyu kaldır", 144, Color.FromArgb(180, 56, 70));
        reportRefresh.Location = new Point(0, 4);
        reportReviewed.Location = new Point(158, 4);
        reportRemove.Location = new Point(358, 4);
        reportRefresh.Click += async (_, _) => await LoadReportsAsync();
        reportReviewed.Click += async (_, _) => await DecideReportAsync(removeVideo: false);
        reportRemove.Click += async (_, _) => await DecideReportAsync(removeVideo: true);
        reportActions.Controls.AddRange([reportRefresh, reportReviewed, reportRemove]);
        reportTab.Controls.Add(_reports);
        reportTab.Controls.Add(reportActions);

        _groupRequests = new GridControl { Dock = DockStyle.Fill };
        _groupRequestView = new GridView(_groupRequests) { OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False }, OptionsBehavior = { Editable = false, ReadOnly = true }, RowHeight = 36 };
        _groupRequests.MainView = _groupRequestView;
        _groupRequests.ViewCollection.Add(_groupRequestView);
        var requestActions = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        var requestRefresh = Button("Başvuruları yenile", 160);
        var requestApprove = Button("Başvuruyu onayla", 156, Color.FromArgb(41, 125, 87));
        var requestReject = Button("Başvuruyu reddet", 156, Color.FromArgb(180, 56, 70));
        requestRefresh.Location = new Point(0, 4);
        requestApprove.Location = new Point(168, 4);
        requestReject.Location = new Point(332, 4);
        requestRefresh.Click += async (_, _) => await LoadGroupRequestsAsync();
        requestApprove.Click += async (_, _) => await DecideGroupRequestAsync(approve: true);
        requestReject.Click += async (_, _) => await DecideGroupRequestAsync(approve: false);
        requestActions.Controls.AddRange([requestRefresh, requestApprove, requestReject]);
        requestTab.Controls.Add(_groupRequests);
        requestTab.Controls.Add(requestActions);

        _votes = new GridControl { Dock = DockStyle.Fill };
        var voteView = new GridView(_votes) { OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False }, OptionsBehavior = { Editable = false, ReadOnly = true }, RowHeight = 36 };
        _votes.MainView = voteView;
        _votes.ViewCollection.Add(voteView);
        _voteSummary = new MemoEdit { Dock = DockStyle.Bottom, Height = 180, Properties = { ReadOnly = true, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple } };
        var voteActions = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        _analyze = Button("Anonim oy örüntülerini AI ile özetle", 280, Color.FromArgb(191, 48, 111));
        _analyze.Location = new Point(0, 4);
        _analyze.Click += async (_, _) => await AnalyzeVotesAsync();
        voteActions.Controls.Add(_analyze);
        voteTab.Controls.Add(_votes);
        voteTab.Controls.Add(_voteSummary);
        voteTab.Controls.Add(voteActions);
        tabs.TabPages.AddRange([videoTab, reportTab, requestTab, voteTab]);
        _gridScrollbars.Add(new TemaGridKaydirma(videoTab, _videos, _videoView));
        _gridScrollbars.Add(new TemaGridKaydirma(reportTab, _reports, _reportView));
        _gridScrollbars.Add(new TemaGridKaydirma(requestTab, _groupRequests, _groupRequestView));
        if (_votes.MainView is GridView configuredVoteView) _gridScrollbars.Add(new TemaGridKaydirma(voteTab, _votes, configuredVoteView));
        Controls.Add(tabs);
        Controls.Add(header);
        UiTheme.Apply(this);
        FormClosed += (_, _) => _gridScrollbars.ForEach(scrollbar => scrollbar.Dispose());
        Load += async (_, _) => await LoadVideosAsync();
        Load += async (_, _) => await LoadReportsAsync();
        Load += async (_, _) => await LoadGroupRequestsAsync();
    }

    private static SimpleButton Button(string text, int width, Color? color = null)
    {
        var button = new SimpleButton { Text = text, Size = new Size(width, 40) };
        if (color is { } value)
        {
            button.Appearance.BackColor = value;
            button.Appearance.ForeColor = Color.White;
            button.Appearance.Options.UseBackColor = true;
            button.Appearance.Options.UseForeColor = true;
        }
        return button;
    }

    private async Task LoadVideosAsync()
    {
        try
        {
            _videos.DataSource = await BackendApiClient.BekleyenVideolariGetirAsync(_session);
            _videoView.BestFitColumns();
            if (_videoView.Columns[nameof(VideoIncelemeSatiri.Id)] is { } id) id.Visible = false;
            if (_videoView.Columns[nameof(VideoIncelemeSatiri.IcerikTuru)] is { } mime) mime.Visible = false;
            if (_videoView.Columns[nameof(VideoIncelemeSatiri.KonserId)] is { } concertId) concertId.Visible = false;
            Caption(_videoView, nameof(VideoIncelemeSatiri.Concert), "Konser");
            Caption(_videoView, nameof(VideoIncelemeSatiri.Artist), "Sanatçı / grup");
            Caption(_videoView, nameof(VideoIncelemeSatiri.Baslik), "Başlık");
            Caption(_videoView, nameof(VideoIncelemeSatiri.BoyutBayt), "Dosya boyutu (bayt)");
            Caption(_videoView, nameof(VideoIncelemeSatiri.YuklenmeUtc), "Yüklenme tarihi");
            Caption(_videoView, nameof(VideoIncelemeSatiri.AiRisk), "Yapay zekâ risk işareti");
            Caption(_videoView, nameof(VideoIncelemeSatiri.AiGerekce), "Ön inceleme notu");
            _videoView.BestFitColumns();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video inceleme listesi alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task LoadReportsAsync()
    {
        try
        {
            _reports.DataSource = await BackendApiClient.BekleyenSikayetleriGetirAsync(_session);
            _reportView.BestFitColumns();
            if (_reportView.Columns[nameof(VideoSikayetSatiri.Id)] is { } id) id.Visible = false;
            Caption(_reportView, nameof(VideoSikayetSatiri.Title), "Video başlığı");
            Caption(_reportView, nameof(VideoSikayetSatiri.Reason), "Bildirim nedeni");
            Caption(_reportView, nameof(VideoSikayetSatiri.Reporter), "Bildiren e-posta");
            Caption(_reportView, nameof(VideoSikayetSatiri.CreatedAtUtc), "Bildirim tarihi");
            _reportView.BestFitColumns();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video şikayetleri alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task DecideReportAsync(bool removeVideo)
    {
        if (_reportView.GetFocusedRow() is not VideoSikayetSatiri report) { KonserMesajKutusu.Show("Önce şikayet seç.", "Şikayet seçilmedi"); return; }
        var action = removeVideo ? "bildirilen videoyu kaldırmayı" : "şikayeti incelendi olarak işaretlemeyi";
        if (KonserMesajKutusu.Show($"Admin kararıyla {action} onaylıyor musun?", "Şikayet kararı", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.SikayetKarariVerAsync(_session, report.Id, removeVideo);
            await LoadReportsAsync();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Şikayet kararı kaydedilemedi", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task LoadGroupRequestsAsync()
    {
        try
        {
            _groupRequests.DataSource = await BackendApiClient.GrupBasvurulariniGetirAsync(_session);
            _groupRequestView.BestFitColumns();
            if (_groupRequestView.Columns[nameof(GrupBasvuruSatiri.Id)] is { } id) id.Visible = false;
            Caption(_groupRequestView, nameof(GrupBasvuruSatiri.GrupAdi), "Sanatçı / grup");
            Caption(_groupRequestView, nameof(GrupBasvuruSatiri.Tur), "Tür");
            Caption(_groupRequestView, nameof(GrupBasvuruSatiri.Mesaj), "Başvuru notu");
            Caption(_groupRequestView, nameof(GrupBasvuruSatiri.Durum), "Durum");
            Caption(_groupRequestView, nameof(GrupBasvuruSatiri.OlusturulduUtc), "Başvuru tarihi");
            Caption(_groupRequestView, nameof(GrupBasvuruSatiri.Eposta), "Başvuran e-posta");
            _groupRequestView.BestFitColumns();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Sanatçı / grup başvuruları alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task DecideGroupRequestAsync(bool approve)
    {
        if (_groupRequestView.GetFocusedRow() is not GrupBasvuruSatiri request) { KonserMesajKutusu.Show("Önce sanatçı / grup başvurusu seç.", "Başvuru seçilmedi"); return; }
        if (!string.Equals(request.Durum, "Bekliyor", StringComparison.OrdinalIgnoreCase)) { KonserMesajKutusu.Show("Bu başvuru daha önce karara bağlanmış.", "Başvuru kapalı"); return; }
        var decision = approve ? "onaylamak" : "reddetmek";
        var consequence = approve
            ? "Başvuranın hesabı, aynı e-posta ve parolayla sanatçı hesabına çevrilip başvurudaki sanatçı / gruba bağlanacak."
            : "Başvuru reddedilecek; kullanıcı hesabı değişmeden kalacak.";
        if (KonserMesajKutusu.Show($"Başvuruyu {decision} istediğini onaylıyor musun?\n\n{consequence}", "Sanatçı / grup başvurusu", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.GrupBasvurusuKarariVerAsync(_session, request.Id, approve);
            await LoadGroupRequestsAsync();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Başvuru kararı kaydedilemedi", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task OpenSelectedVideoAsync()
    {
        if (_videoView.GetFocusedRow() is not VideoIncelemeSatiri video) { KonserMesajKutusu.Show("Önce incelenecek videoyu seç.", "Video seçilmedi"); return; }
        try
        {
            var path = await BackendApiClient.VideoyuIndirAsync(_session, video);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video açılamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task DecideVideoAsync(string decision)
    {
        if (_videoView.GetFocusedRow() is not VideoIncelemeSatiri video) { KonserMesajKutusu.Show("Önce videoyu seç.", "Video seçilmedi"); return; }
        var action = decision == "Onaylandi" ? "onaylamak" : "reddetmek";
        if (KonserMesajKutusu.Show($"AI sonucu yalnızca yardımcı bilgidir. Videoyu insan admin olarak {action} istediğini onaylıyor musun?", "Admin kararı", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.VideoKarariVerAsync(_session, video.Id, decision, _note.Text ?? "");
            await LoadVideosAsync();
            _note.Text = "";
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video kararı kaydedilemedi", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task AnalyzeVotesAsync()
    {
        _analyze.Enabled = false;
        try
        {
            var result = await BackendApiClient.OyRiskAnaliziAlAsync(_session);
            _votes.DataSource = result.Metrics;
            if (_votes.MainView is GridView view)
            {
                view.BestFitColumns();
                Caption(view, nameof(AdminOyRiskOlcusu.Concert), "Konser");
                Caption(view, nameof(AdminOyRiskOlcusu.VoteCount), "Oy sayısı");
                Caption(view, nameof(AdminOyRiskOlcusu.VoterCount), "Oy kullanan kişi sayısı");
                Caption(view, nameof(AdminOyRiskOlcusu.BusiestMinuteVoteCount), "En yoğun dakikadaki oy");
                Caption(view, nameof(AdminOyRiskOlcusu.LargestRepeatedSelectionGroup), "En büyük tekrar grubu");
                Caption(view, nameof(AdminOyRiskOlcusu.RepeatedSelectionGroups), "Tekrarlanan seçim grubu");
                view.BestFitColumns();
            }
            _voteSummary.Text = result.Summary + Environment.NewLine + Environment.NewLine + "Bu yalnızca anonim örüntü uyarısıdır; karar ve işlem admin tarafından verilir. Bilet/oy kayıtları otomatik değiştirilmez.";
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Oy örüntüsü analizi alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { if (!IsDisposed) _analyze.Enabled = true; }
    }

    private static void Caption(GridView view, string field, string caption)
    {
        if (view.Columns[field] is { } column) column.Caption = caption;
    }
}
