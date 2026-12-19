using System.Diagnostics;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

internal sealed class FrmAdminAiInceleme : XtraForm
{
    private readonly AdminOturumu _session;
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
    private readonly GridControl _agentGrid;
    private readonly GridView _agentView;
    private readonly MemoEdit _agentReport;
    private readonly SimpleButton _agentRun;
    private readonly SimpleButton _agentApply;
    private readonly SimpleButton _agentDismiss;
    private List<AjanOneriSatiri> _agentRows = [];

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmAdminAiInceleme(AdminOturumu session)
    {
        _session = session;
        Text = "Çal Bakalım · AI ve içerik incelemesi";
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(920, 600);
        var header = SayfaDuzeni.BaslikBandi("Yönetim", "AI ve içerik incelemesi",
            "AI yalnızca ön inceleme yapar; videolar, şikayetler ve başvurular için son kararı insan admin verir.");

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var agentTab = new XtraTabPage { Text = "Moderasyon ajanı", Padding = new Padding(0, 16, 0, 0) };
        var videoTab = new XtraTabPage { Text = "Videolar", Padding = new Padding(0, 16, 0, 0) };
        var reportTab = new XtraTabPage { Text = "Video şikayetleri", Padding = new Padding(0, 16, 0, 0) };
        var requestTab = new XtraTabPage { Text = "Sanatçı / grup başvuruları", Padding = new Padding(0, 16, 0, 0) };
        var voteTab = new XtraTabPage { Text = "Şüpheli oy örüntüleri", Padding = new Padding(0, 16, 0, 0) };

        // Every tab: toolbar (refresh on the left, decisions on the right) above a grid card.
        _videos = new GridControl { Dock = DockStyle.Fill };
        _videoView = NewView(_videos);
        _note = new TextEdit { Width = 360, Properties = { NullValuePrompt = "İnsan admin inceleme notu (isteğe bağlı)", NullValuePromptShowForEmptyValue = true } };
        _refresh = Button("Videoları yenile", 168, "svgimages/icon%20builder/actions_refresh.svg");
        _open = Button("Videoyu aç", 136, "svgimages/xaf/action_debug_start.svg");
        _approve = Button("Onayla", 112, "svgimages/diagramicons/check.svg", primary: true);
        _reject = Button("Reddet", 112, "svgimages/outlook%20inspired/close.svg");
        _refresh.Click += async (_, _) => await LoadVideosAsync();
        _open.Click += async (_, _) => await OpenSelectedVideoAsync();
        _approve.Click += async (_, _) => await DecideVideoAsync("Onaylandi");
        _reject.Click += async (_, _) => await DecideVideoAsync("Reddedildi");
        videoTab.Controls.Add(GridCard(_videos));
        videoTab.Controls.Add(SayfaDuzeni.AracCubugu([_refresh, _open], [_note, _reject, _approve]));

        _reports = new GridControl { Dock = DockStyle.Fill };
        _reportView = NewView(_reports);
        var reportRefresh = Button("Şikayetleri yenile", 176, "svgimages/icon%20builder/actions_refresh.svg");
        var reportReviewed = Button("İncelendi olarak işaretle", 216, "svgimages/diagramicons/check.svg");
        var reportRemove = Button("Videoyu kaldır", 160, "svgimages/outlook%20inspired/close.svg", primary: true);
        reportRefresh.Click += async (_, _) => await LoadReportsAsync();
        reportReviewed.Click += async (_, _) => await DecideReportAsync(removeVideo: false);
        reportRemove.Click += async (_, _) => await DecideReportAsync(removeVideo: true);
        reportTab.Controls.Add(GridCard(_reports));
        reportTab.Controls.Add(SayfaDuzeni.AracCubugu([reportRefresh], [reportReviewed, reportRemove]));

        _groupRequests = new GridControl { Dock = DockStyle.Fill };
        _groupRequestView = NewView(_groupRequests);
        var requestRefresh = Button("Başvuruları yenile", 184, "svgimages/icon%20builder/actions_refresh.svg");
        var requestApprove = Button("Başvuruyu onayla", 176, "svgimages/diagramicons/check.svg", primary: true);
        var requestReject = Button("Başvuruyu reddet", 176, "svgimages/outlook%20inspired/close.svg");
        requestRefresh.Click += async (_, _) => await LoadGroupRequestsAsync();
        requestApprove.Click += async (_, _) => await DecideGroupRequestAsync(approve: true);
        requestReject.Click += async (_, _) => await DecideGroupRequestAsync(approve: false);
        requestTab.Controls.Add(GridCard(_groupRequests));
        requestTab.Controls.Add(SayfaDuzeni.AracCubugu([requestRefresh], [requestReject, requestApprove]));

        _votes = new GridControl { Dock = DockStyle.Fill };
        NewView(_votes);
        _voteSummary = new MemoEdit { Dock = DockStyle.Bottom, Height = 176, Properties = { ReadOnly = true, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple } };
        _voteSummary.Text = "Analiz sonuçları burada görünür. Oy ve bilet kayıtları otomatik olarak değiştirilmez.";
        _analyze = Button("Anonim oy örüntülerini AI ile özetle", 320, "svgimages/miscellaneous/ai.svg", primary: true);
        _analyze.Click += async (_, _) => await AnalyzeVotesAsync();
        var voteCard = GridCard(_votes);
        var voteGap = new PanelControl { Dock = DockStyle.Bottom, Height = 16, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        voteCard.Controls.Add(voteGap);
        voteCard.Controls.Add(_voteSummary);
        voteTab.Controls.Add(voteCard);
        voteTab.Controls.Add(SayfaDuzeni.AracCubugu([_analyze], []));
        // Moderation agent tab: the agent reads every queue and proposes decisions; the admin applies them one by one.
        _agentGrid = new GridControl { Dock = DockStyle.Fill };
        _agentView = NewView(_agentGrid);
        _agentReport = new MemoEdit { Dock = DockStyle.Bottom, Height = 160, Properties = { ReadOnly = true, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple } };
        _agentReport.Text = "Ajan bekleyen videoları, açık şikayetleri ve başvuruları kendisi okur, her kayıt için karar önerir. " +
            "Hiçbir öneri kendiliğinden uygulanmaz: seçip \"Öneriyi uygula\" dediğinde ve onayladığında işlem yapılır.";
        _agentRun = Button("Ajanı çalıştır", 168, "svgimages/miscellaneous/ai.svg", primary: true);
        _agentApply = Button("Öneriyi uygula", 160, "svgimages/diagramicons/check.svg", primary: true);
        _agentDismiss = Button("Öneriyi yoksay", 160, "svgimages/outlook%20inspired/close.svg");
        _agentRun.Click += async (_, _) => await RunModerationAgentAsync();
        _agentApply.Click += async (_, _) => await ApplyAgentProposalAsync();
        _agentDismiss.Click += (_, _) => DismissAgentProposal();
        var agentCard = GridCard(_agentGrid);
        var agentGap = new PanelControl { Dock = DockStyle.Bottom, Height = 16, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        agentCard.Controls.Add(agentGap);
        agentCard.Controls.Add(_agentReport);
        agentTab.Controls.Add(agentCard);
        agentTab.Controls.Add(SayfaDuzeni.AracCubugu([_agentRun], [_agentDismiss, _agentApply]));
        ShowAgentRows();

        tabs.TabPages.AddRange([agentTab, videoTab, reportTab, requestTab, voteTab]);

        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(48, 16, 48, 24) };
        body.Controls.Add(tabs);
        Controls.Add(body);
        Controls.Add(header);
        UiTheme.Apply(this);
        Load += async (_, _) => await LoadVideosAsync();
        Load += async (_, _) => await LoadReportsAsync();
        Load += async (_, _) => await LoadGroupRequestsAsync();
    }

    private static SimpleButton Button(string text, int width, string svg, bool primary = false)
    {
        var button = new SimpleButton { Text = text, Size = new Size(width, SayfaDuzeni.IkincilButonYuksekligi) };
        if (primary) SayfaDuzeni.Birincil(button);
        else SayfaDuzeni.Ikincil(button);
        UiTheme.SetSvgIcon(button, svg, new Size(16, 16), ImageLocation.MiddleLeft);
        return button;
    }

    private static GridView NewView(GridControl grid)
    {
        var view = new GridView(grid)
        {
            OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False },
            OptionsBehavior = { Editable = false, ReadOnly = true },
        };
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.DataSourceChanged += (_, _) => UiTheme.ApplyTurkishCaptions(view);
        return view;
    }

    private static GlassCardPanel GridCard(GridControl grid)
    {
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        card.Controls.Add(grid);
        return card;
    }

    private async Task LoadVideosAsync()
    {
        try
        {
            _videos.DataSource = await BackendApiClient.BekleyenVideolariGetirAsync(_session);
            UiTheme.ApplyTurkishCaptions(_videoView);
            _videoView.BestFitColumns();
            if (_videoView.Columns[nameof(VideoIncelemeSatiri.Id)] is { } id) id.Visible = false;
            if (_videoView.Columns[nameof(VideoIncelemeSatiri.IcerikTuru)] is { } mime) mime.Visible = false;
            if (_videoView.Columns[nameof(VideoIncelemeSatiri.KonserId)] is { } concertId) concertId.Visible = false;
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video inceleme listesi alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task LoadReportsAsync()
    {
        try
        {
            _reports.DataSource = await BackendApiClient.BekleyenSikayetleriGetirAsync(_session);
            UiTheme.ApplyTurkishCaptions(_reportView);
            _reportView.BestFitColumns();
            if (_reportView.Columns[nameof(VideoSikayetSatiri.Id)] is { } id) id.Visible = false;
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
            UiTheme.ApplyTurkishCaptions(_groupRequestView);
            _groupRequestView.BestFitColumns();
            if (_groupRequestView.Columns[nameof(GrupBasvuruSatiri.Id)] is { } id) id.Visible = false;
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
            if (_votes.MainView is GridView view) { UiTheme.ApplyTurkishCaptions(view); view.BestFitColumns(); }
            _voteSummary.Text = result.Summary + Environment.NewLine + Environment.NewLine + "Bu yalnızca anonim örüntü uyarısıdır; karar ve işlem admin tarafından verilir. Bilet/oy kayıtları otomatik değiştirilmez.";
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Oy örüntüsü analizi alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { if (!IsDisposed) _analyze.Enabled = true; }
    }

    private async Task RunModerationAgentAsync()
    {
        _agentRun.Enabled = false;
        UseWaitCursor = true;
        _agentReport.Text = "Ajan çalışıyor: kuyrukları okuyor ve öneri hazırlıyor…";
        try
        {
            var result = await BackendApiClient.ModerasyonAjaniniCalistirAsync(_session);
            _agentRows = result.Proposals.Select(AjanOneriSatiri.Olustur).OrderBy(x => x.OncelikSirasi).ToList();
            ShowAgentRows();
            var steps = result.Steps.Count == 0 ? "" : Environment.NewLine + Environment.NewLine + "Ajanın adımları:" + Environment.NewLine +
                string.Join(Environment.NewLine, result.Steps.Select((step, i) => $"{i + 1}. {step}"));
            _agentReport.Text = $"{result.Report}{Environment.NewLine}{Environment.NewLine}{_agentRows.Count} öneri hazır. Öneriler admin onayı olmadan uygulanmaz.{steps}";
        }
        catch (Exception ex)
        {
            _agentReport.Text = "Ajan çalıştırılamadı.";
            KonserMesajKutusu.Show(ex.Message, "Moderasyon ajanı", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed) { _agentRun.Enabled = true; UseWaitCursor = false; }
        }
    }

    private void ShowAgentRows()
    {
        _agentGrid.DataSource = _agentRows.ToList();
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in _agentView.Columns)
        {
            column.Visible = column.FieldName is nameof(AjanOneriSatiri.Oncelik) or nameof(AjanOneriSatiri.Kuyruk) or nameof(AjanOneriSatiri.Kayit) or nameof(AjanOneriSatiri.Oneri) or nameof(AjanOneriSatiri.Gerekce);
        }
        if (_agentView.Columns[nameof(AjanOneriSatiri.Kayit)] is { } target) target.Caption = "Kayıt";
        if (_agentView.Columns[nameof(AjanOneriSatiri.Oneri)] is { } action) action.Caption = "Ajanın önerisi";
        if (_agentView.Columns[nameof(AjanOneriSatiri.Oncelik)] is { } priority) priority.Caption = "Öncelik";
        if (_agentView.Columns[nameof(AjanOneriSatiri.Gerekce)] is { } reason) reason.Caption = "Gerekçe";
        _agentView.BestFitColumns();
        _agentApply.Enabled = _agentDismiss.Enabled = _agentRows.Count > 0;
    }

    private void DismissAgentProposal()
    {
        if (_agentView.GetFocusedRow() is not AjanOneriSatiri row) { KonserMesajKutusu.Show("Önce bir öneri seç.", "Öneri seçilmedi"); return; }
        _agentRows.Remove(row);
        ShowAgentRows();
    }

    private async Task ApplyAgentProposalAsync()
    {
        if (_agentView.GetFocusedRow() is not AjanOneriSatiri row) { KonserMesajKutusu.Show("Önce bir öneri seç.", "Öneri seçilmedi"); return; }
        if (KonserMesajKutusu.Show($"Ajanın önerisi: {row.Oneri}\nKayıt: {row.Kayit}\nGerekçe: {row.Gerekce}\n\nBu kararı admin olarak uygulamak istiyor musun?",
                "Ajan önerisini uygula", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _agentApply.Enabled = false;
        try
        {
            var note = $"Moderasyon ajanı önerisi admin onayıyla uygulandı: {row.Gerekce}";
            if (note.Length > 500) note = note[..500];
            switch (row.Eylem)
            {
                case "VideoyuOnayla": await BackendApiClient.VideoKarariVerAsync(_session, row.HedefId, "Onaylandi", note); await LoadVideosAsync(); break;
                case "VideoyuReddet": await BackendApiClient.VideoKarariVerAsync(_session, row.HedefId, "Reddedildi", note); await LoadVideosAsync(); break;
                case "SikayetiKapat": await BackendApiClient.SikayetKarariVerAsync(_session, row.HedefId, removeVideo: false); await LoadReportsAsync(); break;
                case "SikayetIleVideoyuKaldir": await BackendApiClient.SikayetKarariVerAsync(_session, row.HedefId, removeVideo: true); await LoadReportsAsync(); await LoadVideosAsync(); break;
                case "BasvuruyuOnayla": await BackendApiClient.GrupBasvurusuKarariVerAsync(_session, row.HedefId, approve: true); await LoadGroupRequestsAsync(); break;
                case "BasvuruyuReddet": await BackendApiClient.GrupBasvurusuKarariVerAsync(_session, row.HedefId, approve: false); await LoadGroupRequestsAsync(); break;
                default: KonserMesajKutusu.Show("Bu öneri türü tanınmadı; uygulanmadı.", "Ajan önerisi"); return;
            }
            _agentRows.Remove(row);
            ShowAgentRows();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Ajan önerisi uygulanamadı", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { if (!IsDisposed) _agentApply.Enabled = _agentRows.Count > 0; }
    }
}

/// <summary>Moderasyon ajanı önerisinin admin tablosundaki görünümü.</summary>
internal sealed record AjanOneriSatiri(string Oncelik, string Kuyruk, string Kayit, string Oneri, string Gerekce, string Eylem, int HedefId, int OncelikSirasi)
{
    public static AjanOneriSatiri Olustur(ModerasyonOneriYaniti oneri) => new(
        oneri.Priority,
        oneri.Queue switch { "Video" => "Video", "Sikayet" => "Şikayet", "Basvuru" => "Başvuru", _ => oneri.Queue },
        oneri.Target,
        oneri.Action switch
        {
            "VideoyuOnayla" => "Videoyu onayla",
            "VideoyuReddet" => "Videoyu reddet",
            "SikayetiKapat" => "Şikayeti incelendi olarak kapat",
            "SikayetIleVideoyuKaldir" => "Videoyu kaldır",
            "BasvuruyuOnayla" => "Başvuruyu onayla",
            "BasvuruyuReddet" => "Başvuruyu reddet",
            _ => oneri.Action
        },
        oneri.Reason,
        oneri.Action,
        oneri.TargetId,
        oneri.Priority switch { "Yüksek" => 0, "Orta" => 1, _ => 2 });
}
