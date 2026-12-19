using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

internal sealed class FrmAdminHesapYonetimi : XtraForm
{
    private readonly AdminOturumu _session;
    private readonly GridControl _admins;
    private readonly GridView _adminView;
    private readonly GridControl _members;
    private readonly GridView _memberView;
    private readonly GridControl _applications;
    private readonly GridView _applicationView;
    private readonly LookUpEdit _artistChoice;
    private IReadOnlyList<GrupOzetSatiri> _artists = [];
    private readonly SimpleButton _assignArtist;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmAdminHesapYonetimi(AdminOturumu session)
    {
        _session = session;
        Text = "Çal Bakalım · Hesaplar ve başvurular";
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(920, 600);

        // Same composition as the other admin pages: header band, then tabs
        // with a toolbar (refresh left, decisions right) above a grid card.
        var header = SayfaDuzeni.BaslikBandi("Yönetim", "Hesaplar ve başvurular",
            "Kullanıcı e-posta adreslerini, adminleri ve sanatçı başvurularını yönetin.");

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var adminTab = new XtraTabPage { Text = "Admin hesapları", Padding = new Padding(0, 16, 0, 0) };
        var memberTab = new XtraTabPage { Text = "Kayıtlı kullanıcılar", Padding = new Padding(0, 16, 0, 0) };
        var applicationTab = new XtraTabPage { Text = "Sanatçı / grup başvuruları", Padding = new Padding(0, 16, 0, 0) };

        (_admins, _adminView) = CreateGrid();
        var refreshAdmins = CreateButton("Adminleri yenile", 168, "svgimages/icon%20builder/actions_refresh.svg");
        var addAdmin = CreateButton("Admin hesabı ekle", 184, "svgimages/icon%20builder/actions_add.svg", primary: true);
        adminTab.Controls.Add(GridCard(_admins));
        adminTab.Controls.Add(SayfaDuzeni.AracCubugu([refreshAdmins], [addAdmin]));

        // Only the user list gets a search (filter) row; it can grow long.
        (_members, _memberView) = CreateGrid(filterRow: true);
        _artistChoice = new LookUpEdit { Width = 320 };
        _artistChoice.Properties.NullText = "Aynı e-postaya bağlı sanatçıyı seçin";
        _artistChoice.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _artistChoice.Properties.DisplayMember = nameof(GrupOzetSatiri.Ad);
        _artistChoice.Properties.ValueMember = nameof(GrupOzetSatiri.Id);
        var refreshMembers = CreateButton("Kullanıcıları yenile", 184, "svgimages/icon%20builder/actions_refresh.svg");
        _assignArtist = CreateButton("Sanatçıya ata", 160, "svgimages/business%20objects/bo_user.svg", primary: true);
        memberTab.Controls.Add(GridCard(_members));
        memberTab.Controls.Add(SayfaDuzeni.AracCubugu([refreshMembers], [_artistChoice, _assignArtist]));

        (_applications, _applicationView) = CreateGrid();
        var refreshApplications = CreateButton("Başvuruları yenile", 184, "svgimages/icon%20builder/actions_refresh.svg");
        var approve = CreateButton("Başvuruyu onayla", 176, "svgimages/diagramicons/check.svg", primary: true);
        var reject = CreateButton("Başvuruyu reddet", 176, "svgimages/outlook%20inspired/close.svg");
        applicationTab.Controls.Add(GridCard(_applications));
        applicationTab.Controls.Add(SayfaDuzeni.AracCubugu([refreshApplications], [reject, approve]));

        tabs.TabPages.AddRange([adminTab, memberTab, applicationTab]);
        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(48, 16, 48, 24) };
        body.Controls.Add(tabs);
        Controls.Add(body);
        Controls.Add(header);
        UiTheme.Apply(this);

        refreshAdmins.Click += async (_, _) => await LoadAdminsAsync();
        addAdmin.Click += async (_, _) => await AddAdminAsync();
        refreshMembers.Click += async (_, _) => await LoadMembersAsync();
        _memberView.FocusedRowChanged += (_, _) => UpdateArtistChoices();
        _assignArtist.Click += async (_, _) => await AssignArtistAsync();
        refreshApplications.Click += async (_, _) => await LoadApplicationsAsync();
        approve.Click += async (_, _) => await DecideApplicationAsync(true);
        reject.Click += async (_, _) => await DecideApplicationAsync(false);
        Load += async (_, _) =>
        {
            await LoadAdminsAsync();
            await LoadMembersAsync();
            await LoadApplicationsAsync();
        };
    }

    private static (GridControl Grid, GridView View) CreateGrid(bool filterRow = false)
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid)
        {
            OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False, ShowAutoFilterRow = filterRow },
            OptionsBehavior = { Editable = false, ReadOnly = true }
        };
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        return (grid, view);
    }

    private static GlassCardPanel GridCard(GridControl grid)
    {
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        card.Controls.Add(grid);
        return card;
    }

    private static SimpleButton CreateButton(string text, int width, string svg, bool primary = false)
    {
        var button = new SimpleButton { Text = text, Size = new Size(width, SayfaDuzeni.IkincilButonYuksekligi) };
        if (primary) SayfaDuzeni.Birincil(button);
        else SayfaDuzeni.Ikincil(button);
        UiTheme.SetSvgIcon(button, svg, new Size(16, 16), ImageLocation.MiddleLeft);
        return button;
    }

    private async Task LoadAdminsAsync()
    {
        try
        {
            _admins.DataSource = await BackendApiClient.AdminlariGetirAsync(_session);
            UiTheme.ApplyTurkishCaptions(_adminView);
            HideId(_adminView);
            Caption(_adminView, nameof(AdminHesabiSatiri.Eposta), "E-posta");
            Caption(_adminView, nameof(AdminHesabiSatiri.OlusturulduUtc), "Oluşturulma tarihi");
            Caption(_adminView, nameof(AdminHesabiSatiri.EtkinMi), "Etkin");
            _adminView.BestFitColumns();
        }
        catch (Exception ex) { ShowError(ex, "Admin hesapları yüklenemedi"); }
    }

    private async Task AddAdminAsync()
    {
        using var dialog = new AdminHesabiDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var account = await BackendApiClient.AdminHesabiOlusturAsync(_session, dialog.Eposta, dialog.Sifre);
            await LoadAdminsAsync();
            KonserMesajKutusu.Show($"Admin hesabı oluşturuldu: {account.Eposta}", "Admin hesabı eklendi");
        }
        catch (Exception ex) { ShowError(ex, "Admin hesabı eklenemedi"); }
    }

    private async Task LoadMembersAsync()
    {
        try
        {
            _members.DataSource = await BackendApiClient.ToplulukUyeleriniGetirAsync(_session);
            UiTheme.ApplyTurkishCaptions(_memberView);
            HideId(_memberView);
            Caption(_memberView, nameof(ToplulukUyesiSatiri.Eposta), "E-posta");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.OlusturulduUtc), "Kayıt tarihi");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.Rol), "Rol");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.SanatciAdi), "Sanatçı / grup");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.EtkinMi), "Etkin");
            _memberView.BestFitColumns();
            _artists = await BackendApiClient.GruplariGetirAsync(_session);
            UpdateArtistChoices();
        }
        catch (Exception ex) { ShowError(ex, "Kullanıcı hesapları yüklenemedi"); }
    }

    private void UpdateArtistChoices()
    {
        var member = _memberView.GetFocusedRow() as ToplulukUyesiSatiri;
        var choices = member is null
            ? Array.Empty<GrupOzetSatiri>()
            : _artists.Where(artist => string.Equals(artist.Eposta, member.Eposta, StringComparison.OrdinalIgnoreCase)).ToArray();
        _artistChoice.Properties.DataSource = choices;
        _artistChoice.EditValue = null;
        _assignArtist.Enabled = choices.Length > 0 && member is { EtkinMi: true, SanatciId: null };
    }

    private async Task AssignArtistAsync()
    {
        if (_memberView.GetFocusedRow() is not ToplulukUyesiSatiri member || _artistChoice.EditValue is not int artistId) return;
        if (KonserMesajKutusu.Show(
                $"{member.Eposta} adresli kullanıcıyı seçilen sanatçı hesabına atamak istiyor musunuz? Bu atamada sanatçı paneli parolası, kullanıcının kayıtlı hesabındaki parolayla eşitlenir.",
                "Sanatçı atamasını onayla", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.ToplulukUyesiniSanatciyaAtaAsync(_session, member.Id, artistId);
            await LoadMembersAsync();
            KonserMesajKutusu.Show("Sanatçı hesabı kullanıcıya atandı.", "Atama tamamlandı");
        }
        catch (Exception ex) { ShowError(ex, "Sanatçı ataması yapılamadı"); }
    }

    private async Task LoadApplicationsAsync()
    {
        try
        {
            _applications.DataSource = await BackendApiClient.GrupBasvurulariniGetirAsync(_session);
            UiTheme.ApplyTurkishCaptions(_applicationView);
            HideId(_applicationView);
            Caption(_applicationView, nameof(GrupBasvuruSatiri.GrupAdi), "Sanatçı / grup");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Tur), "Tür");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Mesaj), "Başvuru notu");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Durum), "Durum");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.OlusturulduUtc), "Başvuru tarihi");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Eposta), "Başvuran e-posta");
            _applicationView.BestFitColumns();
        }
        catch (Exception ex) { ShowError(ex, "Başvurular yüklenemedi"); }
    }

    private async Task DecideApplicationAsync(bool approve)
    {
        if (_applicationView.GetFocusedRow() is not GrupBasvuruSatiri application) return;
        if (application.Durum != "Bekliyor")
        {
            KonserMesajKutusu.Show("Bu başvuru daha önce karara bağlanmış.", "Başvuru tamamlandı");
            return;
        }
        var action = approve ? "onaylamak" : "reddetmek";
        if (KonserMesajKutusu.Show($"{application.GrupAdi} başvurusunu {action} istediğinize emin misiniz?", "Başvuru kararı", MessageBoxButtons.YesNo, approve ? MessageBoxIcon.Question : MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.GrupBasvurusuKarariVerAsync(_session, application.Id, approve);
            await LoadApplicationsAsync();
            if (approve) await LoadMembersAsync();
            KonserMesajKutusu.Show(approve ? "Başvuru onaylandı; kullanıcı sanatçı hesabına bağlandı." : "Başvuru reddedildi.", "Karar kaydedildi");
        }
        catch (Exception ex) { ShowError(ex, "Başvuru kararı kaydedilemedi"); }
    }

    private static void HideId(GridView view)
    {
        if (view.Columns["Id"] is { } id) id.Visible = false;
    }

    private static void Caption(GridView view, string field, string caption)
    {
        if (view.Columns[field] is { } column) column.Caption = caption;
    }

    private static void ShowError(Exception error, string title) =>
        KonserMesajKutusu.Show(error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
