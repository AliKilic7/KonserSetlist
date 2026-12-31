using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

internal sealed class FrmAdminAiInceleme : XtraForm
{
    private readonly AdminOturumu _session;
    private readonly GridControl _votes;
    private readonly GridControl _groupRequests;
    private readonly GridView _groupRequestView;
    private readonly MemoEdit _voteSummary;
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
        Text = "Çal Bakalım · AI ve başvuru incelemesi";
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(920, 600);
        var header = SayfaDuzeni.BaslikBandi("Yönetim", "AI ve başvuru incelemesi",
            "AI yalnızca ön inceleme yapar; başvurular için son kararı insan admin verir.");

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var agentTab = new XtraTabPage { Text = "Moderasyon ajanı", Padding = new Padding(0, 16, 0, 0) };
        var requestTab = new XtraTabPage { Text = "Sanatçı / grup başvuruları", Padding = new Padding(0, 16, 0, 0) };
        var voteTab = new XtraTabPage { Text = "Şüpheli oy örüntüleri", Padding = new Padding(0, 16, 0, 0) };

        // Every tab: toolbar (refresh on the left, decisions on the right) above a grid card.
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
        // Moderation agent tab: the agent reads the application queue and proposes decisions; the admin applies them one by one.
        _agentGrid = new GridControl { Dock = DockStyle.Fill };
        _agentView = NewView(_agentGrid);
        _agentReport = new MemoEdit { Dock = DockStyle.Bottom, Height = 160, Properties = { ReadOnly = true, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple } };
        _agentReport.Text = "Ajan bekleyen sanatçı / grup başvurularını kendisi okur, her başvuru için karar önerir. " +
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

        tabs.TabPages.AddRange([agentTab, requestTab, voteTab]);

        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(48, 16, 48, 24) };
        body.Controls.Add(tabs);
        Controls.Add(body);
        Controls.Add(header);
        UiTheme.Apply(this);
        Load += (_, _) => ShowAgentRows();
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
        _agentReport.Text = "Ajan çalışıyor: başvuruları okuyor ve öneri hazırlıyor…";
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
        // Before the grid has a handle its columns do not exist yet; create them so captions and hidden columns apply.
        if (_agentView.Columns[nameof(AjanOneriSatiri.Oncelik)] is null) _agentView.PopulateColumns();
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in _agentView.Columns)
        {
            column.Visible = column.FieldName is nameof(AjanOneriSatiri.Oncelik) or nameof(AjanOneriSatiri.Kayit) or nameof(AjanOneriSatiri.Oneri) or nameof(AjanOneriSatiri.Gerekce);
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
            switch (row.Eylem)
            {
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
internal sealed record AjanOneriSatiri(string Oncelik, string Kayit, string Oneri, string Gerekce, string Eylem, int HedefId, int OncelikSirasi)
{
    public static AjanOneriSatiri Olustur(ModerasyonOneriYaniti oneri) => new(
        oneri.Priority,
        oneri.Target,
        oneri.Action switch
        {
            "BasvuruyuOnayla" => "Başvuruyu onayla",
            "BasvuruyuReddet" => "Başvuruyu reddet",
            _ => oneri.Action
        },
        oneri.Reason,
        oneri.Action,
        oneri.TargetId,
        oneri.Priority switch { "Yüksek" => 0, "Orta" => 1, _ => 2 });
}
